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
#
# Sync protection (2026-12-13; Docs/CLOUD_DEVELOPMENT.md "Sync protection"), checked on a dry run before anything is sent:
#   - Studio-generated output folders (sync-exclude.txt, PROTECTED section) are never removed nor overwritten from the laptop;
#   - refuses when an asset or folder under Assets/ that would be sent has no .meta (Unity would invent a GUID on the Studio),
#     naming the Studio's GUID when the Studio has that .meta;
#   - refuses when a sync would change the GUID in a .meta the Studio already has (references there would break);
#   - refuses unexpected removals: any under Assets/FPSKit_Generated/, any .cs.meta, or more than FPSKIT_SYNC_MAX_DELETES (50).
# Overrides, one run each: FPSKIT_SYNC_ALLOW_DELETES=1, FPSKIT_SYNC_ALLOW_GUID_CHANGE=1, FPSKIT_SYNC_ALLOW_MISSING_META=1.
# Tools/Cloud/sync-rollback.sh turns all of it off (exactly the earlier behaviour) and back on.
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

# Protection off (Tools/Cloud/sync-rollback.sh): the PROTECTED section of the exclusions is left out, no guard runs.
PROTECT=1; [ -f "$CLOUD_DIR/sync-protection.off" ] && PROTECT=0
EXCLUDES="$CLOUD_DIR/sync-exclude.txt"
if [ "$PROTECT" = 0 ]; then
  EXCLUDES="$(mktemp)"; trap 'rm -f "$EXCLUDES"' EXIT
  sed '/^# PROTECTED-BEGIN/,/^# PROTECTED-END/d' "$CLOUD_DIR/sync-exclude.txt" > "$EXCLUDES"
  echo "cloud-sync: sync protection is OFF (Tools/Cloud/sync-protection.off; turn it on with Tools/Cloud/sync-rollback.sh --on)" >&2
fi

TS="$(date +%Y%m%d-%H%M%S)"
LIST="$LOCAL_OUT/sync-$TS.txt"
FLAGS=(-rlt --relative --partial --delete --backup "--backup-dir=$REMOTE_ROOT/Backups/sync-$TS"
       --exclude-from="$EXCLUDES" --compress --compress-choice=zstd --compress-level=1
       --out-format='%i %l %n' --stats -e "ssh ${SSH_OPTS[*]}")
[ "$DRY" = 1 ] && FLAGS+=(--dry-run)

t0=$(date +%s)
EXTRA=(); for f in UserSettings/Search.index; do [ -f "$f" ] && EXTRA+=("$f"); done   # explained below
# G3b (2026-12-14): the design contracts read each approved type's layout.json (the plot); only those small files go,
# never the rest of BuildingApproval/ (1.8 GB of Blender work). The list is the one designs.json names.
while IFS= read -r f; do [ -f "$f" ] && EXTRA+=("$f"); done < <(python3 -c "import json;[print(t['layout']) for t in json.load(open('WorldPlan/layers/designs.json'))['types']]" 2>/dev/null)

