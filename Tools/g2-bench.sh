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
#   the player  the Studio-built Linux player (FPSKitBatch.BuildG2Bench), windowed 1280x720, 30 fps cap by default (his rule
#               2026-12-14; FPSKIT_BENCH_CAP=60 for 60, at most 60; the player enforces it; uncapped needs -fpskitBenchUncapped AND FPSKIT_BENCH_UNCAPPED_APPROVED=yes, i.e. his
#               separate approval). Camera-only route over the 3 x 3 tiles, 5 s warm-up + 120 s.
#   heat        the same guard as unity-batch.sh (Tools/heat.sh): freeze the player at package 95 C / board 75 C, let it
#               go below 80 / 68 C. Each freeze window is logged with wall-clock times; the analysis cuts those frames
#               out and reports the interruptions separately. Temperatures go to Build/Perf/heat.log every 10 s.
#               Temperature control is the guard plus the frame cap, never CPU affinity alone.
#   sleep       systemd-inhibit keeps the laptop awake for the run (one inhibitor for the whole script).
#   the player  launched directly, so $! IS the player: the heat guard tracks that process number, checked against the
#               player file (/proc/<pid>/exe); if it cannot be confirmed, the run refuses to start (2026-12-14 fix: the
#               Unity player renames its process, so finding it by name failed).
#   GUARDTEST   mode for his approved check (2026-12-14): the real player for 15 s on scene A, the guard pauses it once
#               and resumes it, both confirmed from the process state; no measurements are analysed or reported.
#   results     Build/G2Bench/<time>/: the player's JSON, freezes.txt, player.log, analysis.txt (+ .json).
#               A run with no rendered frames is INVALID (the player exits 3) and is reported as such.
set -euo pipefail
cd "$(dirname "$0")/.."
PLAYER="${1:?usage: FPSKIT_BENCH_APPROVED=yes Tools/g2-bench.sh <player.x86_64> [A|B|AB|GUARDTEST] [seconds]}"
MODE="${2:-B}"; SECS="${3:-120}"
[ "${FPSKIT_BENCH_APPROVED:-}" = yes ] || { echo "g2-bench: refused: a laptop benchmark needs Ishaan's approval for this run (FPSKIT_BENCH_APPROVED=yes)"; exit 2; }
[ -x "$PLAYER" ] || { echo "g2-bench: no player at $PLAYER"; exit 2; }
. Tools/heat.sh
START_BELOW="${FPSKIT_BENCH_START_BELOW:-80}"
CAP="${FPSKIT_BENCH_CAP:-30}"
RUN="Build/G2Bench/$(date +%Y%m%d-%H%M%S)-$MODE"; mkdir -p "$RUN"

# running players by their executable file (a script naming a player on its command line is never one)
players_running() { local e; for e in /proc/[0-9]*/exe; do readlink "$e" 2>/dev/null; done | grep '\.x86_64$' | sort -u | tr '\n' ' '; }
PLAYER_REAL="$(readlink -f "$PLAYER")"
# T = stopped. The state follows the LAST ')' of /proc/<pid>/stat: the process name may contain spaces (the Unity
# player renames itself to a two-word "... Main"; reading field 3 gave "Main", 2026-12-14 guard check).
proc_state() { sed 's/.*) //' "/proc/$1/stat" 2>/dev/null | cut -d' ' -f1; }

