#!/bin/bash
# Started by ttyd for each browser connection: attach to (or create) the Claude
# session for one Tududi project. The only argument comes from the URL
# (ttyd --url-arg, forwarded by the Tududi proxy): $1 = project uid.
# A workspace with "shared_session" gives all its projects one session.
set -u
# Install layout (host/install.sh): config in PANEL_CONFIG_DIR, runtime data (socket, sessions,
# uploads) in PANEL_DATA_DIR, these scripts next to this file.
PANEL_CONFIG_DIR="${PANEL_CONFIG_DIR:-$HOME/.config/mrekinci-panel}"
PANEL_DATA_DIR="${PANEL_DATA_DIR:-$HOME/.local/share/mrekinci-panel}"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export PANEL_CONFIG_DIR PANEL_DATA_DIR
nvm_bin="$(ls -d "$HOME"/.nvm/versions/node/*/bin 2>/dev/null | sort -V | tail -1)"
export PATH="${nvm_bin:+$nvm_bin:}$HOME/.local/bin:$HOME/.npm-global/bin:/usr/local/bin:/usr/bin:/bin"
uid="${1:-}"

# Mechanical input validation only (security sanitisation).
if [[ ! "$uid" =~ ^[a-z0-9]{8,40}$ ]]; then
  echo "Geçersiz proje bağlantısı."; sleep 10; exit 1
fi

mapfile -t info < <(python3 "$here/tududi_cli.py" resolve "$uid" 2>/dev/null)
dir="${info[0]:-}"; session="${info[1]:-}"; mode="${info[2]:-}"; workspace="${info[3]:-}"; note="${info[4]:-}"; confdir="${info[5]:-}"
if [[ -z "$dir" || ! -d "$dir" || ! "$session" =~ ^claude-[a-z0-9-]+$ ]]; then
  echo "Bu proje hiçbir çalışma alanında bulunamadı ya da klasörü yok."; sleep 10; exit 1
fi

common="Kullanıcı Tududi ekranında seninle yan yana çalışıyor. Önemli karar, bulgu ve özetleri Tududi'ye yaz: işe başlarken 'tududi task add \"Ad\" --status in_progress' (var olan görev için 'tududi task set \"Ad\" --status in_progress'), bitince '--status done'; not için 'tududi note add \"Başlık\" \"İçerik\"'. Kullanıcı ekran görüntüsü eklediğinde mesajında $PANEL_DATA_DIR/uploads/ altında bir dosya yolu görürsün; o resmi Read aracıyla açıp bak. Kullanıcıyla sade Türkçe konuş; kullanıcı yazılımcı değil. $note"
if [[ "$mode" == "shared" ]]; then
  prompt="Bu Claude oturumu Tududi'deki '$workspace' çalışma alanının tüm projeleri için ortak sohbettir. Projeleri ve kimliklerini 'tududi projects' ile gör; her 'tududi' komutunda ilgili projeyi '--project <kimlik>' ile belirt (örn. 'tududi --project <kimlik> show'). Kullanıcının hangi projeden bahsettiğini konuşmadan anla; emin değilsen sor. $common"
  env_args=(-e TUDUDI_WORKSPACE="$workspace")
else
  prompt="Bu Claude oturumu Tududi'deki bir projeye bağlı (proje kimliği $uid; adını ve durumunu 'tududi show' ile öğren). İlerlemeyi yalnız bu projeye yaz. $common"
  env_args=(-e TUDUDI_PROJECT_UID="$uid" -e TUDUDI_WORKSPACE="$workspace")
fi

# A workspace may run on its own Claude login (CLAUDE_CONFIG_DIR); mechanical check only.
if [[ -n "$confdir" ]]; then
  if [[ ! "$confdir" =~ ^$HOME/\.claude-[a-z0-9-]+$ || ! -d "$confdir" ]]; then
    echo "Bu çalışma alanının Claude hesabı klasörü bulunamadı."; sleep 10; exit 1
  fi
  env_args+=(-e CLAUDE_CONFIG_DIR="$confdir")
fi

if tmux has-session -t "$session" 2>/dev/null; then
  exec tmux attach-session -t "$session"
fi
exec tmux new-session -s "$session" -c "$dir" "${env_args[@]}" \
  -e PATH="$PATH" -e CLAUDE_TERMINAL_PROMPT="$prompt" \
  -e PANEL_CONFIG_DIR="$PANEL_CONFIG_DIR" -e PANEL_DATA_DIR="$PANEL_DATA_DIR" \
  "$here/run-claude.sh" "$session"
