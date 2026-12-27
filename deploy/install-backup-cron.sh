#!/usr/bin/env bash
# Install (or print) the nightly FastBip backup cron job on the VPS.
#
# Usage (from deploy/):
#   sudo ./install-backup-cron.sh                     # install /etc/cron.d/fastbip-backup
#   ./install-backup-cron.sh --dry-run                # print the cron file only
#   sudo ./install-backup-cron.sh --user fastbip --schedule "0 3 * * *"
#   ./install-backup-cron.sh --dry-run --allow-local-only
#
# Before installing, configure deploy/.env with BACKUP_REMOTE (an rclone
# remote:path) and configure that remote with `rclone config` (use an encrypted
# "crypt" remote for off-server storage). rclone must be installed on the VPS.
set -euo pipefail

cd "$(dirname "$0")"
DEPLOY_DIR="$(pwd -P)"
ENV_FILE="${ENV_FILE:-$DEPLOY_DIR/.env}"

RUN_USER="${SUDO_USER:-$(id -un)}"
SCHEDULE="${BACKUP_SCHEDULE:-0 3 * * *}"
LOG_FILE="${BACKUP_LOG_FILE:-$DEPLOY_DIR/backups/backup.log}"
DRY_RUN=0
ALLOW_LOCAL_ONLY=0

usage() {
  sed -n '2,13p' "$0"
}

while [ $# -gt 0 ]; do
  case "$1" in
    --user) RUN_USER="${2:?--user needs a value}"; shift 2 ;;
    --schedule) SCHEDULE="${2:?--schedule needs 5 cron fields}"; shift 2 ;;
    --log) LOG_FILE="${2:?--log needs a path}"; shift 2 ;;
    --dry-run) DRY_RUN=1; shift ;;
    --allow-local-only) ALLOW_LOCAL_ONLY=1; shift ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage; exit 2 ;;
  esac
done

get_setting() {
  local name="$1" current=""
  case "$name" in
    BACKUP_REMOTE) current="${BACKUP_REMOTE:-}" ;;
    KEEP_DAYS) current="${KEEP_DAYS:-}" ;;
  esac
  if [ -n "$current" ]; then
    printf '%s' "$current"
    return
  fi
  if [ -f "$ENV_FILE" ]; then
    local val
    val="$(grep -E "^[[:space:]]*${name}=" "$ENV_FILE" | tail -n 1 | cut -d= -f2- || true)"
    val="${val%$'\r'}"
    if [[ "$val" =~ ^\"(.*)\"$ ]]; then val="${BASH_REMATCH[1]}"; fi
    if [[ "$val" =~ ^\'(.*)\'$ ]]; then val="${BASH_REMATCH[1]}"; fi
    printf '%s' "$val"
  fi
}

# Validate the schedule: exactly 5 whitespace-separated cron fields.
read -r -a schedule_fields <<< "$SCHEDULE"
if [ "${#schedule_fields[@]}" -ne 5 ]; then
  echo "Invalid schedule '$SCHEDULE': expected 5 cron fields, for example \"0 3 * * *\"." >&2
  exit 1
fi
for field in "${schedule_fields[@]}"; do
  if ! [[ "$field" =~ ^[0-9*/,\-]+$ ]]; then
    echo "Invalid schedule field '$field'." >&2
    exit 1
  fi
done

if ! [[ "$RUN_USER" =~ ^[A-Za-z_][A-Za-z0-9_-]*$ ]]; then
  echo "Invalid user '$RUN_USER': pass a Linux user name with --user." >&2
  exit 1
fi
if ! id -u "$RUN_USER" >/dev/null 2>&1; then
  echo "User '$RUN_USER' does not exist." >&2
  exit 1
fi
for path_value in "$DEPLOY_DIR" "$ENV_FILE" "$LOG_FILE"; do
  if [[ "$path_value" == *"'"* ]]; then
    echo "Path contains a single quote and cannot be put in cron safely: $path_value" >&2
    exit 1
  fi
done

[ -x "$DEPLOY_DIR/backup.sh" ] || chmod +x "$DEPLOY_DIR/backup.sh"

BACKUP_REMOTE="$(get_setting BACKUP_REMOTE)"
if [ -z "$BACKUP_REMOTE" ]; then
  if [ "$ALLOW_LOCAL_ONLY" -eq 1 ]; then
    echo "WARNING: BACKUP_REMOTE is empty; the job will run with ALLOW_LOCAL_ONLY=1 (local copies only)." >&2
  else
    echo "BACKUP_REMOTE is empty. Set an rclone remote:path in $ENV_FILE (for example backup-crypt:fastbip-backups) before installing." >&2
    echo "For local-only tests, pass --allow-local-only." >&2
    exit 1
  fi
elif ! [[ "$BACKUP_REMOTE" =~ ^[A-Za-z0-9_-]+:.+ ]]; then
  echo "BACKUP_REMOTE must be an rclone remote:path, for example backup-crypt:fastbip-backups." >&2
  exit 1
elif ! command -v rclone >/dev/null 2>&1; then
  if [ "$DRY_RUN" -eq 1 ]; then
    echo "WARNING: rclone is not in PATH (dry-run continues; install rclone before the real install)." >&2
  else
    echo "rclone is not installed. Install it and configure the remote first." >&2
    exit 1
  fi
fi

cron_env=""
if [ "$ALLOW_LOCAL_ONLY" -eq 1 ]; then
  cron_env="ALLOW_LOCAL_ONLY=1 "
fi

cron_content="# Managed by deploy/install-backup-cron.sh — FastBip nightly PostgreSQL backup + off-server copy.
SHELL=/bin/bash
PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
$SCHEDULE $RUN_USER cd '$DEPLOY_DIR' && ${cron_env}ENV_FILE='$ENV_FILE' ./backup.sh >> '$LOG_FILE' 2>&1
"

if [ "$DRY_RUN" -eq 1 ]; then
  printf '%s' "$cron_content"
  echo
  echo "(dry-run only; nothing was installed)"
  exit 0
fi

if [ "$(id -u)" -ne 0 ]; then
  echo "Installing needs root. Re-run with sudo, or use --dry-run." >&2
  exit 1
fi

mkdir -p "$DEPLOY_DIR/backups"
touch "$LOG_FILE"
chown "$RUN_USER:$(id -gn "$RUN_USER")" "$LOG_FILE"
chmod 640 "$LOG_FILE"

tmp_cron="$(mktemp)"
trap 'rm -f "$tmp_cron"' EXIT
printf '%s' "$cron_content" > "$tmp_cron"
install -o root -g root -m 0644 "$tmp_cron" /etc/cron.d/fastbip-backup

echo "Installed /etc/cron.d/fastbip-backup"
echo "  Schedule : $SCHEDULE (server local time)"
echo "  Run as   : $RUN_USER"
echo "  Log file : $LOG_FILE"
echo "Verify with: cat /etc/cron.d/fastbip-backup"
echo "Test a run now: sudo -u $RUN_USER cd $DEPLOY_DIR && ./backup.sh"
