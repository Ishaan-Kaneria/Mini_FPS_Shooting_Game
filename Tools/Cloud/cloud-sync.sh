#!/usr/bin/env bash
# Copies the working tree (committed or not, LFS files as their real contents) to the Studio's project copy.
#
#   Tools/Cloud/cloud-sync.sh --dry-run    what would be sent, how much, what would be removed; changes nothing
#   Tools/Cloud/cloud-sync.sh              send it
#
# One way only, laptop -> Studio; nothing on the laptop is ever written. Only Assets/, Packages/, ProjectSettings/, Tools/ and
# WorldPlan/ (the frozen M4 map G1 generates from, 2026-12-13) are sent, less Tools/Cloud/sync-exclude.txt. Files that no
# longer exist on the laptop are removed from the Studio's copy of
# those five folders, but moved, not deleted: they and every file overwritten go to ~/FPSKitCloud/Backups/sync-<time>/ (the
# newest 5 are kept). Everything else on the Studio (Library/, builds, logs, other folders) is never touched. Refuses while a
# Unity job is running there, or while any file is an unresolved Git LFS pointer. Each run is recorded in Build/Cloud/sync-history.csv.
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
DRY=0; [ "${1:-}" = "--dry-run" ] && DRY=1
cd "$PROJECT"
mkdir -p "$LOCAL_OUT"

# Unresolved Git LFS pointers (a ~130-byte text file where an asset should be) import as broken assets and fail checks
# in odd ways (2026-12-06: the TMP glyph atlas, eight checks failed). Refused before anything is sent; fix with
# `git lfs checkout <path>` (local store) or `git lfs pull --include <path>`. FPSKIT_ALLOW_LFS_POINTERS=1 overrides.
ptrs=$(find Assets Packages ProjectSettings -type f -size -300c -print0 | xargs -0 grep -l '^version https://git-lfs.github.com/spec' 2>/dev/null || true)
if [ -n "$ptrs" ] && [ "${FPSKIT_ALLOW_LFS_POINTERS:-0}" != 1 ]; then
  echo "cloud-sync: refused, unresolved Git LFS pointer(s) in the working tree:" >&2; echo "$ptrs" | sed 's/^/  /' >&2
  echo "cloud-sync: restore with: git lfs checkout <path>   (or git lfs pull --include <path>)" >&2; exit 6
fi

if cloud "[ -f $REMOTE_ROOT/Jobs/current ] && ! flock -n $REMOTE_ROOT/Jobs/unity.lock true" 2>/dev/null; then
  echo "cloud-sync: a Unity job is running on the Studio ($(cloud "cat $REMOTE_ROOT/Jobs/current")); sync after it ends" >&2; exit 3
fi
cloud "mkdir -p $REMOTE_ROOT/Project $REMOTE_ROOT/bin $REMOTE_ROOT/Backups" || exit $?

TS="$(date +%Y%m%d-%H%M%S)"
LIST="$LOCAL_OUT/sync-$TS.txt"
FLAGS=(-rlt --relative --partial --delete --backup "--backup-dir=$REMOTE_ROOT/Backups/sync-$TS"
       --exclude-from="$CLOUD_DIR/sync-exclude.txt" --compress --compress-choice=zstd --compress-level=1
       --out-format='%i %l %n' --stats -e "ssh ${SSH_OPTS[*]}")
[ "$DRY" = 1 ] && FLAGS+=(--dry-run)

t0=$(date +%s)
set +e
# Unity Search's default index definition: without it the editor throws in SearchDatabase.GetDefaultSearchDatabase on every
# start-up, and the play-mode checks count that exception as a failure (2026-12-07). Unity creates it only through the Search onboarding wizard of an interactive editor; batch mode never does, so a fresh
# machine never gets it (2026-12-07: dozens of batch runs on the Studio, still absent). Search.settings, the window's UI
# preferences, is not needed and stays home. Index: 287 bytes, relative roots only, no paths or names;
# the rest of UserSettings/ stays on the laptop.
EXTRA=(); for f in UserSettings/Search.index; do [ -f "$f" ] && EXTRA+=("$f"); done
nice -n 10 rsync "${FLAGS[@]}" Assets Packages ProjectSettings Tools WorldPlan "${EXTRA[@]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Project/" > "$LIST" 2> "$LIST.err"
rc=$?
set -e
secs=$(( $(date +%s) - t0 ))
if [ "$rc" != 0 ]; then echo "cloud-sync: rsync failed (exit $rc):" >&2; tail -5 "$LIST.err" >&2; exit "$rc"; fi
rm -f "$LIST.err"

set +o pipefail   # the report below pipes into head; a closed pipe is not a failure
new=$(grep -cE '^<f\+{9}' "$LIST" || true)
upd=$(grep -E '^<f' "$LIST" | grep -cvE '^<f\+{9}' || true)
del=$(grep -c '^\*deleting' "$LIST" || true)
bytes=$(awk '/^<f/ {s += $2} END {print s + 0}' "$LIST")
sent=$(awk -F': ' '/^Total bytes sent/ {gsub(",", "", $2); print $2 + 0}' "$LIST")
mb() { awk -v b="$1" 'BEGIN {printf "%.1f MB", b / 1048576}'; }

# Install the runner and record the run before printing anything (a reader closing the pipe early must not skip these).
if [ "$DRY" = 0 ]; then
  # The Studio-side scripts, and the newest five sync backups. Each is written beside the old one and renamed over it, so a
  # chain or runner that is part-way through reading its script keeps the old copy (bash reads scripts as it goes).
  cloud "for t in fpskit-job.sh chain-after.sh verify-apk.sh on-start-recover.sh install-on-start.sh; do
           [ -f $REMOTE_ROOT/Project/Tools/Cloud/remote/\$t ] || continue
           install -m 755 $REMOTE_ROOT/Project/Tools/Cloud/remote/\$t $REMOTE_ROOT/bin/.\$t.new && mv -f $REMOTE_ROOT/bin/.\$t.new $REMOTE_ROOT/bin/\$t
         done;
         ls -1d $REMOTE_ROOT/Backups/sync-* 2>/dev/null | sort | head -n -5 | xargs -r rm -rf"
  [ -f "$LOCAL_OUT/sync-history.csv" ] || echo "time,seconds,new,changed,changed_mb,removed,sent_mb" > "$LOCAL_OUT/sync-history.csv"
  echo "$TS,$secs,$new,$upd,$(awk -v b="$bytes" 'BEGIN {printf "%.1f", b / 1048576}'),$del,$(awk -v b="${sent:-0}" 'BEGIN {printf "%.1f", b / 1048576}')" >> "$LOCAL_OUT/sync-history.csv"
fi

echo "cloud-sync: $([ "$DRY" = 1 ] && echo 'DRY RUN, nothing sent: ' )$new new, $upd changed ($(mb "$bytes") of files), $del to remove (moved to Backups/sync-$TS), $secs s"
[ "$DRY" = 1 ] || echo "cloud-sync: $(mb "${sent:-0}") actually sent (compressed, deltas)"
if [ "$new$upd" != 00 ]; then
  echo "largest:"; grep -E '^<f' "$LIST" | sort -k2 -nr | head -8 | awk '{printf "  %8.1f MB  %s\n", $2 / 1048576, substr($0, index($0, $3))}'
fi
[ "$del" -gt 0 ] && { echo "to remove from the Studio copy (first 15):"; grep '^\*deleting' "$LIST" | head -15 | sed 's/^\*deleting */  /'; }
echo "full list: ${LIST#$PROJECT/}"

