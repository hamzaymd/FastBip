# FastBip — Release Readiness Report

Date: 2026-12-27 (initial audit) · Follow-up condition-closure pass: 2026-12-27
Scope: Full repository audit (backend, frontend, database, security, tests, infrastructure) against the release candidate in the working tree (based on `30f9de6`).
Status: **CONDITIONAL GO** — all engineering, code, configuration-template and automation conditions are closed locally (evidence in section 8). The remaining launch gates are production-environment acceptance steps that need the real VPS, real credentials and physical devices; see section 9.

No commit, push, deploy or production data change was performed.

---

## 1. What was audited

- **Architecture**: ASP.NET Core 10 (net10.0) API + React 19 / TanStack Router / Vite SPA in one container; PostgreSQL 17 in production; EF Core migrations applied at startup; background workers (`PushNotificationQueue`, `OrderRetentionService`).
- **Backend**: 8 controllers, 11 services, EF Core model and 6 migrations, Identity authentication with JWT access tokens (15 min) + rotating refresh tokens (14 days), per-user token version revocation, rate limiting, CORS, security headers, RFC 7807 error middleware, health checks, request logging.
- **Frontend**: 11 pages, auth guards, role guards, i18n (en/fr/ar + RTL), PWA manifest, service worker (app shell cache + Web Push), push subscription flows, order pad, public tracking page.
- **Infrastructure**: root `Dockerfile`, `deploy/docker-compose.yml`, `deploy/docker-compose.local.yml`, `deploy/Caddyfile`, `deploy/backup.sh`, `deploy/.env.example`, `deploy/DEPLOY.md`, `.github/workflows/ci.yml`.
- **Tests**: 70 backend tests (unit + HTTP integration), 3 Playwright E2E tests, live smoke/security/rate-limit script, mixed-endpoint load test, backup/restore drill on PostgreSQL 17.

The pre-existing `deploy/.env` is gitignored and was not read into the repository.

---

## 2. Tests executed — results

| Check | Command / tool | Result |
| --- | --- | --- |
| Backend build (Release used by Docker) | `dotnet build FastBip/FastBip.csproj` / Docker build | **PASS** (0 warnings, 0 errors) |
| Backend tests (full suite) | `dotnet test FastBip.Tests/FastBip.Tests.csproj` | **70 passed, 0 failed, 0 skipped** |
| NuGet vulnerability scan | `dotnet list FastBip/FastBip.csproj package --vulnerable --include-transitive` | **No vulnerable packages** |
| Frontend lint | `npm run lint` | **PASS** (0 errors, 0 warnings; was 15 errors) |
| Frontend type check + production build | `npm run build` (`tsc -b && vite build`) | **PASS** (chunk-size warning only: main bundle 557 kB / 169 kB gzip) |
| npm audit (prod deps) | `npm audit --omit=dev` | **0 vulnerabilities** |
| npm audit (all deps, after fix) | `npm audit` | **0 vulnerabilities** |
| Playwright E2E | `npx playwright test` (Chromium headless, local production container on 8084) | **4 passed, 0 failed** (follow-up added employee-to-customer workflow test; 15.8 s) |
| Production Docker image build | `docker compose -f docker-compose.yml -f docker-compose.local.yml build app` | **PASS** |
| Container health | Docker healthcheck (`curl /health`) + `curl` | **healthy, HTTP 200 "Healthy"** |
| PostgreSQL migrations | App startup on PostgreSQL 17 | **6/6 applied**, including new `20261227114351_ActiveOrderNumberUnique` |
| Unique index on live order numbers | `pg_indexes` query | `CREATE UNIQUE INDEX ... ("StoreId","OrderNumber") WHERE "Status" = ANY (ARRAY[0,1,3])` |
| Backup + restore drill | `deploy/backup.sh`, restore into isolated DB `FastBipRestoreTest` | **PASS**; row counts matched, restored app logged in and served the restored order (section 8.7) |
| Compose config validation | `docker compose config --quiet` | **PASS** |
| Caddy config validation | `caddy validate --adapter caddyfile` (`caddy:2-alpine`) | **Valid configuration** |
| Runtime version in image | `docker exec fastbip-app-1 dotnet --list-runtimes` | ASP.NET Core **10.0.16**, .NET **10.0.16** (patched) |
| E2E data cleanup | SQL cleanup by QA prefixes | local DB restored to 17 users / 13 tenants / 0 orders |

### Backend test suite content

Existing suites (59 tests) plus **11 new regression tests** (70 total):

- `AuthorizationApiTests` (new, 5): cross-tenant store/order isolation (404 on read, write, state change), employee access restricted to assigned stores, non-admin blocked from admin endpoints, role change invalidates old access token, duplicate store name returns 400.
- `LoginApiTests` (+2): deactivated account with wrong password does not reveal the ban; refresh token is single-use.
- `OrderServiceTests` (+1): database rejects two live orders with the same number; completed order frees the number.
- `OrderRetentionServiceTests` (new, 2): old orders and their subscriptions deleted, fresh orders kept, expired refresh tokens deleted; non-positive retention setting does not wipe orders.
- `PushNotificationQueueTests` (+1): a row claimed by an interrupted worker is skipped during the claim window and recovered afterwards.

### Playwright E2E (local production build)

1. Owner signs in, creates store via API, takes order #1 from the order pad, customer tracking page opens and shows Pending, staff mark Ready, tracking page updates to Ready by polling.
2. **Follow-up:** Owner onboards an Employee (one-time generated password); the employee signs in through the UI in a fresh browser context, creates order #1 from the employee order pad, the customer opens the tracking link in a separate context and sees Pending; the employee moves the order Preparing → Ready → Completed through the UI and the customer page updates to Ready then Completed.
3. Visitor creates an account in the signup UI and signs in.
4. Forgot-password page submits and shows the API error when SMTP is not configured.

### Live smoke and security checks (local production container, PostgreSQL)

