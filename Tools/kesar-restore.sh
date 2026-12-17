#!/usr/bin/env bash
# Brings back the Kesar scene as it was before the 22 new buildings (backed up 2026-12-16, code at commit f42a0f39): the generated scene and
# the Linux player. Starts nothing and needs Unity closed. The scene it replaces is kept beside the backup, so this can be undone.
#   Tools/kesar-restore.sh            this laptop
#   Tools/kesar-restore.sh --studio   the Studio's copy as well
# Rebuilding the scene afterwards makes the new buildings again; the old builder is in commit f42a0f39.
. "$(dirname "${BASH_SOURCE[0]}")/Cloud/common.sh"
WORK='set -e; B=$1; [ -f "$B/files.sha256" ] || { echo "kesar-restore: no backup at $B"; exit 1; }
[ ! -e Temp/UnityLockfile ] || ! fuser -s Temp/UnityLockfile 2>/dev/null || { echo "kesar-restore: close Unity first"; exit 1; }
(cd "$B" && sha256sum --quiet -c files.sha256) || { echo "kesar-restore: the backup is damaged, nothing changed"; exit 1; }
K="$B-replaced-$(date +%Y%m%d-%H%M%S)"; mkdir -p "$K"; for d in Assets/FPSKit_Generated/Kesar Assets/FPSKit_Generated/Kesar.meta Build/Kesar; do [ -e "$d" ] && { mkdir -p "$K/$(dirname "$d")"; mv "$d" "$K/$d"; }; cp -a "$B/$d" "$d"; done
echo "kesar-restore: the scene and player from before the 22 new buildings are back; what they replaced is in $K"'
cd "$PROJECT"; bash -c "$WORK" _ Build/backups/kesar-before-22
if [ "${1:-}" = --studio ]; then cloud "cd $REMOTE_ROOT/Project && bash -c $(printf %q "$WORK") _ ../Backups/kesar-before-22"; fi
