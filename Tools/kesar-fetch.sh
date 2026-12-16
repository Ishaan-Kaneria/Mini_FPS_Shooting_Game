#!/usr/bin/env bash
# Brings the built Kesar scene from the Studio to this laptop so it opens in the Unity editor (FPSKit > Kesar > Open Kesar).
# Starts nothing. Takes the files named in Build/Kesar/kesar-needs.txt, but only git-ignored (generated) ones: a source file here is
# never overwritten; a source file that is missing here is listed instead.
#   Tools/kesar-fetch.sh            the scene and what it uses
#   Tools/kesar-fetch.sh --build    the Linux player as well (Build/Kesar/Linux)
. "$(dirname "${BASH_SOURCE[0]}")/Cloud/common.sh"
cd "$PROJECT"; R=(rsync -rlt --compress --compress-choice=zstd --compress-level=1 -e "ssh ${SSH_OPTS[*]}"); SRC="$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Project"
mkdir -p Build/Kesar; "${R[@]}" --exclude 'Linux*' "$SRC/Build/Kesar/" Build/Kesar/
[ -s Build/Kesar/kesar-needs.txt ] || { echo "kesar-fetch: no scene on the Studio yet"; exit 1; }
export LC_ALL=C   # sort and comm must agree on the order
LIST=$(mktemp); trap 'rm -f "$LIST"' EXIT
# each file, its .meta, and the .meta of every folder above it
awk '{print; print $0 ".meta"; n = split($0, p, "/"); d = p[1]; for (i = 2; i < n; i++) {d = d "/" p[i]; print d ".meta"}}' Build/Kesar/kesar-needs.txt | sort -u > "$LIST.all"
git check-ignore --no-index --stdin < "$LIST.all" > "$LIST" || true
comm -23 "$LIST.all" <(sort "$LIST") | while read -r f; do [ -e "$f" ] || echo "kesar-fetch: source file missing here: $f"; done; rm -f "$LIST.all"
"${R[@]}" --files-from="$LIST" "$SRC/" ./ || echo "kesar-fetch: some files did not arrive (see above)"
echo "kesar-fetch: $(wc -l < "$LIST") generated files, scene folder $(du -sh Assets/FPSKit_Generated/Kesar 2>/dev/null | cut -f1)"
if [ "${1:-}" = --build ]; then "${R[@]}" --delete --exclude '/home/' "$SRC/Build/Kesar/Linux/" Build/Kesar/Linux/; echo "kesar-fetch: player Build/Kesar/Linux ($(du -sh Build/Kesar/Linux | cut -f1)), start it with Build/Kesar/Linux/Play_Kesar.sh"; fi
