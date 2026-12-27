# FastBip — Production Deployment Guide

This guide deploys FastBip to a Linux VPS with Docker Engine + Compose:
three containers — `caddy` (HTTPS), `app` (ASP.NET Core API + built React SPA),
`postgres` (PostgreSQL 17). Migrations run automatically at app startup.

Never run destructive commands (`docker compose down -v`, database drops) on production.

---

## 1. Prerequisites

- VPS with Docker Engine and the Compose plugin; 1 GB RAM is enough.
- Ports **80** and **443** open on the firewall (and 443/UDP for HTTP/3).
- DNS `A` record for the chosen hostname pointing at the VPS (for example `fastbip.example.com`). Caddy only issues a certificate once DNS resolves.
- Outbound HTTPS for the server (SMTP on the configured port, push services, package pulls during build).
- Git (or a copy/archive of this repository).

Checklist of ports after deployment: only 80/443 are published. `app` and `postgres` are reachable only on the compose network.

## 2. Get the code

```bash
sudo mkdir -p /opt/fastbip && sudo chown "$USER" /opt/fastbip
git clone <your-repo-url> /opt/fastbip
cd /opt/fastbip/deploy
```

The release candidate in this working tree includes the Caddy service and the
`ActiveOrderNumberUnique` migration. Commit/merge it first if you deploy from git.

## 3. Configure environment (`deploy/.env`)

`.env` is gitignored. Create it from the template:

```bash
cp .env.example .env    # only if .env does not exist yet
nano .env
```

Fill at least:

| Variable | Value |
| --- | --- |
| `APP_HOST` | Public hostname without scheme, e.g. `fastbip.example.com` |
| `POSTGRES_DB` | Default `FastBip` |
| `POSTGRES_USER` | Default `fastbip` |
| `POSTGRES_PASSWORD` | Strong random password |
| `CONNECTION_STRING` | `Host=postgres;Port=5432;Database=FastBip;Username=fastbip;Password=<same password>;` |
| `JWT_SECRET_KEY` | Random 32+ bytes: `openssl rand -base64 48` |
| `VAPID_PUBLIC_KEY` / `VAPID_PRIVATE_KEY` | `npx web-push generate-vapid-keys` |
| `VAPID_SUBJECT` | Optional. Blank uses `https://<APP_HOST>`. Or `mailto:admin@yourdomain.com` (real domain; Apple rejects `.local`/localhost) |
| `EMAIL_HOST` | SMTP host from your mail provider |
| `EMAIL_PORT` | `587` (STARTTLS) |
| `EMAIL_USERNAME` / `EMAIL_PASSWORD` | SMTP login |
| `EMAIL_FROM_ADDRESS` | Sender address allowed by the provider |
| `EMAIL_FROM_NAME` | `FastBip` (default) |
| `EMAIL_SECURITY` | `StartTls` (default). Built-in SMTP supports STARTTLS on 587, **not** implicit TLS 465. `None` only for a local test relay. |

Notes:
- While `EMAIL_HOST` or `EMAIL_FROM_ADDRESS` is blank, forgot-password answers 503 and the rest of the app works.
- `Frontend__BaseUrl` and `Cors__AllowedOrigins__0` are derived from `https://${APP_HOST}` in `docker-compose.yml` — reset links and customer QR links use that origin.
- Changing `JWT_SECRET_KEY` signs everyone out. Rotating VAPID keys forces every device to re-subscribe.
- Never commit `.env`.

If you use an external/managed PostgreSQL, set `CONNECTION_STRING` accordingly (for example `SSL Mode=Require`) and see **Using an existing reverse proxy or managed PostgreSQL** in `deploy/DEPLOY.md`.

### Secure environment checklist (run before first start)

```bash
cd /opt/fastbip/deploy
chmod 600 .env
./preflight.sh            # add --allow-no-email only if password reset is intentionally off
```

`preflight.sh` reads `.env` without sourcing or printing secret values. It blocks the deploy when:

