#!/usr/bin/env bash
# Opens or closes the laptop window for Blender jobs (Tools/blender-batch.sh refuses outside it).
# Only on Ishaan's word that the laptop is available. Usage: Tools/blender-window.sh open MINUTES | close | status
set -uo pipefail
F="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/Build/Perf/blender-window"
mkdir -p "$(dirname "$F")"
case "${1:-status}" in
  open)  m="${2:?minutes}"; echo $(( $(date +%s) + m * 60 )) > "$F"; echo "window open until $(date -d @"$(cat "$F")" '+%F %T')" ;;
  close) rm -f "$F"; echo "window closed" ;;
  *)     if [ -f "$F" ] && [ "$(date +%s)" -lt "$(cat "$F")" ]; then echo "open until $(date -d @"$(cat "$F")" '+%F %T')"; else echo "closed"; fi ;;
esac
