# FastBip — Manual QA and Acceptance Checklist

Use this checklist on the deployed production URL for client delivery and before the official launch. Mark each item Pass / Fail / N/A and record the device, browser/OS version, date and tester.

**Legend**
- **Automated** — already covered by automated tests in this repository (see `FASTBIP_RELEASE_READINESS_REPORT.md`).
- **Manual (device)** — requires a physical phone/tablet/desktop browser and cannot be verified in CI.

Test accounts: create a fresh workspace through the signup page for each test round, or use the client-provided account. Do not leave test workspaces on the client's production tenant list without agreement.

---

## 1. Test matrix

| Platform | Required for launch | Notes |
| --- | --- | --- |
| iPhone (iOS 16.4+, Safari) | Yes | Push only works when installed to Home Screen |
| iPhone (iOS 16.4+) browser tab | Yes | Install guidance must appear; push disabled in tab |
| iPhone on iOS < 16.4 (if available) | Optional | Must show "iOS too old" guidance; tracking page still polls |
| Android (Chrome, recent) | Yes | Push works in browser and installed PWA |
| Desktop Chrome or Edge | Yes | Staff order pad + push |
| Desktop Firefox | Recommended | Push uses Mozilla push service |
| Desktop Safari (macOS) | Optional | Push supported on recent macOS Safari |
| Tablet / small phone (360 px width) | Yes | Order pad, QR modal, bottom status bar usable |

---

## 2. Installation and PWA

| # | Check | Type | Expected |
| --- | --- | --- | --- |
| 2.1 | Open production URL over HTTPS | Automated (headers) + Manual | Loads with valid certificate, no mixed-content warnings |
| 2.2 | `manifest.webmanifest` is loaded on staff pages, not on `/order/<token>` | Automated/code + Manual | Android shows install prompt; customer tracking page has no staff manifest |
| 2.3 | Android: "Add to Home Screen"/Install app | Manual (device) | App installs, opens standalone, correct name/icon |
| 2.4 | iOS: Share → Add to Home Screen, open from icon | Manual (device) | Standalone app opens full screen with FastBip icon/name |
| 2.5 | Home-screen icon launches `/` (staff) and the order page (customer) | Manual (device) | Correct start screen on both |
| 2.6 | Offline app shell: open app, enable airplane mode, reload | Manual | Cached shell appears (API calls fail gracefully) |
| 2.7 | Service worker update: deploy new build, reopen app twice | Manual | Old cache removed, new assets used; no stale white screen |
| 2.8 | Dark/light theme toggle persists | Manual | Theme kept after reload |
| 2.9 | Language switch (English / Français / العربية) | Automated (build) + Manual | Text changes; Arabic is right-to-left; choice persists; push language follows choice |

---

## 3. Complete customer journey (in restaurant)

| # | Step | Type | Expected |
| --- | --- | --- | --- |
| 3.1 | Owner signs in | Automated (E2E) + Manual | Lands on dashboard, name/role correct |
| 3.2 | Owner creates a store | Automated (integration) + Manual | Store appears in Stores and on order pad |
| 3.3 | Owner onboards an employee (New account, generated password) | Automated (integration + E2E) + Manual | Password shown once; employee signs in as staff and sees only assigned store |
| 3.4 | Staff opens Orders, takes order #1 | Automated (E2E) | Order appears in "Just created" and in the list, QR modal opens |
| 3.5 | Customer scans QR / opens tracking link on their phone | Automated (E2E tracking) + Manual (device) | Page shows store, order number, Pending status, store name, expiry |
| 3.6 | Customer enables "Notify me" on the order page | Manual (device) | Permission prompt appears; card shows "On"; status bar turns ready |
| 3.7 | Staff marks order Preparing | Automated (E2E) + Manual | Customer page updates within ~3 s polling |
| 3.8 | Staff marks order Ready | Automated (E2E) + Manual | Customer page shows Ready; push notification arrives (see section 4) |
| 3.9 | Customer opens the tracking page / taps "Got it" | Automated (ack) + Manual | Remaining repeated alerts stop |
| 3.10 | Staff marks Completed | Automated (E2E) + Manual | Order leaves active queue; customer page shows Collected/Completed |
| 3.11 | Staff cancels a Pending/Preparing order | Manual | Customer page shows cancellation message; no further alerts |
| 3.12 | Try an invalid transition (e.g., Pending → Completed) | Automated (unit) + Manual UI | Button not offered / API rejects with clear message |
| 3.13 | Order number reuse after completion/cancellation | Automated (unit + DB) + Manual | Number becomes selectable again |
| 3.14 | Two staff tap the same free number at the same moment | Automated (concurrency live) + Manual | Only one order is created; the other gets a clear error |
| 3.15 | Order disappears after 24h retention | Automated (retention unit) + manual spot check next day | Track link returns expired/not found; order gone from board |

