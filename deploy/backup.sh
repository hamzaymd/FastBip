#!/usr/bin/env bash
# Back up the FastBip PostgreSQL database from the running compose stack.
#
# Usage (on the VPS, from the deploy folder):
#   ./backup.sh                 # writes ./backups/fastbip-<date>.sql.gz
#   BACKUP_DIR=/mnt/backups ./backup.sh
#   KEEP_DAYS=30 ./backup.sh    # delete archives older than 30 days
#
# Restore into an empty database:
#   gunzip -c backups/fastbip-2026-12-14_0300.sql.gz \
#     | docker compose exec -T postgres psql -U fastbip -d FastBip
#
# The dump uses --clean --if-exists, so a restore also drops the existing tables.
set -euo pipefail

cd "$(dirname "$0")"

BACKUP_DIR="${BACKUP_DIR:-./backups}"
KEEP_DAYS="${KEEP_DAYS:-14}"
DB_USER="${POSTGRES_USER:-fastbip}"
DB_NAME="${POSTGRES_DB:-FastBip}"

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

mv "$partial" "$target"
echo "Backup written: $target ($(du -h "$target" | cut -f1))"

find "$BACKUP_DIR" -name 'fastbip-*.sql.gz' -type f -mtime "+$KEEP_DAYS" -print -delete

# Keep a copy off the server: uncomment and set a remote when you have one.
# rclone copy "$target" remote:fastbip-backups/
