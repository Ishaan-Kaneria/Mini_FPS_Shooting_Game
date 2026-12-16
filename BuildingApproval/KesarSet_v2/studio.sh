#!/bin/bash
# Keeps the test scenes' generated files the same on both sides.   studio.sh new   brings home only files the laptop lacks (before a sync)
#                                                                  studio.sh all   brings everything home (after a passed run)
cd "$(dirname "$0")/../.." || exit 1; . Tools/Cloud/common.sh; x=(); [ "$1" = new ] && x=(--ignore-existing)
for d in StreetSet PatelShop; do rsync -a "${x[@]}" --exclude Source --out-format='%n' -e "ssh ${SSH_OPTS[*]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Project/Assets/FPSKit_Generated/$d/" "Assets/FPSKit_Generated/$d/" | awk '!/\/$/{n++} END{print "'$d'", n+0, "files"}'; done