---

## 4. Push notification acceptance — Android and iOS (manual, real devices)

**Automated here:** server-side Web Push encryption/signing (`WebPushTests`), push queue retry/failure/claim recovery (`PushNotificationQueueTests`), order/public-ack endpoints, authenticated push endpoints, and the full owner → employee → customer order flow (Playwright E2E). **Not automated:** OS permission prompts, push service delivery (FCM/APNs), background/closed-app delivery, sound/vibration, notification actions, install-to-Home-Screen and service-worker updates. Those require physical devices and MUST be signed off below.

### 4.0 Preconditions and how to trigger each alert

- Production URL uses HTTPS with a valid public certificate; `APP_HOST` is a real domain.
- `deploy/.env` has VAPID keys generated for production and `VAPID_SUBJECT` is blank or a real `https://` / `mailto:` contact (not localhost/.local). `curl -s https://<APP_HOST>/api/push/key` returns a public key.
- Two staff devices signed in to one workspace with a store (owner + employee account), and one customer device with a new Pending order link (`https://<APP_HOST>/order/<token>`). Use a separate browser profile or device for customer vs staff.
- **Staff "New order" alert:** customer device enables notifications on an active order; a staff device creates a new order. All subscribed staff devices in that store must get the alert.
- **Customer "Ready" alert:** customer taps "Notify me" on `/order/<token>`; staff marks the order Ready. The customer device gets the alert and repeat alerts about every 10 s until acknowledged or about 45 deliveries.
- **Acknowledge (ack):** opening the order page while it is Ready, tapping the notification, or pressing the "Got it" action sends `POST /api/public/orders/<token>/ack` and stops repeats.
- Record the device model, OS version, browser/app version, HTTPS URL, VAPID public-key first 8 chars, timestamp and result for every case. Take a screenshot of the lock-screen/notification shade when asked (evidence column).
- Clear before each run: browser site data or uninstall/reinstall the PWA, iOS Settings → Notifications → FastBip (remove/reset permission), Android App info → Notifications.

### 4.1 Android acceptance (Chrome stable, physical phone; repeat on installed PWA)

| ID | Test | Steps | Expected | P/F | Evidence / notes |
| --- | --- | --- | --- | --- | --- |
| A1 | HTTPS + manifest | Open `https://<APP_HOST>/` and `/order/<token>` | Valid certificate, no warning; manifest on staff pages; customer page has order-specific title/name | | |
| A2 | Permission denied | Tap "Enable"/status bar → deny browser prompt | Status bar explains notifications are blocked; no subscription is sent; app still usable | | |
| A3 | Permission allowed + subscription | Clear site data → enable notifications → allow prompt | Permission granted; status bar steps green (permission, service worker, server); Profile → Push notifications lists this device | | |
| A4 | Browser tab | In Chrome tab (not installed) enable notifications | Subscription saved; test notification arrives (if Android allows background delivery in tab) | | |
| A5 | Install PWA | Chrome menu → Install app / Add to Home screen → open from icon | Standalone window, correct icon/name, opens `/` | | |
| A6 | Installed PWA subscription | Open installed app → enable notifications | Permission + server steps green; device listed in Profile | | |
| A7 | Test notification | Profile → Push notifications → Send test notification | Notification appears; tap opens app | | |
| A8 | New-order alert (foreground) | Staff app open; another device takes order #1 | Notification (or in-app banner + notification per OS) arrives; staff list updates; customer device gets no staff alert | | |
| A9 | New-order alert (background) | Put staff app in background; take another order | Notification arrives with correct store/order text and localized language | | |
| A10 | New-order alert (closed app) | Swipe staff PWA from recents; take another order | Notification arrives; sound/vibration follows Android channel/device settings | | |
| A11 | Customer Ready alert — foreground | Customer has order page open and Notify me on; staff marks Ready | Page shows Ready within ~3 s; banner + notification (deduplicated); ack sent; repeats stop | | |
| A12 | Customer Ready alert — lock screen | Lock customer phone; staff marks Ready | Lock-screen notification arrives within ~10 s with sound/vibration (as enabled); screenshot | | |
| A13 | Customer Ready alert — background | Customer app backgrounded; mark another order Ready | Notification arrives within ~10 s | | |
| A14 | Customer Ready alert — closed app | Swipe customer PWA from recents; mark another order Ready | Notification arrives within ~10 s; repeats continue while unacknowledged | | |
| A15 | Repeat + replacement | Leave customer order Ready/unalerted for 30 s | Repeats about every 10 s; notifications replace/group (same tag), do not pile up endlessly; stop by ~45 deliveries | | |
| A16 | Tap notification | Tap Ready notification | Opens `/order/<token>`, shows Ready; ack sent; repeats stop within one cycle | | |
| A17 | "Got it" action | Trigger Ready, expand notification, tap "Got it" | Notification dismissed, ack recorded without opening page, repeats stop | | |
| A18 | "Track order" action | Trigger Ready, tap "Track order" | Order page opens and acknowledges | | |
| A19 | Open page manually | Trigger Ready, then open order page from QR/link (do not tap push) | Page acknowledges automatically when visible; in-app banner shown once; repeats stop | | |
| A20 | Turn off / re-enable | Tap "Turn off notifications" on order, mark another order Ready; then re-enable and repeat | No alert while off; alerts resume after re-enable (use a fresh active order) | | |
| A21 | Staff sign out | Sign out staff account, have another device take an order | Signed-out device receives no staff alert; Profile/device list on another staff device shows removal | | |
| A22 | Language | Switch to Français then العربية; trigger new-order and Ready alerts | Notification title/body use that language; Arabic text readable | | |
| A23 | Reinstall / site data cleared | Clear Chrome site data for the app (or uninstall/reinstall PWA), enable again | New subscription works; old device is removed/cleaned up automatically after push failures; no duplicate active devices | | |
| A24 | Failing device cleanup (if testable) | Block notifications or invalidate subscription; wait across background cycles | Device shows error after a failure; removed after 8 consecutive failures spanning at least 6 h; record if not simulated | | |

