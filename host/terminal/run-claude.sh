#!/bin/bash
# Runs inside the tmux session for one Claude chat and keeps that chat alive:
# the conversation has a fixed id stored in sessions/<key>.id, so after an exit,
# a crash or a server reboot the same conversation is resumed where it stopped.
# $1 = session key (validated by launch.sh); prompt comes from CLAUDE_TERMINAL_PROMPT.
set -u
key="$1"
state="${PANEL_DATA_DIR:-$HOME/.local/share/mrekinci-panel}/sessions"
mkdir -p "$state"
idfile="$state/$key.id"
if [[ ! -s "$idfile" ]]; then
  cat /proc/sys/kernel/random/uuid > "$idfile"
fi
id="$(cat "$idfile")"
while true; do
  if ! command -v claude >/dev/null 2>&1; then
    # Clear guidance instead of a 'command not found' loop; starts by itself once installed.
    echo
    echo "Claude Code bu bilgisayarda kurulu değil / Claude Code is not installed."
    echo "Ubuntu penceresinde (Windows: Başlat > Ubuntu) şunu çalıştırın / Run in an Ubuntu window:"
    echo "  curl -fsSL https://claude.ai/install.sh | bash"
    echo "Kurulunca Claude burada kendiliğinden açılır / Claude starts here by itself once installed."
    while ! command -v claude >/dev/null 2>&1; do sleep 5; hash -r; done
  fi
  if compgen -G "${CLAUDE_CONFIG_DIR:-$HOME/.claude}/projects/*/$id.jsonl" > /dev/null; then
    claude --resume "$id" --append-system-prompt "$CLAUDE_TERMINAL_PROMPT"
  else
    claude --session-id "$id" --append-system-prompt "$CLAUDE_TERMINAL_PROMPT"
  fi
  echo
  echo "Claude kapandı; aynı sohbet 3 saniye içinde yeniden açılıyor (tamamen kapatmak için Ctrl+C)."
  sleep 3 || exit 0
done
