#!/usr/bin/env bash
# M4 world map: build the world, Kesar and the first neighbourhood from WorldPlan/layers, validate them, then draw
# maps A-D and the interactive page E. Outputs go to Build/WorldPlan/ (git-ignored, regenerable).
# Usage: Tools/worldmap/run.sh            build + validate + all maps + map.html
#        Tools/worldmap/run.sh --check    build + validate only (no drawing)
#        Tools/worldmap/run.sh --isolation  determinism + local-edit test on copies of the layers (Build/WorldPlan/ISOLATION.md)
#        Tools/worldmap/run.sh --baseline   build + validate, then compare with the frozen M4 baseline (WorldPlan/baseline)
#        Tools/worldmap/run.sh --tests      registry tests (seconds): frozen ids, retired ids never reissued
# The only tracked file a run may change is WorldPlan/layers/ids.json (new keys get new stable ids, WORLD-006).
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$here"
if [ ! -x .venv/bin/python ]; then
  echo "Creating Tools/worldmap/.venv (numpy, Pillow)..."
  python3 -m venv .venv
  .venv/bin/pip install --quiet -r requirements.txt
fi
py=.venv/bin/python
start=$(date +%s)
if [ "${1:-}" = "--isolation" ]; then
  exec $py wm_test_isolation.py
fi
if [ "${1:-}" = "--tests" ]; then
  exec $py wm_test_registry.py
fi
if [ "${1:-}" = "--baseline" ]; then
  $py wm_build.py
  exec $py wm_baseline.py --compare
fi
$py wm_build.py
if [ "${1:-}" != "--check" ]; then
  $py wm_render.py
  $py wm_html.py
fi
out="$(cd "$here/../.." && pwd)/Build/WorldPlan"
echo
grep -m1 '^Summary' "$out/VALIDATION.md" || true
echo "Report: $out/VALIDATION.md"
[ "${1:-}" != "--check" ] && echo "Maps:   $out/A_world_map.png ... $out/D3_neighbourhood_satellite.png; page: $out/map.html"
echo "Done in $(( $(date +%s) - start )) s."
