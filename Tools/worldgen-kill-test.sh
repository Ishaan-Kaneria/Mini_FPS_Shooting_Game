#!/usr/bin/env bash
# G1.3 real-kill recovery check (Docs/G1_PLAN.md): Unity generates the first neighbourhood into Build/WorldGenKill/ and
# kills its own process (SIGKILL, no clean-up) after N cell outputs; a second Unity process resumes the same store and
# must end byte-identical to a clean run (Build/WorldGen/g1-kill.json). Heavy: run it as a Studio sh: step, e.g.
#   Tools/Cloud/cloud-unity.sh check 'sh:Tools/worldgen-kill-test.sh 70'
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
AFTER="${1:-70}"
UNITY="${FPSKIT_UNITY:-$HOME/UnityCloud/Editor/Unity}"
LOGDIR="${FPSKIT_ROOT:-$PWD/Build}/Logs"; mkdir -p "$LOGDIR"
TAG="${FPSKIT_JOB:-local}"
"$UNITY" -batchmode -nographics -projectPath "$PWD" -executeMethod FPSKit.EditorTools.FPSKitBatch.WorldGenKill \
  -fpskitPhase kill -fpskitAfter "$AFTER" -logFile "$LOGDIR/$TAG-kill-a.log" < /dev/null > /dev/null 2>&1
code=$?
echo "kill phase exit $code (137 = killed as planned)"
grep -h "KILLING\|\[WorldGen\]" "$LOGDIR/$TAG-kill-a.log" | tail -3
[ "$code" = 137 ] || { echo "FAIL: the Unity process was not killed by the test (exit $code)"; exit 1; }
# a killed editor leaves its lock behind; the resume must not be refused for it
rm -f Temp/UnityLockfile
"$UNITY" -batchmode -nographics -projectPath "$PWD" -executeMethod FPSKit.EditorTools.FPSKitBatch.WorldGenKill \
  -fpskitPhase resume -logFile "$LOGDIR/$TAG-kill-b.log" < /dev/null > /dev/null 2>&1
code=$?
grep -h "\[WorldGenTest\]" "$LOGDIR/$TAG-kill-b.log"
echo "resume phase exit $code"
exit "$code"
