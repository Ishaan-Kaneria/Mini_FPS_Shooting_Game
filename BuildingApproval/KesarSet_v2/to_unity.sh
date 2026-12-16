#!/bin/bash
# Copies every packed model and its facts into the Unity project, with a .meta for new files (the Studio sync needs one).
cd "$(dirname "$0")/../.." || exit 1; D=Assets/FPSKit_Generated/StreetSet/Source; n=0
for d in BuildingApproval/KesarSet_v2/Out/*/; do id=$(basename "$d"); [ -f "$d/$id.fbx" ] && grep -q 'PACK EXPORTED' "$d/pack.log" && [ "$d/$id.fbx" -nt "$d/$id.blend" ] || { echo "not ready: $id"; continue; }
  cp -p "$d/$id.fbx" "$d/$id.json" $D/; cp -p "$d/${id}_rest.tsv" "$D/${id}_rest.txt"; n=$((n+1)); done
for f in $D/*.fbx $D/*.json $D/*.txt; do [ -f "$f.meta" ] || printf 'fileFormatVersion: 2\nguid: %s\n' "$(python3 -c 'import uuid;print(uuid.uuid4().hex)')" > "$f.meta"; done; echo "$n models in $D"
