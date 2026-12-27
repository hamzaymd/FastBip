# FastBip VPS deploy steps

Target in this guide: `https://test-fastbip.projectsymd.com`
Server path: `/opt/fastbip-production`
Reverse proxy: existing nginx on ports 80 and 443 (Caddy is not used here).

## 1. Push the code

Run on your computer:

```bash
git add -A
git commit -m "Describe the change"
git push origin main
```

## 2. Connect and pull on the VPS

```bash
ssh root@<server-ip>
cd /opt/fastbip-production
git pull --ff-only
git log --oneline -1
```

## 3. Check the environment

```bash
cd /opt/fastbip-production/deploy
./preflight.sh --allow-no-email   # use ./preflight.sh when EMAIL_* keys are set
```

The result must say `READY`. `--allow-no-email` shows one warning: password
reset stays at 503 until `EMAIL_*` keys are added to `deploy/.env`.

Never print or commit `deploy/.env`. Keep its mode at `600`.

## 4. Build and start the app

Use the nginx override so Caddy never starts:

```bash
docker compose -f docker-compose.yml -f docker-compose.nginx.yml up -d --build postgres app
```

The first build can take 1 to 3 minutes. Only the `app` container is recreated.
PostgreSQL and its data volume stay in place.

Do not run `docker compose down -v`. That deletes the database volume.

## 5. Verify the deploy

```bash
docker compose -f docker-compose.yml -f docker-compose.nginx.yml ps
curl -s -o /dev/null -w 'local_health=%{http_code}\n' http://127.0.0.1:8084/health
curl -s -o /dev/null -w 'public_health=%{http_code}\n' https://test-fastbip.projectsymd.com/health
curl -s -o /dev/null -w 'login=%{http_code}\n' https://test-fastbip.projectsymd.com/login
docker compose -f docker-compose.yml -f docker-compose.nginx.yml logs --tail=15 app
```

Expected result:

- `fastbip-app-1` is `healthy` on `127.0.0.1:8084->8080/tcp`.
- `fastbip-postgres-1` is `healthy`.
- Both health checks and `/login` return `200`.
- The app log shows `Hosting environment: Production` and no errors.

New database migrations run by themselves when the app starts.

## 6. Roll back the app

If the new version fails, check out the last good commit and rebuild:

```bash
cd /opt/fastbip-production
git log --oneline -5
git checkout <good-commit>
cd deploy
docker compose -f docker-compose.yml -f docker-compose.nginx.yml up -d --build app
```

The rollback tag from the first deploy is `backup/pre-deploy-20261227`.
Go back to `main` after the fix with `git checkout main`.

## 7. First-time server setup (already done on this VPS)

1. Install Docker Engine and the Compose plugin.
2. Clone the repository to `/opt/fastbip-production`.
3. Copy `deploy/.env.example` to `deploy/.env` and fill every key.
4. Run `chmod 600 deploy/.env`.
5. Point the DNS `A` record at the server IP.
6. Make nginx proxy `test-fastbip.projectsymd.com` to `http://127.0.0.1:8084`
   and get the certificate with Certbot.
7. Run the preflight check, then start `postgres` and `app` with the command in
   step 4.

## 8. Still open on this server

- Add `EMAIL_*` keys to `deploy/.env` to turn on password reset emails.
- Install `rclone`, set `BACKUP_REMOTE` and `KEEP_DAYS`, then run
  `./install-backup-cron.sh` for off-server backups.
- Install pending OS updates and reboot at a safe time.

More detail: `deploy/DEPLOY.md` and `FASTBIP_DEPLOYMENT_GUIDE.md`.