### 4.2 iOS / iPadOS acceptance (iOS 16.4+, Safari + Home Screen app)

| ID | Test | Steps | Expected | P/F | Evidence / notes |
| --- | --- | --- | --- | --- | --- |
| I1 | Version gate (if iOS < 16.4 available) | Open staff app and order page on older iOS | Clear "iOS 16.4+ required" guidance; tracking page still updates by polling | | |
| I2 | Safari tab gating | Open `https://<APP_HOST>/` in Safari tab | Status bar says Home Screen install is required; no push permission prompt; no subscription | | |
| I3 | Add to Home Screen | Share → Add to Home Screen → open icon | Standalone app, full screen, correct icon/name, opens `/` | | |
| I4 | Permission allowed + subscription | In Home Screen app enable notifications → Allow | iOS prompt shown; server steps green; Push subscriptions row shows this device; `https://<APP_HOST>/api/push/key` reachable | | |
| I5 | Permission denied | Reset permission (Settings → Notifications → FastBip) → enable → Don't Allow | Status bar explains blocked state; re-enabling later in iOS Settings works | | |
| I6 | Test notification | Profile → Push notifications → Send test notification, then lock/background app | Notification arrives in Notification Center/lock screen; tap opens app | | |
| I7 | Staff new-order alert — foreground | Staff app open; another device takes order #1 | Record actual iOS behavior: notification banner or in-app banner/list update; staff list updates; customer gets no staff alert | | |
| I8 | Staff new-order alert — background | Background the staff Home Screen app; take another order | Notification arrives; sound/vibration per iOS settings; screenshot | | |
| I9 | Staff new-order alert — closed app | Terminate the Home Screen app; take another order | Notification arrives; no foreground required | | |
| I10 | Customer enable on order page | Customer opens `/order/<token>` in Safari, installs to Home Screen, enables Notify me | Subscription succeeds from installed app; order page shows notification enabled | | |
| I11 | Customer Ready — lock screen | Lock customer iPhone; staff marks Ready | Lock-screen notification arrives within ~10 s; sound/vibration per iOS settings; screenshot | | |
| I12 | Customer Ready — background | Background customer app; mark another order Ready | Notification arrives within ~10 s | | |
| I13 | Customer Ready — closed app | Swipe/terminate customer Home Screen app; mark another order Ready | Notification arrives within ~10 s; repeats continue while unacknowledged | | |
| I14 | Repeat/grouping | Leave Ready order unacknowledged for 30 s | Repeats about every 10 s; iOS groups/replaces them (unique tag per repeat); stop by ~45 deliveries | | |
| I15 | Tap notification | Tap Ready notification | Opens installed app on `/order/<token>`, shows Ready; ack sent; repeats stop | | |
| I16 | "Track order" action | Trigger Ready, press and hold or tap "Track order" | Order page opens and acknowledges | | |
| I17 | "Got it" action | Trigger Ready, use "Got it" action | Ack recorded without opening the page; repeats stop (record if iOS does not show the action) | | |
| I18 | Auto-ack on page open | Trigger Ready then open order page from link | Ack sent when visible; in-app banner once; repeats stop | | |
| I19 | Turn off / re-enable | Turn off order notifications → mark another order Ready; re-enable and repeat | No alert while off; resumes after re-enable (fresh active order) | | |
| I20 | Staff sign out | Sign out staff account; take an order from another device | Signed-out iPhone gets no staff alert | | |
| I21 | Language | Switch to Français then العربية; trigger alerts | Notification title/body localized; Arabic readable/right-to-left | | |
| I22 | Reinstall | Delete Home Screen app → reinstall → enable notifications | New subscription works; old subscription is cleaned up; no duplicate active devices | | |
| I23 | Low Power Mode / Focus (record only) | Enable Low Power Mode or a Focus; trigger Ready | Record whether alert arrives / sound suppressed; OS behavior, note for client | | |

