#!/usr/bin/env bash
# Waits for a Studio job, then copies its per-job results to the laptop at once (lane I P1, 2026-12-24: results must not sit
# unread on the Studio). Usage: Tools/Cloud/kesar-wait-fetch.sh <job id> [minutes]
# Copies Build/Kesar/per-job/ (the job's own result copies) and the job's step logs into Build/Kesar/per-job/<job id>/.
set -u
J="${1:?job id}"; M="${2:-300}"; cd "$(dirname "$0")/../.."
. Tools/Cloud/common.sh
Tools/Cloud/cloud-wait.sh "$J" "$M"; code=$?
mkdir -p "Build/Kesar/per-job/$J"
rsync -t -e "ssh ${SSH_OPTS[*]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Project/Build/Kesar/per-job/" "Build/Kesar/per-job/" -r 2>/dev/null || echo "per-job: nothing to copy"
rsync -t -e "ssh ${SSH_OPTS[*]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Logs/$J-*.log" "Build/Kesar/per-job/$J/" 2>/dev/null || echo "logs: nothing to copy"
echo "copied to Build/Kesar/per-job/ ($(ls "Build/Kesar/per-job/$J" | wc -l) logs)"
exit $code
