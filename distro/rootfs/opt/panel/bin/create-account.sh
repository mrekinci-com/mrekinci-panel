#!/bin/bash
# Creates the first panel account. Run as root by Panel.exe; reads the e-mail (line 1) and the password
# (line 2) from standard input so the password never appears in a command line or a file.
# Usage: create-account.sh [tr|en]. Exit: 0 ok, 2 invalid input, 3 sign-in failed, 1 other error.
set -euo pipefail
. /opt/panel/bin/common.sh
IFS= read -r email || true
IFS= read -r password || true
lang="${1:-tr}"; [[ "$lang" =~ ^(tr|en)$ ]] || lang=tr
# Mechanical format checks only.
[[ "$email" =~ ^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$ ]] || { echo "invalid-email"; exit 2; }
[ ${#password} -ge 8 ] || { echo "short-password"; exit 2; }
if [ -s $CONF/tududi.json ]; then echo "exists"; exit 0; fi
tz="$(readlink /etc/localtime 2>/dev/null | sed 's|.*/zoneinfo/||')"; [ -n "$tz" ] || tz=UTC
set -a; . /opt/panel/etc/app.env; set +a
cd /opt/panel/app/backend
as_panel node scripts/user-create.js "$email" "$password" true >/dev/null
# This account may use the Claude terminal.
sed -i "s|^CLAUDE_TERMINAL_ALLOWED_EMAILS=.*|CLAUDE_TERMINAL_ALLOWED_EMAILS=$email|" $CONF/panel.env
systemctl restart panel-app.service
wait_health 120 || { echo "app-down"; exit 1; }
if ! as_panel PANEL_EMAIL="$email" PANEL_PASSWORD="$password" PANEL_LANG="$lang" PANEL_TZ="$tz" \
        PANEL_PORT=9292 PANEL_CONFIG_DIR="$CONF" python3 /opt/panel/host/first-account.py; then
    echo "signin-failed"; exit 3
fi
