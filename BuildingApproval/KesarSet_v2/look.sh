#!/bin/bash
# bash look.sh <out folder> <id>...   pictures and one sheet per building
cd "$(dirname "$0")/../.." || exit 1; V=BuildingApproval/KesarSet_v2; O=$1; shift
for id in "$@"; do flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 $V/Out/$id/$id.blend --python $V/preview.py -- $id $O 2>&1 | grep -aE 'Error|line [0-9]+'
python3 $V/sheet.py $O/$id.png 3 $(ls $O/${id}_{front,rear,shop,living,bed,bath,kitchen,stair,stair2}.png 2>/dev/null); done
