#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 3 ]]; then
  echo "Usage: $0 <host> <user> <password> [remote_dir]"
  exit 1
fi

HOST="$1"
USER="$2"
PASS="$3"
REMOTE_DIR="${4:-/opt/ducksoup}"

if ! command -v sshpass >/dev/null 2>&1; then
  echo "sshpass is required on local machine"
  exit 1
fi

echo "[1/4] Ensuring remote dependencies (git, docker)"
sshpass -p "$PASS" ssh -o StrictHostKeyChecking=no "$USER@$HOST" "
set -e
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y git docker.io docker-compose-plugin
systemctl enable docker
systemctl restart docker
"

echo "[2/4] Syncing repository to $REMOTE_DIR"
sshpass -p "$PASS" ssh -o StrictHostKeyChecking=no "$USER@$HOST" "
set -e
mkdir -p '$REMOTE_DIR'
if [ ! -d '$REMOTE_DIR/.git' ]; then
  git clone https://github.com/ducksoup-sro/ducksoup.git '$REMOTE_DIR'
fi
cd '$REMOTE_DIR'
git fetch --all
git reset --hard origin/main
"

echo "[3/4] Creating default Settings.json if missing"
sshpass -p "$PASS" ssh -o StrictHostKeyChecking=no "$USER@$HOST" "
set -e
cd '$REMOTE_DIR'
if [ ! -f Settings.json ]; then
  cat > Settings.json <<'JSON'
{
  \"Address\": \"127.0.0.1\",
  \"Port\": 1433,
  \"Username\": \"sa\",
  \"Password\": \"CHANGE_ME\",
  \"SharDb\": \"SRO_VT_SHARD\",
  \"LogDb\": \"SRO_VT_LOG\",
  \"AccountDb\": \"SRO_VT_ACCOUNT\",
  \"ProxyDb\": \"DuckSoup\",
  \"MaximumPool\": 500,
  \"MinimumPool\": 50,
  \"ConnectionLifetime\": 0,
  \"WebSecureCookies\": true,
  \"WebCookieSameSite\": \"Lax\"
}
JSON
fi
"

echo "[4/4] Starting stack"
sshpass -p "$PASS" ssh -o StrictHostKeyChecking=no "$USER@$HOST" "
set -e
cd '$REMOTE_DIR'
docker compose down || true
docker compose up -d --build
docker ps --format '{{.Names}}\t{{.Status}}\t{{.Ports}}' | grep ducksoup || true
"

echo "Deployment complete. Panel URL: http://$HOST:9000/panel"
