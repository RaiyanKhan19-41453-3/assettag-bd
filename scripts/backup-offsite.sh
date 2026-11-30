#!/usr/bin/env bash
# Copy the newest local backup to an S3-compatible off-site bucket (e.g. MinIO
# in another region/account). Requires OFFSITE_S3_* variables in .env.
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ -f .env ]]; then set -a; source .env; set +a; fi
: "${OFFSITE_S3_ENDPOINT:?OFFSITE_S3_ENDPOINT is required}"
: "${OFFSITE_S3_BUCKET:?OFFSITE_S3_BUCKET is required}"
: "${OFFSITE_S3_ACCESS_KEY:?OFFSITE_S3_ACCESS_KEY is required}"
: "${OFFSITE_S3_SECRET_KEY:?OFFSITE_S3_SECRET_KEY is required}"

LOCAL_BACKUP="${1:-$(find backups -type f -name '*.dump.gz' -print0 2>/dev/null | xargs -0 -r ls -t | head -1)}"
if [[ -z "$LOCAL_BACKUP" || ! -f "$LOCAL_BACKUP" ]]; then
  echo "No local backup found. Run scripts/backup.sh first." >&2
  exit 1
fi

docker run --rm --entrypoint mc \
  -e "MC_HOST_offsite=https://${OFFSITE_S3_ACCESS_KEY}:${OFFSITE_S3_SECRET_KEY}@${OFFSITE_S3_ENDPOINT}" \
  minio/mc:latest \
  cp "$LOCAL_BACKUP" "offsite/${OFFSITE_S3_BUCKET}/$(basename "$LOCAL_BACKUP")"

echo "Uploaded $LOCAL_BACKUP to s3://${OFFSITE_S3_BUCKET}/"
