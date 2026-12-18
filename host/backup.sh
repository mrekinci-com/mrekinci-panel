#!/bin/bash
# Hourly database backup (same as the live server): consistent SQLite copy, 14 days kept.
set -eu
. "$(dirname "$0")/common.sh"
D="$PANEL_DATA_DIR/backups"; S="$PANEL_DATA_DIR/db/production.sqlite3"; T=$(date -u +%Y%m%dT%H%MZ)
mkdir -p "$D"; chmod 700 "$D"
[ -f "$S" ] || { echo "$T DB yok" >> "$D/backup.log"; exit 1; }
python3 - "$S" "$D/production-$T.sqlite3" <<'PY'
import sqlite3, sys
s = sqlite3.connect(f"file:{sys.argv[1]}?mode=ro", uri=True); d = sqlite3.connect(sys.argv[2]); s.backup(d); d.close()
PY
chmod 600 "$D/production-$T.sqlite3"
find "$D" -name 'production-*.sqlite3' -mtime +14 -delete
