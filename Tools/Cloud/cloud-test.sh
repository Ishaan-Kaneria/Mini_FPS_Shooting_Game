#!/usr/bin/env bash
# Headless checks on the Studio, one Unity process each, in one job (sync first).
#   Tools/Cloud/cloud-test.sh [--wait] [Verify...]     default: the quick set below
# Only checks that run locally WITHOUT UNITY_GRAPHICS=1 belong here (Docs/CLOUD_DEVELOPMENT.md "What runs where").
# Checks that borrow his real save (VerifyWorldFlow, continue-test.sh) find none on the Studio and use isolated data there.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
wait=(); [ "${1:-}" = "--wait" ] && { wait=(--wait); shift; }
QUICK=(CompileCheck VerifyStatics VerifyControls VerifyLevels VerifyStore VerifyRosters VerifySaveRename)
[ $# -gt 0 ] || set -- "${QUICK[@]}"
m=(); for v in "$@"; do m+=("FPSKitBatch.$v"); done
exec "$(dirname "$0")/cloud-unity.sh" "${wait[@]}" test "${m[@]}"
