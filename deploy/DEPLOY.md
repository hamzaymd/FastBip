# Deploying FastBip (app mode, PostgreSQL) to a VPS

Three containers: the API + built SPA (`app`), PostgreSQL (`postgres`) and
Caddy, which terminates HTTPS for the subdomain and proxies to the app. Caddy
reads `deploy/Caddyfile` and obtains the certificate for `APP_HOST`
automatically.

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

### Preflight check (required before start)

```bash
chmod 600 .env
./preflight.sh
```

`preflight.sh` checks permissions, all required variables, placeholders, key
formats, SMTP settings and connection-string consistency without printing
secret values. It must print `Preflight result: READY`. Use
`./preflight.sh --allow-no-email` only when password reset is intentionally off.
See `FASTBIP_DEPLOYMENT_GUIDE.md` for the full secure deployment checklist.

## 4. Start it

```bash
docker compose up -d --build
docker compose logs -f caddy   # must show 'certificate obtained successfully'
docker compose logs -f app
```

The first boot applies the EF Core migrations to the empty database, so give it
a minute after PostgreSQL reports healthy.

## 5. Check it

```bash
curl -i https://<APP_HOST>/health          # 200 Healthy once the DB answers
docker compose ps                          # app (healthy), caddy, postgres Up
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

- **Ports 80/443 already taken** (for example by the portfolio's nginx): use the
  `docker-compose.nginx.yml` override and start only `postgres` and `app`; do not
  start `caddy`. The override publishes the app on `127.0.0.1:8084`. Add an nginx
  `server` block for the subdomain with `proxy_pass http://127.0.0.1:8084;`,
  `proxy_set_header Host $host;`, `proxy_set_header X-Real-IP $remote_addr;`,
  `proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;` and
  `proxy_set_header X-Forwarded-Proto $scheme;` — TLS then stays with whatever
  already owns 443.

  ```bash
  docker compose -f docker-compose.yml -f docker-compose.nginx.yml up -d --build postgres app
  ```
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

- **Data Protection keys live in the `dataprotection-keys` Docker volume.**
  Password-reset links survive a normal redeploy. Deleting the volume (for
  example `docker compose down -v`) invalidates reset links issued before it.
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

`deploy/backup.sh` dumps PostgreSQL from the running stack (`--clean --if-exists`),
checks the size and gzip integrity, keeps the last `KEEP_DAYS` archives (14 by
default) in `deploy/backups/` (gitignored), and copies each archive off the server
with `rclone` to `BACKUP_REMOTE`. The off-server copy is verified after upload.
A failed dump, upload or verification exits non-zero (the local archive is kept
except for a bad dump); `ALLOW_LOCAL_ONLY=1` skips the remote for local tests.

Set up an off-server destination with rclone (any S3-compatible / SFTP provider;
wrap it in an rclone `crypt` remote so archives are encrypted before upload):

```bash
# on the VPS
curl https://rclone.org/install.sh | sudo bash
rclone config                                    # create provider remote, e.g. 'pixel'
# create an encrypted remote 'backup-crypt' pointing at pixel:<bucket>/fastbip
```

Add to `deploy/.env`:

```dotenv
BACKUP_REMOTE=backup-crypt:fastbip-backups
KEEP_DAYS=14
```

Install the nightly cron job (default 03:00 server time):

```bash
cd /opt/fastbip/deploy
sudo ./install-backup-cron.sh                    # writes /etc/cron.d/fastbip-backup
# options: --user fastbip  --schedule "0 3 * * *"  --dry-run  --log /path/backup.log
cat /etc/cron.d/fastbip-backup
tail -n 20 backups/backup.log                    # after the first run
```

Manual run and verification:

```bash
cd /opt/fastbip/deploy
./backup.sh                                      # local + off-server copy
rclone ls backup-crypt:fastbip-backups/ | tail -5
gunzip -c backups/fastbip-<date>.sql.gz | grep -c 'CREATE TABLE'   # sanity check
```

Restore into an isolated database first (the dump also drops existing tables):

```bash
docker compose exec -T postgres psql -U fastbip -d postgres \
  -c 'CREATE DATABASE "FastBipRestoreTest";'
gunzip -c backups/fastbip-<date>.sql.gz \
  | docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U fastbip -d FastBipRestoreTest
# compare row counts, then:
docker compose exec -T postgres psql -U fastbip -d postgres -c 'DROP DATABASE "FastBipRestoreTest";'
```

A backup on the same disk is not a backup. Monitor the backup log for failures
and confirm off-server copies regularly. Full restore and verification steps are
in `FASTBIP_DEPLOYMENT_GUIDE.md` section 8.
