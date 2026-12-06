#!/usr/bin/env bash
set -euo pipefail

# Khi Van Chi Tu - Automated Ubuntu 24.04 / Debian 13 Docker VPS Installer
# Installs Node.js 22 LTS, PostgreSQL, Nakama v3.42.0 Linux, cloudflared, and supervisor scripts.

APP_ROOT="/opt/khivanchitu"
DATA_DIR="/var/lib/khivanchitu"
NAKAMA_VERSION="3.42.0"

echo "=== [1/6] Installing base OS packages (PostgreSQL, curl, ca-certificates, tmux, cron) ==="
export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -y -qq curl ca-certificates gnupg tar gzip postgresql postgresql-contrib tmux cron lsof

echo "=== [2/6] Installing Node.js 22 LTS ==="
if ! command -v node >/dev/null 2>&1 || [ "$(node -v | sed 's/v//' | cut -d. -f1)" -lt 22 ]; then
  curl -fsSL https://deb.nodesource.com/setup_22.x | bash -
  apt-get install -y -qq nodejs
fi
node -v

echo "=== [3/6] Installing Nakama v${NAKAMA_VERSION} Linux ==="
mkdir -p "$APP_ROOT" "$DATA_DIR" "$DATA_DIR/backups" "$DATA_DIR/logs"
ARCH="$(uname -m)"
if [ "$ARCH" = "aarch64" ] || [ "$ARCH" = "arm64" ]; then
  NK_ARCH="arm64"
  CF_ARCH="arm64"
else
  NK_ARCH="amd64"
  CF_ARCH="amd64"
fi

if [ ! -x "$DATA_DIR/nakama" ]; then
  NK_URL="https://github.com/heroiclabs/nakama/releases/download/v${NAKAMA_VERSION}/nakama-${NAKAMA_VERSION}-linux-${NK_ARCH}.tar.gz"
  echo "Downloading $NK_URL ..."
  curl -fsSL "$NK_URL" -o /tmp/nakama.tar.gz
  tar -xzf /tmp/nakama.tar.gz -C "$DATA_DIR" nakama
  chmod +x "$DATA_DIR/nakama"
  rm -f /tmp/nakama.tar.gz
fi
"$DATA_DIR/nakama" --version

echo "=== [4/6] Installing cloudflared (${CF_ARCH}) ==="
if ! command -v cloudflared >/dev/null 2>&1; then
  curl -fsSL "https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-linux-${CF_ARCH}" -o /usr/local/bin/cloudflared
  chmod +x /usr/local/bin/cloudflared
fi
cloudflared --version

echo "=== [5/6] Configuring local PostgreSQL database (port 5432, user khivanchitu) ==="
service postgresql start || /etc/init.d/postgresql start
if [ ! -f "$DATA_DIR/.pg_pass" ]; then
  head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n' > "$DATA_DIR/.pg_pass"
  chmod 600 "$DATA_DIR/.pg_pass"
fi
PG_PASS="$(cat "$DATA_DIR/.pg_pass")"
su - postgres -c "psql -tc \"SELECT 1 FROM pg_roles WHERE rolname='khivanchitu'\" | grep -q 1 || psql -c \"CREATE USER khivanchitu WITH SUPERUSER PASSWORD '${PG_PASS}';\""
su - postgres -c "psql -tc \"SELECT 1 FROM pg_database WHERE datname='khivanchitu'\" | grep -q 1 || psql -c \"CREATE DATABASE khivanchitu OWNER khivanchitu;\""
su - postgres -c "psql -c \"ALTER USER khivanchitu WITH PASSWORD '${PG_PASS}';\""

echo "=== [6/6] Installing Node gateway production dependencies ==="
cd "$APP_ROOT/server"
npm install --omit=dev --no-audit --no-fund

echo "=== INSTALL COMPLETE ==="
