#!/bin/bash
# Fast local preview for CODE-ONLY changes (Ishaan 2026-12-25: "Use the fast local compilation and preview approach for suitable gameplay
# changes. Permanent Unity integration remains mandatory."). The method is Codex's Tools/LocalPlay/build.sh, made generic.
# It takes a copy of an existing Linux player and recompiles the game's own code (every Assets/**/*.cs that a player build compiles: not
# Editor/, Editor~/ or Tests/) into its Assembly-CSharp.dll, with the compiler bundled with Unity. There is no Unity editor, no import and
# no shader work: one thread, seconds.
#
#   Tools/local-preview.sh <base player dir> <new preview dir>
#   e.g. Tools/local-preview.sh Build/Kesar/Linux-dev-de835cc4 Build/Kesar/Linux-preview-$(git rev-parse --short HEAD)
#
# Suitable only when the change is code: no new or changed serialized field in a scene or asset, no new scene object, shader, asset,
# scene or setting (those need a real Unity build). New MonoBehaviours added at runtime (AddComponent) work in a Mono player.
# A preview is never a validated build: the permanent Unity build and its checks still decide.
set -euo pipefail
cd "$(dirname "$0")/.."
base="${1:?base player folder}"; dest="${2:?new preview folder}"
ed="${UNITY_EDITOR_DATA:-$HOME/Unity/Hub/Editor/6000.6.0f1/Editor/Data}"
m=Kesar_Data/Managed
test -f "$base/$m/Assembly-CSharp.dll" || { echo "local-preview: no $base/$m/Assembly-CSharp.dll"; exit 1; }
[ -e "$dest" ] && { echo "local-preview: $dest exists (nothing is overwritten)"; exit 1; }
w=$(mktemp -d); trap 'rm -rf "$w"' EXIT
export DOTNET_PROCESSOR_COUNT=1
refs=(); for f in "$base/$m"/*.dll; do [[ $f == */Assembly-CSharp.dll ]] || refs+=("-r:$f"); done
mapfile -t files < <(find Assets -name '*.cs' -not -path '*/Editor/*' -not -path '*/Editor~/*' -not -path '*/Tests/*' | LC_ALL=C sort)   # Unity's order: a partial class's fields follow the file order, and a player reads saved fields in that order
t0=$(date +%s.%N)
taskset -c 8 "$ed/NetCoreRuntime/dotnet" "$ed"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll -parallel- -target:library -nologo -noconfig -nostdlib \
  -langversion:9.0 -optimize+ -nowarn:0169,0414,0649,0067,0618,0612,1701,1702 \
  -define:UNITY_6000_0_OR_NEWER,UNITY_STANDALONE_LINUX,UNITY_STANDALONE,ENABLE_INPUT_SYSTEM,ENABLE_LEGACY_INPUT_MANAGER,ENABLE_MONO \
  -out:"$w/Assembly-CSharp.dll" "${refs[@]}" "${files[@]}"
