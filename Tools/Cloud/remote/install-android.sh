#!/usr/bin/env bash
# Runs on the Studio. Installs Android Build Support for Unity 6000.6.0f1 (f7f8ed4d1e24) into the located editor, exactly as
# Unity Hub would (the laptop's install, ~/Unity/Hub/Editor/6000.6.0f1/modules.json, is the reference), from official sources
# only: the file list, URLs, sizes and checksums come from Unity's release API for this version; files from
# download.unity3d.com and dl.google.com. Hub 4.0.2 delegates install-modules to a separate CLI, hence this script.
#
#   bash install-android.sh            download, verify, assemble in a staging folder, then move into the editor
#   bash install-android.sh --check    only report what is installed
#
# Reversible: everything lands in <editor>/Data/PlaybackEngines/AndroidPlayer (absent before); delete it to undo.
# Downloads are kept in ~/FPSKitCloud/Downloads/android/ (a re-run does not download again).
set -euo pipefail
VERSION=6000.6.0f1; REV=f7f8ed4d1e24
ED="${FPSKIT_UNITY_DIR:-$HOME/UnityCloud/Editor}"
DEST="$ED/Data/PlaybackEngines/AndroidPlayer"
DL="$HOME/FPSKitCloud/Downloads/android"
STAGE="$DL/stage/AndroidPlayer"
WANT=(android android-open-jdk-17.0.18+8 android-sdk-ndk-tools android-ndk-r27c android-sdk-build-tools-36.0.0
      android-sdk-platform-tools-36.0.0 android-sdk-platforms-34 android-sdk-platforms-36 android-sdk-platforms-37.0
      android-sdk-command-line-tools-16.0)

# CMake 3.22.1: the Android build requires it in SDK/cmake/3.22.1 (Hub's module list does not include it; the laptop's SDK has
# it). From Google's SDK repository manifest: URL, size and SHA-1 checked before unpacking.
ensure_cmake() {
  local d="$DEST/SDK/cmake/3.22.1"; [ -x "$d/bin/cmake" ] && { echo "cmake 3.22.1 present"; return 0; }
  mkdir -p "$DL"; curl -fsS --max-time 60 https://dl.google.com/android/repository/repository2-3.xml -o "$DL/repository2-3.xml"
  read -r url size sha < <(python3 - "$DL/repository2-3.xml" <<'PY'
import sys, xml.etree.ElementTree as ET
for p in ET.parse(sys.argv[1]).getroot().iter("remotePackage"):
    if p.get("path") == "cmake;3.22.1":
        for a in p.iter("archive"):
            if a.findtext("host-os") == "linux":
                c = a.find("complete"); print(c.findtext("url"), c.findtext("size"), c.findtext("checksum"))
PY
)
  [ -n "${sha:-}" ] || { echo "cmake;3.22.1 not in Google's manifest"; return 1; }
  local f="$DL/$url"
  [ -f "$f" ] && [ "$(stat -c %s "$f")" = "$size" ] || curl -fL --retry 3 -sS -o "$f" "https://dl.google.com/android/repository/$url"
  [ "$(stat -c %s "$f")" = "$size" ] || { echo "cmake size mismatch"; return 1; }
  [ "$(sha1sum "$f" | cut -d' ' -f1)" = "$sha" ] || { echo "cmake SHA-1 mismatch"; return 1; }
  rm -rf "$DL/cmake-stage"; mkdir -p "$DL/cmake-stage"; unzip -q "$f" -d "$DL/cmake-stage"
  [ -x "$DL/cmake-stage/bin/cmake" ] || { echo "unexpected cmake zip layout"; return 1; }
  mkdir -p "$DEST/SDK/cmake"; mv "$DL/cmake-stage" "$d"
  echo "cmake installed: $("$d/bin/cmake" --version | head -1) (size + SHA-1 verified)"
}

if [ "${1:-}" = "--check" ]; then
  [ -d "$DEST" ] || { echo "Android support: not installed"; exit 1; }
  echo "Android support: $(find "$DEST" -type f | wc -l) files, $(du -sh "$DEST" | cut -f1)"
  grep -h Revision "$DEST/NDK/source.properties" 2>/dev/null; "$DEST/OpenJDK/bin/java" -version 2>&1 | head -1
  ls "$DEST/SDK/platforms" "$DEST/SDK/build-tools" "$DEST/SDK/cmdline-tools" "$DEST/SDK/cmake" 2>/dev/null | tr '\n' ' '; echo; exit 0
fi
[ -d "$DEST" ] && { echo "already installed at $DEST (delete it first to reinstall)"; ensure_cmake; exit $?; }
[ -x "$ED/Unity" ] || { echo "no editor at $ED"; exit 1; }
"$ED/Unity" -version 2>/dev/null | grep -q "$VERSION" || { echo "editor is not $VERSION"; exit 1; }
command -v bsdtar >/dev/null && command -v unzip >/dev/null || sudo -n apt-get install -y -qq libarchive-tools unzip >/dev/null
mkdir -p "$DL"

