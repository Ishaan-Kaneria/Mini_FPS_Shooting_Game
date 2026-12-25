#!/bin/bash
set -eu
cd "$(dirname "$0")/../.."
ulimit -c 0
dir=$(mktemp -d)
echo "Preview log $dir/player.log"
export KESAR_PREVIEW_HOME="$dir"
source Tools/heat.sh
temp(){ local p="$(heat_pkg)" s="$(heat_sen)"; if [[ -z "$p" || "$s" -ge 75 || "$s" -lt 1 ]]; then echo 100000; else echo "$((p*1000))"; fi; }
[[ $(temp) -lt 80000 ]] || exit 1
taskset -c 8 Build/Kesar/Linux-LocalPlay/Play_Local.sh -batchmode -nographics -noaudio -job-worker-count 1 -localSmoke >"$dir/stdout" 2>&1 &
pid=$!
trap 'kill "$pid" 2>/dev/null || true' EXIT
for i in {1..90}; do
  if ! kill -0 "$pid" 2>/dev/null; then break; fi
  if [[ $(temp) -ge 85000 ]]; then echo "heat stop"; exit 2; fi
  sleep .5
done
if kill -0 "$pid" 2>/dev/null; then echo "timeout"; exit 3; fi
status=0
wait "$pid" || status=$?
trap - EXIT
grep -E 'LocalPlay|Exception|error|Unable to load' "$dir/player.log" | cut -c1-180 |head -24 || true
exit "$status"
