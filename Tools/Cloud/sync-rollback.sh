#!/usr/bin/env bash
# One-command rollback of the sync protection (Docs/CLOUD_DEVELOPMENT.md "Sync protection").
#
#   Tools/Cloud/sync-rollback.sh                   protection OFF: cloud-sync.sh behaves exactly as before 2026-12-13
#                                                  (no guard, the PROTECTED exclusions left out); nothing else changes
#   Tools/Cloud/sync-rollback.sh --on              protection back ON
#   Tools/Cloud/sync-rollback.sh --status          which it is
#   Tools/Cloud/sync-rollback.sh --restore <sync-YYYYmmdd-HHMMSS>
#                                                  put back on the Studio what that sync moved into Backups/ (removed or
#                                                  overwritten files), without overwriting anything newer; refuses while a
#                                                  Unity job runs. The backup folder itself is kept.
#
# The switch is one local file, Tools/Cloud/sync-protection.off (git-ignored): no tracked file is edited, so rolling back
# and forward needs no commit, and a checkout never flips it.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
OFF="$CLOUD_DIR/sync-protection.off"
case "${1:-}" in
  ""|--off)
    printf 'Sync protection turned off %s by Tools/Cloud/sync-rollback.sh. Remove this file (or run --on) to turn it back on.\n' "$(date -Is)" > "$OFF"
    echo "sync protection: OFF (cloud-sync.sh now runs exactly as before the protection; undo: Tools/Cloud/sync-rollback.sh --on)";;
  --on)
    rm -f "$OFF"; echo "sync protection: ON";;
  --status)
    [ -f "$OFF" ] && echo "sync protection: OFF ($(head -1 "$OFF"))" || echo "sync protection: ON";;
  --restore)
    b="${2:?usage: sync-rollback.sh --restore sync-YYYYmmdd-HHMMSS}"
    case "$b" in sync-[0-9]*-[0-9]*) ;; *) echo "sync-rollback: not a sync backup name: $b" >&2; exit 2;; esac
    if cloud "[ -f $REMOTE_ROOT/Jobs/current ] && ! flock -n $REMOTE_ROOT/Jobs/unity.lock true" 2>/dev/null; then
      echo "sync-rollback: a Unity job is running on the Studio; restore after it ends" >&2; exit 3
    fi
    cloud "set -e; src=$REMOTE_ROOT/Backups/$b; [ -d \"\$src\" ] || { echo \"sync-rollback: no \$src\" >&2; exit 4; }
           n=\$(find \"\$src\" -type f | wc -l)
           rsync -a --update --backup --backup-dir=$REMOTE_ROOT/Backups/restore-$b-\$(date +%Y%m%d-%H%M%S) \"\$src/\" $REMOTE_ROOT/Project/
           echo \"sync-rollback: restored up to \$n file(s) from Backups/$b into the Studio project (newer files kept; anything replaced went to Backups/restore-$b-*)\"";;
  *) sed -n '2,15p' "$0"; exit 2;;
esac
