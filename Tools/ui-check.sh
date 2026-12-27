#!/bin/bash
# The Kesar interface's own check in a built or preview player (KesarScreensTest): real key presses through menu, pause, settings, dashboard, car.
#   Tools/ui-check.sh <player folder> <out folder> ["menu play dash car cost sizes return"]
#   With graphics it starts on the efficient cores (8-15): on the fast ones the start-up alone went from 67 to 100 C in a second (2026-12-27). UI_WIDE=1
#   gives it all cores once it stands in the world, for the measurements.
#   UI_OFFSCREEN=1: the graphics device without a window (the screen stays free).
#   UI_PICTURES=1: with graphics, in a window on the screen, and a picture of every screen (only in Ishaan's window). Else headless.
# The same guards as Tools/local-check.sh, and the same lock: one game at a time, mains only, frozen at 85 C until 70 C, stopped at 95 C or when a
# frozen game does not cool in 60 s. Its own HOME: his saves and settings are never touched.
set -uo pipefail
P="$(realpath "${1:?player folder}")"; mkdir -p "${2:?out folder}"; OUT="$(realpath "$2")"; PARTS="${3:-menu play dash car cost sizes return}"
[ "$(cat /sys/class/power_supply/ADP1/online 2>/dev/null || echo 1)" = 1 ] || { echo "ui-check: on battery"; exit 2; }
exec 8> "/run/user/$(id -u)/fpskit-local-check.lock"; flock -n 8 || { echo "ui-check: another heavy check is running"; exit 2; }
pgrep -f 'Kesar\.x86_64' > /dev/null && { echo "ui-check: a Kesar game is open (his, or another session's)"; exit 2; }
pgrep -x Unity > /dev/null && { echo "ui-check: a Unity editor is running (one heavy job at a time)"; exit 2; }
temp() { cat /sys/class/thermal/thermal_zone*/temp 2>/dev/null | sort -n | tail -1 | awk '{print int($1/1000)}'; }
for _ in $(seq 30); do [ "$(temp)" -lt 70 ] && break; sleep 2; done; [ "$(temp)" -lt 70 ] || { echo "ui-check: too warm to start ($(temp) C)"; exit 2; }
H="$(mktemp -d)"; S="$H/save"; mkdir -p "$S"; rm -f "$OUT/results.txt" "$OUT/heat.log"; if [ "${UI_PICTURES:-0}" = 1 ]; then M=(-screen-fullscreen 0 -screen-width 1600 -screen-height 900); export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"; CPUS=8-15; elif [ "${UI_OFFSCREEN:-0}" = 1 ]; then M=(-batchmode); export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"; CPUS=8-15; else M=(-batchmode -nographics); CPUS="${LOCAL_CPUS:-8-9}"; fi
# UI_GDB=1: under the debugger, which writes where a crash happened to crash.txt
W=(); [ "${UI_GDB:-0}" = 1 ] && W=(gdb -q -batch -ex "handle SIGXCPU SIGPWR SIG33 SIG34 SIG35 SIG36 nostop noprint pass" -ex run -ex "bt 40" -ex "info threads" --args)
HOME="$H" XDG_CONFIG_HOME="$H/.config" taskset -c "$CPUS" nice -n 10 timeout "${PLAY_TIMEOUT:-420}" "${W[@]}" "$P/Kesar.x86_64" "${M[@]}" ${UI_ARGS:-} -kesarSave "$S" -kesarUiTest "$OUT" -kesarUiParts "$PARTS" -logFile "$OUT/player.log" > "$OUT/crash.txt" 2>&1 8>&- &
T=$!; wide=0; frozen=0; since=0; peak=0; stopped=""; game() { pkill "-$1" -f "$P/Kesar.x86_64"; }
while kill -0 $T 2>/dev/null; do
  if [ "${UI_WIDE:-0}" = 1 ] && [ $wide = 0 ] && grep -q "in the world after" "$OUT/player.log" 2>/dev/null; then for p in $(pgrep -f "$P/Kesar.x86_64"); do taskset -a -p -c 0-15 "$p" > /dev/null 2>&1; done; wide=1; echo "all cores from here" >> "$OUT/heat.log"; fi
  t=$(temp); [ "$t" -gt "$peak" ] && peak=$t
  # the trace, and above 78 C what was busy then (top's second sample: now, not the average since it started)
  echo "$(date +%T) $t $frozen$([ "$t" -ge 78 ] && top -b -n2 -d0.2 | awk '/^ *PID/{n++;next} n==2&&k++<3{printf "  %s %s%%", $12, $9}')" >> "$OUT/heat.log"
  if [ "$t" -ge 95 ] || { [ $frozen = 1 ] && [ $(( $(date +%s) - since )) -ge 60 ]; }; then stopped=" STOPPED FOR HEAT"; game CONT; game TERM; break
  elif [ "$t" -ge 85 ] && [ $frozen = 0 ]; then game STOP; frozen=1; since=$(date +%s); elif [ "$t" -le 70 ] && [ $frozen = 1 ]; then game CONT; frozen=0; fi; sleep 1
done
wait $T; code=$?; [ -n "$stopped" ] && echo "FAIL UI-HEAT stopped at $peak C" >> "$OUT/results.txt"; echo "ui-check: exit $code, peak $peak C$stopped; $(grep -c '^PASS' "$OUT/results.txt") passed, $(grep -c '^FAIL' "$OUT/results.txt") failed; $OUT/results.txt"; rm -rf "$H"