- `APP_HOST` is empty, a placeholder, an IP address, or contains `https://` / a port / a path.
- `POSTGRES_PASSWORD` is empty, a placeholder, a default (`fastbip`, `postgres`), shorter than 12 characters, or contains `;`.
- `CONNECTION_STRING` misses required fields, still contains `CHANGE_ME`, or does not match `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` when `Host=postgres` (external hosts get a warning to check SSL mode).
- `JWT_SECRET_KEY` is empty, a placeholder, or shorter than 32 bytes.
- `VAPID_PUBLIC_KEY` / `VAPID_PRIVATE_KEY` are empty or not valid URL-safe base64 key shapes, or `VAPID_SUBJECT` contains localhost / `.local` / `example.com`.
- SMTP is incomplete (`EMAIL_HOST` + `EMAIL_FROM_ADDRESS` required; `EMAIL_PORT=465` is rejected because implicit TLS is unsupported; `EMAIL_SECURITY` must be `StartTls` or `None`). Missing SMTP credentials are a warning; `EMAIL_SECURITY=None` is a warning.
- `.env` is tracked by git, or its permissions allow group/other read.

Checklist for the VPS:

- [ ] `.env` exists only on the VPS with `chmod 600`, is ignored by git, and is never pasted in tickets or chat.
- [ ] Every secret is generated fresh for production (`openssl rand -base64 48` for JWT, `openssl rand -base64 24` for the DB password, `npx web-push generate-vapid-keys` for VAPID). Do not reuse local development values.
- [ ] `APP_HOST` has a public DNS `A` record pointing to the VPS (see section 6.1).
- [ ] SMTP credentials belong to the production sender domain and the domain has SPF, DKIM and DMARC configured by the mail provider.
- [ ] `BACKUP_REMOTE` points to a configured rclone remote (encrypted `crypt` remote recommended) and `rclone` is installed.
- [ ] Firewall allows only 80/tcp, 443/tcp, 443/udp and SSH; 5432 and 8080 are closed to the internet.
- [ ] Docker access is limited to root / the `docker` group; the host is patched and has automatic security updates.
- [ ] `docker compose config` is NOT pasted into tickets or chats: it expands secret values.
- [ ] `./preflight.sh` prints `Preflight result: READY`.

## 4. Database migration procedure

Migrations are automatic and safe to repeat:

1. On `docker compose up -d --build`, the `app` waits for the `postgres` healthcheck (`.database_healthy`), then runs `Database.MigrateAsync()` before accepting requests.
2. Current migrations: `InitialCreate`, `PushNotificationLanguages`, `PushDeviceNames`, `PushFailureTracking`, `AccessTokenRevocation`, `ActiveOrderNumberUnique`.
3. Verify:

```bash
docker compose logs app | grep -i migration
docker compose exec -T postgres psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" \
  -c 'SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId";'
```

Expected: all six rows above. The new `ActiveOrderNumberUnique` migration drops the old non-unique `IX_Orders_StoreId` index and creates the filtered unique index `IX_Orders_StoreId_OrderNumber` for active orders (`Status` 0, 1, 3). If existing data violates uniqueness, startup fails loudly before serving traffic — check duplicate active numbers per store before upgrading an old database:

```sql
SELECT "StoreId", "OrderNumber", count(*)
FROM "Orders" WHERE "Status" IN (0,1,3)
GROUP BY "StoreId", "OrderNumber" HAVING count(*) > 1;
```

If rows are returned, mark the extra duplicates completed/cancelled before deploying.

Keep the app at a single instance: migrations-at-startup and the in-memory token blacklist assume one `app` container.

## 5. Start the stack

```bash
cd /opt/fastbip/deploy
docker compose up -d --build
docker compose ps
docker compose logs -f app
```

Expected `docker compose ps`: `app` healthy, `caddy` Up, `postgres` healthy.
The image runs as a non-root user; app health is checked with `curl /health`.

## 6. Health verification

```bash
curl -i https://<APP_HOST>/health
# HTTP/2 200, body: Healthy

curl -sSI https://<APP_HOST>/ | head -20
# 200, text/html, Content-Security-Policy, X-Content-Type-Options: nosniff, X-Frame-Options: DENY

docker compose ps
docker compose logs --tail=50 app
docker compose logs --tail=50 caddy
```

