# Shared paths for the scripts in /opt/panel/bin.
U=panel
H=/home/panel
CONF=$H/.config/mrekinci-panel
DATA=$H/.local/share/mrekinci-panel
HEALTH=http://127.0.0.1:9292/api/health
as_panel() { /usr/sbin/runuser -u "$U" -- env HOME="$H" "$@"; }
wait_health() {  # seconds
    for _ in $(seq 1 "$1"); do curl -fsS "$HEALTH" >/dev/null 2>&1 && return 0; sleep 1; done
    return 1
}
