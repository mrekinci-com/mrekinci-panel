"""Gives one more panel account the Claude terminal: its own workspace (tmux session, project folders under
~/Projeler/<name>, its own API key for the `tududi` command) and, if asked, its own Claude login
(~/.claude-<name>). Running it again for the same account updates it. Used by /opt/panel/bin/enable-terminal.sh.
Input (environment): PANEL_EMAIL, PANEL_PASSWORD, PANEL_SEPARATE (1 = own Claude login), PANEL_PORT,
PANEL_CONFIG_DIR. Exit 3 = the e-mail / password did not sign in."""
import http.cookiejar, json, os, re, sys, urllib.error, urllib.request

port = os.environ.get("PANEL_PORT", "9292")
base = f"http://127.0.0.1:{port}"
headers = {"Host": f"localhost:{port}", "Origin": f"http://localhost:{port}", "Content-Type": "application/json"}
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def call(method, path, body=None):
    req = urllib.request.Request(base + path, method=method, headers=headers,
                                 data=json.dumps(body).encode() if body is not None else None)
    with opener.open(req, timeout=30) as r:
        return json.loads(r.read() or b"{}")


def write_private(path, data):
    tmp = path + ".tmp"
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=1)
    os.replace(tmp, path)


def items(body, key):
    if isinstance(body, list):
        return body
    return body.get(key, []) if isinstance(body, dict) else []


email = os.environ["PANEL_EMAIL"].strip()
try:
    call("POST", "/api/login", {"email": email, "password": os.environ["PANEL_PASSWORD"]})
except urllib.error.HTTPError as error:
    if error.code in (400, 401, 403, 429):
        print("signin-failed")
        sys.exit(3)
    raise

cfg_dir = os.environ["PANEL_CONFIG_DIR"]
home = os.path.expanduser("~")
cfg_path = os.path.join(cfg_dir, "claude-terminal.json")
with open(cfg_path) as fh:
    cfg = json.load(fh)
workspaces = cfg.setdefault("workspaces", [])


def account_of(ws):
    try:
        with open(os.path.expanduser(ws["credentials"])) as fh:
            return json.load(fh).get("email", "").strip().lower()
    except (OSError, ValueError, KeyError):
        return ""


ws = next((w for w in workspaces if account_of(w) == email.lower()), None)
if ws is None:
    used = {w.get("shared_session") for w in workspaces}
    stem = re.sub(r"[^a-z0-9]+", "-", email.split("@")[0].lower()).strip("-")[:24] or "hesap"
    name, n = stem, 2
    while name in used or name == "ana":
        name, n = f"{stem}-{n}", n + 1
    root = os.path.join(home, "Projeler", name)
    note = next((w.get("prompt_note") for w in workspaces if w.get("prompt_note")), "")
    ws = {
        "name": email,
        "credentials": os.path.join(cfg_dir, f"tududi-{name}.json"),
        "default_dir": root,
        "project_root": root,
        "project_dirs": {},
        "shared_session": name,
        "prompt_note": note,
    }
    workspaces.append(ws)
name = ws["shared_session"]
os.makedirs(ws["default_dir"], exist_ok=True)

if not os.path.exists(os.path.expanduser(ws["credentials"])):
    token = call("POST", "/api/profile/api-keys", {"name": "Claude terminali (tududi komutu)"})["token"]
    write_private(os.path.expanduser(ws["credentials"]), {"email": email, "api_token": token})
if not items(call("GET", "/api/projects"), "projects"):
    call("POST", "/api/project", {"name": "Genel", "state": "in_progress"})

if os.environ.get("PANEL_SEPARATE") == "1":
    login_dir = os.path.join(home, f".claude-{name}")
    os.makedirs(login_dir, mode=0o700, exist_ok=True)
    ws["claude_config_dir"] = login_dir
    settings_path = os.path.join(login_dir, "settings.json")
    try:
        with open(settings_path) as fh:
            settings = json.load(fh)
    except (OSError, ValueError):
        settings = {}
    if "statusLine" not in settings:
        settings["statusLine"] = {"type": "command", "command": "/opt/panel/host/terminal/statusline.sh", "padding": 0}
        with open(settings_path, "w") as fh:
            json.dump(settings, fh, indent=2)
else:
    ws.pop("claude_config_dir", None)

write_private(cfg_path, cfg)
print(f"Terminal hazır / terminal ready: {email} (claude-{name})")
