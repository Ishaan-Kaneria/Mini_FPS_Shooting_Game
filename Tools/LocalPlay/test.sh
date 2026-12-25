#!/bin/bash
set -eu
cd "$(dirname "$0")/../.."
ed="$HOME/Unity/Hub/Editor/6000.6.0f1/Editor/Data"
m="$PWD/Build/Kesar/Linux-dev-de835cc4/Kesar_Data/Managed"
w=$(mktemp -d)
trap 'rm -rf "$w"' EXIT
taskset -c 8 "$ed/NetCoreRuntime/dotnet" "$ed"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll -parallel- -nologo -noconfig -nostdlib -r:"$m/mscorlib.dll" -r:"$m/netstandard.dll" -r:"$m/UnityEngine.CoreModule.dll" -out:"$w/test.exe" Tools/LocalPlay/{Games,Tests/Check}.cs
ulimit -c 0
MONO_PATH="$m" taskset -c 8 "$ed/MonoBleedingEdge/bin/mono" "$w/test.exe"
