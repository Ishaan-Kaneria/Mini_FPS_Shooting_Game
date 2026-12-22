#!/usr/bin/env bash
# Runs on the Studio. Installs Windows Build Support (Mono) for Unity 6000.6.0f1 (f7f8ed4d1e24) into the located editor, as Unity Hub would,
# from official sources only: URL, size and checksum come from Unity's release API for this version (module windows-mono); the file is
# from download.unity3d.com. For the Kesar demo's Windows build (2026-12-22). Same pattern as install-android.sh.
#
#   bash install-windows.sh            download, verify, assemble in a staging folder, then move into the editor
#   bash install-windows.sh --check    only report what is installed
#
# Reversible: everything lands in <editor>/Data/PlaybackEngines/WindowsStandaloneSupport (absent before); delete it to undo.
# The download is kept in ~/FPSKitCloud/Downloads/windows/ (a re-run does not download again).
set -euo pipefail
VERSION=6000.6.0f1; REV=f7f8ed4d1e24
ED="${FPSKIT_UNITY_DIR:-$HOME/UnityCloud/Editor}"
DEST="$ED/Data/PlaybackEngines/WindowsStandaloneSupport"
DL="$HOME/FPSKitCloud/Downloads/windows"

if [ "${1:-}" = "--check" ]; then
  if [ -d "$DEST" ]; then echo "installed: $DEST ($(find "$DEST" -type f | wc -l) files, $(du -sh "$DEST" | cut -f1))"; else echo "not installed: $DEST"; fi
  exit 0
fi
[ -d "$DEST" ] && { echo "already installed: $DEST"; exit 0; }
command -v bsdtar >/dev/null || sudo -n apt-get install -y -qq libarchive-tools >/dev/null
mkdir -p "$DL"

curl -fsS --max-time 60 "https://services.api.unity.com/unity/editor/release/v1/releases?version=$VERSION&platform=LINUX&architecture=X86_64&limit=1" -o "$DL/release.json"
read -r url size integ < <(python3 - "$DL/release.json" "$REV" <<'EOF'
import json, sys
r = json.load(open(sys.argv[1]))["results"][0]
assert r["shortRevision"] == sys.argv[2], f"revision {r['shortRevision']} != {sys.argv[2]}"
def walk(ms):
    for m in ms:
        if m["id"] == "windows-mono": return m
        s = walk(m.get("subModules", []))
        if s: return s
for d in r["downloads"]:
    m = walk(d.get("modules", []))
    if m:
        assert m["url"].startswith("https://download.unity3d.com/"), m["url"]
        print(m["url"], m["downloadSize"]["value"], m.get("integrity") or ""); break
else: raise SystemExit("windows-mono not in the release manifest")
EOF
)
f="$DL/$(basename "${url%%\?*}")"
if [ ! -f "$f" ] || [ "$(stat -c %s "$f")" != "$size" ]; then
  echo "download windows-mono ($(( size / 1048576 )) MB)"; curl -fL --retry 3 --retry-delay 5 -sS -o "$f.part" "$url"; mv "$f.part" "$f"
fi
[ "$(stat -c %s "$f")" = "$size" ] || { echo "SIZE MISMATCH"; exit 1; }
if [ -n "$integ" ]; then
  algo="${integ%%-*}"; want="${integ#*-}"; got=$(openssl dgst "-$algo" -binary "$f" | base64 -w0)
  [ "$got" = "$want" ] || { echo "CHECKSUM MISMATCH ($algo)"; exit 1; }
  echo "verified windows-mono: size + $algo"
fi

S="$DL/stage"; rm -rf "${S:?}"; mkdir -p "$S/pkg" "$S/payload"
bsdtar -xf "$f" -C "$S/pkg"
payload=$(find "$S/pkg" -name Payload -type f | head -1); [ -n "$payload" ] || { echo "no Payload in the .pkg"; exit 1; }
bsdtar -xf "$payload" -C "$S/payload"
src="$S/payload"; [ -d "$src/WindowsStandaloneSupport" ] && src="$src/WindowsStandaloneSupport"
[ -d "$src/Variations" ] || src=$(dirname "$(find "$S/payload" -type d -name Variations | head -1)")
[ -d "$src/Variations" ] || { echo "unexpected layout: no Variations folder"; exit 1; }
mv "$src" "$S/WindowsStandaloneSupport"; mv "$S/WindowsStandaloneSupport" "$DEST"; rm -rf "${S:?}"
echo "installed: $DEST"; bash "$0" --check