| Check | Result |
| --- | --- |
| Register + login (two workspaces) | 200 / 200 |
| Create store + order | 201 / 200 |
| Two concurrent orders with same number | statuses `[200, 400]`, only **1** active order #2 stored |
| Public track → mark Ready → track → ack | 200 / 200 / status Ready / 204 |
| Cross-tenant store read, orders list, order PATCH | 404 / 404 / 404 |
| Refresh rotation: first / replay / new access token | 200 / 401 / 200 |
| Tampered JWT | 401 |
| Order number 31 | 400 |
| Weak password registration | 400 |
| Forgot-password with no SMTP config | 503 "Email sending is not configured on the server." |
| Rate limit (12 bad logins, one IP) | 10 × 401, then 2 × 429; `Retry-After: 60`; ProblemDetails message returned |
| Security headers on `/` | CSP with `frame-ancestors 'none'`, `nosniff`, `X-Frame-Options: DENY`, Referrer-Policy, Permissions-Policy; no HSTS over plain HTTP (expected) |
| Production surface | `/swagger/index.html` 404, `/orders` SPA fallback HTML 200, unknown `/api/...` 404 |
| CORS | allowed origin echoed, `https://evil.example` gets no ACAO header |

---

## 3. Performance results (local Docker Desktop, not a VPS)

Mixed-endpoint load test: 25 concurrent workers, 15 seconds, against the local production-parity container + PostgreSQL 17.

- Total requests: **23,170** — **1,543.7 req/s**, **0 errors (0.000%)**
- `GET /api/public/orders/{token}`: 11,666 requests — avg 12.15 ms, P50 11.09 ms, **P95 20.94 ms**, P99 31.28 ms
- `GET /api/orders?storeId=...` (authenticated): 6,890 requests — avg 19.34 ms, P50 18.27 ms, **P95 30.35 ms**, P99 38.39 ms
- `GET /api/dashboard/summary` (authenticated): 4,614 requests — avg 21.66 ms, P50 20.45 ms, **P95 33.07 ms**, P99 41.18 ms
- Container memory (sampled before/after): app 150.1 MiB → 188.7 MiB; PostgreSQL 59.57 MiB → 103.3 MiB

A public-only pass reached 1,932 req/s with P95 20.42 ms and 0 errors. These numbers show headroom for a single restaurant/group workload; they are not a VPS capacity guarantee and should be re-measured on the target VPS if high traffic is expected. The authenticated request path includes one extra database read per request (`OnTokenValidated` checks `AccessTokenVersion` and `IsDeactivated`).

---

## 4. Security audit findings

### Fixed in this release candidate

| # | Severity | Finding | Fix |
| --- | --- | --- | --- |
| 1 | **High (production deployment)** | `docker-compose.yml` had no Caddy service although `DEPLOY.md` described HTTPS through Caddy; production would have had no TLS front end / public entry point. | Added `deploy/Caddyfile` and `caddy` service (80/443, automatic TLS, named volumes), app now only `expose: 8080`, local override publishes `127.0.0.1:8084`. |
| 2 | **High (dependency)** | NuGet advisories: `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg, CVE-2026-128145, High), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` / `Microsoft.Extensions.Identity.Core` 10.0.14 (GHSA-47j5-f64q-w7xc, GHSA-fq9x-gv3c-8fxr, Moderate). | Upgraded packages to 10.0.16 (incl. explicit `Microsoft.Bcl.Cryptography` 10.0.16); runtime image confirmed 10.0.16; scan now reports zero vulnerable packages. |
| 3 | **Medium (concurrency)** | Two staff could create two live orders with the same number: the pre-check was not backed by a database constraint. | Added filtered unique index `(StoreId, OrderNumber) WHERE Status IN (0,1,3)` + migration `ActiveOrderNumberUnique`; loser gets 400/409; verified on PostgreSQL and by test. |
| 4 | **Medium (auth)** | Concurrent replay of one refresh token could rotate it twice (validate → revoke race). | New `TryConsumeRefreshTokenAsync` performs one conditional `UPDATE ... WHERE RevokedAt IS NULL`; only 1 affected row wins. Regression test covers single use. |
| 5 | **Medium (access control)** | Staff (`Employee`) could read another store's details and employee list within the same workspace by id. | `StoreService.GetByIdAsync` and `FindAccessibleStoreAsync` now require an employee assignment for employee-only users. Regression test added. |
| 6 | **Medium (auth)** | Role changes left the old role in access tokens for up to 15 minutes (demoted admin kept admin API access). | `UserService.ChangeUserRoleAsync` bumps `AccessTokenVersion` after a real role change; old token gets 401 and refresh issues the new role. Regression test added. |
| 7 | **Low/Medium (account enumeration)** | Login checked `IsDeactivated` before the password, so anyone could tell an address belonged to a banned account without knowing the password. | Password is verified first; generic "Invalid credentials." for wrong password, banned message only with the correct password. Test added. |
| 8 | **Low (error handling)** | Duplicate store/tenant name races surfaced as 500 (unique constraint). | `DbUpdateException` mapped to 400 with actionable message in store create, tenant create/update and signup workspace creation. Test added. |
| 9 | **Low (retention)** | Expired refresh tokens were never deleted (unbounded table growth). | Retention worker deletes expired refresh tokens each pass; test added. |
| 10 | **Low (security hardening)** | JWT validation did not restrict the accepted algorithm list. | `ValidAlgorithms = [SecurityAlgorithms.HmacSha256]`. |
| 11 | **Low (error contract/i18n)** | `messages.ts` stripped the ASP.NET `(Parameter 'dto')` suffix with an over-escaped regex that never matched. | Regex corrected; lint error removed as a side benefit. |
| 12 | **Low (build/CI)** | No CI workflow; frontend had 15 lint errors; `.env.example` began with `[TEMPLATE]` (invalid dotenv line); no healthcheck in image. | Added `.github/workflows/ci.yml` (backend build/test, frontend lint/build), fixed all lint errors, removed `[TEMPLATE]`, added `curl` + Docker `HEALTHCHECK` on `/health`. |
| 13 | **Low (docs)** | `DEPLOY.md` said Data Protection keys die on redeploy, while compose already mounts a named volume. | Corrected documentation to describe the `dataprotection-keys` volume. |

### Checked and found sound (no change needed)

