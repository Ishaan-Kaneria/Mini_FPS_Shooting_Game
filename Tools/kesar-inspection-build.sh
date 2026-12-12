#!/usr/bin/env bash
# Kesar inspection walkthrough: the whole pipeline, generators to a runnable Linux build (Inspection v5, 2026-12-10).
#
#   Tools/kesar-inspection-build.sh [--skip-blender] [--out Build/Inspection/v5]
#
# 1. the shop atlas (English only), every building blend (building_model.py --interior-lib: shared bath kit, back-to-wall
#    fixtures and furniture, trade stock, coplanar resolver), the bungalow's finished copy;
# 2. a coplanar audit of every blend (Build/Inspection/coplanar/<blend>.json);
# 3. the FBX/JSON exports and the manifest (inspection_set.py, then --manifest-only: the manifest must follow the exports);
# 4. the Unity build on the Lightning Studio (Tools/Cloud, Docs/CLOUD_DEVELOPMENT.md) with the kirana/shop checks
#    (Tools/kirana-proto-test.sh) run there against the new player;
# 5. the fetched build copied to --out, launcher included (Play_KesarInspection.sh).
# Blender jobs run one at a time under the shared lock and wait while the CPU is above 88 C. Never commits anything.
set -euo pipefail
cd "$(dirname "$0")/.."
OUT=Build/Inspection/v5
SKIP=0
while [ $# -gt 0 ]; do
  case "$1" in
    --skip-blender) SKIP=1 ;;
    --blender-only) BONLY=1 ;;
    --out) OUT="$2"; shift ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
  shift
done
LOGS=Build/Inspection/logs; mkdir -p "$LOGS" Build/Inspection/coplanar
LOCK=/run/user/$(id -u)/fpskit-blender.lock
cool() { while [ "$(sensors 2>/dev/null | awk '/Package id/{gsub(/[+°C]/,"",$4); print int($4)}' || echo 0)" -gt 88 ]; do sleep 30; done; }
blender() { cool; flock "$LOCK" bash Tools/blender-batch.sh --background --factory-startup --threads 2 "$@"; }

if [ $SKIP -eq 0 ]; then
  python3 -I Tools/blender/shop_atlas.py >"$LOGS/atlas.log"
  python3 -I - <<'PY'
from PIL import Image
a = Image.open('BuildingApproval/InteriorLibrary_v1/ATLAS/ShopAtlas_v2.png'); a.crop((0, 0, 1024, 1024)).save('BuildingApproval/InteriorLibrary_v1/ATLAS/ShopAtlas_v1.png')
PY
  for d in BuildingApproval/KesarFinishPass_v1/SHOPS/*/ BuildingApproval/KesarFinishPass_v1/HOMES/*/; do
    n=$(basename "$d")
    blender --python Tools/blender/building_model.py -- "$d" --no-render --interior-lib >"$LOGS/model_$n.log" 2>&1
    if grep -q Traceback "$LOGS/model_$n.log"; then echo "FAILED $n (see $LOGS/model_$n.log)"; exit 1; fi
    echo "built $n"
  done
  blender BuildingApproval/KesarBungalow_v7_baseline/MODEL/KesarBungalow.blend --python Tools/blender/bungalow_finish_copy.py -- --no-render >"$LOGS/bungalow.log" 2>&1
  grep -q Traceback "$LOGS/bungalow.log" && { echo "FAILED bungalow"; exit 1; }
  for f in BuildingApproval/KesarFinishPass_v1/SHOPS/*/MODEL/*.blend BuildingApproval/KesarFinishPass_v1/HOMES/*/MODEL/*.blend BuildingApproval/KesarFinishPass_v1/BUNGALOW/MODEL/KesarBungalow_finish.blend; do
    blender "$f" --python Tools/blender/coplanar_audit.py -- "Build/Inspection/coplanar/$(basename "$f" .blend).json" 2>&1 | grep COPLANAR_AUDIT || true
  done
  # 2026-12-11: nothing may stand in a cabinet door's swing (his rule: no design faults)
  for f in BuildingApproval/KesarFinishPass_v1/SHOPS/*/MODEL/*.blend BuildingApproval/KesarFinishPass_v1/HOMES/*/MODEL/*.blend BuildingApproval/KesarFinishPass_v1/BUNGALOW/MODEL/KesarBungalow_finish.blend; do
    r=$(blender "$f" --python Tools/blender/cabinet_swing_check.py 2>/dev/null | grep '^SWING')
    echo "$r"; case "$r" in *clear) ;; *) echo "FAILED swing check: $f"; exit 1 ;; esac
  done
  # v5d: the approved kirana prototype keeps its own export; its atlas copies follow the English-only source (same layout)
  for f in Assets/FPSKit_Generated/KiranaProto/Source/Textures/ShopAtlas_v2.png Assets/FPSKit_Generated/KiranaProto/Source/Textures/ShopAtlas_v2.png.001.png; do
    [ -f "$f" ] && cp BuildingApproval/InteriorLibrary_v1/ATLAS/ShopAtlas_v2.png "$f"
  done
  # v5f: every double bed against the collider boxes Unity will use, before any Unity work (Tools/blender/bed_preflight.py)
  bash Tools/bed-preflight.sh "Build/Inspection/bed_preflight_$(basename "$OUT").jsonl"
  python3 -I Tools/blender/inspection_set.py >"$LOGS/inspection_set.log" 2>&1
  python3 -I Tools/blender/inspection_set.py --manifest-only
fi

if [ "${BONLY:-0}" = 1 ]; then echo "blender stage done (--blender-only): nothing sent to the Studio"; exit 0; fi
Tools/Cloud/cloud-sync.sh | tail -1
JOB=$(Tools/Cloud/cloud-unity.sh inspection FPSKit.EditorTools.FPSKitInspection.BuildBatch \
  'sh:cp Tools/kesar-inspection-play.sh $FPSKIT_ROOT/Builds/$FPSKIT_JOB/Play_KesarInspection.sh && chmod +x $FPSKIT_ROOT/Builds/$FPSKIT_JOB/Play_KesarInspection.sh' \
  'sh:bash Tools/kirana-proto-test.sh $FPSKIT_ROOT/Builds/$FPSKIT_JOB/KesarInspection.x86_64 $FPSKIT_ROOT/Builds/$FPSKIT_JOB/kirana_tests' \
  -- -buildTarget Linux64 -insOut '@ROOT@/Builds/@JOB@/KesarInspection.x86_64' 2>&1 | grep -o 'job [0-9a-z-]* started' | awk '{print $2}')
echo "studio job $JOB"
Tools/Cloud/cloud-wait.sh "$JOB"
Tools/Cloud/cloud-fetch.sh "$JOB" >/dev/null
rm -rf "$OUT"; mkdir -p "$(dirname "$OUT")"
cp -r "Build/Cloud/$JOB/build" "$OUT"
chmod +x "$OUT"/*.x86_64 "$OUT"/*.sh
echo "kirana/shop checks: $(tail -1 "$OUT/kirana_tests/ALL_RESULTS.txt")"
echo "launcher: $OUT/Play_KesarInspection.sh   (--tour <dir> for the route suite, -insShots <dir> for the captures, -insMetrics <file.json> for memory and draw calls)"
