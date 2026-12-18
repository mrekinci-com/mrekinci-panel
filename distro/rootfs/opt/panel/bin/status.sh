#!/bin/bash
# One line per fact, read by Panel.exe (key=value).
. /opt/panel/bin/common.sh
echo "version=$(cat /opt/panel/VERSION 2>/dev/null)"
[ "$(ps -p 1 -o comm= 2>/dev/null)" = systemd ] && echo systemd=yes || echo systemd=no
curl -fsS "$HEALTH" >/dev/null 2>&1 && echo health=ok || echo health=down
[ -s $CONF/panel.env ] && echo prepared=yes || echo prepared=no
[ -s $CONF/tududi.json ] && echo account=yes || echo account=no
[ -x $H/.local/bin/claude ] && echo claude=yes || echo claude=no
[ -x $H/.npm-global/bin/codex ] && echo codex=yes || echo codex=no
exit 0