- No raw SQL (`FromSqlRaw` / `ExecuteSqlRaw`) — EF LINQ only; no SQL injection path found.
- No `dangerouslySetInnerHTML` / `eval` in React code; React escapes output; push-test page escapes `<` when writing log HTML.
- JWTs are sent in the `Authorization` header, not cookies; CORS is restricted to configured origins; therefore no CSRF exposure on the JSON API.
- Password policy: 12+ chars, digit, non-alphanumeric; Identity lockout after 5 failures for 15 minutes; auth rate limit 10/min/IP verified live; public endpoints 60/min/IP.
- Public QR tokens: 256-bit random, stored hashed (SHA-256), lookup by hash, expiry enforced; errors do not reveal order existence; customer ack returns 204 even for unknown tokens.
- Web Push endpoint allowlist: only `fcm.googleapis.com`, `updates.push.services.mozilla.com`, `*.push.apple.com`, `*.notify.windows.com`, HTTPS, default port, no userinfo/fragment — blocks SSRF via subscription endpoints. Subscription keys are validated as P-256 points and 16-byte auth secret.
- Push subscriptions are scoped by user/tenant/store or order; staff status list only exposes devices inside the caller's workspace.
- Password reset: one generic response for unknown/deactivated/throttled accounts, 1-hour single-use token, lockout cleared, refresh tokens revoked, access-token version bumped; per-account email throttle 60s.
- Deactivation/password change/deletion: refresh tokens revoked and/or version bump; `OnTokenValidated` rejects deactivated or deleted accounts.
- Error middleware returns generic 500 without internals; logs include method/path/user id/status; email recipients masked in logs.
- No secrets tracked in git; `.env`, `appsettings.Development.json`, local `.env.local` are ignored; tests contain only throwaway credentials.
- Docker runtime runs as non-root `$APP_UID`; PostgreSQL is not published to the host in production compose; app port is not published in production compose.
- Backup script uses `set -euo pipefail`, writes to `.part`, validates size, prunes by age; restore verified.
- `deploy/.env.example` documents every required variable; production compose maps them into ASP.NET configuration.

---

## 5. Remaining issues and accepted risks

| Severity | Item | Status / action |
| --- | --- | --- |
| **Production acceptance gate (SMTP)** | Password-reset workflow is verified end-to-end against the production image with a real SMTP conversation (32/32 checks, section 8.3). Real mail-provider credentials are not in the repository and the local `deploy/.env` has no `EMAIL_*` values; forgot-password correctly returns 503 until SMTP is configured. | On the VPS set `EMAIL_HOST`, `EMAIL_PORT=587`, `EMAIL_USERNAME`, `EMAIL_PASSWORD`, `EMAIL_FROM_ADDRESS`, `EMAIL_FROM_NAME`, `EMAIL_SECURITY=StartTls`; run guide section 7.1 with real mailboxes (EN/FR/AR) and confirm SPF/DKIM/DMARC. |
| **Production acceptance gate (environment values)** | Production values do not exist yet on a VPS: `APP_HOST` (DNS A record ready), `POSTGRES_PASSWORD`, matching `CONNECTION_STRING`, `JWT_SECRET_KEY` (32+ bytes), `VAPID_PUBLIC_KEY`, `VAPID_PRIVATE_KEY`, `VAPID_SUBJECT` (or blank), `EMAIL_*`, `BACKUP_REMOTE`. The current local `deploy/.env` was NOT modified and fails preflight (`APP_HOST` empty; SMTP missing). | `deploy/preflight.sh` is implemented and tested (section 8.1). On the VPS fill `deploy/.env` with fresh secrets, `chmod 600`, run `./preflight.sh` until `READY`, then `docker compose up -d --build`. |
| **Production acceptance gate (HTTPS issuance)** | Real public certificate issuance by Caddy cannot be tested without the public domain and VPS. Config, redirect, headers and TLS proxy behavior were validated locally (section 8.2). | Deploy on the VPS with DNS + ports 80/443; verify public certificate issuer/SAN/dates, HTTP→HTTPS 308, HSTS and `/health` using guide section 6.1; record outputs. |
| **Production acceptance gate (push devices)** | Real push delivery and OS behavior on physical devices cannot be automated here (no devices). Server-side Web Push encryption/signing is unit-tested (`WebPushTests`); queue/failure recovery is covered by tests. | Detailed Android (A1–A24) and iOS (I1–I23) acceptance cases plus trigger steps and sign-off tables are now in `FASTBIP_MANUAL_QA_CHECKLIST.md` section 4; run and sign off on physical devices before launch. |
| **Production acceptance gate (off-server backups)** | Off-server storage credentials cannot be configured in this environment. Backup automation is implemented and tested locally with an rclone stub (section 8.6). | On the VPS install `rclone`, configure an encrypted `crypt` remote, set `BACKUP_REMOTE` in `.env`, run `sudo ./install-backup-cron.sh`, run `./backup.sh` once and confirm the archive with `rclone ls` (guide section 8). |
| Low | In-memory JWT blacklist and password-reset email throttle reset on restart; single app instance assumed. | Documented in `DEPLOY.md`; password reset/password change/deactivation still revoke through the database-backed version counter. |
| Low | `PUT /api/push/language` is anonymous (rate-limited) and identifies the device only by its unguessable push endpoint. | Accepted: endpoint is a browser-held capability; worst case is changing the alert language of a known device. |
| Low | Profile email change does not require email confirmation. | Accepted for now; only the signed-in account or an admin can change it. |
| Low | Admin can demote/delete themselves or the last admin; no last-admin guard. | Operational risk, not a data leak; add a guard in a future release if required. |
| Low | `AllowedHosts` remains `*`; app links are built from configured `Frontend:BaseUrl`, not the Host header. | Accepted; can later pin to `APP_HOST`. |
| Low | `push-test.html` diagnostic page ships in `wwwroot` and is exempt from CSP (needs inline script). | First-party static page, no external resources; remove from production build if not needed by support. |
| Low | Main frontend bundle 557 kB (169 kB gzip) triggers Vite's 500 kB warning. | Cosmetic; no functional effect. |
| Info | The 4 Playwright E2E tests are not yet in CI because they need a running app + database; CI runs backend build/tests and frontend lint/build. | Run `FASTBIP_E2E_URL=https://<APP_HOST> npm run test:e2e` against production before release. |

---

## 6. Files modified / added

