#!/bin/bash
# Updates the panel from a new Linux package (Panel.exe passes the rootfs .tar.gz of the new version):
# replaces /opt/panel only; the account, data, settings, Claude logins and conversations stay.
# Run as root. On failure the previous version is put back.
set -euo pipefail
src="$1"
[ -f "$src" ] || { echo "package not found: $src"; exit 2; }
tmp="$(mktemp -d /opt/.panel-new.XXXXXX)"
trap 'rm -rf "$tmp"' EXIT
tar -xzf "$src" -C "$tmp" --wildcards '*opt/panel/*'
new="$tmp/opt/panel"
[ -x "$new/bin/setup.sh" ] || { echo "package has no panel"; exit 2; }
chown -R panel:panel "$new/app"
systemctl stop panel-app.service panel-terminal.service || true
rm -rf /opt/panel.old
mv /opt/panel /opt/panel.old
mv "$new" /opt/panel
if /opt/panel/bin/setup.sh; then
    rm -rf /opt/panel.old
    echo "updated to $(cat /opt/panel/VERSION)"
else
    echo "update failed, restoring $(cat /opt/panel.old/VERSION 2>/dev/null)"
    rm -rf /opt/panel
    mv /opt/panel.old /opt/panel
    /opt/panel/bin/setup.sh || true
    exit 1
fi
