# Deploying FastBip (app mode, PostgreSQL) to a VPS

Three containers: the API + built SPA (`app`), PostgreSQL (`postgres`) and
Caddy, which terminates HTTPS for the subdomain and proxies to the app.

The repository's root `Dockerfile` is shared with the portfolio demo. Here it is
built with `VITE_DEMO_MODE=false` and every `Demo__*` / SQLite value is
overridden, so this stack is the real app: PostgreSQL with migrations, no seeded
data, no Swagger UI.

## 1. Prerequisites

- A VPS with Docker Engine and the Compose plugin. **1 GB RAM is enough**:
  PostgreSQL needs about 100 MB, where SQL Server Express wanted roughly 2 GB.
- Ports **80** and **443** free on the host (Caddy needs both for the
  certificate challenge and for HTTPS).
- A DNS `A` record for the subdomain pointing at the VPS IP. Caddy only issues a
  certificate once the name resolves to this server.

## 2. Get the code on the server

```bash
sudo mkdir -p /opt/fastbip && sudo chown "$USER" /opt/fastbip
git clone <your-repo-url> /opt/fastbip
cd /opt/fastbip/deploy
```

## 3. Fill in the environment file

`deploy/.env` is gitignored. `deploy/.env.example` documents every key.

```bash
cp .env.example .env    # only when .env does not exist yet
nano .env
```

| Variable | What it is |
| --- | --- |
| `APP_HOST` | The public subdomain, e.g. `fastbip.example.com`. No scheme. |
| `POSTGRES_PASSWORD` | Password for the bundled PostgreSQL account. |
| `CONNECTION_STRING` | Points at the `postgres` service; change only this line to use a managed PostgreSQL. |
| `JWT_SECRET_KEY` | Token signing key, 32+ bytes. Changing it signs everyone out. |
| `VAPID_PUBLIC_KEY` / `VAPID_PRIVATE_KEY` | Web Push key pair. Rotating them makes every device re-subscribe. |
| `VAPID_SUBJECT` | `mailto:` address on a resolving domain, or the app's own https origin. Apple rejects placeholders such as `.local` or `localhost`. |

Generate missing values with:

```bash
openssl rand -base64 48          # JWT_SECRET_KEY
npx web-push generate-vapid-keys # VAPID keys
```

### Password reset email

`/api/Auth/forgot-password` emails a one-hour reset link. Sending uses SMTP; fill
these keys in the same `.env` file:

| Variable | What it is |
| --- | --- |
| `EMAIL_HOST` | SMTP server host from your mail provider. |
| `EMAIL_PORT` | `587` by default (STARTTLS). |
| `EMAIL_USERNAME` / `EMAIL_PASSWORD` | SMTP login from your mail provider. |
| `EMAIL_FROM_ADDRESS` | Sender address your provider allows. |
| `EMAIL_FROM_NAME` | Sender name; `FastBip` by default. |
| `EMAIL_SECURITY` | `StartTls` (default), or `None` for a local relay only. |

The built-in SMTP client uses STARTTLS on port 587; it does not support implicit
TLS on port 465. While `EMAIL_HOST` or `EMAIL_FROM_ADDRESS` is blank, the
forgot-password endpoint answers 503 and nothing else changes. The reset link is
built from `Frontend__BaseUrl`, so `APP_HOST` must be the public domain.

A successful reset ends every existing session at once: refresh tokens are
revoked and old access tokens are rejected on their next request. Access tokens
normally last 15 minutes (`Jwt:ExpirationInMinutes`).

## 4. Start it

```bash
docker compose up -d --build
docker compose logs -f app
```

The first boot applies the EF Core migrations to the empty database, so give it
a minute after PostgreSQL reports healthy.

## 5. Check it

```bash
curl -i https://<APP_HOST>/health          # 200 Healthy once the DB answers
docker compose ps                          # all three services Up
```

Then open `https://<APP_HOST>`, register a workspace, and create an order to see
the QR/order link and a push device subscription.

## Day-to-day

```bash
docker compose pull && docker compose up -d --build   # redeploy
docker compose logs -f app                            # API logs
docker compose down                                   # stop (data volumes kept)
```

`docker compose down -v` deletes the database volume as well — only do that when
you mean to start from an empty database.

## Using an existing reverse proxy or managed PostgreSQL

