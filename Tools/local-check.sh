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
temp() { cat /sys/class/thermal/thermal_zone*/temp 2>/dev/null | sort -n | tail -1 | awk '{print int($1/1000)}'; }
while [ "$(temp)" -ge "$COOL" ]; do echo "local-check: waiting to cool below $COOL C (now $(temp) C)"; sleep 10; done
mkdir -p "Build/Kesar/$WORK"; H="Build/Kesar/$WORK/heat.log"; : > "$H"; PAT="$(realpath "$P")/Kesar.x86_64"
( frozen=0; while sleep 1; do t=$(temp); echo "$(date +%T) $t $frozen" >> "$H"
    if [ "$t" -ge "$KILL" ]; then pkill -CONT -f "$PAT"; pkill -f "$PAT"; echo "$(date +%T) KILLED at $t C" >> "$H"
    elif [ "$t" -ge "$HOT" ] && [ $frozen = 0 ]; then pkill -STOP -f "$PAT" && frozen=1 && echo "$(date +%T) FROZEN at $t C" >> "$H"
    elif [ "$t" -le "$COOL" ] && [ $frozen = 1 ]; then pkill -CONT -f "$PAT"; frozen=0; echo "$(date +%T) RESUMED at $t C" >> "$H"; fi
    pgrep -f "kesar-save.sh $PARTS" > /dev/null || { pkill -CONT -f "$PAT"; break; }
  done ) &
KS_WORK="$WORK" PLAY_TIMEOUT="${PLAY_TIMEOUT:-300}" taskset -c "$CPUS" nice -n 10 bash Tools/Cloud/remote/kesar-save.sh "$PARTS" "$P" 2>&1 | grep '\[Kesar\] \(PASS\|FAIL\) save'
wait
# the exact build the results came from (Ishaan 2026-12-26): the player's PREVIEW.txt (commit, sources and dll sha256, data files)
R="Build/Kesar/$WORK/out/results.txt"
if [ -f "$R" ]; then { echo "BUILD player $(realpath "$P")"; [ -f "$P/PREVIEW.txt" ] && sed 's/^/BUILD /' "$P/PREVIEW.txt" || echo "BUILD no PREVIEW.txt (a Unity build: see its own build log)"; } >> "$R"; fi
echo "local-check: peak $(awk '{print $2}' "$H" | sort -n | tail -1) C, frozen $(grep -c FROZEN "$H") times, killed $(grep -c KILLED "$H"); results Build/Kesar/$WORK/out/results.txt"
