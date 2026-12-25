#!/usr/bin/env bash
# Level 1 tests (Ishaan 2026-12-25): pure-logic tests over the REAL production code, on the laptop in seconds, with no Unity editor,
# import, scene, graphics, Blender or game. It compiles the whole of Assets/Scripts/Runtime (as quick-compile.sh does, so the tests
# call the shipping classes, never a copy) plus the test groups (Assets/Scripts/Editor/QuickTestKit.cs and *QuickTests.cs) with the
# C# compiler bundled in the installed Unity, then runs them on Unity's bundled Mono, pinned to one efficiency-core thread.
# The same groups run inside Unity as FPSKitBatch.VerifyQuickTests, to compare. A pass here proves the logic only: never Unity
# physics, rendering, scene integration, NavMesh or performance.
#   Tools/quick-tests.sh [all|<group>|<test id>]   e.g. contact, KCR-03
# Env: QT_CPUS (default 8, one E-core thread; at most two, e.g. 8-9), QT_STOP_AT (default 90: refuse to start or stop above this C).
# Exit: 0 all passed; 1 any failure, a filter that matched nothing, a compile error or heat. Log: Logs/quick-tests-<time>.log.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
FILTER="${1:-all}"; CPUS="${QT_CPUS:-8}"; STOP_AT="${QT_STOP_AT:-90}"
ED="${FPSKIT_UNITY_DATA:-$HOME/Unity/Hub/Editor/6000.6.0f1/Editor/Data}"
DOTNET="$ED/NetCoreRuntime/dotnet"; CSC="$ED/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"; MONO="$ED/MonoBleedingEdge/bin/mono"
[ -x "$DOTNET" ] && [ -f "$CSC" ] && [ -x "$MONO" ] || { echo "quick-tests: no bundled compiler or Mono under $ED"; exit 1; }
case "$CPUS" in *,*|*-*) n=$(( ${CPUS##*[-,]} - ${CPUS%%[-,]*} + 1 )); [ "$n" -le 2 ] || { echo "quick-tests: at most two threads (QT_CPUS=$CPUS)"; exit 1; } ;; esac
temp() { sensors 2>/dev/null | grep 'Package id' | grep -o '+[0-9]*' | head -1 | tr -d + || true; }
t0c="$(temp)"; [ -n "$t0c" ] && [ "$t0c" -ge "$STOP_AT" ] && { echo "quick-tests: CPU at $t0c C, not starting (limit $STOP_AT)"; exit 1; }
mkdir -p Logs; LOG="Logs/quick-tests-$(date +%Y%m%d-%H%M%S).log"
REV="$(git rev-parse --short=8 HEAD)"; DIRTY="$(git status --porcelain -- Assets/Scripts Tools/QuickTests | wc -l)"
WORK="$(mktemp -d "${TMPDIR:-/tmp}/fpskit-quick-tests.XXXXXX")"; trap 'rm -rf "${WORK:?}"' EXIT
PIN=(taskset -c "$CPUS"); command -v taskset >/dev/null || PIN=()
refs=("-r:$ED/NetStandard/ref/2.1.0/netstandard.dll" "-r:$ED/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll")
for d in "$ED"/Managed/UnityEngine/UnityEngine*.dll; do refs+=("-r:$d"); done
for d in Library/ScriptAssemblies/*.dll; do case "$(basename "$d")" in Assembly-CSharp*|*Test*|*CodeGen*|*Editor*) continue ;; esac; refs+=("-r:$d"); done
common=(-nologo -nostdlib -noconfig -langversion:9.0 -nowarn:0169,0414,0649,0067,0618,0612,1701,1702 -define:UNITY_6000_0_OR_NEWER -define:UNITY_STANDALONE_LINUX -define:ENABLE_INPUT_SYSTEM -define:ENABLE_LEGACY_INPUT_MANAGER)
{
  echo "quick-tests: filter $FILTER, revision $REV$([ "$DIRTY" -gt 0 ] && echo " + $DIRTY uncommitted script file(s)"), threads $CPUS, CPU ${t0c:-?} C"
  # the whole production runtime, cached by the hash of its sources (a changed file always recompiles)
  HASH="$(cat Assets/Scripts/Runtime/*.cs | sha1sum | cut -c1-12)"; CACHE="${TMPDIR:-/tmp}/fpskit-quick-tests-cache"; mkdir -p "$CACHE"
  s=$(date +%s.%N)
  if [ ! -f "$CACHE/Runtime-$HASH.dll" ]; then
    rm -f "$CACHE"/Runtime-*.dll
    "${PIN[@]}" "$DOTNET" "$CSC" "${common[@]}" -target:library -out:"$WORK/Runtime.dll" "${refs[@]}" Assets/Scripts/Runtime/*.cs > "$WORK/rt.txt" 2>&1 \
      || { grep 'error CS' "$WORK/rt.txt" | sed "s|$PWD/||" | head -30; echo "quick-tests: FAIL production runtime does not compile"; exit 1; }
    cp "$WORK/Runtime.dll" "$CACHE/Runtime-$HASH.dll"; how="compiled"
  else how="unchanged, reused"; fi
  cp "$CACHE/Runtime-$HASH.dll" "$WORK/Runtime.dll"
  printf 'runtime (%s, all %s files): %.1f s\n' "$how" "$(ls Assets/Scripts/Runtime/*.cs | wc -l)" "$(echo "$(date +%s.%N) - $s" | bc)"
  s=$(date +%s.%N)
  "${PIN[@]}" "$DOTNET" "$CSC" "${common[@]}" -define:UNITY_EDITOR -target:exe -out:"$WORK/QuickTests.exe" "${refs[@]}" "-r:$WORK/Runtime.dll" \
    Assets/Scripts/Editor/QuickTestKit.cs Assets/Scripts/Editor/*QuickTests.cs Tools/QuickTests/Main.cs > "$WORK/qt.txt" 2>&1 \
    || { grep 'error CS' "$WORK/qt.txt" | sed "s|$PWD/||" | head -30; echo "quick-tests: FAIL test groups do not compile"; exit 1; }
  printf 'test groups (%s): %.1f s\n' "$(ls Assets/Scripts/Editor/*QuickTests.cs | xargs -n1 basename | tr '\n' ' ')" "$(echo "$(date +%s.%N) - $s" | bc)"
  cp "$ED"/Managed/UnityEngine/UnityEngine.CoreModule.dll "$WORK/"
  MONO_PATH="$ED/MonoBleedingEdge/lib/mono/4.5:$ED/MonoBleedingEdge/lib/mono/4.5/Facades:$ED/Managed/UnityEngine" \
    /usr/bin/time -f "run: %e s wall, %U s cpu, %M KB peak memory" "${PIN[@]}" timeout 120 "$MONO" "$WORK/QuickTests.exe" "$FILTER"; rc=$?
  t1c="$(temp)"; echo "CPU after: ${t1c:-?} C"
  [ -n "$t1c" ] && [ "$t1c" -ge "$STOP_AT" ] && { echo "quick-tests: CPU reached $t1c C"; rc=1; }
  echo "quick-tests: $([ $rc = 0 ] && echo PASS || echo FAIL) (exit $rc)"; exit $(( rc == 0 ? 0 : 1 ))
} 2>&1 | tee "$LOG"; exit "${PIPESTATUS[0]}"
