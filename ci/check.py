"""Checks a fresh install like a user would: login, terminal config, terminal page through the app's
proxy, a real terminal connection (ttyd → launch.sh → tududi resolve → tmux session), the `tududi`
command. Standard library only."""
import base64, hashlib, http.cookiejar, json, os, socket, subprocess, sys, time, urllib.request

port = os.environ.get("PANEL_PORT", "9292")
SESSION = os.environ.get("PANEL_SESSION", "claude-ana")  # tmux session of the account's workspace
base = f"http://127.0.0.1:{port}"
H = {"Host": f"localhost:{port}", "Origin": f"http://localhost:{port}"}
jar = http.cookiejar.CookieJar()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))


def call(method, path, body=None):
    req = urllib.request.Request(base + path, method=method, headers={**H, "Content-Type": "application/json"},
                                 data=json.dumps(body).encode() if body is not None else None)
    with op.open(req, timeout=30) as r:
        return r.status, r.read()


def ok(cond, msg):
    print(("OK   " if cond else "FAIL ") + msg)
    if not cond:
        sys.exit(1)


status, _ = call("GET", "/api/health"); ok(status == 200, "health")
status, _ = call("POST", "/api/login", {"email": os.environ["PANEL_EMAIL"], "password": os.environ["PANEL_PASSWORD"]})
ok(status == 200, "login")
status, body = call("GET", "/api/claude-terminal/config"); cfg = json.loads(body)
ok(cfg.get("enabled") is True and cfg.get("default_project", {}).get("uid"), "terminal enabled with a default project")
uid = cfg["default_project"]["uid"]
status, body = call("GET", f"/claude-terminal/?arg={uid}")
ok(status == 200 and b"<html" in body.lower(), "terminal page through the proxy")

# Minimal WebSocket client: ttyd starts launch.sh when a client sends its first JSON message.
cookie = "; ".join(f"{c.name}={c.value}" for c in jar)
key = base64.b64encode(os.urandom(16)).decode()
s = socket.create_connection(("127.0.0.1", int(port)), timeout=15)
s.sendall((f"GET /claude-terminal/ws?arg={uid} HTTP/1.1\r\nHost: localhost:{port}\r\nUpgrade: websocket\r\n"
           f"Connection: Upgrade\r\nSec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n"
           f"Sec-WebSocket-Protocol: tty\r\nOrigin: http://localhost:{port}\r\nCookie: {cookie}\r\n\r\n").encode())
head = s.recv(4096).decode(errors="replace")
accept = base64.b64encode(hashlib.sha1((key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").encode()).digest()).decode()
ok(" 101 " in head.split("\r\n")[0] and accept in head, "terminal WebSocket upgrade")


def frame(payload: bytes, opcode=1):
    mask = os.urandom(4)
    data = bytes(b ^ mask[i % 4] for i, b in enumerate(payload))
    n = len(payload)
    hdr = bytes([0x80 | opcode]) + (bytes([0x80 | n]) if n < 126 else bytes([0x80 | 126]) + n.to_bytes(2, "big"))
    return hdr + mask + data


s.sendall(frame(json.dumps({"AuthToken": "", "columns": 100, "rows": 30}).encode()))
deadline = time.time() + 30
session = False
while time.time() < deadline:
    if subprocess.run(["tmux", "has-session", "-t", SESSION], capture_output=True).returncode == 0:
        session = True
        break
    time.sleep(1)
ok(session, f"terminal connection started the tmux session {SESSION} (launch.sh + tududi resolve)")
s.close()

env = {**os.environ, "PATH": os.path.expanduser("~/.local/bin") + ":" + os.environ["PATH"]}
out = subprocess.run(["tududi", "projects"], capture_output=True, text=True, env=env).stdout
ok("Genel" in out, "`tududi projects` lists the first project")
print("All checks passed.")
