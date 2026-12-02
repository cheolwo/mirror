#!/bin/bash
# Hongdal branch web - Naver Cloud "Init Script" (Ubuntu 24.04, Micro). ASCII only (console requirement).
# Steps: swap 2GB -> .NET SDK (global.json) -> sparse clone Hongdal.Branch from the public repo -> publish -> systemd -> Caddy https.
# Opens the public intro page only (Branch__PublicOnly=true): join / login / admin pages stay closed.
# Hosts: hongdal.kr (+www) and <public-ip>.sslip.io. hongdal.kr gets https once its A record points here.
# Log: /var/log/hongdal-init.log
set -euo pipefail
exec > /var/log/hongdal-init.log 2>&1
DOMAIN="${DOMAIN:-hongdal.kr}"
REPO="https://github.com/cheolwo/mirror.git"
BRANCH="dev/mirror-integration"
export DEBIAN_FRONTEND=noninteractive HOME=/root DOTNET_CLI_TELEMETRY_OPTOUT=1

# 0) wait for internet (max 10 min)
for i in $(seq 1 60); do curl -s -m 5 -o /dev/null https://api.ipify.org && break; sleep 10; done

# 1) swap for the build (1GB RAM)
if [ ! -f /swapfile ]; then fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile && swapon /swapfile && echo '/swapfile none swap sw 0 0' >> /etc/fstab; fi

# 2) tools + Caddy
apt-get update -y
apt-get install -y git curl ca-certificates gnupg debian-keyring debian-archive-keyring apt-transport-https sqlite3 openssl
if ! command -v caddy >/dev/null; then
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' > /etc/apt/sources.list.d/caddy-stable.list
  apt-get update -y && apt-get install -y caddy
fi

# 3) source (only Hongdal.Branch + root files)
mkdir -p /srv/hongdal && cd /srv/hongdal
if [ ! -d src/.git ]; then
  git clone --depth 1 --filter=blob:none --sparse -b "$BRANCH" "$REPO" src
fi
cd src && git sparse-checkout set Hongdal.Branch && git pull --depth 1 origin "$BRANCH" || true

# 4) .NET SDK (version from global.json) -> publish
if [ ! -x /opt/dotnet/dotnet ]; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --jsonfile /srv/hongdal/src/global.json --install-dir /opt/dotnet
fi
export PATH=/opt/dotnet:$PATH
dotnet publish Hongdal.Branch/Branch.Web -c Release -o /srv/hongdal/app.new
rm -rf /srv/hongdal/app.old; [ -d /srv/hongdal/app ] && mv /srv/hongdal/app /srv/hongdal/app.old || true
mv /srv/hongdal/app.new /srv/hongdal/app

# 5) user, folders, secrets (data key is generated here, never leaves the server)
id hongdal >/dev/null 2>&1 || useradd --system --home /srv/hongdal --shell /usr/sbin/nologin hongdal
mkdir -p /srv/hongdal/data /srv/hongdal/app/App_Data /etc/hongdal
if [ ! -f /etc/hongdal/secrets.env ]; then
  cat > /etc/hongdal/secrets.env <<ENV
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5000
ConnectionStrings__Branch=Data Source=/srv/hongdal/data/branch.db
Branch__DataKey=$(openssl rand -base64 32)
Branch__PublicOnly=true
Branch__LinksFile=/etc/hongdal/real-links.txt
ENV
  chmod 600 /etc/hongdal/secrets.env
fi
# hangout room links (branch|KakaoChat or Discord|title|order|url), base64 because titles are Korean; kept out of the repo
[ -f /etc/hongdal/real-links.txt ] || echo 'LINKS_BASE64' | base64 -d > /etc/hongdal/real-links.txt
chown -R hongdal:hongdal /srv/hongdal
chmod 644 /etc/hongdal/real-links.txt

cat > /etc/systemd/system/hongdal.service <<'UNIT'
[Unit]
Description=Hongdal branch web
After=network.target
[Service]
WorkingDirectory=/srv/hongdal/app
ExecStart=/opt/dotnet/dotnet /srv/hongdal/app/Branch.Web.dll
EnvironmentFile=/etc/hongdal/secrets.env
User=hongdal
Restart=always
RestartSec=5
[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload && systemctl enable hongdal && systemctl restart hongdal

# 6) https - the sslip.io name works right away; Caddy keeps retrying names whose DNS is not ready yet
IP=$(curl -s https://api.ipify.org)
HOSTS="${IP}.sslip.io"
[ -n "$DOMAIN" ] && HOSTS="$DOMAIN, www.$DOMAIN, $HOSTS"
cat > /etc/caddy/Caddyfile <<CADDY
$HOSTS {
    encode gzip
    reverse_proxy 127.0.0.1:5000
}
CADDY
systemctl restart caddy
echo "DONE $HOSTS" | tee /srv/hongdal/OPENED.txt