# ---- preflight (before each mode)
preflight() {  # $1 = output folder, $2 = mode
  local out="$1" online=0 p s load
  fail() { echo "g2-bench: preflight failed: $*" | tee "$out/preflight.txt"; exit 4; }
  for f in /sys/class/power_supply/*/online; do [ -f "$f" ] && [ "$(cat "$f")" = 1 ] && online=1; done
  [ "$online" = 1 ] || fail "not on mains (benchmarks on battery ran a third slower)"
  p="$(heat_pkg)"; s="$(heat_sen)"
  [ -n "$p" ] && [ "$p" -lt "$START_BELOW" ] || fail "CPU package ${p:-unknown} C (start below $START_BELOW)"
  [ "$s" -lt 68 ] || fail "board sensor $s C (start below 68)"
  pgrep -x Unity >/dev/null && fail "the Unity editor is running"
  [ -z "$(players_running)" ] || fail "another player is running: $(players_running)"
  load="$(cut -d' ' -f1 /proc/loadavg)"; awk -v l="$load" 'BEGIN{exit !(l < 2.0)}' || fail "load average $load (start below 2.0)"
  { echo "preflight OK $(date '+%F %T'): mains, $(heat_now), load $load, mode $2, $SECS s, start limit $START_BELOW C"; } | tee "$out/preflight.txt"
}

# ---- one mode, guarded; temperatures every 2 s to temps.txt (the analysis reports the peak)
run_one() {  # $1 = mode (A, B, or GUARDTEST)
  local m="$1" out="$RUN/$1" pid paused=0 code scene="$1" secs="$SECS"
  [ "$m" = GUARDTEST ] && { scene=A; secs=15; }
  mkdir -p "$out"; preflight "$out" "$m"
  "$PLAYER" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/player.log" \
    -fpskitBench -fpskitBenchScene "$scene" -fpskitBenchSeconds "$secs" -fpskitBenchCap "$CAP" -fpskitBenchOut "$out/bench.json" &
  pid=$!
  # the guard must have the game to watch: $! confirmed as the player file, else refuse (stop the player, no run)
  sleep 1
  if [ "$(readlink "/proc/$pid/exe" 2>/dev/null)" != "$PLAYER_REAL" ]; then
    echo "g2-bench: the guard cannot confirm the player (pid $pid -> $(readlink "/proc/$pid/exe" 2>/dev/null || echo gone)): refusing to run" | tee -a "$out/preflight.txt"
    kill "$pid" 2>/dev/null; wait "$pid" 2>/dev/null || true; return 7
  fi
  echo "guard watches pid $pid = $PLAYER_REAL" | tee -a "$out/preflight.txt"
  : > "$out/freezes.txt"; : > "$out/temps.txt"
  if [ "$m" = GUARDTEST ]; then
    local t0=$SECONDS ok=1 st
    sleep 6
    kill -STOP "$pid"; sleep 2; st="$(proc_state "$pid")"
    echo "pause: state $st (T = stopped) $(date +%T)" | tee -a "$out/preflight.txt"; [ "$st" = T ] || ok=0
    kill -CONT "$pid"; sleep 2; st="$(proc_state "$pid")"
    echo "resume: state $st (not T = running) $(date +%T)" | tee -a "$out/preflight.txt"; [ -n "$st" ] && [ "$st" != T ] || ok=0
    set +e; wait "$pid"; code=$?; set -e
    [ -s "$out/bench.json" ] || ok=0
    echo "player exit $code after $((SECONDS - t0)) s; finished its route after the resume: $([ -s "$out/bench.json" ] && echo yes || echo no)" | tee -a "$out/preflight.txt"
    [ "$ok" = 1 ] && [ "$code" = 0 ] && { echo "GUARDTEST PASSED" | tee -a "$out/preflight.txt"; return 0; }
    echo "GUARDTEST FAILED" | tee -a "$out/preflight.txt"; return 8
  fi
  while kill -0 "$pid" 2>/dev/null; do
    echo "$(date +%s) $(heat_pkg) $(heat_sen)" >> "$out/temps.txt"
    if [ "$paused" = 0 ] && heat_hot; then kill -STOP "$pid" 2>/dev/null || true; paused=1; echo "freeze $(date +%s.%N) $(heat_now) state $(proc_state "$pid")" >> "$out/freezes.txt"; fi
    if [ "$paused" = 1 ] && heat_cool; then kill -CONT "$pid" 2>/dev/null || true; paused=0; echo "resume $(date +%s.%N) $(heat_now) state $(proc_state "$pid")" >> "$out/freezes.txt"; fi
    sleep 2
  done
  set +e; wait "$pid"; code=$?; set -e
  echo "player exit $code" | tee -a "$out/preflight.txt"
  python3 Tools/g2-bench-analyse.py "$out" | tee "$out/analysis.txt"
  return "$code"
}

heat_log_start "g2-bench $MODE"
systemd-inhibit --what=sleep:idle:handle-lid-switch --who=g2-bench --why="G2 benchmark" sleep infinity & INHIBIT=$!
trap 'kill "$INHIBIT" 2>/dev/null; heat_log_stop; power_restore' EXIT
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
