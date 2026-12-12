#!/usr/bin/env bash
# M1.25 equal-condition benchmark (Docs/ASSET_OPTIMIZATION.md "Pilot"). One release build (FPSKitBatch.BuildOptBench:
# menu, Desert Outpost and its rooms, the streamed patch's base and four tiles) runs, one at a time and each from the same
# cool start, on mains, Medium tier, 1920x1080, Vulkan:
#   whole   isolated / integrated  : WalkProbe on DesertOutpost as the open world
#   stream  isolated / integrated  : WalkProbe on DesertStream_Base (same coordinates, same route, crossing tile edges)
#   resident census (menu, enter, gameplay, tile, menu-return) on both scenes: ResidentProbe
# Isolated = population and autosave off; integrated = both on (autosave every 20 s).
# His save folder (~/.config/unity3d/DefaultCompany/Mini_FPS_Shooting_Game: PlayerPrefs and world.json) is copied first and
# put back after every run, whatever happens: the player build shares it with his game.
#   usage: Tools/opt-bench.sh <tag> [runs...]   runs default: whole-iso whole-int stream-iso stream-int res-whole res-stream
cd "$(dirname "$0")/.."
. Tools/heat.sh
power_balanced
TAG="${1:?tag (before, after)}"; shift
RUNS=("$@"); [ $# -eq 0 ] && RUNS=(whole-iso whole-int stream-iso stream-int res-whole res-stream)
BIN="${BENCH_BIN:-Build/Perf/optbench/FPSKitOptBench.x86_64}"
[ -x "$BIN" ] || { echo "no build at $BIN: run Tools/unity-batch.sh FPSKitBatch.BuildOptBench"; exit 1; }
SAVE="$HOME/.config/unity3d/DefaultCompany/Mini_FPS_Shooting_Game"
BACKUP="$PWD/Build/AssetOptimization/save-backup-$TAG"
OUTDIR="$PWD/Build/AssetOptimization/bench/$TAG"
mkdir -p "$OUTDIR"
rm -rf "$BACKUP"; mkdir -p "$BACKUP"; cp -a "$SAVE/." "$BACKUP/"
restore() { rm -rf "$SAVE"; mkdir -p "$SAVE"; cp -a "$BACKUP/." "$SAVE/"; }
heat_log_start "opt-bench $TAG"
trap 'restore; heat_log_stop; power_restore' EXIT
cpu_temp() { sensors 2>/dev/null | grep 'Package id' | grep -o '+[0-9]*' | head -1 | tr -d + || true; }
power() { [ "$(cat /sys/class/power_supply/ADP1/online 2>/dev/null)" = "1" ] && echo "mains" || echo "BATTERY"; }
if [ "$(power)" = "BATTERY" ]; then echo "opt-bench: refused: on battery; plug in" >&2; exit 3; fi
for RUN in "${RUNS[@]}"; do
  case "$RUN" in
    whole-iso)  ARGS=(-fpskitwalk "$OUTDIR/$RUN.txt" -fpskitscene DesertOutpost -fpskitworld -fpskitquiet); OUT="$OUTDIR/$RUN.txt" ;;
    whole-int)  ARGS=(-fpskitwalk "$OUTDIR/$RUN.txt" -fpskitscene DesertOutpost -fpskitworld); OUT="$OUTDIR/$RUN.txt" ;;
    stream-iso) ARGS=(-fpskitwalk "$OUTDIR/$RUN.txt" -fpskitscene DesertStream_Base -fpskitworld -fpskitquiet); OUT="$OUTDIR/$RUN.txt" ;;
    stream-int) ARGS=(-fpskitwalk "$OUTDIR/$RUN.txt" -fpskitscene DesertStream_Base -fpskitworld); OUT="$OUTDIR/$RUN.txt" ;;
    res-whole)  ARGS=(-fpskitresident "$OUTDIR/$RUN" -fpskitscene DesertOutpost); OUT="$OUTDIR/$RUN/summary.txt" ;;
    res-stream) ARGS=(-fpskitresident "$OUTDIR/$RUN" -fpskitscene DesertStream_Base); OUT="$OUTDIR/$RUN/summary.txt" ;;
    *) echo "unknown run $RUN"; continue ;;
  esac
  restore
  rm -f "$OUT"
  until { [ "$(cpu_temp)" = "" ] || [ "$(cpu_temp)" -lt 70 ]; } && heat_cool; do sleep 10; done
  echo "opt-bench: $TAG $RUN (cpu $(cpu_temp) C, board $(heat_sen) C, $(power))"
  "$BIN" -screen-width 1920 -screen-height 1080 -screen-fullscreen 1 -force-vulkan -logFile "$OUTDIR/$RUN.log" \
         -fpskitquality Medium "${ARGS[@]}" &
  PID=$!; MAX=0; SEN=0; HOT=0
  for i in $(seq 1 450); do
    [ -f "$OUT" ] && break; kill -0 $PID 2>/dev/null || break
    t="$(cpu_temp)"; [ -n "$t" ] && [ "$t" -gt "$MAX" ] && MAX=$t
    b="$(heat_sen)"; [ "$b" -gt "$SEN" ] && SEN=$b
    if heat_sen_hot; then HOT=1; break; fi
    sleep 2
  done
  sleep 3; kill $PID 2>/dev/null || true; wait $PID 2>/dev/null || true
  if [ "$HOT" = 1 ]; then echo "opt-bench: $RUN stopped for heat ($(heat_now))"; echo "stopped for heat" >> "$OUTDIR/$RUN.heat"; continue; fi
  if [ -f "$OUT" ]; then echo "cpu package max ${MAX} C, board sensors max ${SEN} C during the run, on $(power)" >> "$OUT"; else echo "opt-bench: no report for $RUN; see $OUTDIR/$RUN.log"; fi
done
restore
echo "opt-bench: done; his save folder restored"
