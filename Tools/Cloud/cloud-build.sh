#!/usr/bin/env bash
# A player build on the Studio, from the synced copy (sync first).
#   Tools/Cloud/cloud-build.sh linux [menu|desert|settings|<scene paths, comma separated>] [--dev] [--wait]
#   Tools/Cloud/cloud-build.sh android ...      (Android module, SDK, NDK, JDK and CMake installed by remote/install-android.sh; check the APK with remote/verify-apk.sh)
#   Tools/Cloud/cloud-build.sh android-play ["District,..."]   the playable phone APK: touch controls, named districts only (default Industrial Warehouse)
# Output: ~/FPSKitCloud/Builds/<job>/ and Reports/<job>.json; bring it home with Tools/Cloud/cloud-fetch.sh <job>.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
target="${1:-}"; shift || true
case "$target" in linux) m=FPSKitCloudBuild.Linux ;; android) m=FPSKitCloudBuild.Android ;; android-play) m=FPSKitBatch.BuildAndroid ;; *) sed -n '2,6p' "$0"; exit 2 ;; esac
scenes=menu; extra=(); wait=()
for a in "$@"; do case "$a" in --dev) extra+=(-fpskitDev) ;; --wait) wait=(--wait) ;; *) scenes="$a" ;; esac; done
if [ "$target" = android-play ]; then
  # The playable phone build (FPSKitBatch.BuildAndroid): touch layer on staged copies, the real Android settings, an APK,
  # only the named districts (default: Industrial Warehouse; never the whole world). Check: bin/verify-apk.sh on the APK.
  [ "$scenes" = menu ] && scenes="Industrial Warehouse"
  exec "$(dirname "$0")/cloud-unity.sh" "${wait[@]}" "build-android-play" "$m" -- -buildTarget Android -fpskitApk \
       -fpskitDistricts "$scenes" -fpskitOutput "@ROOT@/Builds/@JOB@/FPSKit.apk"
fi
exec "$(dirname "$0")/cloud-unity.sh" "${wait[@]}" "build-$target" "$m" -- -fpskitScenes "$scenes" -fpskitOut "@ROOT@/Builds/@JOB@" -fpskitReport "@ROOT@/Reports/@JOB@.json" "${extra[@]}"
