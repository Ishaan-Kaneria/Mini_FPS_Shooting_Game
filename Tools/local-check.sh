#!/bin/bash
# Laptop-only game checks (Ishaan 2026-12-25: "All development and testing happens locally on my laptop. No Studio. Maintain thermal
# safeguards and run one heavy job at a time."). Runs Tools/Cloud/remote/kesar-save.sh parts against a built or preview player, headless,
# in its own work folder (an isolated HOME: his save and coins are never touched), with:
#   - two efficiency-core threads (LOCAL_CPUS, default 8-9) and low priority;
#   - a watchdog sampling the hottest sensor every second: above LOCAL_HOT (85 C) it FREEZES the players (SIGSTOP), below LOCAL_COOL
#     (70 C) it lets them go on; above LOCAL_KILL (95 C) it stops the check. A 2026-12-25 run on four threads read 100 C for one sample;
#   - one check at a time (a lock), and a refusal on battery unless LOCAL_BATTERY_OK=1.
#   Tools/local-check.sh <player folder> "<parts>" [work name]      e.g. Tools/local-check.sh Build/Kesar/Linux-preview-abc "crash deadlock5"
# Results: Build/Kesar/<work>/out/results.txt; the heat trace beside it (heat.log). Times are real time: frozen seconds slow the game
# clock too, so a freeze can fail a timed case; the trace says when that happened.
set -uo pipefail
cd "$(dirname "$0")/.."
P="${1:?player folder}"; PARTS="${2:?parts}"; WORK="${3:-local-$(echo "$PARTS" | tr ' ' '-')}"
CPUS="${LOCAL_CPUS:-8-9}"; HOT="${LOCAL_HOT:-85}"; COOL="${LOCAL_COOL:-70}"; KILL="${LOCAL_KILL:-95}"
[ "$(cat /sys/class/power_supply/ADP1/online 2>/dev/null || echo 1)" = 1 ] || [ "${LOCAL_BATTERY_OK:-0}" = 1 ] || { echo "local-check: on battery (set LOCAL_BATTERY_OK=1 to run anyway)"; exit 2; }
exec 8> /run/user/$(id -u)/fpskit-local-check.lock; flock -n 8 || { echo "local-check: another heavy check is running"; exit 2; }
temp() { if [ -n "${LOCAL_TEMP_FILE:-}" ]; then cat "$LOCAL_TEMP_FILE"; return; fi     # the guard's own dry test only (Tools/test-heat-guard.sh)
  cat /sys/class/thermal/thermal_zone*/temp 2>/dev/null | sort -n | tail -1 | awk '{print int($1/1000)}'; }
while [ "$(temp)" -ge "$COOL" ]; do echo "local-check: waiting to cool below $COOL C (now $(temp) C)"; sleep 10; done
mkdir -p "Build/Kesar/$WORK"; H="Build/Kesar/$WORK/heat.log"; : > "$H"; PAT="$(realpath "$P")/Kesar.x86_64"
# The whole run stops (2026-12-27) on a kill, or when a frozen game does not let the laptop cool below COOL within FREEZE_MAX seconds:
# then the heat is not the game's and the cooling has failed (at 03:05 that day the frozen game sat at 90-97 C for 45 s, then 104 C).
# Nothing here is ever relaxed by a run; the run is simply ended and recorded as a failure.
stop_run() { echo "$(date +%T) STOPPED THE RUN: $1" >> "$H"; mkdir -p "Build/Kesar/$WORK/out"; echo "FAIL KS-HEAT $1; the run was stopped (later processes not run)" >> "Build/Kesar/$WORK/out/results.txt"
  pkill -f "kesar-save.sh $PARTS"; pkill -CONT -f "$PAT"; pkill -f "$PAT"; }
FREEZE_MAX="${LOCAL_FREEZE_MAX:-60}"
# above 78 C the three busiest processes go beside the reading (top's second sample: now, not since start), so a spike names its cause
# (2026-12-27: one-second spikes from about 80 to 97-101 C with the game on two efficiency cores; the cause was not recorded then)
( frozen=0; since=0; while sleep 1; do t=$(temp); echo "$(date +%T) $t $frozen$([ "$t" -ge 78 ] && top -b -n2 -d0.2 | awk '/^ *PID/{n++;next} n==2&&k++<3{printf "  %s %s%%", $12, $9}')" >> "$H"
    if [ "$t" -ge "$KILL" ]; then pkill -CONT -f "$PAT"; pkill -f "$PAT"; echo "$(date +%T) KILLED at $t C" >> "$H"; stop_run "killed at $t C (limit $KILL C)"; break
    elif [ "$t" -ge "$HOT" ] && [ $frozen = 0 ]; then pkill -STOP -f "$PAT" && frozen=1 && since=$(date +%s) && echo "$(date +%T) FROZEN at $t C" >> "$H"
    elif [ "$t" -le "$COOL" ] && [ $frozen = 1 ]; then pkill -CONT -f "$PAT"; frozen=0; echo "$(date +%T) RESUMED at $t C" >> "$H"
    elif [ $frozen = 1 ] && [ $(( $(date +%s) - since )) -ge "$FREEZE_MAX" ]; then stop_run "the laptop did not cool below $COOL C in $FREEZE_MAX s with the game frozen (now $t C): a cooling fault"; break; fi
    pgrep -f "kesar-save.sh $PARTS" > /dev/null || { pkill -CONT -f "$PAT"; break; }
  done ) &
KS_WORK="$WORK" PLAY_TIMEOUT="${PLAY_TIMEOUT:-300}" taskset -c "$CPUS" nice -n 10 bash Tools/Cloud/remote/kesar-save.sh "$PARTS" "$P" 2>&1 | grep '\[Kesar\] \(PASS\|FAIL\) save'
wait
# the exact build the results came from (Ishaan 2026-12-26): the player's PREVIEW.txt (commit, sources and dll sha256, data files)
R="Build/Kesar/$WORK/out/results.txt"
if [ -f "$R" ]; then { echo "BUILD player $(realpath "$P")"; [ -f "$P/PREVIEW.txt" ] && sed 's/^/BUILD /' "$P/PREVIEW.txt" || echo "BUILD no PREVIEW.txt (a Unity build: see its own build log)"; } >> "$R"; fi
echo "local-check: peak $(awk '{print $2}' "$H" | sort -n | tail -1) C, frozen $(grep -c FROZEN "$H") times, killed $(grep -c KILLED "$H")$(grep -q 'STOPPED THE RUN' "$H" && echo ", RUN STOPPED for heat"); results Build/Kesar/$WORK/out/results.txt"