### 4.3 Desktop browsers (Chrome/Edge/Firefox, optional macOS Safari)

| ID | Test | Expected | P/F | Notes |
| --- | --- | --- | --- | --- |
| D1 | Profile → Send test notification | Desktop notification appears; click opens the app | | |
| D2 | Staff new-order alert with tab in background | Notification arrives; customer device gets no staff alert | | |
| D3 | Customer Ready alert with tab in background | Notification arrives; repeats about every 10 s until ack | | |
| D4 | Browser fully closed (if OS/browser permits) | Record whether push arrives; browser push service behavior | | |
| D5 | Tap notification / Got it | Opens order page or acknowledges; repeats stop | | |
| D6 | Two staff devices + one customer device | Staff alerts go only to staff devices; customer alert goes only to that customer device | | |

### 4.4 Push acceptance sign-off (required before official launch)

| Platform | Device / model | OS version | Browser / PWA version | Tester | Date | Cases passed / failed | Result | Evidence links |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Android | | | Chrome / installed PWA | | | | PASS / FAIL | |
| iOS | | | iOS Home Screen app | | | | PASS / FAIL | |
| Desktop | | | Chrome/Edge/Firefox | | | | PASS / FAIL | |

Launch gate: at least one Android device and one iPhone must pass all mandatory cases (A1–A23, I1–I22), including closed-app delivery and customer acknowledgement. Any failure blocks launch sign-off until fixed or formally accepted in writing by the client.

---

## 5. Restaurant employee workflows and permissions

| # | Check | Type | Expected |
| --- | --- | --- | --- |
| 5.1 | Employee sees only assigned store(s) in Stores/Orders/Dashboard | Automated (integration) + Manual | Other stores of the business return 404 / are hidden |
| 5.2 | Employee cannot open business settings or admin pages | Automated (integration) + Manual | Hidden in navigation; direct URL blocked |
| 5.3 | Client (owner) sees all own stores and can manage employees | Automated + Manual | Works; plan limits enforced (Trial 1 store / 3 employees) |
| 5.4 | Owner creates employee account; temporary password shown once | Automated (integration + E2E) + Manual | Password returned once, never again in list |
| 5.5 | Employee signs in with email + temporary password and changes it in Profile | Automated (session revocation) + Manual | Old password stops working; all sessions end |
| 5.6 | Suspended workspace cannot create stores/staff/orders | Automated (unit) + Manual (if admin can set status) | Clear error message |
| 5.7 | Platform admin can list/change/delete users and tenants | Manual | Admin pages work; non-admin gets 403 |
| 5.8 | Role change takes effect immediately | Automated (integration) + Manual | Old session is asked to refresh/sign in; new role applies |

---

## 6. Account, password reset and security checks

