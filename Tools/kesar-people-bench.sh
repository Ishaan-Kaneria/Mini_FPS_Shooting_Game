#!/usr/bin/env bash
# Kesar rendered people benchmark (Ishaan 2026-12-23, M1/M3): PREPARED, NOT RUN. A laptop run needs his scheduling approval, so this
# refuses to start unless FPSKIT_BENCH_APPROVED=yes is set for that one run. Same heat rules as Tools/g2-bench.sh.
#
#   FPSKIT_BENCH_APPROVED=yes Tools/kesar-people-bench.sh <Kesar player folder> [seconds per run, default 45]
#
# Runs   every place (bazaar, residential, quiet edge, a drive along Station Road through a populated street) x every count (approved =
#        the tier's own 8/16/24 fallback, then 16, 32, 48, 64: NPC-013's experimental counts), one player process each, identical places and
#        facings (KesarSaveStage.Bench). Windowed 1280x720, Medium tier as the player last chose, 30 fps cap (FPSKIT_BENCH_CAP, at most 60).
# Heat   preflight before every run: mains, CPU package below FPSKIT_BENCH_START_BELOW (default 80) C, board below 68 C, no Unity or other
#        player, load below 2. The guard freezes the player at package 95 C / board 75 C and lets it go below 80 / 68 C (Tools/heat.sh);
#        a frozen run is reported and the benchmark STOPS (his rule: report and stop, no reruns).
# Output Build/KesarBench/<time>/bench.jsonl (one line per run: fps average and 1% low, CPU and GPU ms, memory, draws, triangles,
#        animation and navigation ms, visible people, 50 ms hitches, tile loads), each run's player.log, temps.txt, freezes.txt.
set -euo pipefail
cd "$(dirname "$0")/.."
DIR="${1:?usage: FPSKIT_BENCH_APPROVED=yes Tools/kesar-people-bench.sh <Kesar player folder> [seconds]}"; SECS="${2:-45}"
[ "${FPSKIT_BENCH_APPROVED:-}" = yes ] || { echo "kesar-people-bench: refused: a laptop benchmark needs Ishaan's approval for this run (FPSKIT_BENCH_APPROVED=yes)"; exit 2; }
PLAYER="$DIR/Kesar.x86_64"; [ -x "$PLAYER" ] || { echo "kesar-people-bench: no player at $PLAYER"; exit 2; }
. Tools/heat.sh
START_BELOW="${FPSKIT_BENCH_START_BELOW:-80}"; CAP="${FPSKIT_BENCH_CAP:-30}"; [ "$CAP" -le 60 ] || CAP=60
RUN="Build/KesarBench/$(date +%Y%m%d-%H%M%S)"; mkdir -p "$RUN"; HOMEDIR="$RUN/home"; mkdir -p "$HOMEDIR"   # its own HOME: his save is never touched
PLAYER_REAL="$(readlink -f "$PLAYER")"
players_running() { local e; for e in /proc/[0-9]*/exe; do readlink "$e" 2>/dev/null; done | grep '\.x86_64$' | sort -u | tr '\n' ' '; }
proc_state() { sed 's/.*) //' "/proc/$1/stat" 2>/dev/null | cut -d' ' -f1; }

preflight() {
  local out="$1" online=0 p s load
  fail() { echo "kesar-people-bench: preflight failed: $*" | tee -a "$out/preflight.txt"; exit 4; }
  for f in /sys/class/power_supply/*/online; do [ -f "$f" ] && [ "$(cat "$f")" = 1 ] && online=1; done
  [ "$online" = 1 ] || fail "not on mains"
  for i in $(seq 1 60); do p="$(heat_pkg)"; [ -n "$p" ] && [ "$p" -lt "$START_BELOW" ] && break; sleep 10; done   # cool down between runs, at most 10 min
  p="$(heat_pkg)"; s="$(heat_sen)"
  [ -n "$p" ] && [ "$p" -lt "$START_BELOW" ] || fail "CPU package ${p:-unknown} C (start below $START_BELOW)"
  [ "$s" -lt 68 ] || fail "board sensor $s C (start below 68)"
  pgrep -x Unity >/dev/null && fail "the Unity editor is running"
  [ -z "$(players_running)" ] || fail "another player is running: $(players_running)"
  load="$(cut -d' ' -f1 /proc/loadavg)"; awk -v l="$load" 'BEGIN{exit !(l < 2.0)}' || fail "load average $load"
  echo "preflight OK $(date '+%F %T'): $(heat_now), load $load" >> "$out/preflight.txt"
}

run_one() {  # $1 place, $2 count
  local out="$RUN/$1-$2" pid paused=0 code
  mkdir -p "$out"; preflight "$out"
  HOME="$HOMEDIR" "$PLAYER" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/player.log" \
    -kesarSaveTest "$out" "wait 2;bench $1 $2 $SECS" -kesarBenchCap "$CAP" &
  pid=$!; sleep 1
  if [ "$(readlink "/proc/$pid/exe" 2>/dev/null)" != "$PLAYER_REAL" ]; then echo "guard cannot confirm the player: refusing" | tee -a "$out/preflight.txt"; kill "$pid" 2>/dev/null; return 7; fi
  : > "$out/freezes.txt"; : > "$out/temps.txt"
  while kill -0 "$pid" 2>/dev/null; do
    echo "$(date +%s) $(heat_pkg) $(heat_sen)" >> "$out/temps.txt"
    if [ "$paused" = 0 ] && heat_hot; then kill -STOP "$pid" 2>/dev/null || true; paused=1; echo "freeze $(date +%s.%N) $(heat_now)" >> "$out/freezes.txt"; fi
    if [ "$paused" = 1 ] && heat_cool; then kill -CONT "$pid" 2>/dev/null || true; paused=0; echo "resume $(date +%s.%N) $(heat_now)" >> "$out/freezes.txt"; fi
    sleep 2
  done
  set +e; wait "$pid"; code=$?; set -e
  [ -f "$out/bench.jsonl" ] && cat "$out/bench.jsonl" >> "$RUN/bench.jsonl"
  if grep -q '^freeze' "$out/freezes.txt"; then echo "kesar-people-bench: the heat guard froze $1 $2: stopping (report and stop)" | tee "$RUN/stopped.txt"; exit 5; fi
  [ -f "$out/bench.jsonl" ] || { echo "kesar-people-bench: $1 $2 wrote no measurement (player exit $code): stopping" | tee "$RUN/stopped.txt"; exit 3; }
}

heat_log_start "kesar-people-bench"
systemd-inhibit --what=sleep:idle:handle-lid-switch --who=kesar-people-bench --why="Kesar people benchmark" sleep infinity & INHIBIT=$!
trap 'kill "$INHIBIT" 2>/dev/null; heat_log_stop; power_restore' EXIT
for place in bazaar residential quiet drive; do for count in approved 16 32 48 64; do run_one "$place" "$count"; done; done
echo "kesar-people-bench: done, $(wc -l < "$RUN/bench.jsonl") runs in $RUN/bench.jsonl"
