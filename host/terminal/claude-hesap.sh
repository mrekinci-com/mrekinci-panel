#!/bin/bash
# Switch the Claude Code login between saved accounts without losing chats.
# Chats live on disk (~/.claude/projects, fixed ids in claude-terminal/sessions)
# and are not tied to an account, so after a switch `claude --resume` keeps the
# same conversation. Login copies stay in $PANEL_CONFIG_DIR/claude-accounts (700/600).
#   claude-hesap liste            saved accounts and the active one
#   claude-hesap kaydet <ad>      save the current login under <ad>
#   claude-hesap gec <ad>         save the current login, switch to <ad>
#   claude-hesap yedek            copy all chats to ~/backups/claude-chats
set -euo pipefail
store="${PANEL_CONFIG_DIR:-$HOME/.config/mrekinci-panel}/claude-accounts"
creds="$HOME/.claude/.credentials.json"
cfg="$HOME/.claude.json"
mkdir -p "$store"; chmod 700 "$store"

valid_name() { [[ "${1:-}" =~ ^[a-z0-9-]{1,32}$ ]] || { echo "Ad yalnız küçük harf, rakam ve '-' olabilir." >&2; exit 2; }; }
active_email() { python3 -c "import json;print(json.load(open('$cfg')).get('oauthAccount',{}).get('emailAddress','?'))"; }

save() {
  valid_name "$1"; umask 077
  cp "$creds" "$store/$1.credentials.json"
  python3 - "$cfg" "$store/$1.account.json" <<'EOF'
import json,sys
json.dump(json.load(open(sys.argv[1])).get('oauthAccount'), open(sys.argv[2],'w'))
EOF
  echo "$1" > "$store/active"
  echo "Kaydedildi: $1 ($(active_email))"
}

case "${1:-}" in
  liste)
    for f in "$store"/*.account.json; do
      [[ -e "$f" ]] || { echo "Kayıtlı hesap yok. Önce: claude-hesap kaydet <ad>"; exit 0; }
      name=$(basename "$f" .account.json)
      mail=$(python3 -c "import json;print((json.load(open('$f')) or {}).get('emailAddress','?'))")
      mark=""; [[ "$(cat "$store/active" 2>/dev/null)" == "$name" ]] && mark="  ← aktif"
      echo "$name: $mail$mark"
    done ;;
  kaydet) save "${2:-}" ;;
  gec)
    valid_name "${2:-}"
    # 2026-12-17: 'by' runs on its own in a separate terminal (~/.claude-by); its refresh
    # token rotates there, so the saved copy is stale and must not be loaded here as well.
    # Blocked only while that folder is signed in to the same account (2026-12-25: a folder named
    # after the account may since have been signed in to another one).
    if [[ -e "$HOME/.claude-$2/.credentials.json" && -s "$store/$2.account.json" ]] && python3 - "$HOME/.claude-$2/.claude.json" "$store/$2.account.json" <<'PY'
import json, sys
def mail(path, nested):
    try:
        d = json.load(open(path))
    except (OSError, ValueError):
        return None
    d = d.get('oauthAccount') or {} if nested else d.get('oauthAccount', d)
    return (d.get('emailAddress') or '').lower() or None
there, saved = mail(sys.argv[1], True), mail(sys.argv[2], False)
sys.exit(0 if there is None or there == saved else 1)
PY
    then
      echo "'$2' hesabı ayrı bir terminalde çalışıyor ($HOME/.claude-$2); ana terminale geçirilemez." >&2; exit 2
    fi
    [[ -s "$store/$2.credentials.json" ]] || { echo "'$2' kayıtlı değil. O hesapla /login yapıp 'claude-hesap kaydet $2' çalıştırın." >&2; exit 2; }
    current=$(cat "$store/active" 2>/dev/null || true)
    [[ -n "$current" ]] && save "$current" >/dev/null   # keep the newest refresh token
    cp "$creds" "$HOME/.claude/backups/credentials.before-switch-$(date -u +%Y%m%dT%H%M%SZ).json"
    umask 077; cp "$store/$2.credentials.json" "$creds"
    python3 - "$cfg" "$store/$2.account.json" <<'EOF'
import json,sys,os
d=json.load(open(sys.argv[1])); d['oauthAccount']=json.load(open(sys.argv[2]))
tmp=sys.argv[1]+'.tmp'; json.dump(d,open(tmp,'w'),indent=2); os.replace(tmp,sys.argv[1])
EOF
    echo "$2" > "$store/active"
    echo "Geçildi: $2 ($(active_email)). Açık Claude sohbetinde /exit yazın; aynı sohbet 3 sn içinde yeni hesapla açılır." ;;
  yedek)
    dest="$HOME/backups/claude-chats/$(date -u +%Y%m%dT%H%M%SZ)"; mkdir -p "$dest"
    cp -a "$HOME/.claude/projects" "$dest/projects"
    for extra in "$HOME"/.claude-*/projects; do
      [[ -d "$extra" ]] && cp -a "$extra" "$dest/projects-$(basename "$(dirname "$extra")")"
    done
    cp -a "${PANEL_DATA_DIR:-$HOME/.local/share/mrekinci-panel}/sessions" "$dest/sessions" 2>/dev/null || true
    echo "Sohbet yedeği: $dest" ;;
  *) sed -n '2,10p' "$0"; exit 2 ;;
esac
