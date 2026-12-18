# Shared settings for install.sh / start.sh / stop.sh / backup.sh.
PANEL_HOME="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PANEL_CONFIG_DIR="${PANEL_CONFIG_DIR:-$HOME/.config/mrekinci-panel}"
PANEL_DATA_DIR="${PANEL_DATA_DIR:-$HOME/.local/share/mrekinci-panel}"
PANEL_PORT="${PANEL_PORT:-9292}"
PANEL_UID="$(id -u)"; PANEL_GID="$(id -g)"
export PANEL_HOME PANEL_CONFIG_DIR PANEL_DATA_DIR PANEL_PORT PANEL_UID PANEL_GID
TTYD="$HOME/.local/bin/ttyd"
SOCK="$PANEL_DATA_DIR/sock/ttyd.sock"
PIDFILE="$PANEL_DATA_DIR/ttyd.pid"
# docker without sudo once the user is in the docker group; sudo before that.
dk() { if docker info >/dev/null 2>&1; then docker "$@"; else sudo docker "$@"; fi; }
compose() { dk compose -f "$PANEL_HOME/host/compose.yml" -p mrekinci-panel "$@"; }
say() { printf '%s\n' "$*"; }