**Backend**
- `FastBip/FastBip.csproj`, `FastBip.Tests/FastBip.Tests.csproj` — dependency upgrades (10.0.16, explicit patched `Microsoft.Bcl.Cryptography`).
- `FastBip/Data/ApplicationDbContext.cs` — filtered unique index on live order numbers.
- `FastBip/Migrations/20261227114351_ActiveOrderNumberUnique.cs` (+ `.Designer.cs`), `ApplicationDbContextModelSnapshot.cs` — migration and model snapshot.
- `FastBip/Program.cs` — JWT `ValidAlgorithms`.
- `FastBip/Services/AuthService.cs` — password-first ban check, duplicate workspace race handling, atomic refresh rotation.
- `FastBip/Services/Interfaces/IRefreshTokenService.cs`, `FastBip/Services/RefreshTokenService.cs` — `TryConsumeRefreshTokenAsync`.
- `FastBip/Services/UserService.cs` — token version bump on role change.
- `FastBip/Services/StoreService.cs` — employee store scoping, duplicate store name handling.
- `FastBip/Services/TenantService.cs` — duplicate tenant name handling.
- `FastBip/Services/OrderRetentionService.cs` — expired refresh token cleanup, testable internal cleanup method.
- Tests added/updated: `FastBip.Tests/Integration/AuthorizationApiTests.cs` (new), `FastBip.Tests/Unit/OrderRetentionServiceTests.cs` (new), `FastBip.Tests/Integration/LoginApiTests.cs`, `FastBip.Tests/Unit/OrderServiceTests.cs`, `FastBip.Tests/Unit/PushNotificationQueueTests.cs`.

**Frontend**
- `FastFront/FastBipFront/package.json`, `package-lock.json` — added `@playwright/test` dev dependency, `test:e2e` script, `npm audit fix` (0 vulnerabilities).
- `FastFront/FastBipFront/playwright.config.ts`, `FastFront/FastBipFront/e2e/app.spec.ts` — new E2E suite.
- `FastFront/FastBipFront/src/i18n/i18nContext.ts` (new), `src/components/auth/RouteLayouts.tsx` (new), `src/router.tsx`, `src/i18n/I18nProvider.tsx`, `src/i18n/messages.ts` — lint fixes (hook/context split, router layouts, regex bug).
- `src/components/layout/AppShell.tsx`, `src/components/notifications/NotificationStatusBar.tsx`, `src/components/orders/CreateOrderForm.tsx`, `src/components/orders/OrderNotificationsCard.tsx`, `src/components/stores/StoreEmployeesModal.tsx`, `src/hooks/useAsyncResource.ts`, `src/pages/BusinessPage.tsx`, `src/pages/OrdersPage.tsx`, `src/pages/admin/AdminUsersPage.tsx`, `src/services/pushService.ts` — lint/state-pattern fixes (no user-visible behaviour change intended; E2E verifies the main flow).
- Import path updates from `i18n/I18nProvider` to `i18n/i18nContext` in the files that use `useI18n`.
- `FastFront/FastBipFront/.gitignore` — ignore `test-results`, `playwright-report`.

**Infrastructure / docs**
- `Dockerfile` — install `curl`, add `HEALTHCHECK`.
- `deploy/docker-compose.yml` — add `caddy`, volumes, healthcheck, app `expose` instead of host port.
- `deploy/docker-compose.local.yml` — publish app on `127.0.0.1:8084`.
- `deploy/Caddyfile` (new), `deploy/.env.example` (removed `[TEMPLATE]`), `deploy/DEPLOY.md` (Caddy healthcheck line, Data Protection key note).
- `.github/workflows/ci.yml` (new).
- `FASTBIP_RELEASE_READINESS_REPORT.md`, `FASTBIP_DEPLOYMENT_GUIDE.md`, `FASTBIP_MANUAL_QA_CHECKLIST.md` (new).

**Follow-up pass (condition closure)**
- `deploy/preflight.sh` (new) — validates `.env` permissions, git tracking, hostname, PostgreSQL/connection-string match, JWT length, VAPID/format/subject, SMTP host/from/port/security; never prints secrets.
- `deploy/backup.sh` (modified) — reads `.env` settings, verifies gzip integrity, requires `BACKUP_REMOTE` (rclone `remote:path`) by default, copies off-server, verifies the remote object, prunes remote archives, exits non-zero on failure and keeps the local archive. `ALLOW_LOCAL_ONLY=1` for local tests.
- `deploy/install-backup-cron.sh` (new) — installs `/etc/cron.d/fastbip-backup` (default 03:00), validates remote/rclone/schedule/user, supports `--dry-run`, `--user`, `--schedule`, `--log`, `--allow-local-only`.
- `deploy/.env.example` — added `BACKUP_REMOTE` and `KEEP_DAYS`.
- `deploy/DEPLOY.md` — preflight step, Caddy certificate log check, automated/off-server backup instructions.
- `FASTBIP_DEPLOYMENT_GUIDE.md` — secure environment checklist, Caddy HTTPS/issuance validation procedure and troubleshooting, SMTP production verification, employee-flow verification, rclone/cron backup setup.
- `FASTBIP_MANUAL_QA_CHECKLIST.md` — section 4 expanded into detailed Android (A1–A24), iOS (I1–I23) and desktop push acceptance cases with preconditions, trigger steps and sign-off tables; acceptance criteria updated.
- `FastFront/FastBipFront/e2e/app.spec.ts` — added 4th E2E test (employee onboarding → employee UI order → customer tracking Ready → Completed).
- Removed an accidental empty directory `deploy/Caddyfile;C` created during local validation (never tracked).

---

## 7. Main commands executed (summary)

```bash
dotnet build FastBip/FastBip.csproj -nologo -v q
dotnet test FastBip.Tests/FastBip.Tests.csproj -nologo -v q
dotnet ef migrations add ActiveOrderNumberUnique --project FastBip
dotnet list FastBip/FastBip.csproj package --vulnerable --include-transitive
dotnet package search <package> --exact-match
cd FastFront/FastBipFront && npm install -D @playwright/test && npx playwright install chromium
npm run lint && npm run build && npx playwright test
npm audit --omit=dev && npm audit fix && npm audit
cd deploy && docker compose -f docker-compose.yml -f docker-compose.local.yml build app
docker compose ... up -d postgres && docker compose ... up -d --no-deps app
docker compose ... exec -T postgres psql -U fastbip -d FastBip ...   # migrations, index, counts, QA cleanup
./backup.sh && restore into FastBipRestoreTest && compare counts && drop test DB
docker compose config --quiet
MSYS2_ARG_CONV_EXCL='*' docker run --rm ... caddy:2-alpine caddy validate ...
docker exec fastbip-app-1 dotnet --list-runtimes
node <temp smoke script>   # live smoke, security headers, CORS, rate limit, refresh rotation, concurrent order
node <temp load script>    # 25 workers x 15 s mixed-endpoint load test
```