# 1. The manifest for exactly this version, Linux x64.
curl -fsS --max-time 60 "https://services.api.unity.com/unity/editor/release/v1/releases?version=$VERSION&platform=LINUX&architecture=X86_64&limit=1" -o "$DL/release.json"
python3 - "$DL/release.json" "$REV" "${WANT[@]}" > "$DL/manifest.tsv" <<'EOF'
import json, sys
d = json.load(open(sys.argv[1])); rev = sys.argv[2]; want = set(sys.argv[3:])
r = d["results"][0]
assert r["shortRevision"] == rev, f"revision {r['shortRevision']} != {rev}"
found = {}
def walk(ms):
    for m in ms:
        if m["id"] in want: found[m["id"]] = m
        walk(m.get("subModules", []))
for dl in r["downloads"]: walk(dl.get("modules", []))
missing = want - set(found)
assert not missing, f"not in the release manifest: {missing}"
for i in sys.argv[3:]:
    m = found[i]; u = m["url"]
    assert u.startswith("https://download.unity3d.com/") or u.startswith("https://dl.google.com/android/repository/"), u
    print("\t".join([i, u, str(m["downloadSize"]["value"]), m.get("integrity") or ""]))
EOF

# 2. Download and verify: exact size always; the checksum where the manifest gives one (sha384/md5 SRI, base64).
while IFS=$'\t' read -r id url size integ; do
  f="$DL/$(basename "${url%%\?*}")"
  if [ ! -f "$f" ] || [ "$(stat -c %s "$f")" != "$size" ]; then
    echo "download $id ($(( size / 1048576 )) MB)"; curl -fL --retry 3 --retry-delay 5 -sS -o "$f.part" "$url"; mv "$f.part" "$f"
  fi
  [ "$(stat -c %s "$f")" = "$size" ] || { echo "SIZE MISMATCH $id"; exit 1; }
  if [ -n "$integ" ]; then
    algo="${integ%%-*}"; want="${integ#*-}"
    got=$(openssl dgst "-$algo" -binary "$f" | base64 -w0)
    [ "$got" = "$want" ] || { echo "CHECKSUM MISMATCH $id ($algo)"; exit 1; }
    echo "verified $id: size + $algo"
  else echo "verified $id: size (no checksum in the manifest)"; fi
done < "$DL/manifest.tsv"

# 3. Assemble in staging, with Hub's destinations and renames (modules.json).
rm -rf "$DL/stage"; mkdir -p "$STAGE"
path() { awk -F'\t' -v i="$1" '$1 == i {print $2}' "$DL/manifest.tsv" | xargs -I{} basename {}; }
X="$DL/stage/pkg"; mkdir -p "$X"
bsdtar -xf "$DL/$(path android)" -C "$X"
payload=$(find "$X" -name Payload -type f | head -1); [ -n "$payload" ] || { echo "no Payload in the .pkg"; exit 1; }
mkdir -p "$X/payload"; bsdtar -xf "$payload" -C "$X/payload"
# The payload's root is the AndroidPlayer folder's contents (possibly under one wrapper folder).
src="$X/payload"; [ -d "$src/AndroidPlayer" ] && src="$src/AndroidPlayer"
[ -f "$src/AndroidPlayerBuildProgram.exe" ] || src=$(dirname "$(find "$X/payload" -name AndroidPlayerBuildProgram.exe | head -1)")
cp -a "$src/." "$STAGE/"; rm -rf "$X"
mkdir -p "$STAGE/OpenJDK" "$STAGE/SDK/platforms" "$STAGE/SDK/build-tools" "$STAGE/SDK/cmdline-tools" "$STAGE/NDK"
unzip -q -o "$DL/$(path android-open-jdk-17.0.18+8)" -d "$STAGE/OpenJDK"
unzip -q -o "$DL/$(path android-sdk-ndk-tools)" -d "$STAGE/SDK" || true      # a 166-byte placeholder zip
unzip -q -o "$DL/$(path android-ndk-r27c)" -d "$STAGE/NDK"
( shopt -s dotglob; mv "$STAGE/NDK/android-ndk-r27c/"* "$STAGE/NDK/"; rmdir "$STAGE/NDK/android-ndk-r27c" )
unzip -q -o "$DL/$(path android-sdk-build-tools-36.0.0)" -d "$STAGE/SDK/build-tools"
mv "$STAGE/SDK/build-tools/android-16" "$STAGE/SDK/build-tools/36.0.0"
unzip -q -o "$DL/$(path android-sdk-platform-tools-36.0.0)" -d "$STAGE/SDK"
for p in 34 36 37.0; do unzip -q -o "$DL/$(path android-sdk-platforms-$p)" -d "$STAGE/SDK/platforms"; done
unzip -q -o "$DL/$(path android-sdk-command-line-tools-16.0)" -d "$STAGE/SDK/cmdline-tools"
mv "$STAGE/SDK/cmdline-tools/cmdline-tools" "$STAGE/SDK/cmdline-tools/16.0"
echo "staged: $(find "$STAGE" -type f | wc -l) files, $(du -sh "$STAGE" | cut -f1); platforms: $(ls "$STAGE/SDK/platforms" | tr '\n' ' ')"
[ "${FPSKIT_STAGE_ONLY:-0}" = 1 ] && { echo "stage only: not moved into the editor"; exit 0; }
mv "$STAGE" "$DEST"; rm -rf "$DL/stage"
echo "installed: $DEST"; ensure_cmake; bash "$0" --check
