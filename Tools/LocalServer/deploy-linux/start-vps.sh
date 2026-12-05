#!/usr/bin/env bash
set -euo pipefail

# Khi Van Chi Tu - Linux VPS Launcher (PostgreSQL + Nakama + Node Gateway + Cloudflare Tunnel)
# Supports BOTH:
#   1. Named Custom Domain Tunnel: set CF_TUNNEL_TOKEN in /var/lib/khivanchitu/vps.env
#   2. Free Quick Tunnel (*.trycloudflare.com): leave CF_TUNNEL_TOKEN empty

APP_ROOT="/opt/khivanchitu"
DATA_DIR="/var/lib/khivanchitu"
LOG_DIR="$DATA_DIR/logs"
ENV_FILE="$DATA_DIR/vps.env"
mkdir -p "$LOG_DIR" "$DATA_DIR/backups"

if [ -f "$ENV_FILE" ]; then
  set -a
  # shellcheck disable=SC1090
  source "$ENV_FILE"
  set +a
fi

PG_PASS="$(cat "$DATA_DIR/.pg_pass")"
export KHIVANTU_DATA_DIR="$DATA_DIR"
export KHIVANTU_GAME_DIR="$APP_ROOT/web"
export KHIVANTU_NAKAMA_EXE="$DATA_DIR/nakama"
export KHIVANTU_WEB_PORT="${KHIVANTU_WEB_PORT:-8080}"
export KHIVANTU_LOOPBACK_ONLY="1"
export KHIVANTU_PUBLIC_TUNNEL="1"
export KHIVANTU_EXTERNAL_PG="1"
export KHIVANTU_PG_DSN="khivanchitu:${PG_PASS}@127.0.0.1:5432/khivanchitu"

# Ensure PostgreSQL is running
service postgresql start >/dev/null 2>&1 || /etc/init.d/postgresql start >/dev/null 2>&1 || true

# Stop any previous instances cleanly
pkill -f "node $APP_ROOT/server/server.mjs" 2>/dev/null || true
pkill -f "$DATA_DIR/nakama" 2>/dev/null || true
pkill -f "cloudflared tunnel" 2>/dev/null || true
sleep 1

# Start Node Gateway + Nakama inside a self-restarting supervisor loop in tmux
cat > "$DATA_DIR/run-gateway-loop.sh" <<'EOF'
#!/usr/bin/env bash
APP_ROOT="/opt/khivanchitu"
DATA_DIR="/var/lib/khivanchitu"
LOG_DIR="$DATA_DIR/logs"
while true; do
  echo "[$(date -u +%FT%TZ)] Starting KhiVanChiTu Gateway + Nakama..." >> "$LOG_DIR/gateway.log"
  cd "$APP_ROOT/server"
  node "$APP_ROOT/server/server.mjs" >> "$LOG_DIR/gateway.log" 2>&1 || true
  echo "[$(date -u +%FT%TZ)] Gateway exited, restarting in 3s..." >> "$LOG_DIR/gateway.log"
  sleep 3
done
EOF
chmod +x "$DATA_DIR/run-gateway-loop.sh"

cat > "$DATA_DIR/run-tunnel-loop.sh" <<'EOF'
#!/usr/bin/env bash
DATA_DIR="/var/lib/khivanchitu"
LOG_DIR="$DATA_DIR/logs"
ENV_FILE="$DATA_DIR/vps.env"
while true; do
  CF_TUNNEL_TOKEN=""
  if [ -f "$ENV_FILE" ]; then
    set -a
    source "$ENV_FILE"
    set +a
  fi
  rm -f "$LOG_DIR/tunnel.log"
  if [ -n "${CF_TUNNEL_TOKEN:-}" ]; then
    echo "[$(date -u +%FT%TZ)] Starting Cloudflare NAMED Tunnel (Custom Domain)..." >> "$LOG_DIR/tunnel.log"
    cloudflared tunnel --no-autoupdate run --token "$CF_TUNNEL_TOKEN" >> "$LOG_DIR/tunnel.log" 2>&1 || true
  else
    echo "[$(date -u +%FT%TZ)] Starting Cloudflare QUICK Tunnel (Free *.trycloudflare.com)..." >> "$LOG_DIR/tunnel.log"
    cloudflared tunnel --no-autoupdate --url "http://127.0.0.1:${KHIVANTU_WEB_PORT:-8080}" >> "$LOG_DIR/tunnel.log" 2>&1 || true
  fi
  echo "[$(date -u +%FT%TZ)] Tunnel exited, restarting in 4s..." >> "$LOG_DIR/tunnel.log"
  sleep 4
done
EOF
chmod +x "$DATA_DIR/run-tunnel-loop.sh"

# Launch detached in tmux sessions (survives SSH disconnect!)
tmux kill-session -t kvct_gateway 2>/dev/null || true
tmux kill-session -t kvct_tunnel 2>/dev/null || true

tmux new-session -d -s kvct_gateway \
  "KHIVANTU_DATA_DIR='$KHIVANTU_DATA_DIR' KHIVANTU_GAME_DIR='$KHIVANTU_GAME_DIR' KHIVANTU_NAKAMA_EXE='$KHIVANTU_NAKAMA_EXE' KHIVANTU_WEB_PORT='$KHIVANTU_WEB_PORT' KHIVANTU_LOOPBACK_ONLY='1' KHIVANTU_PUBLIC_TUNNEL='1' KHIVANTU_EXTERNAL_PG='1' KHIVANTU_PG_DSN='$KHIVANTU_PG_DSN' bash '$DATA_DIR/run-gateway-loop.sh'"

# Wait up to 30s for Gateway + Nakama healthcheck
READY=0
for i in $(seq 1 30); do
  if curl -fsS "http://127.0.0.1:${KHIVANTU_WEB_PORT}/healthcheck" >/dev/null 2>&1; then
    READY=1
    break
  fi
  sleep 1
done

if [ "$READY" -ne 1 ]; then
  echo "ERROR: Gateway/Nakama healthcheck did not become ready within 30s!"
  tail -n 40 "$LOG_DIR/gateway.log" || true
  exit 1
fi
echo "OK: Local Gateway + Nakama healthy on http://127.0.0.1:${KHIVANTU_WEB_PORT}"

# Start Cloudflare Tunnel
tmux new-session -d -s kvct_tunnel "KHIVANTU_WEB_PORT='$KHIVANTU_WEB_PORT' bash '$DATA_DIR/run-tunnel-loop.sh'"

# Install hourly PostgreSQL backup cron job (keeps 24 rolling dumps in /var/lib/khivanchitu/backups)
cat > /etc/cron.d/khivanchitu-backup <<'EOF'
0 * * * * root bash /opt/khivanchitu/deploy-linux/backup-db.sh >> /var/lib/khivanchitu/logs/backup.log 2>&1
EOF
chmod 644 /etc/cron.d/khivanchitu-backup
service cron start >/dev/null 2>&1 || true

# Print active tunnel URL if Quick Tunnel
if [ -z "${CF_TUNNEL_TOKEN:-}" ]; then
  for i in $(seq 1 20); do
    URL="$(grep -oE 'https://[a-zA-Z0-9-]+\.trycloudflare\.com' "$LOG_DIR/tunnel.log" 2>/dev/null | head -n 1 || true)"
    if [ -n "$URL" ]; then
      echo "PUBLIC_GAME_URL=${URL}/game/"
      exit 0
    fi
    sleep 1
  done
  echo "Tunnel started; check $LOG_DIR/tunnel.log for URL."
else
  echo "NAMED_TUNNEL_ACTIVE=1"
fi