Temporary scripts and test artifacts were removed; local QA rows were deleted from PostgreSQL.

**Follow-up pass commands:**

```bash
# Environment preflight (fixtures + current deploy/.env, no secret values printed)
ENV_FILE=C:/tmp/preflight-good.env ./deploy/preflight.sh
ENV_FILE=C:/tmp/preflight-bad.env ./deploy/preflight.sh
./deploy/preflight.sh --allow-no-email

# Caddy validation and local TLS proxy simulation (temporary tls internal Caddyfile)
docker run --rm -e APP_HOST=fastbip.example.com -v C:/dev/deploy/Caddyfile:/etc/caddy/Caddyfile:ro caddy:2-alpine caddy validate --adapter caddyfile
# temporary Caddy container on fastbip_default -> HTTPS /health, HTTP 308, HSTS/CSP, SPA 200

# Password-reset email workflow via local SMTP capture relay + production image on 8085
node C:/tmp/fastbip-reset-e2e.mjs    # 32/32 checks; EN/FR/AR messages, reset, revocation, reuse, throttle

# 30-minute, 50-VU mixed load test against local production-parity staging stack
node C:/tmp/fastbip-stage-load.mjs   # background; progress sampled every 15 s; docker stats every 30 s

# Backup automation and off-server copy (stub rclone) + restore drill
ENV_FILE=C:/tmp/preflight-good.env BACKUP_DIR=C:/tmp/backup-qa ./deploy/backup.sh
FAKE_RCLONE_FAIL=1 ... ./deploy/backup.sh
ENV_FILE=C:/tmp/backup-no-remote.env ./deploy/backup.sh
ALLOW_LOCAL_ONLY=1 ENV_FILE=C:/tmp/backup-no-remote.env ./deploy/backup.sh
./deploy/install-backup-cron.sh --dry-run --user proxy [--schedule ...]
# restore archive into FastBipRestoreTest -> compare counts -> temp app on 8086 -> login + public order -> drop DB

# Final checks
npm run lint && npm run build && npx playwright test   # 0 errors, 4 passed
cd FastFront/FastBipFront && npm audit --omit=dev && npm audit   # 0 vulnerabilities
dotnet build FastBip/FastBip.csproj -c Release -nologo         # 0 warnings, 0 errors
dotnet test FastBip.Tests/FastBip.Tests.csproj -nologo -v q     # 70/70 passed
dotnet list FastBip/FastBip.csproj package --vulnerable --include-transitive
git diff --check
```

Temporary scripts, fixtures and test artifacts were removed; local QA rows were deleted from PostgreSQL (baseline 17 users / 13 tenants / 10 stores / 0 orders restored).

---

## 8. Condition closure evidence (follow-up pass, 2026-12-27)

No new application features or refactors were introduced in this pass. Application code was unchanged; changes were operational scripts, CI/E2E test coverage and documentation. No production secret was read, invented or modified; no deploy was performed.

### 8.1 Condition 1 — Production environment configuration and secure deployment checklist

**Status: CLOSED (script + checklist + tests); VPS values must be filled by the owner.**

- Added `deploy/preflight.sh`. It reads `.env` without sourcing/printing values and fails on: missing/placeholder/IP/scheme/port/path `APP_HOST`; empty/default/short/`;` PostgreSQL password; missing/inconsistent `CONNECTION_STRING`; `JWT_SECRET_KEY` under 32 bytes; invalid VAPID keys or placeholder `VAPID_SUBJECT`; incomplete SMTP or unsupported port 465/security value; group/world-readable `.env`; `.env` tracked by git. Missing SMTP fails unless `--allow-no-email` is given; `EMAIL_SECURITY=None` is warned.
- Fixture test (throwaway values, not real credentials): valid fixture → all checks PASS, `Preflight result: READY (1 warning(s))`, exit 0; the warning is only file mode 644 on the Windows filesystem (on Linux `chmod 600` clears it). Invalid fixture (scheme in `APP_HOST`, `CHANGE_ME` DB password, connection-string mismatch, short JWT, missing SMTP) → 5 blocking failures, exit 1.
- Current local `deploy/.env` (left untouched, secrets not displayed): preflight with `--allow-no-email` reports `NOT READY` — `APP_HOST is empty`; `EMAIL_*` missing; file mode 644. This confirms the check catches the known gaps. The production values must come from the owner.
- Secure deployment checklist added to `FASTBIP_DEPLOYMENT_GUIDE.md` section 3 (fresh secrets, DNS, SMTP domain/SPF/DKIM/DMARC, rclone, firewall, permissions, preflight READY). `deploy/DEPLOY.md` links to it. `.env.example` now includes `BACKUP_REMOTE` and `KEEP_DAYS`.
- `docker compose config --quiet` passes; services are `postgres`, `app`, `caddy`; no `.env` or key files are tracked in git; runtime image is .NET/ASP.NET Core 10.0.16.

### 8.2 Condition 2 — Caddy HTTPS configuration and certificate issuance procedure

**Status: CONFIG AND PROXY BEHAVIOR VALIDATED LOCALLY; public certificate issuance remains a VPS acceptance step (no public domain/VPS available here).**

- `caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile` with production `deploy/Caddyfile`: **Valid configuration**.
- `caddy adapt` output: HTTPS server listening on `:443`, route matched on host `fastbip.example.com`, zstd/gzip encoding, `reverse_proxy` upstream `app:8080`. Production Caddyfile has no `tls internal`; automatic public ACME remains enabled.
- Local TLS proxy simulation (temporary Caddyfile with `{http_port 80, https_port 443}`, `fastbip.test { tls internal; reverse_proxy app:8080 }`, temporary Caddy container on the compose network): Caddy log `certificate obtained successfully` (issuer `Caddy Local Authority - ECC Intermediate`), TLS handshake and certificate dates valid for the test host.
- Through the simulated proxy: `GET https://…/health` → `200 OK` with body `Healthy`, `Strict-Transport-Security: max-age=31536000; includeSubDomains`, CSP, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, Referrer-Policy and Permissions-Policy; `GET http://…/health` → `308 Permanent Redirect` to `https://fastbip.test/health`; `GET /orders` → `200 text/html` SPA.
- Documented the full production issuance procedure, validation commands, renewal requirements (`caddy-data` volume, ports 80/443 permanent) and troubleshooting table in `FASTBIP_DEPLOYMENT_GUIDE.md` section 6.1. Real Let's Encrypt/ZeroSSL issuance and browser-trusted certificate verification must be recorded on the VPS.

