#!/usr/bin/env bash
# Dry test of local-check.sh's heat guard (2026-12-27): no Unity, no game. A stand-in "player" (a two-line script named Kesar.x86_64)
# and a temperature read from a file the test writes. Three cases: cools after a freeze (the run goes on), never cools (the run is
# stopped as a cooling fault), passes the kill limit (the run is stopped). Each must end the way it says, within seconds.
set -u; cd "$(dirname "$0")/.."; T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
mkdir -p "$T/p"; printf '#!/usr/bin/env bash\nsleep 40\n' > "$T/p/Kesar.x86_64"; printf '#!/usr/bin/env bash\nexec bash "$(dirname "$0")/Kesar.x86_64"\n' > "$T/p/Play_Kesar.sh"; chmod +x "$T/p/Play_Kesar.sh" "$T/p/Kesar.x86_64"
ok=0; bad=0
run() {  # name, script of temperatures "seconds:temp ...", expect stopped|ran
  local name=$1 plan=$2 want=$3 f="$T/t-$1" w="heatguard-$1"; echo 50 > "$f"; rm -rf "Build/Kesar/$w"
  ( for step in $plan; do sleep "${step%%:*}"; echo "${step##*:}" > "$f"; done ) &
  local t0=$(date +%s)
  LOCAL_BATTERY_OK=1 LOCAL_TEMP_FILE="$f" LOCAL_HOT=90 LOCAL_COOL=80 LOCAL_KILL=100 LOCAL_FREEZE_MAX=6 PLAY_TIMEOUT=40 timeout 120 bash Tools/local-check.sh "$T/p" "rhd" "$w" > "$T/out-$name" 2>&1
  local took=$(( $(date +%s) - t0 )) got=ran
  [ -s "Build/Kesar/$w/heat.log" ] || got="never-ran ($(head -1 "$T/out-$name"))"
  [ "$got" = ran ] && grep -q 'STOPPED THE RUN' "Build/Kesar/$w/heat.log" 2>/dev/null && got=stopped
  if [ "$got" = "$want" ]; then ok=$((ok+1)); echo "PASS heat guard $name: $got in $took s ($(grep -E 'FROZEN|RESUMED|KILLED|STOPPED' "Build/Kesar/$w/heat.log" | tr '\n' ' ' | cut -c1-200))"
  else bad=$((bad+1)); echo "FAIL heat guard $name: $got, expected $want ($took s)"; fi
  wait; rm -rf "Build/Kesar/$w"
}
run cools  "2:95 3:75" ran                    # freezes, cools in 3 s, resumes: the run goes on
run stuck  "2:95" stopped                     # freezes and never cools: a cooling fault, the run stopped after 6 s
run kill   "2:95 2:101" stopped               # past the kill limit: killed and the run stopped
pgrep -f "$T/p/Kesar.x86_64" > /dev/null && { echo "FAIL heat guard: the stand-in player is still running"; bad=$((bad+1)); pkill -f "$T/p/Kesar.x86_64"; }
echo "heat guard: $ok passed, $bad failed"; [ $bad = 0 ]
