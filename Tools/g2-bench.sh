#!/usr/bin/env bash
# G2 graphical benchmark on the laptop: PREPARED, NOT RUN. Ishaan approves every laptop run (2026-12-13), so this refuses
# to start unless FPSKIT_BENCH_APPROVED=yes is set for that one run.
#
#   FPSKIT_BENCH_APPROVED=yes Tools/g2-bench.sh <FPSKitG2Bench.x86_64> [A|B] [seconds]
#
# What it does:
#   preflight   mains power, CPU package below 80 C and the board below 68 C, no Unity or other player running, low load;
#               any failure stops before the player starts.
#   the player  the Studio-built Linux player (FPSKitBatch.BuildG2Bench), windowed 1280x720, 60 fps cap (the player
#               enforces it; uncapped needs -fpskitBenchUncapped AND FPSKIT_BENCH_UNCAPPED_APPROVED=yes, i.e. his
#               separate approval). Camera-only route over the 3 x 3 tiles, 5 s warm-up + 120 s.
#   heat        the same guard as unity-batch.sh (Tools/heat.sh): freeze the player at package 95 C / board 75 C, let it
#               go below 80 / 68 C. Each freeze window is logged with wall-clock times; the analysis cuts those frames
#               out and reports the interruptions separately. Temperatures go to Build/Perf/heat.log every 10 s.
#               Temperature control is the guard plus the frame cap, never CPU affinity alone.
#   sleep       systemd-inhibit keeps the laptop awake for the run.
#   results     Build/G2Bench/<time>/: the player's JSON, freezes.txt, player.log, analysis.txt (+ .json).
#               A run with no rendered frames is INVALID (the player exits 3) and is reported as such.
set -euo pipefail
cd "$(dirname "$0")/.."
PLAYER="${1:?usage: FPSKIT_BENCH_APPROVED=yes Tools/g2-bench.sh <player.x86_64> [A|B] [seconds]}"
MODE="${2:-B}"; SECS="${3:-120}"
[ "${FPSKIT_BENCH_APPROVED:-}" = yes ] || { echo "g2-bench: refused: a laptop benchmark needs Ishaan's approval for this run (FPSKIT_BENCH_APPROVED=yes)"; exit 2; }
[ -x "$PLAYER" ] || { echo "g2-bench: no player at $PLAYER"; exit 2; }
. Tools/heat.sh
OUT="Build/G2Bench/$(date +%Y%m%d-%H%M%S)-$MODE"; mkdir -p "$OUT"

# ---- preflight
fail() { echo "g2-bench: preflight failed: $*" | tee "$OUT/preflight.txt"; exit 4; }
online=0; for f in /sys/class/power_supply/*/online; do [ -f "$f" ] && [ "$(cat "$f")" = 1 ] && online=1; done
[ "$online" = 1 ] || fail "not on mains (benchmarks on battery ran a third slower)"
p="$(heat_pkg)"; s="$(heat_sen)"
[ -n "$p" ] && [ "$p" -lt 80 ] || fail "CPU package ${p:-unknown} C (start below 80)"
[ "$s" -lt 68 ] || fail "board sensor $s C (start below 68)"
pgrep -f 'Editor/Unity|\.x86_64' >/dev/null && fail "Unity or another player is running"
load="$(cut -d' ' -f1 /proc/loadavg)"; awk -v l="$load" 'BEGIN{exit !(l < 2.0)}' || fail "load average $load (start below 2.0)"
{ echo "preflight OK $(date '+%F %T'): mains, $(heat_now), load $load, mode $MODE, $SECS s"; } | tee "$OUT/preflight.txt"

# ---- run, guarded
heat_log_start "g2-bench $MODE"
trap 'heat_log_stop; power_restore' EXIT
systemd-inhibit --what=sleep:idle:handle-lid-switch --who=g2-bench --why="G2 benchmark" \
  "$PLAYER" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$OUT/player.log" \
  -fpskitBench -fpskitBenchScene "$MODE" -fpskitBenchSeconds "$SECS" -fpskitBenchOut "$OUT/bench.json" &
IPID=$!
sleep 1; PID="$(pgrep -f -n "$(basename "$PLAYER")" || echo "$IPID")"
paused=0; : > "$OUT/freezes.txt"
while kill -0 "$IPID" 2>/dev/null; do
  if [ "$paused" = 0 ] && heat_hot; then kill -STOP "$PID" 2>/dev/null || true; paused=1; echo "freeze $(date +%s.%N) $(heat_now)" >> "$OUT/freezes.txt"; fi
  if [ "$paused" = 1 ] && heat_cool; then kill -CONT "$PID" 2>/dev/null || true; paused=0; echo "resume $(date +%s.%N) $(heat_now)" >> "$OUT/freezes.txt"; fi
  sleep 2
done
set +e; wait "$IPID"; code=$?; set -e
echo "player exit $code" | tee -a "$OUT/preflight.txt"
python3 Tools/g2-bench-analyse.py "$OUT" | tee "$OUT/analysis.txt"
exit "$code"
