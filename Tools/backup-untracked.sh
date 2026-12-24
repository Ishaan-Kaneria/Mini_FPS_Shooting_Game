#!/usr/bin/env bash
# Incremental backup of files GitHub cannot hold (2026-12-22: the repository's Git LFS budget is exceeded and is not being raised).
# Packs every file that is (a) untracked and not ignored, or (b) an LFS file in a local commit not yet pushed, AND whose SHA-256
# is not already in an earlier backup's SHA256SUMS under ~/Backups/kesar-*/. Read-only on the project: it never deletes, moves,
# stages or commits anything, and never touches earlier backups.
#
#   Tools/backup-untracked.sh            make ~/Backups/kesar-incr-<time>/ and verify it by a test restore elsewhere
#   Tools/backup-untracked.sh --dry-run  only list what would go in
#
# Each backup folder: untracked.tar.zst, SHA256SUMS (relative paths, per file), PACKAGE.sha256 (relative, per package file),
# paths.txt, git-head.txt, RESTORE.md. Check anywhere with `sha256sum -c PACKAGE.sha256` inside the folder.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
ROOT="${FPSKIT_BACKUP_ROOT:-$HOME/Backups}"
STAMP=$(date +%Y-%m-%d_%H%M)
OUT="$ROOT/kesar-incr-$STAMP"
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT

# 1. Candidates.
git ls-files --others --exclude-standard -z > "$WORK/untracked0"
: > "$WORK/unpushed0"
if up=$(git rev-parse --abbrev-ref --symbolic-full-name '@{u}' 2>/dev/null); then
  git diff --name-only -z --diff-filter=AM "$up"..HEAD | while IFS= read -r -d '' f; do
    [ -f "$f" ] && [ "$(git check-attr filter -- "$f" | awk '{print $NF}')" = lfs ] && printf '%s\0' "$f" || true
  done > "$WORK/unpushed0"
fi
cat "$WORK/untracked0" "$WORK/unpushed0" | sort -zu > "$WORK/cand0"

# 2. Hashes already backed up (any earlier kesar-* backup; only the first column is used, so path style does not matter).
cat "$ROOT"/kesar-*/SHA256SUMS 2>/dev/null | awk '{print $1}' | sort -u > "$WORK/known"
echo "already backed up: $(wc -l < "$WORK/known") file hashes"

# 3. New or changed files.
: > "$WORK/new0"; : > "$WORK/SHA256SUMS"
while IFS= read -r -d '' f; do
  [ -f "$f" ] || continue
  h=$(sha256sum -- "$f" | awk '{print $1}')
  if ! grep -qx "$h" "$WORK/known"; then printf '%s\0' "$f" >> "$WORK/new0"; printf '%s  %s\n' "$h" "$f" >> "$WORK/SHA256SUMS"; fi
done < "$WORK/cand0"
n=$(tr -cd '\0' < "$WORK/new0" | wc -c)
bytes=$( [ "$n" -gt 0 ] && du -cb --files0-from="$WORK/new0" | tail -1 | cut -f1 || echo 0)
echo "new or changed: $n files, $((bytes / 1048576)) MB"
[ "$n" -eq 0 ] && { echo "nothing to back up"; exit 0; }
if [ "${1:-}" = --dry-run ]; then cut -c67- "$WORK/SHA256SUMS"; exit 0; fi

# 4. Pack.
mkdir -p "$OUT"
cp "$WORK/SHA256SUMS" "$OUT/SHA256SUMS"
tr '\0' '\n' < "$WORK/new0" > "$OUT/paths.txt"
git rev-parse HEAD > "$OUT/git-head.txt"
nice -n 10 tar --null -cf - -T "$WORK/new0" | nice -n 10 zstd -q -3 -T2 -o "$OUT/untracked.tar.zst"
cat > "$OUT/RESTORE.md" <<EOF
# Kesar incremental backup $STAMP
$n files that GitHub could not hold (untracked, or LFS files in unpushed commits), new or changed since earlier backups.
Earlier backups hold the rest: restore the full backup of 2026-12-22 first, then each increment in time order.

1. Check the folder: \`sha256sum -c PACKAGE.sha256\`
2. Unpack into an empty folder: \`mkdir restore && cd restore && zstd -dc ../untracked.tar.zst | tar -xf - && sha256sum -c --quiet ../SHA256SUMS\`
3. Copy into the project without overwriting newer files: \`cp -an restore/. <project>/\`
EOF
(cd "$OUT" && sha256sum $(ls | grep -v '^PACKAGE.sha256$') > PACKAGE.sha256)

# 5. Verify by a test restore in another directory.
mkdir "$WORK/check" && cp -a "$OUT" "$WORK/check/pkg"
( cd "$WORK/check/pkg" && sha256sum -c --quiet PACKAGE.sha256 && mkdir restore && cd restore \
  && zstd -dc ../untracked.tar.zst | tar -xf - && sha256sum -c --quiet ../SHA256SUMS ) \
  && echo "VERIFIED: $OUT ($n files, $(du -sh "$OUT" | cut -f1))" || { echo "VERIFY FAILED: $OUT"; exit 1; }
