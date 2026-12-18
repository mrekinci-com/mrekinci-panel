#!/bin/bash
# Installs Claude Code (official installer) or Codex (npm) for the panel user and prints the version,
# so the caller knows it really works. Usage: install-tools.sh claude|codex  (run as the panel user)
set -uo pipefail
export HOME=/home/panel PATH=/opt/panel/node/bin:/home/panel/.local/bin:/home/panel/.npm-global/bin:/usr/local/bin:/usr/bin:/bin
case "${1:-}" in
    claude)
        if [ ! -x "$HOME/.local/bin/claude" ]; then
            tmp="$(mktemp)"
            curl -fsSL https://claude.ai/install.sh -o "$tmp" && bash "$tmp"
            rm -f "$tmp"
        fi
        exec "$HOME/.local/bin/claude" --version ;;
    codex)
        [ -x "$HOME/.npm-global/bin/codex" ] || npm install -g @openai/codex
        exec "$HOME/.npm-global/bin/codex" --version ;;
    *) echo "usage: install-tools.sh claude|codex"; exit 2 ;;
esac
