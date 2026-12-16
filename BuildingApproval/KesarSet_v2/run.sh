#!/bin/bash
# bash run.sh <step: enhance|pack> <id>...   one building at a time, waiting while the laptop is hot; log in Out/<id>/<step>.log
cd "$(dirname "$0")/../.." || exit 1; V=BuildingApproval/KesarSet_v2; step=$1; shift
for id in "$@"; do
  while [ "$(sensors 2>/dev/null | awk -F'[+.]' '/Package id 0/{print $2; exit}')" -gt 84 ] 2>/dev/null; do sleep 10; done
  mkdir -p $V/Out/$id; src=""; [ "$step" = enhance ] || src=$V/Out/$id/$id.blend
  flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 $src --python-exit-code 3 --python $V/$step.py -- $id "${EXTRA[@]}" > $V/Out/$id/$step.log 2>&1 && echo "$id $step ok" || { echo "$id $step FAILED"; grep -aE 'Error|line [0-9]+, in <module>' $V/Out/$id/$step.log | tail -3; }
done
