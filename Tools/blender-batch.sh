#!/usr/bin/env bash
# The ONE way any agent (Claude or Codex) runs Blender on this laptop (Ishaan 2026-12-24, DECISIONS "Blender on the laptop").
# Background Blender on two CPU threads, through one shared queue, only inside a laptop window he has confirmed:
#   - window:   Build/Perf/blender-window holds an end time (epoch seconds) written only when he says the laptop is
#               available (Tools/blender-window.sh open MINUTES / close). No window, or a past one: refused. Watched for the
#               whole job: when it expires or is closed, the job is stopped safely (below) and logged as STOPPED.
#   - queue:    one flock (/tmp/kesar-blender.lock) shared by every caller; a second job waits (BLENDER_WAIT_S, 3600 s)
#               and then gives up. Never two Blender processes; never alongside a Unity process (benchmarks or batch).
#   - power:    refused on battery; paused (SIGSTOP) while the charger is out, resumed when it is back.
#   - heat:     Tools/heat.sh thresholds (pause at 95 C package / 75 C board, resume below 80 / 68); refused at the start
#               above BLENDER_START_BELOW (85 C); stopped safely if the sensors stop answering.
#   - recheck:  window, mains, sensors, heat, other Blender and Unity are all checked again AFTER the lock is held and
#               immediately before Blender starts (a queued job may have waited an hour).
#   - stop:     a safe stop resumes a paused job, sends SIGTERM, waits BLENDER_GRACE_S (20 s), then SIGKILL; exit 5.
#               Recovery: job scripts must write each output to a temporary name and rename it when complete, so a
#               stopped job leaves earlier files intact; a STOPPED job is rerun in the next window.
#   - threads:  BLENDER_CPUS (default 8-9: two threads), nice 15, and --threads 2.
#   - record:   start, end, duration, peak temperatures and the result go to Build/Perf/blender-jobs.log; the 10 s heat
#               trace goes to Build/Perf/heat.log.
# Usage: Tools/blender-batch.sh <blender args...>        (e.g. -b file.blend --python script.py)
# Direct /snap/blender calls bypass all of this and are not allowed.
# Exit codes: Blender's own; 3 refused (window, power, sensors, heat); 4 refused (queue, another Blender, Unity); 5 stopped.
# Tests (Tools/blender-batch-test.sh) point BLENDER_BIN at a stand-in and use BLENDER_WINDOW_FILE, BLENDER_JOB_LOG,
# BLENDER_LOCK, BLENDER_TEST_POWER (file holding 1/0) and BLENDER_TEST_SENSORS (file holding "pkg board"; empty =
# sensors unavailable) so no real window is opened and no real Blender runs.
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
. Tools/heat.sh
BLENDER_BIN="${BLENDER_BIN:-/snap/blender/current/blender}"
WINDOW_FILE="${BLENDER_WINDOW_FILE:-$ROOT/Build/Perf/blender-window}"
JOB_LOG="${BLENDER_JOB_LOG:-$ROOT/Build/Perf/blender-jobs.log}"
LOCK="${BLENDER_LOCK:-/tmp/kesar-blender.lock}"
START_BELOW="${BLENDER_START_BELOW:-85}"
GRACE="${BLENDER_GRACE_S:-20}"
mkdir -p "$(dirname "$JOB_LOG")"
if [ -n "${BLENDER_TEST_SENSORS:-}" ]; then
  heat_pkg() { awk '{print $1}' "$BLENDER_TEST_SENSORS" 2>/dev/null; }
  heat_sen() { local s; s="$(awk '{print $2}' "$BLENDER_TEST_SENSORS" 2>/dev/null)"; echo "${s:-0}"; }
  have_sensors_cmd() { true; }
else
  have_sensors_cmd() { command -v sensors >/dev/null; }
fi
say() { echo "blender-batch: $*"; echo "$(date '+%F %T') $$ $*" >> "$JOB_LOG"; }
on_mains() { [ "$(cat "${BLENDER_TEST_POWER:-/sys/class/power_supply/ADP1/online}" 2>/dev/null)" = 1 ]; }
sensors_ok() { have_sensors_cmd && [ -n "$(heat_pkg)" ] && [ "$(heat_sen)" -gt 0 ]; }
window_open() { local end; end="$(cat "$WINDOW_FILE" 2>/dev/null)"; [ -n "$end" ] && [ "$(date +%s)" -lt "$end" ]; }
unity_running() { pgrep -f -i '(^|/)Unity( |$)|/Editor/Unity|Kesar\.x86_64|FPSKit\.x86_64' >/dev/null; }

