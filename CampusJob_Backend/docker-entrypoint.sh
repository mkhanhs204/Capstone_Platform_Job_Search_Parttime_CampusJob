#!/bin/sh
set -eu

BACKUP_DIR="${Backup__StorageDirectory:-/app/.local/backups}"
CREDS_FILE="${Backup__CredentialsFile:-/tmp/campusjob-mysql.cnf}"

mkdir -p "$BACKUP_DIR"

if [ "$CREDS_FILE" = "/tmp/campusjob-mysql.cnf" ]; then
    DB_HOST_VAL="${DB_HOST:-host.docker.internal}"
    DB_PORT_VAL="${DB_PORT:-3306}"
    DB_USER_VAL="${DB_USER:-root}"
    DB_PASS_VAL="${DB_PASSWORD:-sa123}"
    DB_SSL_MODE="${DB_SSL_MODE:-PREFERRED}"

    escape_val() {
        printf '%s' "$1" | sed 's/\\/\\\\/g; s/"/\\"/g'
    }

    umask 077
    cat > "$CREDS_FILE" <<EOF
[client]
host="$(escape_val "$DB_HOST_VAL")"
port=${DB_PORT_VAL}
protocol=TCP
user="$(escape_val "$DB_USER_VAL")"
password="$(escape_val "$DB_PASS_VAL")"
ssl-mode=${DB_SSL_MODE}
EOF
    chmod 600 "$CREDS_FILE"
fi

exec dotnet CampusJob.API.dll "$@"