- **Ports 80/443 already taken** (for example by the portfolio's nginx): drop the
  `caddy` service and its `ports:` from `docker-compose.yml`, change `app` from
  `expose: 8080` to `ports: ["127.0.0.1:8080:8080"]`, and add an nginx `server`
  block for the subdomain with `proxy_pass http://127.0.0.1:8080;` plus the usual
  `proxy_set_header Host $host;` — TLS then stays with whatever already owns 443.
- **Managed PostgreSQL**: delete the `postgres` service and its volume, remove
  the `depends_on` block from `app`, and set `CONNECTION_STRING` to that server
  (usually with `SSL Mode=Require`).

## Running it locally (no domain, no TLS)

`docker-compose.local.yml` is a testing-only override: it publishes the API on
`http://localhost:8084` and PostgreSQL on `127.0.0.1:15432` (5432 is reserved on
some Windows machines), and points the app's public URL at the loopback origin.

```bash
cd deploy
# name the services: Caddy only belongs in front on the VPS and needs port 80
# (some Windows machines have it in a reserved range)
docker compose -f docker-compose.yml -f docker-compose.local.yml up -d --build postgres app
```

Then open <http://localhost:8084> and sign in. Never use that override on the
VPS: plain `docker compose up` keeps the database off the host network and puts
Caddy in front.

Running the API with `dotnet run` instead? It reads `appsettings.json`, which
points at `localhost:15432` with the `fastbip` user — override the password with
the one from `deploy/.env`:

```bash
ConnectionStrings__DefaultConnection="Host=localhost;Port=15432;Database=FastBip;Username=fastbip;Password=<from .env>" dotnet run --project FastBip
```

## Moving your existing accounts

`tools/FastBip.AccountMigration` copies workspaces, accounts, stores, employee
assignments and role assignments out of the old SQL Server database. Password
hashes move as-is, so everyone keeps their current password. Orders and push
subscriptions are deliberately left behind (orders expire after 24 hours, a push
subscription belongs to one browser).

```bash
# dry run first: prints what would be copied, writes nothing
dotnet run --project tools/FastBip.AccountMigration -- \
  'Server=LEGION\SQLEXPRESS;Database=FastBip;Trusted_Connection=True;TrustServerCertificate=True;' \
  'Host=localhost;Port=15432;Database=FastBip;Username=fastbip;Password=...' --dry-run

# then for real (re-running is safe: existing rows are skipped)
dotnet run --project tools/FastBip.AccountMigration -- \
  '<source>' '<target>'
```

Against the VPS, the target is the database inside the compose network, which is
not published. Run the tool on the server with a tunnel, e.g.

```bash
ssh -L 15432:127.0.0.1:15432 user@vps   # after adding the local override there,
                                        # or run the tool directly on the VPS
```

## Known limitations on a single VPS

These are acceptable for a test deployment; none of them affect normal use.

- **Data Protection keys live inside the container.** Password-reset and
  email-confirmation tokens issued before a redeploy stop working afterwards.
  Access tokens (JWT) and refresh tokens (hashed in the database) are unaffected.
- **The access-token blacklist is in memory.** Logging out blacklists the token's
  `jti` immediately, but a container restart clears that list, so a token that was
  signed out can be accepted again for at most its remaining lifetime (15 minutes).
  Refresh tokens are revoked in the database and stay revoked.
- **Rate limits key on the client IP from `X-Forwarded-For`.** Sign-in, sign-up
  and token refresh accept 10 requests per minute per IP; public order push
  subscribe and acknowledge accept 60 per minute per IP. Caddy sets that header.
  The app trusts it from any address, so keep port 8084 on loopback or behind
  Caddy, never published directly to the internet.
- **One app instance only.** The push outbox claims batches so two instances would
  not double-send, but the blacklist above and the migration-at-startup step both
  assume a single container.

## Backups

`deploy/backup.sh` dumps the database from the running stack and keeps the last
`KEEP_DAYS` archives (14 by default). It writes to `deploy/backups/`, which is
gitignored, and it deletes a half-written dump when `pg_dump` fails.

```bash
cd /opt/fastbip/deploy
./backup.sh                              # backups/fastbip-<date>.sql.gz
BACKUP_DIR=/mnt/backups ./backup.sh      # somewhere outside the project
KEEP_DAYS=30 ./backup.sh                 # keep a month
```

Run it nightly from cron:

```bash
crontab -e
# 03:00 every day, keep the log
0 3 * * * cd /opt/fastbip/deploy && ./backup.sh >> /var/log/fastbip-backup.log 2>&1
```

Check that a dump is usable, not just that the file exists:

```bash
# should list the tables (AspNetUsers, Orders, Stores, ...)
gunzip -c backups/fastbip-2026-12-14_0300.sql.gz | grep 'CREATE TABLE'
```

Restore into an empty database (the dump also drops existing tables):

```bash
gunzip -c backups/fastbip-2026-12-14_0300.sql.gz \
  | docker compose exec -T postgres psql -U fastbip -d FastBip
```

A backup on the same disk is not a backup. Copy the folder off the server, for
example with `rclone` or `scp`, and test a restore once before you trust it.
