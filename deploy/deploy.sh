#!/usr/bin/env bash
# Chạy trên server, trong thư mục chứa docker-compose.prod.yml và .env:
#   ./deploy.sh <image-tag>
# Quay lại bản cũ: chạy lại với tag cũ (migration database không tự lùi).
set -euo pipefail
cd "$(dirname "$0")"

export IMAGE_TAG="${1:?Cần image tag, ví dụ: ./deploy.sh 3f2a1bc}"
compose() { docker compose -f docker-compose.prod.yml "$@"; }

compose pull web campusjob-api migrate

if [ -n "$(compose ps -q --status running mysql)" ]; then
    mkdir -p pre-deploy-backups
    chmod 700 pre-deploy-backups
    file="pre-deploy-backups/$(date +%Y%m%d-%H%M%S)-before-${IMAGE_TAG}.sql.gz"
    echo "Sao lưu database vào $file"
    compose exec -T mysql sh -c 'MYSQL_PWD="$MYSQL_PASSWORD" mysqldump -u campusjob --single-transaction --no-tablespaces --routines --triggers --hex-blob campusjob' | gzip > "$file"
    ls -1t pre-deploy-backups/*.sql.gz | tail -n +6 | xargs -r rm --
fi

if ! compose up -d --no-build --remove-orphans --wait --wait-timeout 300; then
    compose ps -a
    compose logs --tail 80 migrate campusjob-api web
    exit 1
fi

echo "$IMAGE_TAG" > .deployed-tag
docker image prune -af --filter "until=168h" > /dev/null
compose ps
