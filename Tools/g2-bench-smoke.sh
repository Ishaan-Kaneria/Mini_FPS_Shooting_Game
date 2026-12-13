#!/usr/bin/env bash
# Studio-only smoke test of the G2 benchmark player (no GPU there): it boots each G2 scene headless, flies the route,
# holds the 60 fps cap, writes its JSON, and refuses to call a no-render run a result. Usage: Tools/g2-bench-smoke.sh [player]
set -uo pipefail
cd "$(dirname "$0")/.."
P="${1:-${FPSKIT_ROOT:-..}/Builds/${FPSKIT_JOB:-none}/FPSKitG2Bench.x86_64}"
[ -x "$P" ] || { echo "g2-bench-smoke: no player found"; exit 2; }
O="$(mktemp -d)"; ok=1
for m in B A; do
  timeout 120 "$P" -batchmode -nographics -logFile "$O/$m.log" -fpskitBench -fpskitBenchSmoke -fpskitBenchScene "$m" -fpskitBenchSeconds 10 -fpskitBenchOut "$O/$m.json"
  c=$?
  python3 - "$O/$m.json" "$m" "$c" <<'EOF' || ok=0
import json, sys
j = json.load(open(sys.argv[1])); m, c = sys.argv[2], int(sys.argv[3])
want = "WorldG2_A_UnityTerrain" if m == "A" else "WorldG2_B_MeshChunks"
good = c == 0 and j["status"].startswith("SMOKE") and j["scene"] == want and 450 <= j["framesLogged"] <= 660 and j["streaming"] == "not active"
print(f"g2-bench-smoke {m}: {'PASS' if good else 'FAIL'} exit {c}, {j['status']}, scene {j['scene']}, {j['framesLogged']} frames in {j['seconds']} s "
      f"(60 fps cap -> about 600), rendered {j['framesRendered']}, streaming {j['streaming']}, peak allocated {j['peakAllocatedBytes'] / 1048576:.0f} MB")
sys.exit(0 if good else 1)
EOF
done
# the guard: without the smoke flag a headless (no-render) run must be INVALID and exit 3
timeout 120 "$P" -batchmode -nographics -logFile "$O/inv.log" -fpskitBench -fpskitBenchSeconds 3 -fpskitBenchOut "$O/inv.json"; c=$?
if [ "$c" = 3 ] && grep -q INVALID "$O/inv.json"; then echo "g2-bench-smoke guard: PASS (no rendered frames -> INVALID, exit 3)"; else echo "g2-bench-smoke guard: FAIL (exit $c)"; ok=0; fi
grep -h "G2Benchmark" "$O"/*.log | cut -c1-300
rm -rf "$O"
[ "$ok" = 1 ]
