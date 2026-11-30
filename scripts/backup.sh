#!/usr/bin/env bash
# Create a verified, atomic PostgreSQL dump. A failed pg_dump must never leave
# an empty backup that a later restore would happily accept.
set -euo pipefail

cd "$(dirname "$0")/.."
if [[ -f .env ]]; then
  set -a; source .env; set +a
fi
: "${POSTGRES_USER:=postgres}"
: "${POSTGRES_DB:=assettagbd}"
export DOMAIN="${DOMAIN:-localhost}"
export EMAIL="${EMAIL:-admin@example.com}"

COMPOSE=(docker compose)
if [[ -n "${COMPOSE_FILE:-}" ]]; then
  COMPOSE+=( -f "$COMPOSE_FILE" )
fi

mkdir -p backups
TIMESTAMP="$(date +%Y%m%d_%H%M%S)"
FILE="backups/assettagbd_${TIMESTAMP}.dump.gz"
TMP="${FILE}.tmp"

trap 'rm -f "$TMP"' EXIT

"${COMPOSE[@]}" exec -T db \
  pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc \
  | gzip > "$TMP"

# Validate before publishing: must be non-empty and have a readable TOC.
if [[ ! -s "$TMP" ]]; then
  echo "Backup failed: empty output from pg_dump." >&2
  exit 1
fi
if ! gunzip -c "$TMP" | "${COMPOSE[@]}" exec -T db pg_restore -l - >/dev/null 2>&1; then
  echo "Backup failed: pg_restore could not read the dump catalog." >&2
  exit 1
fi

mv "$TMP" "$FILE"
trap - EXIT

find backups -type f -name '*.dump.gz' -mtime +14 -delete
echo "Backup created: $FILE"
