#!/usr/bin/env bash
# The built Kesar player, unattended on the Studio: a virtual screen and Mesa's software Vulkan (no graphics card there), so the
# pictures and the draw-call and triangle counts are real and the frame times mean nothing. Usage: kesar-tour.sh [tier 0|1|2] [folder]
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../../.."
TIER="${1:-1}"; OUT="$PWD/${2:-Build/Kesar/tour-$TIER}"; B=Build/Kesar/Linux
[ -x "$B/Kesar.x86_64" ] || { echo "[Kesar] FAIL tour: no player at $B"; exit 1; }
rm -rf "$OUT"; mkdir -p "$OUT"; rm -rf "$B/home"
export VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json LP_NUM_THREADS=4 SDL_VIDEODRIVER=x11
Xvfb :77 -screen 0 1600x900x24 -nolisten tcp >/dev/null 2>&1 & X=$!; trap 'kill $X 2>/dev/null' EXIT; sleep 2
DISPLAY=:77 timeout 1500 bash "$B/Play_Kesar.sh" -force-vulkan -kesarTour "$OUT" -kesarTier "$TIER"; CODE=$?
cp "$B/home/player.log" "$OUT/player.log" 2>/dev/null; rm -rf "$B/home"; N=$(ls "$OUT"/*.png 2>/dev/null | wc -l)
if [ $CODE -eq 0 ] && [ -f "$OUT/tour.json" ]; then echo "[Kesar] PASS tour tier $TIER: started, $N pictures, quit cleanly (exit 0)"; else echo "[Kesar] FAIL tour tier $TIER: exit $CODE, $N pictures"; tail -25 "$OUT/player.log"; exit 1; fi