### 8.3 Condition 3 — Password-reset email workflow

**Status: WORKFLOW CLOSED (32/32 checks against the production image with a real SMTP conversation); real-provider deliverability remains a VPS acceptance step.**

Method: temporary container from the production image (`fastbip-app:latest`) on port 8085 connected to the local PostgreSQL, with `Email__Host=host.docker.internal`, `Email__Port=2525`, `Email__Security=None`, `Email__FromAddress=no-reply@fastbip.test` and `Frontend__BaseUrl=http://127.0.0.1:8085`; a temporary local SMTP capture relay received the real `SmtpClient` messages. No external email was sent and no production credentials were used.

- **32 checks passed, 0 failed**, with 3 captured MIME messages (English, French, Arabic; base64 UTF-8 decoded):
  - English subject `Reset your FastBip password`; recipient/envelope sender correct; reset link starts with the configured `Frontend__BaseUrl` → `/reset-password?email=...&token=...`; reset page returns SPA HTML 200.
  - Reset with emailed token → 200; old password login → 401; old access token → 401; old refresh token → 401; new password login → 200; new access token on protected endpoint → 200.
  - Reusing the reset token → 400 generic `This reset link is invalid or has expired. Request a new one.`; wrong token → same 400.
  - Unknown email → 200 same generic answer and **no** message sent; second request within 60 s → 200 and **no** second message.
  - French subject `Réinitialiser votre mot de passe FastBip` and French body text; Arabic subject `إعادة تعيين كلمة مرور FastBip` and Arabic body text (UTF-8 preserved through SMTP).
- Production SMTP provider delivery (inbox/spam, SPF/DKIM/DMARC) cannot be verified without real credentials; the exact production test steps are in `FASTBIP_DEPLOYMENT_GUIDE.md` section 7.1.

### 8.4 Condition 4 — Employee-to-customer order tracking workflow

**Status: CLOSED (automated end-to-end); physical-phone check remains in the manual checklist.**

- Added Playwright test #4 in `FastFront/FastBipFront/e2e/app.spec.ts`: owner registers → signs in via UI → creates store → onboards a new Employee account through the owner API (role `Employee`, one-time generated password) → employee signs in via UI in a new browser context → opens the employee **Order pad** → creates order #1 → customer opens the tracking link in a separate context and sees `Pending` → employee presses `Preparing`, `Mark ready`, `Completed` in the UI → customer page polls to `Ready` (with `Ready for pickup`) then `Completed` (with `Collected`).
- Full E2E suite: **4 passed, 0 failed** (15.8 s) against the local production-parity container on 8084; employee access restrictions, cross-tenant isolation and employee store scoping are also covered by 70 backend tests.
- Two initial test-code selector issues were fixed (employee UI uses `Order pad`/`Take an order`; duplicate action buttons exist in the just-created card and orders table; `Ready for pickup` also appears in the in-app banner). No application code was changed.
- Real-phone customer journey remains in `FASTBIP_MANUAL_QA_CHECKLIST.md` section 3.

### 8.5 Condition 5 — Detailed manual iOS and Android push acceptance checklist

**Status: CLOSED (checklist prepared); device execution is still required before launch.**

- `FASTBIP_MANUAL_QA_CHECKLIST.md` section 4 expanded with: automated-vs-device coverage statement; preconditions (HTTPS, VAPID, trigger methods for staff new-order, customer Ready, repeat alerts, ack); **24 Android cases (A1–A24)**; **23 iOS/iPadOS cases (I1–I23)**; 6 desktop cases (D1–D6); per-device sign-off table; explicit launch gate requiring A1–A23 and I1–I22 on at least one physical Android and one physical iPhone.
- Cases cover install/Home Screen rules, permission deny/allow/reset, browser-tab restrictions, subscription and device list, test notification, staff new-order alerts in foreground/background/closed app, customer Ready alerts foreground/lock-screen/background/closed app, repeat timing (~10 s, up to ~45 deliveries) and replacement/grouping, tap/`Got it`/`Track order` actions, auto-ack on page open, turn off/re-enable, sign-out detachment, French/Arabic localization, reinstall/subscription cleanup, failing-device removal threshold, language switching and iOS Low Power/Focus recording.
- No physical iOS/Android device was available here; nothing in section 4 was executed or marked passed.

### 8.6 Condition 6 — Automated nightly PostgreSQL backups and off-server storage

**Status: IMPLEMENTED AND LOCALLY TESTED; production rclone remote needs the owner's storage credentials.**

- `deploy/backup.sh`: reads `POSTGRES_USER`, `POSTGRES_DB`, `KEEP_DAYS` and `BACKUP_REMOTE` from the environment or `deploy/.env`; writes `.part`, checks size, runs `gzip -t`, prunes local archives, then requires an rclone `remote:path` unless `ALLOW_LOCAL_ONLY=1`; copies with `rclone copy`, verifies the object with `rclone lsf --files-only`, prunes remote archives with `rclone delete --min-age`, and exits non-zero on any failure (keeping the local archive if only the copy fails).
- `deploy/install-backup-cron.sh`: installs `/etc/cron.d/fastbip-backup` with default schedule `0 3 * * *` (server local time), run user default `SUDO_USER` (must be a valid Linux user; belongs to `docker` group), log `deploy/backups/backup.log`, quoting-safe paths, checks `BACKUP_REMOTE` shape and rclone presence (unless `--allow-local-only`), validates 5 cron fields, supports `--dry-run`, `--user`, `--schedule`, `--log`.
- Test evidence (rclone stub in a temporary PATH; no real remote credentials):
  - Backup + off-server copy: exit 0; local archive 15,769 bytes, `gzip -t` OK; remote stub received the archive; rclone calls were `copy`, `lsf ... --files-only`, `delete ... --include fastbip-*.sql.gz --min-age 14d`; log `Off-server copy verified`.
  - Copy failure (`FAKE_RCLONE_FAIL=1`): exit 1; local archive kept; error `off-server copy failed; local backup kept`.
  - Missing `rclone` in PATH with `BACKUP_REMOTE` set: exit 1; `rclone is not installed`.
  - Missing `BACKUP_REMOTE`: local archive written, exit 1, `Backup is local only`.
  - `ALLOW_LOCAL_ONLY=1`: exit 0 with warning skipped off-server copy.
  - Installer dry-run with valid remote → prints cron line (`0 3 * * * proxy cd '/c/dev/deploy' && ENV_FILE='…' ./backup.sh >> '…/backups/backup.log' 2>&1`); missing remote → exit 1; invalid schedule → exit 1; user with spaces → exit 1; `--allow-local-only` → warning + cron line with `ALLOW_LOCAL_ONLY=1`.
  - Both scripts pass `bash -n`.
