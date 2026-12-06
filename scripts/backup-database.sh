#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
url="$(grep -E '^SUPABASE_DB_URL=' "$root/.env" 2>/dev/null | head -1 | cut -d= -f2- | sed -e 's/^"//' -e 's/"$//' || true)"
if [ -z "$url" ]; then echo "Put the Supabase connection link in .env as SUPABASE_DB_URL first."; exit 1; fi
out="${BACKUP_DIR:-$HOME/Documents/GitHub/foreversky-backups}"
keep="${BACKUP_KEEP:-12}"
mkdir -p "$out"
if ! docker info >/dev/null 2>&1; then
  open -a Docker
  for _ in $(seq 1 90); do docker info >/dev/null 2>&1 && break; perl -e 'select(undef,undef,undef,2)'; done
fi
file="$out/foreversky-$(date +%Y-%m-%d-%H%M).dump"
PGURL="$url" docker run --rm -e PGURL postgres:17-alpine sh -c 'pg_dump --format=custom --no-owner --no-privileges "$PGURL"' > "$file.part"
if [ ! -s "$file.part" ]; then rm -f "$file.part"; echo "The backup came back empty. Nothing was saved."; exit 1; fi
mv "$file.part" "$file"
ls -1t "$out"/foreversky-*.dump | tail -n +"$((keep + 1))" | while read -r old; do rm -f -- "$old"; done
echo "Saved $file ($(du -h "$file" | cut -f1))"