# All start conditions; $1 says when (before the queue / after the lock). Returns the exit code to use, 0 = go.
preflight() {
  window_open || { say "REFUSED ($1): no laptop window open (Ishaan has not confirmed the laptop is available)"; return 3; }
  on_mains || { say "REFUSED ($1): on battery"; return 3; }
  sensors_ok || { say "REFUSED ($1): no thermal readings"; return 3; }
  local p; p="$(heat_pkg)"; [ "$p" -ge "$START_BELOW" ] && { say "REFUSED ($1): package $p C (start below $START_BELOW)"; return 3; }
  heat_hot && { say "REFUSED ($1): too hot ($(heat_now))"; return 3; }
  pgrep -x blender >/dev/null && { say "REFUSED ($1): a Blender process is already running outside the queue"; return 4; }
  unity_running && { say "REFUSED ($1): Unity or the game is running"; return 4; }
  return 0
}

preflight "before the queue"; rc=$?; [ "$rc" = 0 ] || exit "$rc"
exec 9>"$LOCK"
flock -w "${BLENDER_WAIT_S:-3600}" 9 || { say "REFUSED: another Blender job held the queue too long"; exit 4; }
preflight "after the lock"; rc=$?; [ "$rc" = 0 ] || exit "$rc"

tree() { local item; for item in "$@"; do echo "$item"; tree $(pgrep -P "$item" || true); done; }
T0=$(date +%s)
STATE="$(mktemp "${TMPDIR:-/tmp}/kesar-blender-state.XXXXXX")"   # "peak_pkg peak_board stop_reason"
echo "0 0" > "$STATE"
say "START $* ($(heat_now))"
heat_log_start "blender $*" 9>&-   # helpers must not hold the queue lock after the job (its sleep kept it 10 s)
power_balanced
taskset -c "${BLENDER_CPUS:-8-9}" nice -n 15 "$BLENDER_BIN" --threads 2 "$@" &
BLENDER_JOB=$!

safe_stop() {   # resume if paused, TERM, grace, KILL
  local procs; procs="$(tree "$BLENDER_JOB")"
  kill -CONT $procs 2>/dev/null; kill -TERM $procs 2>/dev/null
  local i=0; while kill -0 "$BLENDER_JOB" 2>/dev/null && [ "$i" -lt "$GRACE" ]; do sleep 1; i=$((i + 1)); done
  kill -0 "$BLENDER_JOB" 2>/dev/null && kill -KILL $(tree "$BLENDER_JOB") 2>/dev/null
  return 0
}
(
  paused=""; pp=0; ps=0
  while kill -0 "$BLENDER_JOB" 2>/dev/null; do
    stop=""
    window_open || stop="laptop window expired or closed"
    sensors_ok || stop="${stop:+$stop; }thermal readings unavailable"
    if [ -n "$stop" ]; then
      say "STOPPING: $stop (TERM, ${GRACE} s grace, then KILL)"
      echo "$pp $ps $stop" > "$STATE"; safe_stop; exit 0
    fi
    why=""; heat_hot && why="heat ($(heat_now))"; on_mains || why="${why:+$why, }charger out"
    if [ -z "$paused" ] && [ -n "$why" ]; then kill -STOP $(tree "$BLENDER_JOB") 2>/dev/null; paused=1; say "paused: $why"; fi
    if [ -n "$paused" ] && [ -z "$why" ] && heat_cool; then kill -CONT $(tree "$BLENDER_JOB") 2>/dev/null; paused=""; say "resumed ($(heat_now))"; fi
    p="$(heat_pkg)"; s="$(heat_sen)"
    [ "${p:-0}" -gt "$pp" ] && pp=$p; [ "${s:-0}" -gt "$ps" ] && ps=$s; echo "$pp $ps" > "$STATE"
    sleep "${BLENDER_POLL_S:-3}"
  done
) 9>&- &
GUARD_JOB=$!
cleanup() {
  if kill -0 "$BLENDER_JOB" 2>/dev/null; then kill "$GUARD_JOB" 2>/dev/null; safe_stop; fi
  heat_log_stop; power_restore; rm -f "$STATE"
}
trap cleanup EXIT
trap 'say "STOPPING: interrupted"; exit 5' INT TERM HUP
wait "$BLENDER_JOB"; RESULT=$?
wait "$GUARD_JOB" 2>/dev/null
read -r PEAK_P PEAK_S REASON < "$STATE" 2>/dev/null || true
if [ -n "${REASON:-}" ]; then
  say "STOPPED after $(( $(date +%s) - T0 )) s: $REASON; outputs of this job are incomplete, rerun it in the next window (peak package ${PEAK_P:-?} C, board ${PEAK_S:-?} C)"
  exit 5
fi
say "END exit $RESULT after $(( $(date +%s) - T0 )) s, peak package ${PEAK_P:-?} C, board ${PEAK_S:-?} C"
exit "$RESULT"
