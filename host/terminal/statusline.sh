#!/bin/bash
# Status line under the Claude chat: active account, plan and usage limits.
# Claude Code pipes a JSON description of the session on stdin; the last one is
# kept (no secrets in it) so the fields can be checked.
input=$(cat)
printf '%s' "$input" > "${CLAUDE_CONFIG_DIR:-$HOME/.claude}/statusline-last.json" 2>/dev/null
python3 - "$input" <<'EOF'
import json, sys, datetime, os
from zoneinfo import ZoneInfo
TR = ZoneInfo("Europe/Istanbul")
try:
    data = json.loads(sys.argv[1] or "{}")
except ValueError:
    data = {}
try:
    # a terminal with its own login (CLAUDE_CONFIG_DIR, e.g. a second account) keeps its account there
    conf = os.environ.get("CLAUDE_CONFIG_DIR")
    account = json.load(open(os.path.join(conf, ".claude.json") if conf else os.path.expanduser("~/.claude.json"))).get("oauthAccount") or {}
except (OSError, ValueError):
    account = {}
email = account.get("emailAddress", "?")
plan = {"claude_pro": "Pro", "claude_max": "Max"}.get(account.get("organizationType"), account.get("organizationType") or "")
try:
    active = open(os.path.join(conf, "account-label") if conf else os.path.join(os.path.expanduser(os.environ.get("PANEL_CONFIG_DIR", "~/.config/mrekinci-panel")), "claude-accounts", "active")).read().strip()
except OSError:
    active = ""
parts = [f"👤 {active + ': ' if active else ''}{email} ({plan})" if plan else f"👤 {email}"]

def when(value):
    try:
        if isinstance(value, (int, float)):
            moment = datetime.datetime.fromtimestamp(value if value < 1e11 else value / 1000, TR)
        else:
            moment = datetime.datetime.fromisoformat(str(value).replace("Z", "+00:00")).astimezone(TR)
        return moment.strftime("%H:%M") if moment.date() == datetime.datetime.now(TR).date() else moment.strftime("%d.%m %H:%M")
    except (ValueError, OSError, OverflowError):
        return None

limits = data.get("rate_limits") or {}
for key, label in (("five_hour", "5 saat"), ("seven_day", "Hafta")):
    item = limits.get(key) or {}
    used = item.get("used_percentage", item.get("utilization"))
    if used is None:
        continue
    reset = when(item.get("resets_at"))
    parts.append(f"{label}: %{round(float(used))}" + (f" (sıfırlanma {reset})" if reset else ""))
if len(parts) == 1:
    parts.append("limit bilgisi için /usage")
print(" · ".join(parts))
EOF
