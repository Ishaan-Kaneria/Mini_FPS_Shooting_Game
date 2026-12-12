#!/usr/bin/env bash
# The Kesar kirana prototype's automated checks on a built Linux player (KiranaProtoTests): the ledger rules, the reach
# checks in the real scene, and one shopping trip cut by three full quits and relaunches (after the pickup, after the
# unpaid exit, after payment). Every run gets its own HOME, so the profile, Unity's prefs and logs are isolated from
# any real save; nothing outside <out> is written.
#   Tools/kirana-proto-test.sh <KesarKirana.x86_64> <out-folder>
set -uo pipefail
PLAYER="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"; OUT="$(mkdir -p "$2" && cd "$2" && pwd)"
fails=0
run() {   # run <home> <phase>
    local home="$OUT/$1" phase="$2"
    mkdir -p "$home"
    HOME="$home" timeout 180 "$PLAYER" -batchmode -nographics -logFile "$OUT/$phase.log" \
        -kpTest "$phase" -kpProfile "$home/profile" -kpOut "$OUT/$phase.txt"
    local rc=$?
    echo "phase $phase: exit $rc"
    [ -f "$OUT/$phase.txt" ] && grep -E "^(FAIL|SUMMARY)" "$OUT/$phase.txt"
    [ $rc -eq 0 ] || fails=$((fails + 1))
}
run home_logic logic
run home_scene scene
for p in pickup after_pickup after_exit after_payment; do run home_trip "$p"; done
for p in row after_row; do run home_row "$p"; done
if [ "${KP_STORAGE:-0}" = 1 ]; then          # the 2026-12-11 review build (home fridge, dashboard)
    run home_storage_logic storage_logic
    for p in store_trip after_store; do run home_store "$p"; done
    run home_second second_profile
    cp "$OUT/home_store/profile/kirana_profile.json" "$OUT/store_profile_final.json" 2>/dev/null
fi
cp "$OUT/home_trip/profile/kirana_profile.json" "$OUT/trip_profile_final.json" 2>/dev/null
cat "$OUT"/*.txt > "$OUT/ALL_RESULTS.txt"
echo "kirana-proto-test: $(grep -c '^PASS' "$OUT/ALL_RESULTS.txt") passed, $(grep -c '^FAIL' "$OUT/ALL_RESULTS.txt") failed, $fails phase(s) failed"
exit $fails
