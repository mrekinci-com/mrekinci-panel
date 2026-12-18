#!/bin/bash
# Stops the panel (app container and terminal server). tmux sessions keep running while
# Linux runs; Claude conversations resume by their fixed ids after a restart anyway.
set -u
. "$(dirname "$0")/common.sh"
if [ -f "$PIDFILE" ]; then kill "$(cat "$PIDFILE")" 2>/dev/null; rm -f "$PIDFILE"; fi
compose stop >/dev/null 2>&1 || true
say "Durduruldu / Stopped."
