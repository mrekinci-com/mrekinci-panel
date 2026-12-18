#!/usr/bin/env python3
"""tududi — let a project-bound Claude session read and update its own Tududi project.

The project comes from $TUDUDI_PROJECT_UID (set by the terminal launcher) or
--project. Workspaces (Tududi accounts) are listed in
$PANEL_CONFIG_DIR/claude-terminal.json (default ~/.config/mrekinci-panel); the first workspace whose API token can
see the project is used. Nothing is ever deleted.

  tududi show
  tududi task add "Ad" [--status in_progress] [--note "..."] [--due 2026-10-20] [--priority high]
  tududi task set "Ad" [--status done] [--note "..."] [--append "..."]
  tududi note add "Başlık" "İçerik"          (içerik '-' ise stdin)
  tududi note set "Başlık" "İçerik"
  tududi projects                             (all projects in this workspace, with uids)
  tududi resolve <uid>                        (launcher: prints dir, session name, mode, workspace)

A workspace with "shared_session" in the config gives all of its projects one
Claude session; then pass --project <uid> to the project commands.
"""
import argparse
import json
import os
import sys
import urllib.error
import urllib.request

CONFIG = os.path.join(os.path.expanduser(os.environ.get("PANEL_CONFIG_DIR", "~/.config/mrekinci-panel")), "claude-terminal.json")
STATUSES = ["not_started", "in_progress", "done", "archived", "waiting"]
STATUS_TR = {"not_started": "başlamadı", "in_progress": "devam ediyor", "done": "yapıldı",
             "archived": "arşiv", "waiting": "bekliyor"}


def load_config():
    with open(CONFIG) as fh:
        return json.load(fh)


