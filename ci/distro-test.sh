#!/bin/bash
# CI: boots the Windows Linux environment (the image from distro/Dockerfile) with real systemd and does
# what Panel.exe and a user do: setup, account, Claude Code, Codex, user-level checks, restart, update.
# Usage: ci/distro-test.sh <image> <panel-rootfs.tar.gz>
set -euo pipefail
img="$1"; rootfs="$2"
here="$(cd "$(dirname "$0")" && pwd)"
c=paneltest
pass="$(head -c 18 /dev/urandom | base64 | tr -d '/+=')"
step() { printf '\n== %s\n' "$*"; }
fail() { echo "FAIL $*"; docker exec $c journalctl -u panel-app -u panel-terminal -n 80 --no-pager || true; exit 1; }
ex() { docker exec "$@"; }

step "boot with systemd"
docker rm -f $c >/dev/null 2>&1 || true
docker run -d --name $c --hostname panel --privileged --tmpfs /run --tmpfs /run/lock "$img" /sbin/init >/dev/null
for _ in $(seq 1 60); do ex $c /opt/panel/bin/status.sh 2>/dev/null | grep -q '^systemd=yes' && break; sleep 1; done
ex $c /opt/panel/bin/status.sh

step "setup.sh (what Panel.exe runs after the import)"
ex $c /opt/panel/bin/setup.sh || fail setup
ex $c systemctl is-enabled panel-app.service panel-terminal.service panel-backup.timer

step "account through standard input"
printf 'not-an-email\n%s\n' "$pass" | docker exec -i $c /opt/panel/bin/create-account.sh tr && fail "bad e-mail accepted" || [ $? -eq 2 ]
printf 'ci@example.com\nshort\n' | docker exec -i $c /opt/panel/bin/create-account.sh tr && fail "short password accepted" || [ $? -eq 2 ]
printf 'ci@example.com\n%s\n' "$pass" | docker exec -i $c /opt/panel/bin/create-account.sh tr || fail account
if ex $c grep -rq "$pass" /home/panel/.config /opt/panel/etc 2>/dev/null; then fail "password written to a file"; fi

step "Claude Code and Codex"
ex -u panel $c /opt/panel/bin/install-tools.sh claude || fail claude
ex -u panel $c /opt/panel/bin/install-tools.sh codex || fail codex
status="$(ex $c /opt/panel/bin/status.sh)"; echo "$status"
for k in health=ok prepared=yes account=yes claude=yes codex=yes; do grep -qx "$k" <<<"$status" || fail "status $k"; done

step "user-level checks"
# /var/tmp survives the restart test (/tmp is cleared).
docker cp "$here/check.py" $c:/var/tmp/check.py
ex -u panel -e HOME=/home/panel -e PANEL_EMAIL=ci@example.com -e PANEL_PASSWORD="$pass" $c python3 /var/tmp/check.py || fail check

step "terminal for a second account (own Claude login)"
pass2="$(head -c 18 /dev/urandom | base64 | tr -d '/+=')"
docker exec -e P2="$pass2" $c sh -c 'set -a; . /opt/panel/etc/app.env; set +a; cd /opt/panel/app/backend && runuser -u panel -- node scripts/user-create.js second@example.com "$P2"' >/dev/null || fail "second user"
printf 'second@example.com\nwrong-password-1\n' | docker exec -i $c /opt/panel/bin/enable-terminal.sh shared && fail "wrong password accepted" || [ $? -eq 3 ]
printf 'second@example.com\n%s\n' "$pass2" | docker exec -i $c /opt/panel/bin/enable-terminal.sh separate || fail "enable terminal"
ex $c test -d /home/panel/.claude-second || fail "own Claude login folder"
ex $c grep -q 'ALLOWED_EMAILS=ci@example.com,second@example.com$' /home/panel/.config/mrekinci-panel/panel.env || fail "allow list"
ex -u panel -e HOME=/home/panel -e PANEL_EMAIL=second@example.com -e PANEL_PASSWORD="$pass2" -e PANEL_SESSION=claude-second $c python3 /var/tmp/check.py || fail "second account check"
ex -u panel -e HOME=/home/panel -e PANEL_EMAIL=ci@example.com -e PANEL_PASSWORD="$pass" $c python3 /var/tmp/check.py || fail "first account still works"

step "restart (services come back by themselves)"
docker restart $c >/dev/null
for _ in $(seq 1 90); do ex $c curl -fsS http://127.0.0.1:9292/api/health >/dev/null 2>&1 && break; sleep 1; done
ex $c curl -fsS http://127.0.0.1:9292/api/health >/dev/null || fail "not back after restart"
ex -u panel -e HOME=/home/panel -e PANEL_EMAIL=ci@example.com -e PANEL_PASSWORD="$pass" $c python3 /var/tmp/check.py || fail "check after restart"

step "update from an older version (Panel.exe's bootstrap)"
ex $c sh -c 'echo 0.0.1 > /opt/panel/VERSION'
docker cp "$rootfs" $c:/tmp/panel-rootfs.tar.gz
printf '%s\n' 't=$(mktemp -d)' 'tar -xzf "$1" -C "$t" --wildcards "*opt/panel/bin/upgrade.sh" || exit 2' \
    'bash "$t/opt/panel/bin/upgrade.sh" "$1"; rc=$?' 'rm -rf "$t"' 'exit $rc' \
    | docker exec -i $c /bin/bash -s -- /tmp/panel-rootfs.tar.gz || fail update
status="$(ex $c /opt/panel/bin/status.sh)"; echo "$status"
grep -qx "version=$(cat "$here/../VERSION")" <<<"$status" || fail "version after update"
for k in health=ok account=yes claude=yes; do grep -qx "$k" <<<"$status" || fail "status $k after update"; done
ex -u panel $c tmux has-session -t claude-ana || fail "terminal session lost in update"
ex -u panel -e HOME=/home/panel -e PANEL_EMAIL=ci@example.com -e PANEL_PASSWORD="$pass" $c python3 /var/tmp/check.py || fail "check after update"

docker rm -f $c >/dev/null
echo; echo "Linux environment: all checks passed."
