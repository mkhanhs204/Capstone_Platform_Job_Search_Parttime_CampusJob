#!/bin/sh
# Cập nhật schema, sau đó nạp danh mục nền nếu database còn trống.
set -eu

CREDS_FILE=$(mktemp)
trap 'rm -f "$CREDS_FILE"' EXIT
cat > "$CREDS_FILE" <<CNF
[client]
host="$DB_HOST"
port=${DB_PORT:-3306}
user="$DB_USER"
password="$DB_PASSWORD"
default-character-set=utf8mb4
CNF

db() { mysql --defaults-extra-file="$CREDS_FILE" "$DB_NAME" "$@"; }

echo "[migrate] Cap nhat schema..."
./efbundle

if [ "$(db -N -B -e 'SELECT COUNT(*) FROM categories')" = "0" ]; then
    for file in seed/*.sql; do
        echo "[migrate] Nap $file"
        db < "$file" > /dev/null
    done
else
    echo "[migrate] Danh muc nen da co, bo qua."
fi
echo "[migrate] Xong."
