#!/bin/bash
# Starts the panel like the live server: the app container plus the Claude terminal
# (ttyd on a private UNIX socket -> terminal/launch.sh -> tmux -> Claude Code).
#   start.sh            keep running (Windows: Baslat.bat keeps WSL alive); Ctrl+C stops the panel
#   start.sh --detach   return once the panel answers (CI, servers)
set -eu
. "$(dirname "$0")/common.sh"
mode="${1:-}"
if ! dk info >/dev/null 2>&1; then
    if [ "$(ps -p 1 -o comm= 2>/dev/null)" = systemd ]; then sudo systemctl start docker; else sudo service docker start; fi
fi
mkdir -p "$PANEL_DATA_DIR"/db "$PANEL_DATA_DIR"/app-uploads "$PANEL_DATA_DIR"/uploads "$PANEL_DATA_DIR"/sessions
install -d -m 700 "$PANEL_DATA_DIR/sock"
if ! { [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; }; then
    rm -f "$SOCK"
    setsid "$TTYD" --interface "$SOCK" --writable --url-arg --max-clients 8 \
        -t fontSize=14 -t disableLeaveAlert=true -t titleFixed=Claude \
        "$PANEL_HOME/host/terminal/launch.sh" >"$PANEL_DATA_DIR/ttyd.log" 2>&1 </dev/null &
    echo $! >"$PIDFILE"
fi
compose up -d >/dev/null
ready=no
for _ in $(seq 1 120); do
    if curl -fsS "http://127.0.0.1:$PANEL_PORT/api/health" >/dev/null 2>&1; then ready=yes; break; fi
    sleep 1
done
if [ "$ready" != yes ]; then
    say "Panel 2 dakikada açılmadı / Panel did not start within 2 minutes:"
    compose logs --tail 40 || true
    exit 1
fi
say "Hazır / Ready: http://localhost:$PANEL_PORT"
[ "$mode" = --detach ] && exit 0
say "Bu pencereyi açık tutun; Ctrl+C paneli durdurur. / Keep this window open; Ctrl+C stops the panel."
trap '"$PANEL_HOME/host/stop.sh"; exit 0' INT TERM
"$PANEL_HOME/host/backup.sh" || true
while sleep 3600; do "$PANEL_HOME/host/backup.sh" || true; done
