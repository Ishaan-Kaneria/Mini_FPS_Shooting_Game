#!/usr/bin/env bash
# The two-house acceptance test (2026-12-11), on the built two-house player (BuildBatch -kpTwoHouses):
#   run 1 (own HOME): a drink stored in House B only -> full quit -> open A first, then B: A empty, B one; Take one from B.
#   run 2 (own HOME): one drink in each house       -> full quit -> A exactly one, B exactly one.
# Each phase is its own player process, so "restart" is a real quit and relaunch.
#   Tools/kirana-two-house-test.sh <KesarKirana.x86_64> <out dir>
PLAYER="$1"; OUT="$2"; mkdir -p "$OUT"; fails=0
run() {   # run <home> <phase>
    local home="$OUT/$1" phase="$2"; mkdir -p "$home/profile"
    HOME="$home" timeout 180 "$PLAYER" -batchmode -nographics -logFile "$OUT/$phase.log" \
        -kpTest "$phase" -kpProfile "$home/profile" -kpOut "$OUT/$phase.txt"
    local rc=$?; echo "phase $phase: exit $rc"; [ $rc -ne 0 ] && fails=$((fails+1))
    [ -f "$OUT/$phase.txt" ] && grep -E "^(FAIL|SUMMARY)" "$OUT/$phase.txt"
}
run home_b twohouse_store_b
run home_b twohouse_check_b
run home_both twohouse_store_both
run home_both twohouse_check_both
cat "$OUT"/twohouse_*.txt > "$OUT/ALL_RESULTS.txt" 2>/dev/null
echo "two-house: $(grep -c '^PASS' "$OUT/ALL_RESULTS.txt") passed, $(grep -c '^FAIL' "$OUT/ALL_RESULTS.txt") failed, $fails phase(s) failed"
[ $fails -eq 0 ]
