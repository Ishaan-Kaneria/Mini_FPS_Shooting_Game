#!/usr/bin/env bash
# Starts the Kesar inspection walkthrough with its own HOME next to the build, so its test profile (the kirana's saved
# shop record), Unity's window prefs and logs never touch the real game's save or settings. Copied next to
# KesarInspection.x86_64 as Play_KesarInspection.sh.
#   ./Play_KesarInspection.sh                 play (keys: WASD + mouse, M directory, O where-am-I line, F1 hide all, E door/use)
#   ./Play_KesarInspection.sh --fresh         a new test profile (the old one is kept as kirana_profile.json.old)
#   ./Play_KesarInspection.sh --tour <dir>    the graphics check: every entry, every route (doors shut, then open), a purchase
#                                             in every shop, screenshots, then quits
#   ./Play_KesarInspection.sh -insShots <dir> the repeatable checks (the directory's Checks row): stills and clips, then quits
#   ./Play_KesarInspection.sh -kpTest -kpOut <file>   the kirana v3 checks
#   ./Play_KesarInspection.sh -insMetrics <file.json> [-insNoStream]   memory and draw calls at every entry and room spot
#                                             (v5; -insNoStream loads every interior at once, as v4 did), then quits
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"
PROFILE="$DIR/home/profile"
mkdir -p "$PROFILE"
ARGS=()
while [ $# -gt 0 ]; do
    case "$1" in
        --fresh) [ -f "$PROFILE/kirana_profile.json" ] && mv "$PROFILE/kirana_profile.json" "$PROFILE/kirana_profile.json.old"
                 [ -f "$PROFILE/garments.json" ] && mv "$PROFILE/garments.json" "$PROFILE/garments.json.old" ;;
        --tour) ARGS+=(-insTour "$(mkdir -p "$2" && cd "$2" && pwd)"); shift ;;
        *) ARGS+=("$1") ;;
    esac
    shift
done
HOME="$DIR/home" exec "$DIR/KesarInspection.x86_64" -kpProfile "$PROFILE" -logFile "$DIR/home/player.log" "${ARGS[@]}"
