#!/usr/bin/env bash
# G2 graphical benchmark on the laptop: PREPARED, NOT RUN. Ishaan approves every laptop run (2026-12-13), so this refuses
# to start unless FPSKIT_BENCH_APPROVED=yes is set for that one run.
#
#   FPSKIT_BENCH_APPROVED=yes Tools/g2-bench.sh <FPSKitG2Bench.x86_64> [A|B|AB] [seconds]
#   AB = one approved run of both: A, then B after the laptop cools below the start limit again (at most 10 min);
#   stops before B if A failed or the heat guard froze it (his rule 2026-12-13: report and stop, no reruns).
#   FPSKIT_BENCH_START_BELOW = CPU package limit at each start (default 80; his 2026-12-13 run: 60).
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
PLAYER="${1:?usage: FPSKIT_BENCH_APPROVED=yes Tools/g2-bench.sh <player.x86_64> [A|B|AB] [seconds]}"
MODE="${2:-B}"; SECS="${3:-120}"
[ "${FPSKIT_BENCH_APPROVED:-}" = yes ] || { echo "g2-bench: refused: a laptop benchmark needs Ishaan's approval for this run (FPSKIT_BENCH_APPROVED=yes)"; exit 2; }
[ -x "$PLAYER" ] || { echo "g2-bench: no player at $PLAYER"; exit 2; }
. Tools/heat.sh
START_BELOW="${FPSKIT_BENCH_START_BELOW:-80}"
RUN="Build/G2Bench/$(date +%Y%m%d-%H%M%S)-$MODE"; mkdir -p "$RUN"

# ---- preflight (before each mode)
preflight() {  # $1 = output folder, $2 = mode
  local out="$1" online=0 p s load
  fail() { echo "g2-bench: preflight failed: $*" | tee "$out/preflight.txt"; exit 4; }
  for f in /sys/class/power_supply/*/online; do [ -f "$f" ] && [ "$(cat "$f")" = 1 ] && online=1; done
  [ "$online" = 1 ] || fail "not on mains (benchmarks on battery ran a third slower)"
  p="$(heat_pkg)"; s="$(heat_sen)"
  [ -n "$p" ] && [ "$p" -lt "$START_BELOW" ] || fail "CPU package ${p:-unknown} C (start below $START_BELOW)"
  [ "$s" -lt 68 ] || fail "board sensor $s C (start below 68)"
  # by process name, so this script (whose own command line names the player) never counts as a running player
  pgrep -x Unity >/dev/null && fail "the Unity editor is running"
  pgrep '\.x86_64$|^FPSKit' >/dev/null && fail "another player is running"
  load="$(cut -d' ' -f1 /proc/loadavg)"; awk -v l="$load" 'BEGIN{exit !(l < 2.0)}' || fail "load average $load (start below 2.0)"
  { echo "preflight OK $(date '+%F %T'): mains, $(heat_now), load $load, mode $2, $SECS s, start limit $START_BELOW C"; } | tee "$out/preflight.txt"
}

# ---- one mode, guarded; temperatures every 2 s to temps.txt (the analysis reports the peak)
run_one() {  # $1 = mode
  local m="$1" out="$RUN/$1" ipid pid paused=0 code
  mkdir -p "$out"; preflight "$out" "$m"
  systemd-inhibit --what=sleep:idle:handle-lid-switch --who=g2-bench --why="G2 benchmark" \
    "$PLAYER" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/player.log" \
    -fpskitBench -fpskitBenchScene "$m" -fpskitBenchSeconds "$SECS" -fpskitBenchOut "$out/bench.json" &
  ipid=$!
  # the heat guard freezes the player itself: matched by process name (comm is cut to 15 characters; pgrep takes at most 15 with the ^), never a shell
  pid=""; for i in 1 2 3 4 5; do sleep 1; pid="$(pgrep -n "^$(basename "$PLAYER" | cut -c1-14)" || true)"; [ -n "$pid" ] && break; done
  if [ -z "$pid" ]; then echo "g2-bench: the player process did not appear: stopping" | tee -a "$out/preflight.txt"; kill "$ipid" 2>/dev/null; return 7; fi
  echo "player pid $pid ($(cat /proc/$pid/comm))" >> "$out/preflight.txt"
  : > "$out/freezes.txt"; : > "$out/temps.txt"
  while kill -0 "$ipid" 2>/dev/null; do
    echo "$(date +%s) $(heat_pkg) $(heat_sen)" >> "$out/temps.txt"
    if [ "$paused" = 0 ] && heat_hot; then kill -STOP "$pid" 2>/dev/null || true; paused=1; echo "freeze $(date +%s.%N) $(heat_now)" >> "$out/freezes.txt"; fi
    if [ "$paused" = 1 ] && heat_cool; then kill -CONT "$pid" 2>/dev/null || true; paused=0; echo "resume $(date +%s.%N) $(heat_now)" >> "$out/freezes.txt"; fi
    sleep 2
  done
  set +e; wait "$ipid"; code=$?; set -e
  echo "player exit $code" | tee -a "$out/preflight.txt"
  python3 Tools/g2-bench-analyse.py "$out" | tee "$out/analysis.txt"
  return "$code"
}

heat_log_start "g2-bench $MODE"
trap 'heat_log_stop; power_restore' EXIT
if [ "$MODE" = AB ]; then
  set +e; run_one A; ca=$?; set -e
  if [ "$ca" != 0 ]; then echo "g2-bench: A failed (exit $ca): stopping before B (no reruns)" | tee "$RUN/stopped.txt"; exit "$ca"; fi
  if grep -q '^freeze' "$RUN/A/freezes.txt"; then echo "g2-bench: the heat guard froze A: stopping before B (his rule: report and stop)" | tee "$RUN/stopped.txt"; exit 5; fi
  for i in $(seq 1 60); do p="$(heat_pkg)"; [ -n "$p" ] && [ "$p" -lt "$START_BELOW" ] && break; sleep 10; done
  p="$(heat_pkg)"; if [ -z "$p" ] || [ "$p" -ge "$START_BELOW" ]; then echo "g2-bench: did not cool below $START_BELOW C in 10 min after A ($p C): stopping before B" | tee "$RUN/stopped.txt"; exit 6; fi
  run_one B
else
  run_one "$MODE"
fi