# ---- the guard: one dry run of exactly this transfer, read before anything is sent
if [ "$PROTECT" = 1 ]; then
  PRE="$LOCAL_OUT/sync-$TS.guard.txt"
  set +e
  nice -n 10 rsync "${FLAGS[@]}" --dry-run Assets Packages ProjectSettings Tools WorldPlan "${EXTRA[@]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Project/" > "$PRE" 2> "$PRE.err"
  rc=$?
  set -e
  if [ "$rc" != 0 ]; then echo "cloud-sync: the guard's dry run failed (exit $rc):" >&2; tail -5 "$PRE.err" >&2; exit "$rc"; fi
  rm -f "$PRE.err"
  refuse=0
  # 1. assets and folders under Assets/ that would be sent without a .meta (hidden and ~ names are ignored by Unity)
  nometa=$(grep -E '^[<c][fd]' "$PRE" | awk '{print substr($0, index($0, $3))}' | sed 's#/$##' | grep '^Assets/.' | grep -v '\.meta$' |
           grep -vE '(^|/)\.|~$' | while IFS= read -r p; do [ -e "$p.meta" ] || echo "$p"; done || true)
  if [ -n "$nometa" ] && [ "${FPSKIT_SYNC_ALLOW_MISSING_META:-0}" != 1 ]; then
    echo "cloud-sync: REFUSED: $(echo "$nometa" | wc -l) asset(s) or folder(s) would be sent without a .meta (Unity would give them a new GUID there):" >&2
    echo "$nometa" | head -20 | while IFS= read -r p; do
      g=$(cloud "grep -m1 '^guid:' $(printf '%q' "$REMOTE_ROOT/Project/$p.meta") 2>/dev/null" 2>/dev/null || true)
      echo "  $p${g:+   (the Studio has $p.meta, $g: copy it home and commit it)}" >&2
    done
    echo "cloud-sync: let Unity write the .meta on the laptop (or copy the Studio's), commit it, sync again. Override once: FPSKIT_SYNC_ALLOW_MISSING_META=1" >&2
    refuse=7
  fi
  # 2. GUID preservation: a .meta the Studio has that this sync would overwrite with a different GUID
  changed=$(grep -E '^<f' "$PRE" | grep -vE '^<f\+{9}' | awk '{print substr($0, index($0, $3))}' | grep '\.meta$' || true)
  if [ -n "$changed" ]; then
    remote=$(printf '%s\n' "$changed" | cloud "cd $(printf '%q' "$REMOTE_ROOT/Project") && while IFS= read -r f; do printf '%s\t%s\n' \"\$f\" \"\$(grep -m1 '^guid:' \"\$f\" 2>/dev/null)\"; done" || true)
    guid_bad=$(printf '%s\n' "$remote" | while IFS=$'\t' read -r f rg; do
      [ -n "$f" ] && [ -n "$rg" ] || continue
      lg=$(grep -m1 '^guid:' "$f" 2>/dev/null || true)
      [ "$lg" = "$rg" ] || echo "$f: Studio $rg, laptop ${lg:-none}"
    done)
    if [ -n "$guid_bad" ] && [ "${FPSKIT_SYNC_ALLOW_GUID_CHANGE:-0}" != 1 ]; then
      echo "cloud-sync: REFUSED: this sync would change the GUID of $(echo "$guid_bad" | wc -l) .meta file(s) on the Studio (assets there reference the old one):" >&2
      echo "$guid_bad" | head -20 | sed 's/^/  /' >&2
      echo "cloud-sync: keep one GUID: copy the Studio's .meta home (or confirm the laptop's is right). Override once: FPSKIT_SYNC_ALLOW_GUID_CHANGE=1" >&2
      [ "$refuse" = 0 ] && refuse=8   # the first reason found is the exit code
    fi
  fi
  # 3. unexpected removals
  dels=$(grep '^\*deleting' "$PRE" | sed -E 's/^\*deleting +[0-9]+ //' || true)   # the line is '*deleting <size 0> <path>'
  ndel=$(printf '%s' "$dels" | grep -c . || true)
  odd=$(printf '%s\n' "$dels" | grep -E '^Assets/FPSKit_Generated/|\.cs\.meta$' || true)
  if { [ -n "$odd" ] || [ "$ndel" -gt "${FPSKIT_SYNC_MAX_DELETES:-50}" ]; } && [ "${FPSKIT_SYNC_ALLOW_DELETES:-0}" != 1 ]; then
    echo "cloud-sync: REFUSED: unexpected removal from the Studio: $ndel file(s)$([ -n "$odd" ] && echo ", $(echo "$odd" | wc -l) of them generated output or script .meta"):" >&2
    printf '%s\n' "${odd:-$dels}" | head -20 | sed 's/^/  /' >&2
    echo "cloud-sync: if they are really gone on purpose: FPSKIT_SYNC_ALLOW_DELETES=1 Tools/Cloud/cloud-sync.sh (they still go to Backups/sync-<time>/)" >&2
    [ "$refuse" = 0 ] && refuse=9
  fi
  if [ "$refuse" != 0 ]; then
    echo "cloud-sync: nothing was sent$([ "$DRY" = 1 ] && echo ' (dry run)'). Guard report: ${PRE#$PROJECT/}" >&2
    exit "$refuse"
  fi
  echo "cloud-sync: guard passed (metas present, GUIDs kept, $ndel removal(s) expected); protected generated folders untouched"
  [ "$DRY" = 1 ] && rm -f "$PRE"
fi

set +e
# Unity Search's default index definition: without it the editor throws in SearchDatabase.GetDefaultSearchDatabase on every
# start-up, and the play-mode checks count that exception as a failure (2026-12-07). Unity creates it only through the Search onboarding wizard of an interactive editor; batch mode never does, so a fresh
# machine never gets it (2026-12-07: dozens of batch runs on the Studio, still absent). Search.settings, the window's UI
# preferences, is not needed and stays home. Index: 287 bytes, relative roots only, no paths or names;
# the rest of UserSettings/ stays on the laptop.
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