If HTTPS fails, check the DNS record and `docker compose logs caddy` (certificate challenge). Ports 80/443 must be free and reachable from the internet.

### 6.1 Caddy HTTPS and certificate issuance validation

Production uses `deploy/Caddyfile`: site address `{$APP_HOST}`, zstd/gzip encoding, `reverse_proxy app:8080`. Caddy's automatic HTTPS obtains a publicly trusted certificate (Let's Encrypt, falling back to ZeroSSL) over the ACME challenge, stores it in the `caddy-data` volume, redirects HTTP (80) to HTTPS (443) with `308`, serves HTTP/3 on 443/UDP, and renews the certificate automatically about 30 days before expiry. The app trusts `X-Forwarded-Proto` from Caddy (compose network only), so HSTS and HTTPS-aware links work behind the proxy.

Procedure on the VPS:

```bash
# 1. DNS must resolve to this VPS from the public internet
dig +short A <APP_HOST>               # must print the VPS public IPv4
# 2. Nothing else may hold port 80/443; firewall must allow 80/443
sudo ss -ltnp | grep -E ':(80|443)\b' || echo 'ports free'
# 3. Start the stack and watch certificate issuance
docker compose up -d --build
docker compose logs -f caddy          # look for 'obtaining certificate' then 'certificate obtained successfully'
# 4. Verify certificate chain, hostname and dates from outside the VPS
echo | openssl s_client -connect <APP_HOST>:443 -servername <APP_HOST> 2>/dev/null \
  | openssl x509 -noout -subject -issuer -dates
curl -sS -D - -o /dev/null https://<APP_HOST>/health | grep -iE 'HTTP/|strict-transport-security|content-security-policy'
# 5. HTTP must redirect to HTTPS
curl -sS -o /dev/null -D - http://<APP_HOST>/health | grep -iE 'HTTP/|location'
# 6. Renewal check: Caddy renews automatically; keep the caddy-data volume
#    and re-check expiry from time to time: openssl x509 -enddate
```

