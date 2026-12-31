#!/usr/bin/env bash
# Starts any batch method on the Studio as one detached job and returns at once (the job survives this SSH session).
#   Tools/Cloud/cloud-unity.sh <kind> <Method>... [-- <unity args>]
#   Tools/Cloud/cloud-unity.sh compile FPSKitBatch.CompileCheck
#   Tools/Cloud/cloud-unity.sh verify FPSKitBatch.VerifyLevels FPSKitBatch.VerifyStore
# Methods run in order, one Unity process each, -nographics; the first failure ends the job. @JOB@/@ROOT@ in the args become
# the job id and ~/FPSKitCloud. Sync first (cloud-sync.sh); this never syncs on its own. --wait follows it to the end.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
refuse_if_local_editor
WAIT=0; [ "${1:-}" = "--wait" ] && { WAIT=1; shift; }
[ $# -ge 2 ] || { sed -n '2,8p' "$0"; exit 2; }
q=(); for a in "$@"; do q+=("$(printf '%q' "$a")"); done
set +e; out=$(job start "${q[@]}"); rc=$?; set -e
echo "$out"
[ "$rc" = 0 ] || exit "$rc"
id=$(echo "$out" | tail -1)
echo "cloud: job $id started; Tools/Cloud/cloud-logs.sh $id   |   Tools/Cloud/cloud-stop.sh $id"
[ "$WAIT" = 1 ] && exec "$(dirname "$0")/cloud-wait.sh" "$id"
exit 0
