#!/usr/bin/env bash
# Tạo tài khoản ADMIN đầu tiên. Chạy trên server sau lần deploy đầu.
set -euo pipefail
cd "$(dirname "$0")"
compose() { docker compose -f docker-compose.prod.yml "$@"; }

read -rp "Email: " email
read -rp "Username: " username
read -rsp "Mật khẩu (ít nhất 12 ký tự): " password; echo
read -rsp "Nhập lại mật khẩu: " confirm; echo

[[ "$email" =~ ^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$ ]] || { echo "Email không hợp lệ."; exit 1; }
[[ "$username" =~ ^[A-Za-z0-9_]{4,50}$ ]] || { echo "Username chỉ gồm chữ, số, gạch dưới; 4-50 ký tự."; exit 1; }
[ "$password" = "$confirm" ] || { echo "Hai mật khẩu không khớp."; exit 1; }
[ "${#password}" -ge 12 ] || { echo "Mật khẩu quá ngắn."; exit 1; }

hash=$(printf '%s\n' "$password" | compose exec -T web caddy hash-password --algorithm bcrypt | tr -d '\r\n')
[[ "$hash" =~ ^\$2[aby]\$[0-9]{2}\$[./A-Za-z0-9]{53}$ ]] || { echo "Không băm được mật khẩu."; exit 1; }

compose exec -T mysql sh -c 'MYSQL_PWD="$MYSQL_PASSWORD" mysql -u campusjob --default-character-set=utf8mb4 campusjob' <<SQL
INSERT INTO users (id, username, email, password_hash, full_name, account_status, email_verified_at, role_id, created_at, updated_at)
SELECT UUID(), LOWER('$username'), LOWER('$email'), '$hash', 'Quản trị viên', 'ACTIVE', UTC_TIMESTAMP(), id, UTC_TIMESTAMP(), UTC_TIMESTAMP()
FROM roles WHERE name = 'ADMIN';
SQL
echo "Đã tạo tài khoản ADMIN: $email"
