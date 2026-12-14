#!/usr/bin/env bash
# D Shop-House pilot, headless part (Studio job step, CPU only; nothing is rendered): runs the two Linux pilot players built
# with collision prebaking off and on, three times each, with their own HOME, and records wall time to exit, start-up to
# the scene's first Start, peak resident memory (VmHWM, sampled), the collision probes and the player's own memory figures.
#   Tools/dpilot-run.sh <folder with prebake-off/ and prebake-on/>
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
D="$(readlink -f "${1:-Build/DPilot}")"
OUT="$D/runs"; mkdir -p "$OUT"; R="$OUT/summary.txt"; : > "$R"
for tag in prebake-off prebake-on; do
  BIN="$D/$tag/DPilot.x86_64"; [ -x "$BIN" ] || { echo "FAIL $tag: no player at $BIN" | tee -a "$R"; continue; }
  du -sb "$D/$tag" | awk -v t=$tag '{printf "info %s: player folder %.1f MB\n", t, $1/1048576}' | tee -a "$R"
  for i in 1 2 3; do
    H="$OUT/$tag-$i"; mkdir -p "$H/home"
    t0=$(date +%s.%N)
    HOME="$H/home" XDG_CONFIG_HOME="$H/home/.config" \
      "$BIN" -batchmode -nographics -fpskitPilotHeadless -fpskitPilotOut "$H/bench.json" -logFile "$H/player.log" < /dev/null > /dev/null 2>&1 &
    PID=$!; hwm=0
    for ((k = 0; k < 1200; k++)); do
      v=$(awk '/^VmHWM/ {print int($2/1024)}' /proc/$PID/status 2>/dev/null || true); [ -n "$v" ] && hwm=$v
      kill -0 $PID 2>/dev/null || break; sleep 0.1
    done
    kill -0 $PID 2>/dev/null && { echo "FAIL $tag #$i: still running after 120 s (killed)" | tee -a "$R"; kill -9 $PID; }
    wait $PID; code=$?; t1=$(date +%s.%N)
    load=$(python3 -c "import json;d=json.load(open('$H/bench.json'));print(round(d['sceneLoadMs']),d['probesOk'],len(d['probes']),d['allocMB'],d['reservedMB'])" 2>/dev/null || echo "n/a")
    [ "$load" = "n/a" ] && echo "FAIL $tag #$i: no bench result (exit $code)" | tee -a "$R"
    echo "run $tag #$i: exit $code, wall $(python3 -c "print(round($t1-$t0,2))") s, peak RSS ${hwm} MB, [startup ms, probes ok, probes, alloc MB, reserved MB] = $load" | tee -a "$R"
    grep -aE "Exception|Crash!!!|Segmentation fault" "$H/player.log" 2>/dev/null | head -3 | sed "s/^/  log: /" | tee -a "$R"
  done
done
grep -q "^FAIL" "$R" && exit 1 || exit 0
