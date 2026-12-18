#!/bin/bash
# Prepares (first run) or refreshes (after an update) the panel in the Windows Linux environment.
# Run as root by Panel.exe; safe to run again. Exit 4 = systemd is not running (WSL too old).
set -euo pipefail
. /opt/panel/bin/common.sh
if [ "$(ps -p 1 -o comm= 2>/dev/null)" != systemd ]; then
    echo "systemd çalışmıyor: WSL güncel değil (Windows'ta: wsl --update) / systemd is not running: update WSL"
    exit 4
fi
install -d -o $U -g $U -m 755 $H/.config $H/.local $H/.local/share $H/.local/bin $H/.npm-global $H/Projeler
install -d -o $U -g $U -m 700 $CONF $DATA $DATA/sock $DATA/backups $DATA/db
install -d -o $U -g $U -m 755 $DATA/app-uploads $DATA/uploads $DATA/sessions
if [ ! -f $CONF/panel.env ]; then
    (umask 077; cat >$CONF/panel.env <<ENV
# Created once by /opt/panel/bin/setup.sh. No passwords here.
TUDUDI_SESSION_SECRET=$(head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n')
TUDUDI_ALLOWED_ORIGINS=http://localhost:9292,http://127.0.0.1:9292
FRONTEND_URL=http://localhost:9292
CLAUDE_TERMINAL_ALLOWED_EMAILS=
PANEL_ACCESS_ENABLED=false
PANEL_PUBLIC_HOST=
PANEL_PRIVATE_HOSTS=
ENV
    )
    chown $U:$U $CONF/panel.env
fi
# Settings that ship with this version.
cmp -s /opt/panel/etc/wsl.conf /etc/wsl.conf || install -m 644 /opt/panel/etc/wsl.conf /etc/wsl.conf
for f in /opt/panel/systemd/*; do install -m 644 "$f" /etc/systemd/system/; done
ln -sf /opt/panel/host/terminal/tududi_cli.py /usr/local/bin/tududi
ln -sf /opt/panel/host/terminal/claude-hesap.sh /usr/local/bin/claude-hesap
for t in node npm npx; do ln -sf /opt/panel/node/bin/$t /usr/local/bin/$t; done
if [ ! -f $H/.tmux.conf ]; then
    install -o $U -g $U -m 644 /opt/panel/host/tmux.conf $H/.tmux.conf
elif ! grep -q '^set -g mouse on' $H/.tmux.conf; then
    cat /opt/panel/host/tmux.conf >>$H/.tmux.conf
fi
as_panel python3 - <<'PY'
import json, os
path = os.path.expanduser("~/.claude/settings.json")
os.makedirs(os.path.dirname(path), exist_ok=True)
try:
    data = json.load(open(path))
except (OSError, ValueError):
    data = {}
if "statusLine" not in data:
    data["statusLine"] = {"type": "command", "command": "/opt/panel/host/terminal/statusline.sh", "padding": 0}
    json.dump(data, open(path, "w"), indent=2)
PY
systemctl daemon-reload
systemctl enable panel-app.service panel-terminal.service panel-backup.timer panel-chats-backup.timer >/dev/null 2>&1
systemctl restart panel-app.service panel-terminal.service
systemctl start panel-backup.timer panel-chats-backup.timer
if ! wait_health 120; then
    echo "Panel açılmadı / The panel did not start:"
    log="$(journalctl -u panel-app.service -n 60 --no-pager 2>/dev/null || true)"
    printf '%s\n' "$log" | tail -40
    # Mechanical check of the server error: another program holds the panel's port.
    if printf '%s' "$log" | grep -q EADDRINUSE; then echo "port-in-use"; exit 5; fi
    exit 1
fi
echo "ok"
