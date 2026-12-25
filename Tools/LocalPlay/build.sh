#!/bin/bash
# Local offline Mono preview only. Recompile the gameplay assembly in a copy of the user's own Linux player.
set -euo pipefail
cd "$(dirname "$0")/../.."
base=Build/Kesar/Linux-dev-de835cc4
dest=Build/Kesar/Linux-LocalPlay
ed="$HOME/Unity/Hub/Editor/6000.6.0f1/Editor/Data"
m=Kesar_Data/Managed
w=$(mktemp -d)
trap 'rm -rf "$w"' EXIT
test -f "$base/$m/Assembly-CSharp.dll"
export DOTNET_PROCESSOR_COUNT=1
args=()
for f in "$base/$m"/*.dll; do [[ $f == */Assembly-CSharp.dll ]] || args+=("-r:$f"); done
files=()
for f in Assets/Scripts/Runtime/*.cs; do
 if [[ $f == */KesarPlayer.cs ]]; then
  sed '/BuildScreen(); Toast/i\        if (!GetComponent<LocalPlay>()) gameObject.AddComponent<LocalPlay>();' "$f" > "$w/KesarPlayer.cs"
  grep -q 'AddComponent<LocalPlay>' "$w/KesarPlayer.cs"
  files+=("$w/KesarPlayer.cs")
 elif [[ $f == */QualityTiers.cs ]]; then
  sed '/public static void ApplyPost(Camera baseCamera)/{n;a\        if (UnityEngine.SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
  }' "$f" > "$w/QualityTiers.cs"
  files+=("$w/QualityTiers.cs")
 elif [[ $f == */DrivableCar.cs ]]; then
  sed "s/c == null || c.Wrecked)/c == null || c.Wrecked || c.GetComponent<LocalPaint>())/" "$f" > "$w/DrivableCar.cs"
  files+=("$w/DrivableCar.cs")
 else files+=("$f"); fi
done
taskset -c 8 "$ed/NetCoreRuntime/dotnet" "$ed"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll -parallel- -target:library -nologo -noconfig -nostdlib -langversion:9.0 -optimize+ -nowarn:0169,0414,0649,0067,0618,0612,1701,1702 -define:UNITY_6000_0_OR_NEWER,UNITY_STANDALONE_LINUX,UNITY_STANDALONE,ENABLE_INPUT_SYSTEM,ENABLE_LEGACY_INPUT_MANAGER -out:"$w/Assembly-CSharp.dll" "${args[@]}" "${files[@]}" Tools/LocalPlay/*.cs
if [[ ! -e "$dest" ]]; then
 mkdir "$w/player"
 cp -a "$base"/{Kesar.x86_64,Kesar_Data,UnityPlayer.so,libdecor*.so*,Play_Kesar.sh} "$w/player/"
 mv "$w/player" "$dest"
fi
OPENBLAS_NUM_THREADS=1 taskset -c 8 Tools/worldmap/.venv/bin/python Tools/LocalPlay/soldier.py "$w/unit.bin"
cp "$w"/unit.bin* "$dest/"
cp "$w/Assembly-CSharp.dll" "$dest/$m/local.tmp"
mv "$dest/$m/local.tmp" "$dest/$m/Assembly-CSharp.dll"
sed "s@share/KesarGame@share/KesarLocalPlay@g" "$base/Play_Kesar.sh" > "$dest/Play_Kesar.sh"
cp Tools/LocalPlay/run.sh "$dest/Play_Local.sh"
echo "Run $dest/Play_Local.sh"
