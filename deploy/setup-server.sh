#!/usr/bin/env bash
# Chuẩn bị máy chủ Ubuntu mới. Chạy một lần: sudo bash setup-server.sh
set -euo pipefail
[ "$(id -u)" = 0 ] || { echo "Chạy bằng sudo."; exit 1; }
user="${SUDO_USER:-ubuntu}"

apt-get update
apt-get install -y ca-certificates curl unattended-upgrades
install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
. /etc/os-release
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $VERSION_CODENAME stable" > /etc/apt/sources.list.d/docker.list
apt-get update
apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
usermod -aG docker "$user"

# Swap 2 GB để tránh hết RAM khi khởi động nhiều dịch vụ cùng lúc
if [ ! -f /swapfile ]; then
    fallocate -l 2G /swapfile && chmod 600 /swapfile
    mkswap /swapfile && swapon /swapfile
    echo '/swapfile none swap sw 0 0' >> /etc/fstab
fi

install -d -m 0750 -o "$user" -g "$user" /opt/campusjob /opt/campusjob/secrets
echo "Xong. Đăng xuất rồi đăng nhập lại để dùng docker không cần sudo."