echo "local-preview: compiled ${#files[@]} files in $(python3 -c "import time;print(round(time.time()-$t0,1))") s"
# Refuse a preview whose saved-field layout differs from the base player's for any class the base already has: a player reads a scene's
# saved fields in the compiled order, so a moved, added or removed field there scrambles the scene (2026-12-25: KesarPeople's walk graph
# came out empty when partial-class files were compiled in another order). Wholly new classes are fine.
lib="$ed/MonoBleedingEdge/lib/mono/4.5"
taskset -c 8 "$ed/NetCoreRuntime/dotnet" "$ed"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll -nologo -nostdlib -out:"$w/Layout.exe" -r:"$lib/mscorlib.dll" -r:"$lib/System.Core.dll" -r:"$lib/System.dll" Tools/LocalPreview/Layout.cs > /dev/null
lay() { MONO_PATH="$1" taskset -c 8 "$ed/MonoBleedingEdge/bin/mono" "$w/Layout.exe" "$2"; }
lay "$base/$m" "$base/$m/Assembly-CSharp.dll" > "$w/base.txt"; cp -a "$base/$m" "$w/managed"; cp "$w/Assembly-CSharp.dll" "$w/managed/"; lay "$w/managed" "$w/managed/Assembly-CSharp.dll" > "$w/new.txt"
cut -d. -f1 "$w/base.txt" | LC_ALL=C sort -u > "$w/types.txt"
bad=$(diff "$w/base.txt" "$w/new.txt" | grep '^[<>]' | cut -c3- | awk -F'[.:]' '{print $1}' | LC_ALL=C sort -u | LC_ALL=C comm -12 - "$w/types.txt" || true)
if [ -n "$bad" ]; then echo "local-preview: REFUSED, the saved fields of these classes differ from the base player (needs a real Unity build):"; echo "$bad"; diff "$w/base.txt" "$w/new.txt" | head -20; exit 1; fi
echo "local-preview: saved-field layout matches the base player ($(wc -l < "$w/base.txt") fields; new classes: $(diff "$w/base.txt" "$w/new.txt" | grep -c '^>' || true) fields)"
mkdir "$w/player"; cp -a "$base"/. "$w/player/"; cp "$w/Assembly-CSharp.dll" "$w/player/$m/Assembly-CSharp.dll"
# The start-up methods: a player calls only those listed in RuntimeInitializeOnLoads.json (written by Unity at build time), so the game's own
# entries are rewritten from the new code (2026-12-27: a method added since the base build never ran, and the test stage never attached).
taskset -c 8 "$ed/NetCoreRuntime/dotnet" "$ed"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll -nologo -nostdlib -out:"$w/Inits.exe" -r:"$lib/mscorlib.dll" -r:"$lib/System.Core.dll" -r:"$lib/System.dll" Tools/LocalPreview/Inits.cs > /dev/null
MONO_PATH="$w/managed" taskset -c 8 "$ed/MonoBleedingEdge/bin/mono" "$w/Inits.exe" "$w/managed/Assembly-CSharp.dll" > "$w/inits.txt"
python3 - "$w/player/${m%/Managed}/RuntimeInitializeOnLoads.json" "$w/inits.txt" <<'PY' || { echo "local-preview: REFUSED, the start-up methods could not be listed"; exit 1; }
import json, sys
path, found = sys.argv[1], sys.argv[2]
d = json.load(open(path)); old = d["root"]
new = [dict(assemblyName="Assembly-CSharp", nameSpace=n, className=c, methodName=me, loadTypes=int(l), isUnityClass=False)
       for n, c, me, l in (x.strip().split("|") for x in open(found) if x.strip())]
key = lambda e: (e["nameSpace"], e["className"], e["methodName"])
mine = lambda e: e["assemblyName"] == "Assembly-CSharp" and e["nameSpace"] != "__GEN"     # __GEN: Netcode's generated code, kept as built
was = {key(e) for e in old if mine(e)}; now = {key(e) for e in new}
if not new: sys.exit("no start-up methods found")
d["root"] = [e for e in old if not mine(e)] + new
json.dump(d, open(path, "w"), separators=(",", ":"))
print(f"local-preview: start-up methods {len(now)} (added {len(now - was)}: {', '.join(sorted('.'.join(k[1:]) for k in now - was)) or '-'}; removed {len(was - now)}: {', '.join(sorted('.'.join(k[1:]) for k in was - now)) or '-'})")
PY
# data files the game reads from beside the player (PREVIEW_DATA, space separated), e.g. the Horizon exterior's v2.mesh and textures
for f in ${PREVIEW_DATA:-}; do cp "$f" "$w/player/"; echo "local-preview: data $(basename "$f") $(sha256sum "$f" | cut -c1-16)" | tee -a "$w/data.txt"; done
{ echo "base $base"; echo "commit $(git rev-parse HEAD)"; echo "dirty $(git status --short -- Assets | grep -c '\.cs$' || true) .cs files"; echo "sources sha256 $(cat "${files[@]}" | sha256sum | cut -c1-16) (${#files[@]} files, compiled order)"; echo "dll sha256 $(sha256sum "$w/Assembly-CSharp.dll" | cut -c1-16)"; date -u +"built %Y-%m-%dT%H:%MZ"; } > "$w/player/PREVIEW.txt"
[ -f "$w/data.txt" ] && sed 's/^local-preview: //' "$w/data.txt" >> "$w/player/PREVIEW.txt"
mv "$w/player" "$dest"; echo "local-preview: $dest (run $dest/Play_Kesar.sh)"