Expected: certificate issuer is a public CA (Let's Encrypt / ZeroSSL), SAN matches `<APP_HOST>`, `/health` returns 200 with `Strict-Transport-Security` and CSP headers, and HTTP returns `308` to `https://<APP_HOST>/health`.

Troubleshooting:

| Symptom | Check |
| --- | --- |
| Caddy stays on `http-01` / `challenge failed` | DNS `A` record wrong or not propagated; port 80 blocked by firewall/cloud security group; another service on port 80 |
| ACME rate limit or repeated failures | Fix DNS/firewall first; check `docker compose logs caddy`; Caddy retries automatically; do not repeatedly recreate the container |
| Certificate issued for wrong host | `APP_HOST` has a scheme/port/path or `www.` mismatch; re-run `./preflight.sh` |
| Browser warning after DNS change | Restart `caddy` after DNS is correct: `docker compose restart caddy` |
| Renewal fails later | Port 80/443 must stay reachable permanently; keep `caddy-data` volume; check expiry with `openssl x509 -enddate` |

Local validation done in this audit (no public domain available): `caddy validate` reported `Valid configuration`, `caddy adapt` produced the HTTPS server with the host matcher and `app:8080` upstream, and a temporary Caddy container using `tls internal` (local CA) proxied to the app container. That test returned `308` HTTP → HTTPS, `/health` 200 over TLS with HSTS + CSP, and the SPA over HTTPS with 200 HTML. Real public certificate issuance must be confirmed on the VPS after DNS and ports are ready, and the output recorded in the acceptance record.

## 7. Smoke tests after deployment

Run from the VPS (replace host/values):

```bash
# 1. Health + SPA + security headers
curl -fsS https://<APP_HOST>/health
curl -fsSI https://<APP_HOST>/ | grep -iE 'content-security-policy|x-frame-options|x-content-type-options'
# Swagger must be off in production:
curl -s -o /dev/null -w '%{http_code}\n' https://<APP_HOST>/swagger/index.html   # expect 404

# 2. Public endpoints
curl -s https://<APP_HOST>/api/push/key
curl -s -o /dev/null -w '%{http_code}\n' https://<APP_HOST>/api/public/orders/not-a-real-token   # 404

# 3. CORS must only allow the app origin
curl -s -D - -o /dev/null -H 'Origin: https://evil.example' https://<APP_HOST>/api/push/key | grep -i access-control   # no output

# 4. Register a real test workspace (or use the UI)
curl -s -X POST https://<APP_HOST>/api/Auth/register \
  -H 'Content-Type: application/json' \
  -d '{"firstName":"Smoke","lastName":"Test","email":"smoke@yourdomain.com","username":"smoketest","password":"SmokeTest!2026","businessName":"Smoke Test Bistro"}'
```

Then in a browser on the public URL:

1. Sign in with the test owner, open **Stores**, create a store.
2. Open **Orders**, take order #1. Confirm the QR / customer link uses `https://<APP_HOST>/order/...`.
3. Open the customer link on a phone: order page shows the store and order #1, status Pending.
4. Mark the order Ready: customer page changes to Ready; status bar / push card shows the notification state.
5. Mark Complete.
6. **Forgot password**: request a reset link for the owner email; confirm the email arrives and the link opens the reset page; reset the password; confirm old sessions stop working and the new password signs in.
7. **Account/profile**: change password from Profile; confirm sign-in is required again afterwards.
8. Remove the smoke test workspace data through the admin UI or leave it as internal test data; do not leave the known test password active on a client workspace.

### 7.1 Password-reset email verification (production gate)

The workflow is verified end-to-end against the production image with a real SMTP conversation in this audit (32/32 checks: English, French and Arabic messages; reset page HTML; reset; old password, access token and refresh token rejected; used link rejected; wrong token generic error; unknown email generic answer with no email; 60-second per-account throttle). The local test used a temporary capture relay (`EMAIL_SECURITY=None`) because no production SMTP credentials are available in the repository.

Verify on production with the real provider:

1. `./preflight.sh` passes the SMTP checks (STARTTLS on 587).
2. Request a reset from `/forgot-password` in English, French and Arabic with a real mailbox. Confirm each message arrives (check spam), the subject/body are readable UTF-8, and the link starts with `https://<APP_HOST>/reset-password?email=...&token=...`.
3. Open the link, set a new password (12+ chars, digit, symbol), sign in with the new password. Confirm the old password fails and an already signed-in session is refused on its next request.
4. Re-open the same link: expect the generic "invalid or expired" message.
5. Request a reset for an unknown email: expect the same success message and no email.
6. Request twice within 60 seconds for the same account: only the first email arrives.
7. If mail fails: check `docker compose logs app` for `Could not send the password reset email` (recipient logs are masked); verify host, port 587, STARTTLS, credentials, sender domain SPF/DKIM/DMARC. Port 465 is not supported.

### 7.2 Employee-to-customer tracking verification

Automated by Playwright (`FastFront/FastBipFront/e2e/app.spec.ts`): owner registers, creates a store, onboards an Employee (one-time password), the employee signs in, takes order #1, the customer opens the tracking link, the employee marks Preparing → Ready → Completed, and the customer page updates automatically to Ready then Completed. Run against production with `FASTBIP_E2E_URL=https://<APP_HOST> npm run test:e2e` (use a disposable workspace). Also do one manual run on a real phone (checklist section 3).

## 8. Backup procedure (automated nightly + off-server copy)

`deploy/backup.sh` dumps the running PostgreSQL container (`pg_dump --clean --if-exists --no-owner`), writes to a `.part` file, checks size, verifies gzip integrity, keeps the archive in `deploy/backups/` (gitignored), prunes local archives older than `KEEP_DAYS` (default 14, or `KEEP_DAYS` in `.env`), then copies the archive with `rclone` to `BACKUP_REMOTE`, verifies the object exists on the remote, and prunes remote archives older than `KEEP_DAYS`. If `BACKUP_REMOTE` is empty the script writes the local file but exits non-zero (so monitoring sees missing off-server protection); `ALLOW_LOCAL_ONLY=1` skips the remote for local tests. A failed remote copy keeps the local archive and exits non-zero.

### Off-server storage setup (rclone, any S3-compatible / SFTP provider)

No off-server provider credentials are stored in this repository. Use any object storage you control (for example Backblaze B2, Cloudflare R2, Wasabi, AWS S3, or a second server over SFTP) through rclone. For privacy, wrap the provider remote in an rclone **crypt** remote so archives are encrypted on the VPS before upload:

```bash
# 1. Install rclone on the VPS (official install script or your package manager)
curl https://rclone.org/install.sh | sudo bash
# 2. Configure the storage provider remote, for example 'pixel' (S3-compatible endpoint, bucket, keys)
rclone config
# 3. Create an encrypted layer on top of it (choose a strong passphrase stored offline)
rclone config   # new remote -> name: backup-crypt -> type: crypt -> remote: pixel:fastbip-bucket -> set passwords
# 4. Check it works
rclone lsd backup-crypt:
```

Put the destination in `deploy/.env`:

```dotenv
BACKUP_REMOTE=backup-crypt:fastbip-backups
KEEP_DAYS=14
```

### Schedule the nightly job (cron)

```bash
cd /opt/fastbip/deploy
./preflight.sh                       # confirms .env and SMTP
PATH="$PATH" rclone lsd backup-crypt: >/dev/null && echo 'remote ok'
sudo ./install-backup-cron.sh        # writes /etc/cron.d/fastbip-backup (default 03:00 server time)
# options: --user fastbip  --schedule "0 3 * * *"  --dry-run  --log /var/log/fastbip-backup.log
```

The installer checks that `BACKUP_REMOTE` is set and shaped like `remote:path`, that `rclone` is installed, that the schedule has 5 valid fields, and that the run user exists. It creates the log file owned by the run user. The run user must belong to the `docker` group (or run as root) because `backup.sh` calls `docker compose exec`. Check:

```bash
cat /etc/cron.d/fastbip-backup
tail -n 20 backups/backup.log        # after the first run
# Manual test run as the cron user:
sudo -u fastbip ./backup.sh
```

Test and restore commands:

```bash
cd /opt/fastbip/deploy
BACKUP_DIR=/mnt/backups ./backup.sh   # optional local directory override
rclone ls backup-crypt:fastbip-backups/ | tail -5
```

Monitor the cron job: alert if the log contains `Backup failed` or `Backup is local only`, or if no new off-server object appears within 24 hours. Delete local archives outside the script only after confirming they exist on the remote.

### Restore procedure (isolated test, verified in this audit)

The same procedure was executed on a local PostgreSQL 17 container: dump → restore into a fresh database → row counts compared → test database dropped. On production, prefer restoring into a **separate** database first, then switching only if needed.

```bash
cd /opt/fastbip/deploy
# 1. Pick the archive
ls -lt backups/ | head

# 2. Restore into an isolated database (NEVER overwrite the live DB until you are sure)
docker compose exec -T postgres psql -U fastbip -d postgres \
  -c 'CREATE DATABASE "FastBipRestoreTest";'
gunzip -c backups/fastbip-YYYY-MM-DD_HHMM.sql.gz \
  | docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U fastbip -d FastBipRestoreTest

# 3. Compare key counts with production
for db in FastBip FastBipRestoreTest; do
  echo "[$db]"
  docker compose exec -T postgres psql -U fastbip -d "$db" -t -c \
    'SELECT (SELECT count(*) FROM "AspNetUsers") users,
            (SELECT count(*) FROM "Tenants") tenants,
            (SELECT count(*) FROM "Stores") stores,
            (SELECT count(*) FROM "Orders") orders;'
done

# 4. Drop the test database after verification
docker compose exec -T postgres psql -U fastbip -d postgres -c 'DROP DATABASE "FastBipRestoreTest";'
```

Full production restore into the live database (only during an incident):

```bash
docker compose stop app
gunzip -c backups/fastbip-YYYY-MM-DD_HHMM.sql.gz \
  | docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U fastbip -d FastBip
docker compose start app
```

The dump contains `--clean --if-exists`, so the restore drops and recreates tables. Always take a fresh pre-restore backup first.

## 9. Rollback procedure

### Application rollback (no schema change)

```bash
cd /opt/fastbip
git log --oneline -5
git checkout <previous-good-commit>
cd deploy
docker compose up -d --build app
docker compose logs --tail=50 app
curl -i https://<APP_HOST>/health
```

Data remains in the PostgreSQL volume. When rolling back to a commit before a migration, use note below.

### Rollback after `ActiveOrderNumberUnique` migration

The migration only replaces `IX_Orders_StoreId` with the filtered unique index `IX_Orders_StoreId_OrderNumber`; old app code still works with the new index (number uniqueness is enforced at DB level; old app returns 400/409 on the rare race). If you must remove the index, roll back the migration explicitly:

```bash
docker compose run --rm app dotnet ef database update AccessTokenRevocation --project FastBip
```

(If `dotnet ef` is not in the runtime image, restore the pre-upgrade backup instead.)

### Full restore rollback

Use the backup procedure above: stop `app`, restore the last good dump into `FastBip`, start `app`.

### If a deploy fails while building

The running old container keeps serving until the new image is built; `docker compose up -d --build` only replaces containers after a successful build. Fix or check out the previous commit and rerun.

## 10. Operations: logs, monitoring, disk, secrets

- **Logs**: `docker compose logs -f app` (structured ASP.NET logs include method, path, user id, status). Caddy logs TLS/proxy errors.
- **Monitoring**: poll `https://<APP_HOST>/health` every minute from an external monitor; alert on non-200. Also monitor disk usage for `postgres-data`, backups, `caddy-data`.
- **Disk**: `docker system df`, `df -h`. Prune old images cautiously (`docker image prune` only after verifying rollback image availability).
- **Memory**: `docker stats --no-stream`. Local audit observed peak memory of app ~203.5 MiB and PostgreSQL ~125.1 MiB during the 50-client, 30-minute staging load test (160,412 requests, 96,949 writes, 0 errors; see the readiness report section 8.8). Your VPS baseline will differ; monitor the first days.
- **Secrets**: secrets live only in `deploy/.env` (mode 600 recommended: `chmod 600 deploy/.env`). Do not paste values into tickets/chats. `.env` is gitignored and excluded from Docker build context.
- **Firewall**: allow inbound 80/tcp, 443/tcp, 443/udp and SSH; keep 5432 and 8080 closed. Compose publishes only Caddy ports; `app` and `postgres` stay on the compose network.
- **Restart/recovery**: all services have `restart: unless-stopped`; after a VPS reboot Docker restarts PostgreSQL, the app (migrations are idempotent) and Caddy. Verify `/health` after reboot.
- **Data Protection keys**: stored in the `dataprotection-keys` named volume, so password-reset links survive redeploys. `docker compose down -v` deletes Postgres data, keys and Caddy data — never run it on production.
- **Retention**: orders older than 24h (`Orders:RetentionHours`) and expired refresh tokens are deleted by the background worker every 30 minutes (`Orders:CleanupIntervalMinutes`). Completed push-outbox rows are purged after 1 day.

## 11. Known production limitations

- Single app instance assumed (in-memory JWT logout blacklist, in-memory password-reset email throttle, migrations at startup). Password reset/change/deactivation revocation is stored in PostgreSQL and survives restarts.
- Logout blacklist entries are lost on restart; the affected access token expires within 15 minutes (`Jwt:ExpirationInMinutes`).
- Built-in SMTP supports STARTTLS (587); implicit TLS 465 is unsupported.
- Rate limits trust `X-Forwarded-For` from the proxy; keep the app port on the internal network only (compose does this).
- Always run `docker compose -f docker-compose.yml up -d --build` without the local override on the VPS. Never copy `docker-compose.local.yml` usage there.
