"""After the first account exists: sign in, set language and time zone, create the API key the `tududi`
command uses and the first project, and write the terminal's workspace settings. Used by host/install.sh
(Linux) and by the Windows Linux environment (/opt/panel/bin/create-account.sh).
Input: PANEL_EMAIL, PANEL_PASSWORD, PANEL_LANG, PANEL_TZ, PANEL_PORT, PANEL_CONFIG_DIR (environment)."""
import http.cookiejar, json, os, urllib.request

port = os.environ.get("PANEL_PORT", "9292")
base = f"http://127.0.0.1:{port}"
headers = {"Host": f"localhost:{port}", "Origin": f"http://localhost:{port}", "Content-Type": "application/json"}
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def call(method, path, body=None):
    req = urllib.request.Request(base + path, method=method, headers=headers,
                                 data=json.dumps(body).encode() if body is not None else None)
    with opener.open(req, timeout=30) as r:
        return json.loads(r.read() or b"{}")


email = os.environ["PANEL_EMAIL"]
call("POST", "/api/login", {"email": email, "password": os.environ["PANEL_PASSWORD"], "remember": True})
try:
    call("PATCH", "/api/profile", {"language": os.environ.get("PANEL_LANG", "tr"), "timezone": os.environ.get("PANEL_TZ", "UTC")})
except Exception:
    pass
token = call("POST", "/api/profile/api-keys", {"name": "Claude terminali (tududi komutu)"})["token"]
project = call("POST", "/api/project", {"name": "Genel", "state": "in_progress"})
cfg_dir = os.environ["PANEL_CONFIG_DIR"]
home = os.path.expanduser("~")
os.makedirs(os.path.join(home, "Projeler"), exist_ok=True)


def write(name, data):
    path = os.path.join(cfg_dir, name)
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=1)


write("tududi.json", {"email": email, "api_token": token})
write("claude-terminal.json", {
    "base_url": f"http://localhost:{port}",
    "workspaces": [{
        "name": "Ana",
        "credentials": os.path.join(cfg_dir, "tududi.json"),
        "default_dir": os.path.join(home, "Projeler"),
        "project_root": os.path.join(home, "Projeler"),
        "project_dirs": {},
        "shared_session": "ana",
        "prompt_note": "Her projenin kendi klasörü vardır (~/Projeler/<proje adı>); 'tududi projects' çıktısında görünür. Bir projenin dosyalarını yalnız o projenin klasöründe oluştur ve düzenle.",
    }],
})
print("Hesap, terminal anahtarı ve 'Genel' projesi hazır / account, terminal key and project ready:", project.get("uid"))
