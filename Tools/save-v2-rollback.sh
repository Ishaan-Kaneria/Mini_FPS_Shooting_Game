#!/usr/bin/env bash
# Save v2 one-command rollback (Docs/proposals/SAVE_V2_PROPOSAL.md section 7.4, approved 2026-12-13).
#   Tools/save-v2-rollback.sh            move worlds/ aside (kept, never deleted) and switch Save v2 off (savev2.off)
#   Tools/save-v2-rollback.sh --on       switch Save v2 back on (the next safe point migrates afresh from v1)
#   Tools/save-v2-rollback.sh --status   show what is there
#   --dir DIR                            the game's data folder (default: this laptop's Linux player/editor folder,
#                                        ~/.config/unity3d/<company>/<product>); tests pass their own
# v1 (world.json, PlayerPrefs) is never touched: it is the game's reader throughout. Close the game first.
# Android: the same two steps on the phone's app data (adb), not done by this script.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
mode=off; dir=""
while [ $# -gt 0 ]; do
  case "$1" in
    --on) mode=on ;;
    --status) mode=status ;;
    --dir) dir="$2"; shift ;;
    *) echo "save-v2-rollback: unknown argument $1"; exit 2 ;;
  esac; shift
done
if [ -z "$dir" ]; then
  company=$(sed -n 's/^  companyName: //p' ProjectSettings/ProjectSettings.asset | head -1)
  product=$(sed -n 's/^  productName: //p' ProjectSettings/ProjectSettings.asset | head -1)
  dir="$HOME/.config/unity3d/$company/$product"
fi
worlds="$dir/worlds"; flag="$dir/savev2.off"
case "$mode" in
  status)
    echo "data folder: $dir"
    [ -f "$flag" ] && echo "Save v2: OFF ($flag)" || echo "Save v2: on"
    [ -d "$worlds" ] && echo "worlds/: $(find "$worlds" -name manifest.json | wc -l) world(s)" || echo "worlds/: none"
    ls -d "$dir"/worlds.rolledback-* 2>/dev/null | sed 's/^/kept: /' || true
    [ -f "$dir/world.json" ] && echo "v1 world.json: present ($(wc -c < "$dir/world.json") bytes)" || echo "v1 world.json: none" ;;
  off)
    if pgrep -f "Mini_FPS_Shooting_Game|FPSKit.x86_64" >/dev/null 2>&1 && [ -z "${FPSKIT_SAVEV2_FORCE:-}" ] && [ "$dir" = "$HOME/.config/unity3d/$(sed -n 's/^  companyName: //p' ProjectSettings/ProjectSettings.asset | head -1)/$(sed -n 's/^  productName: //p' ProjectSettings/ProjectSettings.asset | head -1)" ]; then
      echo "save-v2-rollback: the game or editor seems to be running: close it first (or FPSKIT_SAVEV2_FORCE=1)"; exit 3
    fi
    mkdir -p "$dir"; touch "$flag"
    if [ -d "$worlds" ]; then
      kept="$dir/worlds.rolledback-$(date +%Y%m%d-%H%M%S)"
      mv "$worlds" "$kept"
      echo "save-v2-rollback: Save v2 off; worlds/ moved to $kept (v1 untouched)"
    else
      echo "save-v2-rollback: Save v2 off; there was no worlds/ (v1 untouched)"
    fi ;;
  on)
    rm -f "$flag"
    echo "save-v2-rollback: Save v2 on; the next safe point migrates from v1 again" ;;
esac
