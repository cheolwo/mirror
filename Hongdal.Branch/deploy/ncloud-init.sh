#!/bin/bash
# 홍달 지사 웹 — 네이버 클라우드 서버를 처음 만들 때 넣는 「Init Script」(Ubuntu 24.04, Micro).
# 하는 일: 스왑 2GB → .NET SDK(global.json 기준) → 공개 저장소에서 Hongdal.Branch만 받아 빌드 → systemd로 늘 켜기 → Caddy로 https.
# 처음엔 소개만 연다(Branch__PublicOnly=true): 가입 · 로그인 · 관리 화면은 닫혀 있다.
# 주소: DOMAIN을 비워 두면 「공인IP.sslip.io」로 https를 받는다(주소를 산 뒤 DOMAIN만 바꾸고 다시 돌리면 됨).
# 기록: /var/log/hongdal-init.log
set -euo pipefail
exec > /var/log/hongdal-init.log 2>&1
DOMAIN="${DOMAIN:-}"
REPO="https://github.com/cheolwo/mirror.git"
BRANCH="dev/mirror-integration"
export DEBIAN_FRONTEND=noninteractive HOME=/root DOTNET_CLI_TELEMETRY_OPTOUT=1

# 1) 메모리 1GB라 빌드용 스왑
if [ ! -f /swapfile ]; then fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile && swapon /swapfile && echo '/swapfile none swap sw 0 0' >> /etc/fstab; fi

# 2) 기본 도구 · Caddy
apt-get update -y
apt-get install -y git curl ca-certificates gnupg debian-keyring debian-archive-keyring apt-transport-https sqlite3 openssl
if ! command -v caddy >/dev/null; then
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' > /etc/apt/sources.list.d/caddy-stable.list
  apt-get update -y && apt-get install -y caddy
fi

# 3) 소스(필요한 폴더만)
mkdir -p /srv/hongdal && cd /srv/hongdal
if [ ! -d src/.git ]; then
  git clone --depth 1 --filter=blob:none --sparse -b "$BRANCH" "$REPO" src
fi
cd src && git sparse-checkout set Hongdal.Branch && git pull --depth 1 origin "$BRANCH" || true

# 4) .NET SDK(global.json의 버전) → 빌드
if [ ! -x /opt/dotnet/dotnet ]; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --jsonfile /srv/hongdal/src/global.json --install-dir /opt/dotnet
fi
export PATH=/opt/dotnet:$PATH
dotnet publish Hongdal.Branch/Branch.Web -c Release -o /srv/hongdal/app.new
rm -rf /srv/hongdal/app.old; [ -d /srv/hongdal/app ] && mv /srv/hongdal/app /srv/hongdal/app.old || true
mv /srv/hongdal/app.new /srv/hongdal/app

# 5) 사용자 · 폴더 · 비밀 값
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
# 놀러오는 방 주소(줄마다 지사번호|KakaoChat 또는 Discord|제목|순서|주소) — 이 파일은 저장소에 두지 않고 서버에서만
[ -f /etc/hongdal/real-links.txt ] || cat > /etc/hongdal/real-links.txt <<'LINKS'
#LINKS_PLACEHOLDER
LINKS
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

# 6) https
if [ -z "$DOMAIN" ]; then IP=$(curl -s https://api.ipify.org); DOMAIN="${IP}.sslip.io"; fi
cat > /etc/caddy/Caddyfile <<CADDY
$DOMAIN {
    encode gzip
    reverse_proxy 127.0.0.1:5000
}
CADDY
systemctl restart caddy
echo "DONE https://$DOMAIN" | tee /srv/hongdal/OPENED.txt