- Off-site setup procedure (rclone install, provider remote, encrypted `crypt` remote, `BACKUP_REMOTE`, `sudo ./install-backup-cron.sh`, log monitoring) added to `FASTBIP_DEPLOYMENT_GUIDE.md` section 8 and `deploy/DEPLOY.md`. No specific off-site provider is preconfigured; the owner must supply storage credentials. No credentials were invented.

### 8.7 Condition 7 — Independent backup restoration verification

**Status: CLOSED (verified locally against PostgreSQL 17 with a fresh marker dataset and an app-level check).**

1. Created a disposable marker workspace `QA Backup my5ugcspjky` with store `Backup Counter` and Pending order #1 via the running app.
2. Ran the new `backup.sh` (off-server stub copy active) → archive `fastbip-2026-12-27_1248.sql.gz` (15,769 bytes, gzip valid).
3. Created isolated database `FastBipRestoreTest` and restored the archive with `psql -v ON_ERROR_STOP=1` → exit 0, 0 errors, restore log 15 lines.
4. Row counts compared **before** any app access: `FastBip` and `FastBipRestoreTest` both had users **18**, tenants **14**, stores **11**, orders **1**, refresh tokens **76**, role rows **19**, `__EFMigrationsHistory` **6**, `PushOutbox` **1** — exact match.
5. Restored schema check: filtered unique index `IX_Orders_StoreId_OrderNumber ON "Orders" (StoreId, OrderNumber) WHERE Status = ANY (ARRAY[0,1,3])` present; marker order `1 | Pending | Backup Counter | QA Backup my5ugcspjky` present.
6. Independent app-level verification: started a temporary production-image container on port 8086 connected only to `FastBipRestoreTest`; `/health` → 200; startup log `No migrations were applied. The database is already up to date.`; login with the restored QA credentials → 200 with access token; public order tracking by the restored token → 200, `orderNumber: "1"`, `status: "Pending"`, `storeName: "Backup Counter"`.
7. Removed the temporary container, dropped `FastBipRestoreTest`, deleted the marker QA rows from the main local DB and verified baseline counts again: **17 users, 13 tenants, 10 stores, 0 orders, 0 push-outbox rows**.

### 8.8 Condition 8 — 50-VU, 30-minute staging load test (mixed reads + real DB writes)

**Status: CLOSED locally on the production-parity staging stack; not executed on a remote VPS (no staging/VPS access).**

Environment: Docker Desktop on this Windows host; production image `fastbip-app:latest` (ASP.NET Core 10.0.16) + PostgreSQL 17 with all 6 migrations; app published on `127.0.0.1:8084`; real `pg_dump`/backup and post-load restore used the same stack. Script: 50 concurrent virtual users, sequential loops with random think time 600–1200 ms, 50 isolated trial workspaces (one per VU), seed Pending order #30 per store for public tracking, per-VU store order #1 (create → cancel) and #2 (create → preparing → ready → public ack → complete), token refresh at 13 and 26 minutes. Measured window: **2026-12-27T12:16:22Z → 12:46:21Z (1,798.6 s, 30 min)**; setup 3 s.

| Metric | Result |
| --- | --- |
| Total requests | **160,412** |
| Throughput | **89.2 req/s** sustained |
| Errors | **0 (0.000%)**; all responses expected 200/204 |
| Write requests | **96,949** (POST orders 33,824; PATCH cancel 24,057; PATCH preparing 9,767; PATCH ready 9,767; PATCH complete 9,767; public ack 9,767), plus 100 refresh-token rotations |
| Order-number conflicts / recovery | 0 |
| Token refreshes | 100 (2 per VU, all 200) |
| App log scan | 0 error/fail/exception lines (2 benign startup warnings `Overriding HTTP_PORTS '8080'…` only) |
| PostgreSQL log scan | 0 error/fatal/panic/deadlock lines (routine checkpoints only) |
| Peak memory (59 samples, 30 s) | app **203.5 MiB**, PostgreSQL **125.1 MiB** |
| CPU (steady state) | app mostly ~42–70% (first sample 607% during setup/JIT burst); PostgreSQL ~27–40% |
| DB growth during test | 33 MB mid-run → 63 MB after 50 tenants (33,874 order rows counting seed orders, 53,408 push-outbox rows); all QA rows cleaned back to baseline after test |

| Route | Requests | Avg ms | P50 ms | P95 ms | P99 ms | Max ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `GET /health` | 4,900 | 2.85 | 2.76 | 3.98 | 5.22 | 37.09 |
| `GET /api/public/orders/{token}` | 29,392 | 3.84 | 3.71 | 5.19 | 6.58 | 108.82 |
| `GET /api/orders?storeId` | 19,365 | 9.76 | 9.60 | 13.09 | 16.04 | 93.53 |
| `GET /api/dashboard/summary` | 9,706 | 11.31 | 11.16 | 15.61 | 19.38 | 185.93 |
| `POST /api/orders` | 33,824 | 18.40 | 17.78 | 23.94 | 31.53 | 152.09 |
| `PATCH /api/orders/{id}/cancel` | 24,057 | 11.05 | 10.48 | 14.94 | 18.45 | 109.70 |
| `PATCH /api/orders/{id}/preparing` | 9,767 | 11.08 | 10.50 | 14.97 | 19.53 | 74.06 |
| `PATCH /api/orders/{id}/ready` | 9,767 | 22.64 | 22.48 | 29.52 | 38.75 | 155.07 |
| `PATCH /api/orders/{id}/complete` | 9,767 | 11.19 | 10.77 | 14.80 | 18.75 | 100.71 |
| `POST /api/public/orders/{token}/ack` | 9,767 | 9.88 | 9.43 | 13.81 | 18.03 | 70.24 |
| `POST /api/Auth/refresh` | 100 | 19.30 | 16.64 | 23.35 | 108.13 | 120.35 |

