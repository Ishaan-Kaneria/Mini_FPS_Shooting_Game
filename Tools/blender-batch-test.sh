#!/usr/bin/env bash
# Checks Tools/blender-batch.sh's safeguards with a lightweight stand-in process instead of Blender (no real Blender,
# no real laptop window: the window, power, sensor, lock and log files are all private to this run).
# Usage: Tools/blender-batch-test.sh        PASS/FAIL per case, exit 0 only if every case passes.
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
T="$(mktemp -d "${TMPDIR:-/tmp}/blender-batch-test.XXXXXX")"; trap 'rm -rf "$T"' EXIT
export BLENDER_WINDOW_FILE="$T/window" BLENDER_JOB_LOG="$T/jobs.log" BLENDER_LOCK="$T/lock" \
       BLENDER_TEST_POWER="$T/power" BLENDER_TEST_SENSORS="$T/sensors" HEAT_LOG="$T/heat.log" HEAT_POWER=keep \
       BLENDER_POLL_S=1 BLENDER_GRACE_S=2 BLENDER_BIN="$T/stand-in" BLENDER_CPUS="$(cut -d- -f1 /sys/devices/system/cpu/online)"
# The stand-in: sleeps STAND_IN_S seconds, notes TERM in $T/term, ignores TERM when STAND_IN_STUBBORN=1.
cat > "$T/stand-in" <<'E'
#!/usr/bin/env bash
d="$(dirname "$0")"
if [ "${STAND_IN_STUBBORN:-0}" = 1 ]; then trap 'echo term >> "$d/term"' TERM; else trap 'echo term >> "$d/term"; exit 143' TERM; fi
end=$(( $(date +%s) + ${STAND_IN_S:-2} )); while [ "$(date +%s)" -lt "$end" ]; do sleep 0.2; done; echo done >> "$d/done"
E
chmod +x "$T/stand-in"
PASS=0; FAIL=0
reset() { echo $(( $(date +%s) + ${1:-600} )) > "$T/window"; echo 1 > "$T/power"; echo "60 50" > "$T/sensors"; rm -f "$T/term" "$T/done"; : > "$T/jobs.log"; }
check() { if eval "$2"; then echo "PASS $1"; PASS=$((PASS + 1)); else echo "FAIL $1"; sed 's/^/    log: /' "$T/jobs.log"; FAIL=$((FAIL + 1)); fi; }
run() { "$ROOT/Tools/blender-batch.sh" -b x.blend > "$T/out" 2>&1; echo $?; }

reset; rm -f "$T/window"; rc=$(run);       check "BB-01 no window: refused (3)"            '[ "$rc" = 3 ] && grep -q "no laptop window" "$T/jobs.log"'
reset; echo $(( $(date +%s) - 5 )) > "$T/window"; rc=$(run); check "BB-02 past window: refused (3)" '[ "$rc" = 3 ]'
reset; echo 0 > "$T/power"; rc=$(run);     check "BB-03 battery: refused (3)"              '[ "$rc" = 3 ] && grep -q "on battery" "$T/jobs.log"'
reset; : > "$T/sensors"; rc=$(run);        check "BB-04 no sensors: refused (3)"           '[ "$rc" = 3 ] && grep -q "no thermal" "$T/jobs.log"'
reset; echo "88 50" > "$T/sensors"; rc=$(run); check "BB-05 hot start 88 C: refused (3)"   '[ "$rc" = 3 ] && grep -q "start below" "$T/jobs.log"'
reset; echo "60 76" > "$T/sensors"; rc=$(run); check "BB-06 hot board 76 C: refused (3)"   '[ "$rc" = 3 ] && grep -q "too hot" "$T/jobs.log"'
reset; rc=$(STAND_IN_S=2 run);             check "BB-07 normal job: runs, END logged, peaks" '[ "$rc" = 0 ] && [ -f "$T/done" ] && grep -q "END exit 0" "$T/jobs.log" && grep -q "peak package 60 C, board 50 C" "$T/jobs.log"'

reset 3; rc=$(STAND_IN_S=30 run)
check "BB-08 window expires mid-job: stopped (5), TERM sent, logged" '[ "$rc" = 5 ] && [ -f "$T/term" ] && [ ! -f "$T/done" ] && grep -q "STOPPED.*window expired or closed" "$T/jobs.log"'

