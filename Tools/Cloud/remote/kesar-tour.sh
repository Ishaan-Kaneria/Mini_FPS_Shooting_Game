#!/usr/bin/env bash
# The built Kesar player, unattended on the Studio: a virtual screen and Mesa's software Vulkan (no graphics card there), so the
# pictures and the draw-call and triangle counts are real and the frame times mean nothing. Usage: kesar-tour.sh [tier 0|1|2] [folder] [player folder] [file of views or ""] [more player arguments]
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../../.."
TIER="${1:-1}"; OUT="$PWD/${2:-Build/Kesar/tour-$TIER}"; B="${3:-Build/Kesar/Linux}"; VIEWS=(); [ -n "${4:-}" ] && VIEWS=(-kesarSpots "$PWD/$4"); VIEWS+=("${@:5}")
[ -x "$B/Kesar.x86_64" ] || { echo "[Kesar] FAIL tour: no player at $B"; exit 1; }
rm -rf "$OUT"; mkdir -p "$OUT"; rm -rf "$B/home"
SHIM="$PWD/Build/Kesar/vk"; mkdir -p "$SHIM"; gcc -shared -fPIC -o "$SHIM/lvp-as-gpu.so" Tools/Cloud/remote/lvp-as-gpu.c -ldl || exit 1
API=$(grep -oE '"api_version": *"[^"]+"' /usr/share/vulkan/icd.d/lvp_icd.json); echo "{\"file_format_version\":\"1.0.1\",\"ICD\":{\"library_path\":\"$SHIM/lvp-as-gpu.so\",$API}}" > "$SHIM/icd.json"
export VK_ICD_FILENAMES="$SHIM/icd.json" VK_DRIVER_FILES="$SHIM/icd.json" LP_NUM_THREADS=4 SDL_VIDEODRIVER=x11
Xvfb :77 -screen 0 1600x900x24 -nolisten tcp >/dev/null 2>&1 & X=$!; trap 'kill $X 2>/dev/null' EXIT; sleep 2
DISPLAY=:77 KESAR_HOME="$PWD/$B/home" timeout "${KESAR_TOUR_SECONDS:-4500}" bash "$B/Play_Kesar.sh" -force-vulkan -force-gfx-direct -kesarNoDrawer -kesarTour "$OUT" -kesarTier "$TIER" "${VIEWS[@]}"; CODE=$?
cp "$B/home/player.log" "$OUT/player.log" 2>/dev/null; rm -rf "$B/home"; N=$(ls "$OUT"/*.png 2>/dev/null | wc -l)
if [ $CODE -eq 0 ] && [ -f "$OUT/tour.json" ]; then echo "[Kesar] PASS tour tier $TIER: started, $N pictures, quit cleanly (exit 0)"; else echo "[Kesar] FAIL tour tier $TIER: exit $CODE, $N pictures"; tail -25 "$OUT/player.log"; exit 1; fi