All load-test data was deleted after the run (users 17, tenants 13, stores 10, orders 0, outbox 0). Limits: results are from a single Windows Docker Desktop host, not a production VPS; they demonstrate application stability and database-write correctness at 50 VUs for 30 minutes, not a VPS capacity guarantee. The temporary load script and sampler were removed.

### 8.9 Condition 9 — Outstanding warnings and production risks review

**Status: REVIEWED.**

Final check results after all changes:

| Check | Result |
| --- | --- |
| Backend Release build | **0 warnings, 0 errors** |
| Backend tests | **70 passed, 0 failed, 0 skipped** |
| NuGet vulnerable packages | **None** |
| Frontend lint (including e2e) | **0 errors** |
| Frontend production build (`tsc -b && vite build`) | **Pass**; Vite chunk-size warning (main bundle ~557 kB / ~169 kB gzip) and Rolldown plugin timing info only |
| npm audit (prod only / all deps) | **0 / 0 vulnerabilities** |
| Playwright E2E | **4 passed, 0 failed** |
| Caddy config validate / adapt | **Valid** / HTTPS server with host matcher + `app:8080` upstream |
| Docker compose config | **Pass** (`postgres`, `app`, `caddy`) |
| `git diff --check` | Exit 0; CRLF line-ending notices for pre-existing modified files (no whitespace errors) |

Remaining warnings/risks and disposition:

| Severity | Item | Disposition |
| --- | --- | --- |
| Launch gate (external) | Production `.env` values are not set in this workspace (`APP_HOST` empty, no SMTP, no `BACKUP_REMOTE`); local `deploy/.env` intentionally not modified. | Owner fills real values on VPS; `./preflight.sh` blocks until ready. |
| Launch gate (external) | Public TLS certificate issuance, real SMTP deliverability, physical iOS/Android push delivery, real off-server rclone target, remote VPS load/capacity. | Procedures and checklists prepared; execute and record on VPS/devices (sections 8.1–8.6, checklist section 4). |
| Low | Benign startup warning `Overriding HTTP_PORTS '8080' … Binding to values defined by URLS instead 'http://+:8080'` (container sets both `ASPNETCORE_URLS` and image default `HTTP_PORTS`). | Cosmetic; listener is correct on 8080 and health passes. No code change. |
| Low | Vite chunk-size warning (>500 kB main bundle). | Cosmetic; code splitting would be refactoring, out of scope. |
| Low | Git CRLF conversion notices on pre-existing files. | No functional effect; no line-ending rewrite was done. |
| Low | Single app instance assumed: in-memory logout blacklist and password-reset email throttle reset on restart; migrations run at startup. | Documented; password reset/change/deactivation revocation is DB-backed via token version + refresh-token revocation. |
| Low | Anonymous `PUT /api/push/language` keyed only by unguessable push endpoint (rate-limited). | Accepted capability-token design; worst case changes alert language for a known device. |
| Low | Profile email change has no re-confirmation step. | Accepted; only the signed-in account or an admin can change it. |
| Low | Admin can demote/delete self or the last admin. | Operational risk; add guard in a future release if required. |
| Low | `AllowedHosts` is `*`; app links use configured `Frontend:BaseUrl`, not Host header. | Accepted; can pin to `APP_HOST` later. |
| Low | `push-test.html` diagnostic page ships in `wwwroot` without CSP (first-party, no external resources). | Accepted; remove from production build if support does not need it. |
| Low | Docker base images use floating tags (`node:24-alpine`, `dotnet/sdk:10.0`, `dotnet/aspnet:10.0`, `postgres:17-alpine`, `caddy:2-alpine`). Runtime observed 10.0.16 on this build. | Rebuild regularly to pick security patches; pin digests in a future release for reproducibility. |
| Low | E2E tests are not in CI (need a running app + database). | Run `FASTBIP_E2E_URL=… npm run test:e2e` against production/pre-prod before launch; CI covers backend tests + frontend lint/build. |
| Info | Rate limits trust `X-Forwarded-For`; compose keeps `app`/`postgres` off the public network. | Keep the firewall closed on 5432/8080 and never use the local override on the VPS. |

No new Critical/High code vulnerability was found in this pass. No application code was changed in this pass, so the existing backend test suite remains valid; the new E2E test increases UI regression coverage.

---

## 9. Release decision

**ENGINEERING: GO. PRODUCTION LAUNCH: CONDITIONAL GO pending five external acceptance steps.**

The release candidate passes all automated checks, the local production-parity stack, the 30-minute 50-VU mixed load test, SMTP workflow verification, backup/off-server automation tests and an independent restore verified through a running app. All nine follow-up conditions have concrete evidence in section 8. No Critical/High code vulnerability, open build warning or lint error remains, and no code change is required for launch.

The launch remains **CONDITIONAL GO** only because these production-only facts cannot be observed from this workspace without the real VPS, credentials and devices:

1. **Environment:** on the VPS, fill `deploy/.env` with fresh production values (`APP_HOST`, PostgreSQL password + matching `CONNECTION_STRING`, `JWT_SECRET_KEY`, VAPID keys, SMTP block, `BACKUP_REMOTE`), `chmod 600 deploy/.env`, and run `./preflight.sh` until it prints `Preflight result: READY`.
2. **HTTPS:** run `docker compose up -d --build`; confirm Caddy obtained a public certificate, HTTP redirects with 308, `https://<APP_HOST>/health` returns 200 with HSTS, `/swagger/index.html` returns 404 and `/` serves the SPA (guide section 6.1); run the production smoke tests (guide section 7).
3. **Email:** send real password-reset emails in English, French and Arabic from `/forgot-password`; verify inbox/spam, link host `https://<APP_HOST>`, reset, old-session revocation, reuse rejection, unknown-email generic answer and 60-second throttle (guide section 7.1).
4. **Backup:** install rclone on the VPS, configure an encrypted `crypt` remote, set `BACKUP_REMOTE`, run `sudo ./install-backup-cron.sh`, run `./backup.sh` once, confirm the archive with `rclone ls`, and do one restore drill on an isolated database (guide section 8).
5. **Push devices:** complete and sign `FASTBIP_MANUAL_QA_CHECKLIST.md` section 4 on at least one physical Android device (A1–A23) and one physical iPhone Home Screen app (I1–I22), including closed-app delivery and customer acknowledgement.

No commit, push, deploy or production-secret change was performed. When items 1–5 are executed and recorded, the release can be marked **GO** without further code work.
