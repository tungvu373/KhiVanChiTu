#!/usr/bin/env bash
set -euo pipefail

# Hourly rolling PostgreSQL backup for Khi Van Chi Tu VPS (keeps latest 24 backups)
DATA_DIR="/var/lib/khivanchitu"
BACKUP_DIR="$DATA_DIR/backups"
mkdir -p "$BACKUP_DIR"

STAMP="$(date -u +%Y%m%d_%H%M%S)"
OUT_FILE="$BACKUP_DIR/khivanchitu_${STAMP}.sql.gz"

su - postgres -c "pg_dump khivanchitu" | gzip -9 > "$OUT_FILE"
chmod 600 "$OUT_FILE"

# Prune older than 24 snapshots
ls -1t "$BACKUP_DIR"/khivanchitu_*.sql.gz 2>/dev/null | tail -n +25 | xargs -r rm -f
echo "[$(date -u +%FT%TZ)] Backup created: $OUT_FILE ($(du -h "$OUT_FILE" | cut -f1))"
