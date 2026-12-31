#!/usr/bin/env bash
# Waits for a cloud job without printing while it runs (one SSH round trip a minute), then prints its summary.
#   Tools/Cloud/cloud-wait.sh <id> [max minutes, default 240]
# Exit: 0 passed, 1 failed/cancelled/interrupted, 124 still running at the limit, 255 Studio unreachable.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
id="${1:?job id}"; max=$(( ${2:-240} * 60 )); t0=$(date +%s); misses=0
while :; do
  set +e; line=$(job status "$id" 2>/dev/null); rc=$?; set -e
  if [ "$rc" = 255 ]; then misses=$((misses + 1)); [ "$misses" -ge 5 ] && { echo "cloud: Studio unreachable 5 times in a row" >&2; exit 255; }
  else misses=0
    case "$(echo "$line" | head -1 | awk '{print $2}')" in
      running|queued) ;;
      passed) echo "$line"; exit 0 ;;
      *) echo "$line"; exit 1 ;;
    esac
  fi
  [ $(( $(date +%s) - t0 )) -ge "$max" ] && { echo "$line" | head -1; exit 124; }
  sleep 60
done
