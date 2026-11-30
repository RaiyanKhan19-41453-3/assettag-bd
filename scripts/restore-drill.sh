#!/usr/bin/env bash
# Restore the newest (or chosen) backup into a throwaway database and verify
# that the schema and key tables are readable. Never touches the live database.
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ -f .env ]]; then set -a; source .env; set +a; fi
FILE="${1:-$(find backups -type f -name '*.dump.gz' -print0 2>/dev/null | xargs -0 -r ls -t | head -1)}"
if [[ -z "$FILE" || ! -f "$FILE" ]]; then
  echo "No backup file found." >&2
  exit 1
fi

USER_NAME="${POSTGRES_USER:-postgres}"
PASSWORD="${POSTGRES_PASSWORD:-postgres}"
CONTAINER="assettagbd-restore-drill-$$"
trap 'docker rm -f "$CONTAINER" >/dev/null 2>&1 || true' EXIT

docker run -d --name "$CONTAINER" \
  -e "POSTGRES_USER=$USER_NAME" -e "POSTGRES_PASSWORD=$PASSWORD" \
  postgres:16-alpine >/dev/null

for _ in $(seq 1 30); do
  docker exec "$CONTAINER" pg_isready -U "$USER_NAME" >/dev/null 2>&1 && break
  sleep 1
done

gunzip -c "$FILE" | docker exec -i "$CONTAINER" \
  pg_restore -U "$USER_NAME" -d "$USER_NAME" --no-owner --exit-on-error

COUNTS=$(docker exec "$CONTAINER" psql -U "$USER_NAME" -d "$USER_NAME" -tAc \
  'select (select count(*) from "Users"), (select count(*) from "Assets"), (select count(*) from "__EFMigrationsHistory")')
MIGRATED=$(echo "$COUNTS" | awk -F'|' '{gsub(/ /,"",$3); print $3}')
EXPECTED=$(find src/AssetTagBD.Infrastructure/Persistence/Migrations -maxdepth 1 -name '20*_*.cs' ! -name '*.Designer.cs' | wc -l | tr -d ' ')
if [[ -n "${EXPECTED_MIGRATIONS:-}" && "${MIGRATED:-0}" -lt "$EXPECTED_MIGRATIONS" ]]; then
  echo "Restore drill FAILED: dump has $MIGRATED migrations but $EXPECTED_MIGRATIONS are required." >&2
  exit 1
fi
if [[ "${MIGRATED:-0}" -lt "$EXPECTED" ]]; then
  echo "Note: dump has $MIGRATED migrations; current code has $EXPECTED (startup will apply the rest)." >&2
fi
echo "Restore drill OK ($FILE): users/assets/migrations = $COUNTS"
