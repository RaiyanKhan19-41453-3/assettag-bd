#!/usr/bin/env bash
# Mirror the MinIO bucket off-site. Postgres backups alone do not protect
# attachments, photos or documents.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -f .env ]]; then set -a; source .env; set +a; fi

: "${OFFSITE_S3_ENDPOINT:?OFFSITE_S3_ENDPOINT is required}"
: "${OFFSITE_S3_BUCKET:?OFFSITE_S3_BUCKET is required}"
: "${OFFSITE_S3_ACCESS_KEY:?OFFSITE_S3_ACCESS_KEY is required}"
: "${OFFSITE_S3_SECRET_KEY:?OFFSITE_S3_SECRET_KEY is required}"
BUCKET="${MINIO_BUCKET:-assettagbd}"

docker run --rm --entrypoint mc \
  -e "MC_HOST_local=http://${MINIO_ACCESS_KEY:-minioadmin}:${MINIO_SECRET_KEY:-minioadmin}@minio:9000" \
  -e "MC_HOST_offsite=https://${OFFSITE_S3_ACCESS_KEY}:${OFFSITE_S3_SECRET_KEY}@${OFFSITE_S3_ENDPOINT}" \
  --network "${COMPOSE_NETWORK:-assettagbd-prod_default}" \
  minio/mc:latest mirror --overwrite local/"$BUCKET" offsite/"$BUCKET"

echo "Object storage mirrored to s3://${OFFSITE_S3_BUCKET}/"