reset; ( sleep 3; rm -f "$T/window" ) & rc=$(STAND_IN_S=30 run); wait
check "BB-09 window closed by hand mid-job: stopped (5)" '[ "$rc" = 5 ] && [ -f "$T/term" ] && grep -q "STOPPED.*window" "$T/jobs.log"'

reset; ( sleep 3; : > "$T/sensors" ) & rc=$(STAND_IN_S=30 run); wait
check "BB-10 sensors lost mid-job: stopped (5)" '[ "$rc" = 5 ] && [ -f "$T/term" ] && grep -q "STOPPED.*thermal readings unavailable" "$T/jobs.log"'

reset; ( sleep 2; echo 0 > "$T/power"; sleep 4; echo 1 > "$T/power" ) & rc=$(STAND_IN_S=5 run); wait
check "BB-11 charger out mid-job: paused, resumed, finished" '[ "$rc" = 0 ] && grep -q "paused: charger out" "$T/jobs.log" && grep -q "resumed" "$T/jobs.log" && [ -f "$T/done" ]'

reset; ( sleep 2; echo "96 50" > "$T/sensors"; sleep 3; echo "70 50" > "$T/sensors" ) & rc=$(STAND_IN_S=5 run); wait
check "BB-12 heat 96 C mid-job: paused, resumed below 80" '[ "$rc" = 0 ] && grep -q "paused: heat" "$T/jobs.log" && grep -q "resumed" "$T/jobs.log" && grep -q "peak package 96" "$T/jobs.log"'

reset; ( sleep 2; echo 0 > "$T/power"; sleep 2; rm -f "$T/window" ) & rc=$(STAND_IN_S=30 run); wait
check "BB-13 window closes while paused: paused job still stopped (5)" '[ "$rc" = 5 ] && [ -f "$T/term" ] && grep -q "STOPPED" "$T/jobs.log"'

reset; rc=$(STAND_IN_STUBBORN=1 STAND_IN_S=30 bash -c "( sleep 3; rm -f \"$T/window\" ) & $ROOT/Tools/blender-batch.sh -b x.blend > $T/out 2>&1; echo \$?")
check "BB-14 job ignores TERM: killed after the grace" '[ "$rc" = 5 ] && [ -f "$T/term" ] && ! pgrep -f "$T/stand-in" >/dev/null'

# Rechecks after the lock: another holder keeps the queue 4 s; B passes its first checks, waits, and the condition
# changes while it waits, so only the check after the lock can catch it.
for c in power window sensors heat; do
  reset; ( flock "$T/lock" sleep 4 ) & H=$!; sleep 0.5
  ( STAND_IN_S=1 "$ROOT/Tools/blender-batch.sh" -b b.blend > "$T/outB" 2>&1; echo $? > "$T/rcB" ) & B=$!
  sleep 1.5
  case $c in
    power)   echo 0 > "$T/power" ;;
    window)  rm -f "$T/window" ;;
    sensors) : > "$T/sensors" ;;
    heat)    echo "86 50" > "$T/sensors" ;;
  esac
  wait $H; wait $B; rcB=$(cat "$T/rcB")
  case $c in
    power)   want="on battery" ;; window) want="no laptop window" ;; sensors) want="no thermal" ;; heat) want="package 86" ;;
  esac
  check "BB-1$((5 + $(echo "power window sensors heat" | tr ' ' '\n' | grep -n "^$c$" | cut -d: -f1) - 1)) recheck after the lock: $c changed while queued -> refused" \
    '[ "$rcB" = 3 ] && grep -q "REFUSED (after the lock): $want" "$T/jobs.log" && ! grep -q START "$T/jobs.log"'
done

reset; ( STAND_IN_S=3 "$ROOT/Tools/blender-batch.sh" -b a.blend > "$T/outA" 2>&1 ) & A=$!; sleep 1
rc=$(STAND_IN_S=1 run); wait $A
check "BB-19 two jobs: second waits for the queue, never overlaps" '[ "$rc" = 0 ] && [ "$(grep -c "START" "$T/jobs.log")" = 2 ] && awk "/START/{s++} /END/{e++} s-e>1{bad=1} END{exit bad}" "$T/jobs.log"'

[ -f "$ROOT/Build/Perf/blender-window" ] && echo "note: a real laptop window file exists (not touched by this test)"
echo "$PASS passed, $FAIL failed"
[ "$FAIL" = 0 ]