def call(base, token, method, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(base.rstrip("/") + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=20) as resp:
            return resp.status, json.loads(resp.read().decode() or "null")
    except urllib.error.HTTPError as exc:
        raw = exc.read().decode()
        try:
            return exc.code, json.loads(raw)
        except ValueError:
            return exc.code, raw


TR_ASCII = str.maketrans("çğıöşüÇĞİÖŞÜ", "cgiosuCGIOSU")


def project_folder_name(name):
    """Folder name from the project name: lowercase ASCII, words joined by '-'."""
    text = str(name or "").translate(TR_ASCII).lower()
    out, dash = [], False
    for ch in text:
        if ch.isascii() and ch.isalnum():
            out.append(ch); dash = False
        elif not dash and out:
            out.append("-"); dash = True
    return "".join(out).strip("-")[:60] or "proje"


def save_config(cfg):
    tmp = CONFIG + ".tmp"
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as fh:
        json.dump(cfg, fh, ensure_ascii=False, indent=2)
    os.replace(tmp, CONFIG)


def project_dir(cfg, ws, project):
    """Folder of a project. With "project_root", each project gets its own folder
    <root>/<name> on first use; the mapping is stored so a later rename keeps it."""
    dirs = ws.setdefault("project_dirs", {})
    uid = project.get("uid")
    if uid in dirs:
        return dirs[uid]
    root = ws.get("project_root")
    if not root:
        return ws["default_dir"]
    used = set(dirs.values())
    base = os.path.join(root, project_folder_name(project.get("name")))
    path = base if base not in used and not os.path.exists(base) else base + "-" + str(uid)[:6]
    os.makedirs(path, exist_ok=True)
    dirs[uid] = path
    save_config(cfg)
    return path


def items(body, key):
    if isinstance(body, list):
        return body
    if isinstance(body, dict) and isinstance(body.get(key), list):
        return body[key]
    return []


def token_of(ws):
    with open(os.path.expanduser(ws["credentials"])) as fh:
        return json.load(fh)["api_token"]


def find_project(cfg, uid):
    for ws in cfg["workspaces"]:
        token = token_of(ws)
        status, body = call(cfg["base_url"], token, "GET", "/api/projects")
        for p in items(body, "projects"):
            if p.get("uid") == uid:
                return ws, token, p
    return None, None, None


def status_name(value):
    if isinstance(value, int) and 0 <= value < len(STATUSES):
        return STATUSES[value]
    return str(value or "not_started")


def project_tasks(cfg, token, project):
    _, body = call(cfg["base_url"], token, "GET", "/api/tasks?type=all&client_side_filtering=true")
    return [t for t in items(body, "tasks") if t.get("project_id") == project["id"]]


def project_notes(cfg, token, project):
    _, body = call(cfg["base_url"], token, "GET", "/api/notes")
    out = []
    for n in items(body, "notes"):
        pid = n.get("project_id") or (n.get("Project") or {}).get("id") or (n.get("project") or {}).get("id")
        if pid == project["id"]:
            out.append(n)
    return out


def norm(text):
    return " ".join(str(text or "").split()).casefold()


def main():
    ap = argparse.ArgumentParser(prog="tududi")
    ap.add_argument("--project", default=os.environ.get("TUDUDI_PROJECT_UID"))
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("show")
    sub.add_parser("projects")
    r = sub.add_parser("resolve"); r.add_argument("uid")
    t = sub.add_parser("task"); ts = t.add_subparsers(dest="action", required=True)
    for name in ("add", "set"):
        p = ts.add_parser(name); p.add_argument("name")
        p.add_argument("--status", choices=STATUSES); p.add_argument("--note")
        p.add_argument("--due"); p.add_argument("--priority", choices=["low", "medium", "high"])
        if name == "set":
            p.add_argument("--append")
    n = sub.add_parser("note"); ns = n.add_subparsers(dest="action", required=True)
    for name in ("add", "set"):
        p = ns.add_parser(name); p.add_argument("title"); p.add_argument("content")
    a = ap.parse_args()
    cfg = load_config()

    if a.cmd == "resolve":
        ws, _, project = find_project(cfg, a.uid)
        if not project:
            sys.exit(1)
        folder = project_dir(cfg, ws, project)
        shared = ws.get("shared_session")
        print(ws["default_dir"] if shared else folder)
        print(f"claude-{shared}" if shared else f"claude-{a.uid}")
        print("shared" if shared else "project")
        print(ws["name"])
        # Optional per-workspace context for Claude (one line, from local config).
        print(" ".join(str(ws.get("prompt_note", "")).split()))
        # Optional separate Claude login/config folder for this workspace (2026-12-17:
        # e.g. a project on a second Claude account); empty = the default ~/.claude.
        conf = ws.get("claude_config_dir") or ""
        print(os.path.expanduser(conf) if conf else "")
        return

    if a.cmd == "projects":
        ws_name = os.environ.get("TUDUDI_WORKSPACE")
        for ws in cfg["workspaces"]:
            if ws_name and ws["name"] != ws_name:
                continue
            _, body = call(cfg["base_url"], token_of(ws), "GET", "/api/projects")
            print(f"[{ws['name']}]")
            for p in items(body, "projects"):
                where = f"  klasör: {project_dir(cfg, ws, p)}" if ws.get("project_root") else ""
                print(f"- {p.get('name')}  (--project {p.get('uid')}){where}")
        return

    if not a.project:
        sys.exit("Proje bilinmiyor: --project <uid> ver ('tududi projects' listeler).")
    ws, token, project = find_project(cfg, a.project)
    if not project:
        sys.exit("Proje bu çalışma alanlarında bulunamadı.")
    base = cfg["base_url"]

    if a.cmd == "show":
        print(f"Proje: {project['name']} ({project.get('state')})")
        for task in project_tasks(cfg, token, project):
            print(f"- [{STATUS_TR.get(status_name(task.get('status')))}] {task['name']}")
        notes = project_notes(cfg, token, project)
        if notes:
            print("Notlar: " + "; ".join(x.get("title") or "" for x in notes))
        return

    if a.cmd == "task":
        current = {norm(x["name"]): x for x in project_tasks(cfg, token, project)}
        existing = current.get(norm(a.name))
        payload = {"name": a.name, "project_id": project["id"]}
        for key in ("status", "note", "priority"):
            if getattr(a, key, None):
                payload[key] = getattr(a, key)
        if a.due:
            payload["due_date"] = a.due
        if a.action == "set" and a.append and existing:
            payload["note"] = ((existing.get("note") or "") + "\n" + a.append).strip()
        if existing is None:
            if a.action == "set":
                sys.exit("Görev bulunamadı; eklemek için 'tududi task add' kullan.")
            payload.setdefault("status", "not_started")
            status, body = call(base, token, "POST", "/api/task", payload)
        else:
            status, body = call(base, token, "PATCH", f"/api/task/{existing['uid']}", payload)
        print("tamam" if status in (200, 201) else f"hata {status}: {body}")
        return

    if a.cmd == "note":
        content = sys.stdin.read() if a.content == "-" else a.content
        existing = {norm(x.get("title")): x for x in project_notes(cfg, token, project)}.get(norm(a.title))
        payload = {"title": a.title, "content": content, "project_uid": project["uid"]}
        if existing is None:
            if a.action == "set":
                sys.exit("Not bulunamadı; eklemek için 'tududi note add' kullan.")
            status, body = call(base, token, "POST", "/api/note", payload)
        else:
            status, body = call(base, token, "PATCH", f"/api/note/{existing['uid']}", payload)
        print("tamam" if status in (200, 201) else f"hata {status}: {body}")


if __name__ == "__main__":
    main()
