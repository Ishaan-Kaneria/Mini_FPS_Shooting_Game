#!/usr/bin/env bash
# Every double bed in the final building blends against the collider boxes Unity will use (Tools/blender/bed_preflight.py).
# Usage: Tools/bed-preflight.sh <out.jsonl>   (one Blender process per blend, under the shared Blender lock)
set -u
OUT=${1:-Build/Inspection/bed_preflight.jsonl}; : > "$OUT"
LOCK=/run/user/$(id -u)/fpskit-blender.lock
for d in BuildingApproval/KesarFinishPass_v1/SHOPS/*/ BuildingApproval/KesarFinishPass_v1/HOMES/*/ BuildingApproval/KesarFinishPass_v1/BUNGALOW/; do
  b=$(ls "$d"MODEL/*.blend 2>/dev/null | grep -v '\.blend1$' | head -1); [ -n "$b" ] || continue
  lay="$d"PLANS/layout.json; [ -f "$lay" ] || continue
  flock "$LOCK" bash Tools/blender-batch.sh --background --factory-startup "$b" --python Tools/blender/bed_preflight.py -- "$lay" "$(basename "$d")" 2>&1 \
    | grep -E '^BEDJSON' | sed 's/^BEDJSON //' >> "$OUT"
done
python3 -c "
import json,sys
R=[json.loads(l) for l in open('$OUT')]
print(f'{sum(r.get(\"ok\",False) for r in R)}/{len(R)} beds pass')"
