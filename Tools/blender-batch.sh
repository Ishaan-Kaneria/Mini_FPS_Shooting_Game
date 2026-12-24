#!/usr/bin/env bash
# The ONE way any agent (Claude or Codex) runs Blender on this laptop (Ishaan 2026-12-24, DECISIONS "Blender on the laptop").
# Background Blender on two CPU threads, through one shared queue, only inside a laptop window he has confirmed:
#   - window:   Build/Perf/blender-window holds an end time (epoch seconds) written only when he says the laptop is
#               available (Tools/blender-window.sh open MINUTES / close). No window, or a past one: refused.
#   - queue:    one flock (/tmp/kesar-blender.lock) shared by every caller; a second job waits (BLENDER_WAIT_S, 3600 s)
#               and then gives up. Never two Blender processes; never alongside a Unity process (benchmarks or batch).
#   - power:    refused on battery; paused (SIGSTOP) while the charger is out, resumed when it is back.
#   - heat:     Tools/heat.sh thresholds (pause at 95 C package / 75 C board, resume below 80 / 68); refused at the start
#               above BLENDER_START_BELOW (85 C); stopped safely if the sensors stop answering.
#   - threads:  BLENDER_CPUS (default 8-9: two threads), nice 15, and --threads 2 for rendering.
#   - record:   start, end, duration, peak temperatures and the result go to Build/Perf/blender-jobs.log; the 10 s heat
#               trace goes to Build/Perf/heat.log.
# Usage: Tools/blender-batch.sh <blender args...>        (e.g. -b file.blend --python script.py)
# Direct /snap/blender calls bypass all of this and are not allowed.
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
. Tools/heat.sh
BLENDER_BIN="${BLENDER_BIN:-/snap/blender/current/blender}"
WINDOW_FILE="$ROOT/Build/Perf/blender-window"
JOB_LOG="$ROOT/Build/Perf/blender-jobs.log"
LOCK=/tmp/kesar-blender.lock
START_BELOW="${BLENDER_START_BELOW:-85}"
mkdir -p "$ROOT/Build/Perf"
say() { echo "blender-batch: $*"; echo "$(date '+%F %T') $$ $*" >> "$JOB_LOG"; }
on_mains() { [ "$(cat /sys/class/power_supply/ADP1/online 2>/dev/null)" = 1 ]; }
sensors_ok() { [ -n "$(heat_pkg)" ] && [ "$(heat_sen)" -gt 0 ]; }
window_open() { local end; end="$(cat "$WINDOW_FILE" 2>/dev/null)"; [ -n "$end" ] && [ "$(date +%s)" -lt "$end" ]; }

window_open || { say "REFUSED: no laptop window open (Ishaan has not confirmed the laptop is available)"; exit 3; }
on_mains || { say "REFUSED: on battery"; exit 3; }
command -v sensors >/dev/null && sensors_ok || { say "REFUSED: no thermal readings"; exit 3; }

exec 9>"$LOCK"
flock -w "${BLENDER_WAIT_S:-3600}" 9 || { say "REFUSED: another Blender job held the queue too long"; exit 4; }
pgrep -x blender >/dev/null && { say "REFUSED: a Blender process is already running outside the queue"; exit 4; }
pgrep -f -i 'Unity(Editor)?( |$)|/Editor/Unity|Kesar\.x86_64|FPSKit\.x86_64' >/dev/null && { say "REFUSED: Unity or the game is running"; exit 4; }
window_open || { say "REFUSED: the laptop window closed while queued"; exit 3; }
p="$(heat_pkg)"; [ -n "$p" ] && [ "$p" -ge "$START_BELOW" ] && { say "REFUSED: package $p C (start below $START_BELOW)"; exit 3; }

tree() { local item; for item in "$@"; do echo "$item"; tree $(pgrep -P "$item" || true); done; }
T0=$(date +%s); PEAK_P=0; PEAK_S=0
say "START $* ($(heat_now))"
heat_log_start "blender $*"
power_balanced
taskset -c "${BLENDER_CPUS:-8-9}" nice -n 15 "$BLENDER_BIN" --threads 2 "$@" &
BLENDER_JOB=$!
(
  paused=""; while kill -0 "$BLENDER_JOB" 2>/dev/null; do
    if ! sensors_ok; then say "STOPPED: thermal readings unavailable"; kill -TERM $(tree "$BLENDER_JOB") 2>/dev/null; kill -CONT $(tree "$BLENDER_JOB") 2>/dev/null; exit 0; fi
    why=""; heat_hot && why="heat ($(heat_now))"; on_mains || why="${why:+$why, }charger out"
    if [ -z "$paused" ] && [ -n "$why" ]; then kill -STOP $(tree "$BLENDER_JOB") 2>/dev/null; paused=1; say "paused: $why"; fi
    if [ -n "$paused" ] && heat_cool && on_mains; then kill -CONT $(tree "$BLENDER_JOB") 2>/dev/null; paused=""; say "resumed ($(heat_now))"; fi
    p="$(heat_pkg)"; s="$(heat_sen)"; echo "$p $s" > "/tmp/kesar-blender-peak.$BLENDER_JOB.now"
    sleep 3
  done
) &
GUARD_JOB=$!
( while kill -0 "$BLENDER_JOB" 2>/dev/null; do read -r p s < "/tmp/kesar-blender-peak.$BLENDER_JOB.now" 2>/dev/null || true
    [ "${p:-0}" -gt "$PEAK_P" ] && PEAK_P=$p; [ "${s:-0}" -gt "$PEAK_S" ] && PEAK_S=$s; echo "$PEAK_P $PEAK_S" > "/tmp/kesar-blender-peak.$BLENDER_JOB"; sleep 3; done ) &
PEAK_JOB=$!
cleanup() {
  kill "$GUARD_JOB" "$PEAK_JOB" 2>/dev/null || true
  if kill -0 "$BLENDER_JOB" 2>/dev/null; then
    local remaining; remaining="$(tree "$BLENDER_JOB")"
    kill -TERM $remaining 2>/dev/null || true; kill -CONT $remaining 2>/dev/null || true; sleep 1; kill -KILL $remaining 2>/dev/null || true
  fi
  heat_log_stop; power_restore
}
trap cleanup EXIT
wait "$BLENDER_JOB"; RESULT=$?
read -r PEAK_P PEAK_S < "/tmp/kesar-blender-peak.$BLENDER_JOB" 2>/dev/null || true
rm -f /tmp/kesar-blender-peak."$BLENDER_JOB"*
say "END exit $RESULT after $(( $(date +%s) - T0 )) s, peak package ${PEAK_P:-?} C, board ${PEAK_S:-?} C"
exit "$RESULT"
