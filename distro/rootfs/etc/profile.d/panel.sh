# Panel paths for interactive shells (same values as the services).
export PANEL_CONFIG_DIR="$HOME/.config/mrekinci-panel" PANEL_DATA_DIR="$HOME/.local/share/mrekinci-panel"
export LANG="${LANG:-C.UTF-8}"
case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) PATH="$HOME/.local/bin:$HOME/.npm-global/bin:$PATH" ;; esac
