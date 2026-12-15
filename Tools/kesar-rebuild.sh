#!/usr/bin/env bash
# The one command that rebuilds Kesar (main scene + nine tiles) on the Studio from the map and WorldPlan/kesar_changes.json, then
# brings it home. Nothing heavy runs on this laptop.
#   Tools/kesar-rebuild.sh            scene only
#   Tools/kesar-rebuild.sh --build    scene and Linux player
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."; . Tools/Cloud/common.sh
Tools/Cloud/cloud-sync.sh
STEPS="FPSKitBatch.RebuildKesar"; [ "${1:-}" = --build ] && STEPS="$STEPS FPSKitBatch.BuildKesarLinux"
OUT=$(ssh "${SSH_OPTS[@]}" "$FPSKIT_CLOUD_HOST" "cd $REMOTE_ROOT/Project && $REMOTE_ROOT/bin/fpskit-job.sh start kesar $STEPS -- -buildTarget Linux64"); echo "$OUT"
JOB=$(echo "$OUT" | grep -oE '[0-9]{8}-[0-9]{6}-kesar' | tail -1); [ -n "$JOB" ] || exit 1
Tools/Cloud/cloud-wait.sh "$JOB"
Tools/kesar-fetch.sh "$@"
