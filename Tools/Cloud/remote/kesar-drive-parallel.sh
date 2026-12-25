#!/usr/bin/env bash
# EXPERIMENT (Ishaan 2026-12-25): the drive parts at 60, 30 and 15 fps side by side on the Studio, each in a work folder of its own
# (Build/Kesar/save-test-<fps>: own HOME, save and results; kesar-save.sh KS_WORK), with nothing else changed: the same player, routes,
# limits, timeouts and real-time play. Not adopted until its frame pacing, isolation, memory, CPU and results are shown to match the
# sequential runs (each drive's KS-DRIVE-STATS line carries its achieved fps, worst frame and late frames).
#   kesar-drive-parallel.sh <tag> [rates]     tag: names the per-job copies (Build/Kesar/per-job/<tag>-drive<fps>-par-results.txt)
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../../.." || exit 1
TAG="${1:?tag}"; RATES="${2:-60 30 15}"; mkdir -p Build/Kesar/per-job; P=Build/Kesar/per-job
declare -A PID; T0=$(date +%s)
for f in $RATES; do
  KS_WORK="save-test-$f" bash Tools/Cloud/remote/kesar-save.sh "drive$f" > "$P/$TAG-drive$f-par-console.txt" 2>&1 &
  PID[$f]=$!; echo "[par] drive$f started, pid ${PID[$f]}"
done
# the whole machine while they run: load, free memory, our players' CPU (every 15 s)
( while :; do echo "$(date +%T) load $(cut -d' ' -f1-3 /proc/loadavg) mem_avail_mb $(( $(grep MemAvailable /proc/meminfo | awk '{print $2}') / 1024 )) players: $(ps -eo args=,%cpu=,rss= | grep "[K]esar.x86_64" | awk '{w="?"; if (match($0, /save-test-[0-9]+/)) w=substr($0, RSTART, RLENGTH); printf "[%s cpu %s%% rss %d MB] ", w, $(NF-1), $NF/1024}')"; sleep 15; done ) > "$P/$TAG-par-machine.txt" 2>&1 &
MON=$!
rc=0
for f in $RATES; do
  wait "${PID[$f]}"; c=$?; [ $c -ne 0 ] && rc=1
  cp "Build/Kesar/save-test-$f/out/results.txt" "$P/$TAG-drive$f-par-results.txt" 2>/dev/null
  echo "[par] drive$f exit $c after $(( $(date +%s) - T0 )) s, $(grep -c '^PASS' "$P/$TAG-drive$f-par-results.txt" 2>/dev/null) pass, $(grep -c '^FAIL' "$P/$TAG-drive$f-par-results.txt" 2>/dev/null) fail"
done
kill "$MON" 2>/dev/null
exit $rc
