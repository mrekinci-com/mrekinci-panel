#!/bin/bash
# Gives another panel account the Claude terminal. Run as root by Panel.exe; the account's e-mail (line 1)
# and password (line 2) come on standard input, never in a command line or a file.
# Usage: enable-terminal.sh shared|separate   (separate = the account gets its own Claude login)
# Exit: 0 ok, 2 invalid input, 3 sign-in failed, 1 other error.
set -euo pipefail
. /opt/panel/bin/common.sh
IFS= read -r email || true
IFS= read -r password || true
mode="${1:-shared}"; [[ "$mode" =~ ^(shared|separate)$ ]] || mode=shared
# Mechanical format checks only.
[[ "$email" =~ ^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$ ]] || { echo "invalid-email"; exit 2; }
[ -n "$password" ] || { echo "invalid-password"; exit 2; }
[ -s $CONF/claude-terminal.json ] || { echo "no-first-account"; exit 1; }
separate=0; [ "$mode" = separate ] && separate=1
rc=0
as_panel PANEL_EMAIL="$email" PANEL_PASSWORD="$password" PANEL_SEPARATE=$separate PANEL_PORT=9292 \
    PANEL_CONFIG_DIR="$CONF" python3 /opt/panel/host/terminal-account.py || rc=$?
[ $rc -eq 0 ] || exit $rc
# Allow the account in the app (comma-separated list, each address once).
as_panel python3 - "$CONF/panel.env" "$email" <<'PY'
import sys
path, email = sys.argv[1], sys.argv[2].strip().lower()
lines = open(path).read().splitlines()
for i, line in enumerate(lines):
    if line.startswith("CLAUDE_TERMINAL_ALLOWED_EMAILS="):
        have = [e.strip() for e in line.split("=", 1)[1].split(",") if e.strip()]
        if email not in [e.lower() for e in have]:
            have.append(email)
        lines[i] = "CLAUDE_TERMINAL_ALLOWED_EMAILS=" + ",".join(have)
        break
else:
    lines.append("CLAUDE_TERMINAL_ALLOWED_EMAILS=" + email)
with open(path, "w") as fh:
    fh.write("\n".join(lines) + "\n")
PY
systemctl restart panel-app.service
wait_health 120 || { echo "app-down"; exit 1; }
echo "ok"