| # | Check | Type | Expected |
| --- | --- | --- | --- |
| 6.1 | Forgot password: known email | Manual (requires SMTP) | Generic success message; email arrives in chosen language with 1-hour link |
| 6.2 | Forgot password: unknown email | Automated + Manual | Same success message; no email |
| 6.3 | Reset password via emailed link | Automated (fake SMTP) + Manual (real SMTP) | New password works; old password fails; old sessions end |
| 6.4 | Use reset link twice / expired link | Automated + Manual | Generic "invalid or expired" message |
| 6.5 | Change password from Profile | Automated + Manual | Old password fails; current session ends on next request; sign in again with new password |
| 6.6 | Admin deactivates an employee | Automated + Manual | Employee loses access immediately; cannot sign in; generic error with wrong password |
| 6.7 | Brute force: 6 wrong passwords | Automated/rate limit live + Manual | Account lockout / 429 after burst; no account enumeration in messages |
| 6.8 | Cross-tenant isolation in browser | Automated + live | Second workspace cannot open first workspace's store/order by URL/API |
| 6.9 | Customer tracking link for expired/unknown token | Automated + Manual | Friendly "not found or expired" error |
| 6.10 | Language switch on login and reset pages | Manual | French/Arabic screens translate server messages correctly |

---

## 7. Production infrastructure acceptance

| # | Check | Type | Expected |
| --- | --- | --- | --- |
| 7.1 | `docker compose ps` | Manual (VPS) | `app` healthy, `caddy` Up, `postgres` healthy |
| 7.2 | `https://<APP_HOST>/health` | Manual (VPS) | 200 "Healthy" |
| 7.3 | Valid HTTPS certificate + auto-renewal | Manual (VPS) | Browser shows valid cert; Caddy logs show issuance |
| 7.4 | `/swagger/index.html` | Automated/Manual | 404 in production |
| 7.5 | Firewall: 5432 and 8080 closed publicly | Manual (VPS) | External port scan finds only 80/443 (+ SSH) |
| 7.6 | Restart resilience: `docker compose restart` and VPS reboot | Manual (VPS) | Stack returns; `/health` 200; data persists |
| 7.7 | Nightly backup cron installed and runs | Manual (VPS; installer tested locally) | `/etc/cron.d/fastbip-backup` exists; `backups/fastbip-*.sql.gz` created; log shows `Off-server copy verified` |
| 7.8 | Restore drill on isolated DB | Verified locally in audit + re-run on VPS | Row counts match, restored data works; test DB dropped |
| 7.9 | Off-server backup copy | Automated by `backup.sh` via rclone; verify on VPS | `rclone ls <BACKUP_REMOTE>` lists today's archive; an encrypted `crypt` remote is recommended |
| 7.10 | Logs contain no passwords/tokens/reset links | Manual review | Only masked emails, user ids, method/path/status |
| 7.11 | Disk/memory headroom | Manual (VPS) | `df -h`, `docker stats` healthy after a day of use |
| 7.12 | Real password-reset email via configured SMTP | Manual | Arrives in inbox (check spam) and link opens the correct public host |

---

## 8. Regression areas to re-check after any hotfix

- Login (email or username), refresh, logout, forgot/reset password.
- Role change / deactivation / profile password change ends old sessions.
- Cross-tenant store/order access returns 404.
- Concurrent duplicate order number (two staff taps).
- Public tracking page, Ready notification repeats, customer ack.
- Forgot-password generic answer for unknown email.
- Frontend build + lint + Playwright E2E (`npm run lint`, `npm run build`, `npm run test:e2e` against a deployed URL via `FASTBIP_E2E_URL`).
- Backend test suite (`dotnet test FastBip.Tests/FastBip.Tests.csproj`).

---

## 9. Production acceptance criteria

The release is accepted when all of the following are true:

1. `deploy/.env` is complete on the VPS, `./preflight.sh` prints `READY`, and `docker compose ps` shows all three services healthy.
2. `https://<APP_HOST>/health` returns 200 over valid public HTTPS with HSTS; `/swagger` returns 404; HTTP redirects to HTTPS.
3. Owner signup → store → order → QR → customer tracking → Ready → Completed works on production with a real phone.
4. Section 4.1 (Android) and 4.2 (iOS) pass on at least one physical device each: real push arrives with the app closed, customer ack stops repeats, and sound/vibration behavior is recorded.
5. Real password-reset email arrives, link resets the password, and old sessions stop working.
6. A second workspace cannot read or change the first workspace's store/order (manual sanity check).
7. Nightly backup is scheduled, a backup file exists, a restore drill was done on an isolated database, and a copy is stored off-server.
8. No failed items remain in sections 2–7 above without written client approval.

Record results here:

| Tester | Date | Environment/URL | Devices | Result (GO / NO-GO) | Notes |
| --- | --- | --- | --- | --- | --- |
| | | | | | |
