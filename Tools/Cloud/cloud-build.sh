#!/usr/bin/env bash
# A player build on the Studio, from the synced copy (sync first).
#   Tools/Cloud/cloud-build.sh linux [menu|desert|settings|<scene paths, comma separated>] [--dev] [--wait]
#   Tools/Cloud/cloud-build.sh android ...      (needs the Android module, SDK, NDK and JDK on the Studio: not installed yet)
# Output: ~/FPSKitCloud/Builds/<job>/ and Reports/<job>.json; bring it home with Tools/Cloud/cloud-fetch.sh <job>.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
target="${1:-}"; shift || true
case "$target" in linux) m=FPSKitCloudBuild.Linux ;; android) m=FPSKitCloudBuild.Android ;; *) sed -n '2,6p' "$0"; exit 2 ;; esac
scenes=menu; extra=(); wait=()
for a in "$@"; do case "$a" in --dev) extra+=(-fpskitDev) ;; --wait) wait=(--wait) ;; *) scenes="$a" ;; esac; done
exec "$(dirname "$0")/cloud-unity.sh" "${wait[@]}" "build-$target" "$m" -- -fpskitScenes "$scenes" -fpskitOut "@ROOT@/Builds/@JOB@" -fpskitReport "@ROOT@/Reports/@JOB@.json" "${extra[@]}"
