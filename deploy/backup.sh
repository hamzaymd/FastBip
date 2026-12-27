#!/usr/bin/env bash
# Back up the FastBip PostgreSQL database from the running compose stack and
# copy the archive to an off-server rclone remote.
#
# Usage (on the VPS, from the deploy folder):
#   ./backup.sh                       # local ./backups + off-server copy
#   BACKUP_DIR=/mnt/backups ./backup.sh
#   KEEP_DAYS=30 ./backup.sh          # delete archives older than 30 days (local and remote)
#   ALLOW_LOCAL_ONLY=1 ./backup.sh    # skip off-server copy (tests only)
#
# Settings are read from the environment first, then from deploy/.env:
#   POSTGRES_USER, POSTGRES_DB, BACKUP_REMOTE, KEEP_DAYS
# BACKUP_REMOTE must be an rclone remote:path, e.g. backup-crypt:fastbip-backups.
# It must contain ":" unless ALLOW_LOCAL_ONLY=1.
#
# Restore into an empty database:
#   gunzip -c backups/fastbip-2026-12-14_0300.sql.gz \
#     | docker compose exec -T postgres psql -U fastbip -d FastBip
#
# The dump uses --clean --if-exists, so a restore also drops the existing tables.
set -euo pipefail

cd "$(dirname "$0")"

ENV_FILE="${ENV_FILE:-./.env}"

get_setting() {
  local name="$1" current=""
  case "$name" in
    BACKUP_REMOTE) current="${BACKUP_REMOTE:-}" ;;
    KEEP_DAYS) current="${KEEP_DAYS:-}" ;;
    POSTGRES_USER) current="${POSTGRES_USER:-}" ;;
    POSTGRES_DB) current="${POSTGRES_DB:-}" ;;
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

log() { echo "[$(date -Iseconds)] $*"; }

BACKUP_DIR="${BACKUP_DIR:-./backups}"
KEEP_DAYS="$(get_setting KEEP_DAYS)"; KEEP_DAYS="${KEEP_DAYS:-14}"
DB_USER="$(get_setting POSTGRES_USER)"; DB_USER="${DB_USER:-fastbip}"
DB_NAME="$(get_setting POSTGRES_DB)"; DB_NAME="${DB_NAME:-FastBip}"
BACKUP_REMOTE="$(get_setting BACKUP_REMOTE)"
ALLOW_LOCAL_ONLY="${ALLOW_LOCAL_ONLY:-0}"

if ! [[ "$KEEP_DAYS" =~ ^[0-9]+$ ]] || [ "$KEEP_DAYS" -lt 1 ]; then
  echo "Backup failed: KEEP_DAYS must be a positive integer." >&2
  exit 1
fi
if [ -n "$BACKUP_REMOTE" ] && ! [[ "$BACKUP_REMOTE" =~ ^[A-Za-z0-9_-]+:.+ ]]; then
  echo "Backup failed: BACKUP_REMOTE must be an rclone remote:path (for example backup-crypt:fastbip-backups)." >&2
  exit 1
fi

mkdir -p "$BACKUP_DIR"

stamp="$(date +%F_%H%M)"
target="$BACKUP_DIR/fastbip-$stamp.sql.gz"
partial="$target.part"

# A failed or interrupted dump removes its half-written file.
cleanup() {
  rm -f "$partial"
}
trap cleanup EXIT

# Write to a temporary name: a crash mid-dump must not look like a good backup.
docker compose exec -T postgres pg_dump -U "$DB_USER" -d "$DB_NAME" \
  --clean --if-exists --no-owner | gzip > "$partial"

# An empty or tiny file means the dump failed, even when the pipeline exit code is 0.
if [ ! -s "$partial" ] || [ "$(stat -c %s "$partial")" -lt 1000 ]; then
  echo "Backup failed: dump is empty or too small." >&2
  exit 1
fi

# Reject a corrupt gzip stream before it can be treated as a valid backup.
if ! gzip -t "$partial"; then
  echo "Backup failed: gzip integrity check failed." >&2
  exit 1
fi

mv "$partial" "$target"
log "Backup written: $target ($(du -h "$target" | cut -f1))"

find "$BACKUP_DIR" -name 'fastbip-*.sql.gz' -type f -mtime "+$KEEP_DAYS" -print -delete

if [ -z "$BACKUP_REMOTE" ]; then
  if [ "$ALLOW_LOCAL_ONLY" = "1" ]; then
    log "WARNING: BACKUP_REMOTE is not set; off-server copy skipped (ALLOW_LOCAL_ONLY=1)."
  else
    echo "Backup is local only: set BACKUP_REMOTE to an rclone remote:path, or use ALLOW_LOCAL_ONLY=1 for local tests." >&2
    exit 1
  fi
else
  if ! command -v rclone >/dev/null 2>&1; then
    echo "Backup failed: BACKUP_REMOTE is set but rclone is not installed." >&2
    exit 1
  fi
  remote="${BACKUP_REMOTE%/}"
  base="$(basename "$target")"

  if ! rclone copy "$target" "$remote/"; then
    echo "Backup failed: off-server copy failed; local backup kept at $target" >&2
    exit 1
  fi

  # Confirm the object really exists on the remote before reporting success.
  if ! rclone lsf "$remote/" --files-only | grep -Fxq "$base"; then
    echo "Backup failed: off-server verification failed for $remote/$base; local backup kept at $target" >&2
    exit 1
  fi

  # Remote retention matches local retention; a prune error does not hide a good backup.
  if ! rclone delete "$remote/" --include "fastbip-*.sql.gz" --min-age "${KEEP_DAYS}d"; then
    log "WARNING: could not prune remote archives older than ${KEEP_DAYS} days."
  fi
  log "Off-server copy verified: $remote/$base"
fi

log "Backup complete."
