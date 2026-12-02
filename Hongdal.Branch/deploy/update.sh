#!/bin/bash
# Hongdal branch web - update an already-running Naver Cloud server (run as root).
#   curl -fsSL https://raw.githubusercontent.com/cheolwo/mirror/dev/mirror-integration/Hongdal.Branch/deploy/update.sh | bash -s -- [LINKS_BASE64]
# What it does:
#   1) if LINKS_BASE64 is given, replaces /etc/hongdal/real-links.txt (invite links stay off the public repo)
#   2) pulls the latest Hongdal.Branch, publishes to app.new, swaps it in only if the build succeeds, restarts
#   3) installs a timer that repeats step 2 every 10 minutes when the branch has new commits
#      (so after this one login, a push is enough to update the site)
# Log: /var/log/hongdal-update.log
set -euo pipefail
BRANCH="dev/mirror-integration"
export HOME=/root DOTNET_CLI_TELEMETRY_OPTOUT=1 PATH=/opt/dotnet:$PATH
# src is owned by the hongdal user (init chown), so root git needs this
git config --global --get-all safe.directory 2>/dev/null | grep -qx /srv/hongdal/src || git config --global --add safe.directory /srv/hongdal/src

if [ "${1:-}" != "" ]; then
  echo "$1" | base64 -d > /etc/hongdal/real-links.txt.new
  grep -q '|' /etc/hongdal/real-links.txt.new
  mv /etc/hongdal/real-links.txt.new /etc/hongdal/real-links.txt
  chmod 644 /etc/hongdal/real-links.txt
  echo "links updated: $(grep -c '|' /etc/hongdal/real-links.txt) rows"
fi

cat > /usr/local/sbin/hongdal-update <<'UPD'
#!/bin/bash
# pull + publish + swap + restart. "--if-changed" skips when the branch did not move.
set -euo pipefail
exec >> /var/log/hongdal-update.log 2>&1
export HOME=/root DOTNET_CLI_TELEMETRY_OPTOUT=1 PATH=/opt/dotnet:$PATH
BRANCH="dev/mirror-integration"
git config --global --get-all safe.directory 2>/dev/null | grep -qx /srv/hongdal/src || git config --global --add safe.directory /srv/hongdal/src
cd /srv/hongdal/src
OLD=$(git rev-parse HEAD)
git fetch --depth 1 origin "$BRANCH"
NEW=$(git rev-parse FETCH_HEAD)
if [ "${1:-}" = "--if-changed" ] && [ "$OLD" = "$NEW" ]; then exit 0; fi
echo "$(date -Is) update $OLD -> $NEW"
git reset --hard FETCH_HEAD
rm -rf /srv/hongdal/app.new
dotnet publish Hongdal.Branch/Branch.Web -c Release -o /srv/hongdal/app.new
mkdir -p /srv/hongdal/app.new/App_Data
rm -rf /srv/hongdal/app.old
mv /srv/hongdal/app /srv/hongdal/app.old
mv /srv/hongdal/app.new /srv/hongdal/app
chown -R hongdal:hongdal /srv/hongdal/app
systemctl restart hongdal
echo "$(date -Is) done $NEW"
UPD
chmod 755 /usr/local/sbin/hongdal-update

cat > /etc/systemd/system/hongdal-update.service <<'UNIT'
[Unit]
Description=Hongdal branch web - pull and rebuild when the branch changed
[Service]
Type=oneshot
ExecStart=/usr/local/sbin/hongdal-update --if-changed
UNIT
cat > /etc/systemd/system/hongdal-update.timer <<'UNIT'
[Unit]
Description=Check for Hongdal branch web updates every 10 minutes
[Timer]
OnBootSec=5min
OnUnitActiveSec=10min
[Install]
WantedBy=timers.target
UNIT
systemctl daemon-reload

echo "building... (about 3-6 minutes on Micro)"
if ! /usr/local/sbin/hongdal-update; then echo "FAILED - last log lines:"; tail -25 /var/log/hongdal-update.log; exit 1; fi
systemctl enable --now hongdal-update.timer
systemctl is-active hongdal
echo "OK - $(tail -1 /var/log/hongdal-update.log)"
