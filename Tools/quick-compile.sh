#!/usr/bin/env bash
# A seconds-long compile check of the game's scripts on the laptop, with the C# compiler bundled in the installed Unity
# editor: no Unity process, no import, no project lock (so it is not a heavy job, Docs/CLOUD_DEVELOPMENT.md). It compiles
# Assets/Scripts/Runtime as a player build would (no UNITY_EDITOR), and with --editor also Assets/Scripts/Editor on top,
# against the engine assemblies and the package assemblies already compiled in Library/ScriptAssemblies. It catches
# syntax, type and API mistakes before a Studio round; it does not replace CompileCheck (no Unity code generators, no
# other script folders, package assemblies only as new as the last local editor compile).
#   Tools/quick-compile.sh [--editor]
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
ED="${FPSKIT_UNITY_DATA:-$HOME/Unity/Hub/Editor/6000.6.0f1/Editor/Data}"
DOTNET="$ED/NetCoreRuntime/dotnet"; CSC="$ED/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"
[ -x "$DOTNET" ] && [ -f "$CSC" ] || { echo "quick-compile: no bundled compiler under $ED"; exit 2; }
# two processors only: unpinned, the compiler takes all of them and the laptop reached 95 C (2026-12-27)
PIN=(taskset -c "${CPUS:-8,9}"); command -v taskset >/dev/null || PIN=()
OUT="${TMPDIR:-/tmp}/fpskit-quick-compile"; mkdir -p "$OUT"
refs=("-r:$ED/NetStandard/ref/2.1.0/netstandard.dll" "-r:$ED/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll")
for d in "$ED"/Managed/UnityEngine/UnityEngine*.dll; do refs+=("-r:$d"); done
for d in Library/ScriptAssemblies/*.dll; do
  case "$(basename "$d")" in Assembly-CSharp*|*Test*|*CodeGen*) continue ;; esac
  [ "${1:-}" = --editor ] || case "$(basename "$d")" in *Editor*) continue ;; esac
  refs+=("-r:$d")
done
common=(-nologo -nostdlib -noconfig -target:library -langversion:9.0 -nowarn:0169,0414,0649,0067,0618,0612,1701,1702 -define:UNITY_6000_0_OR_NEWER -define:UNITY_STANDALONE_LINUX -define:ENABLE_INPUT_SYSTEM -define:ENABLE_LEGACY_INPUT_MANAGER)
"${PIN[@]}" "$DOTNET" "$CSC" "${common[@]}" -out:"$OUT/Runtime.dll" "${refs[@]}" Assets/Scripts/Runtime/*.cs > "$OUT/runtime.txt" 2>&1; rc=$?
grep -E "error CS" "$OUT/runtime.txt" | sed "s|$PWD/||" | sort -u | head -60
echo "runtime: exit $rc ($(grep -c 'error CS' "$OUT/runtime.txt") errors)"
if [ "${1:-}" = --editor ] && [ $rc = 0 ]; then
  erefs=("${refs[@]}" "-r:$OUT/Runtime.dll"); for d in "$ED"/Managed/UnityEditor*.dll "$ED"/Managed/UnityEngine/UnityEditor*.dll; do [ -f "$d" ] && erefs+=("-r:$d"); done
  "${PIN[@]}" "$DOTNET" "$CSC" "${common[@]}" -define:UNITY_EDITOR -out:"$OUT/Editor.dll" "${erefs[@]}" Assets/Scripts/Editor/*.cs > "$OUT/editor.txt" 2>&1; erc=$?
  grep -E "error CS" "$OUT/editor.txt" | sed "s|$PWD/||" | sort -u | head -60
  echo "editor: exit $erc ($(grep -c 'error CS' "$OUT/editor.txt") errors)"; rc=$erc
fi
exit $rc
