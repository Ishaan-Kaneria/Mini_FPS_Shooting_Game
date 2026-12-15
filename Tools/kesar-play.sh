#!/usr/bin/env bash
# Starts the Kesar build with a HOME of its own beside the build, so its settings, pictures and anything it saves stay apart from
# the real game's save and coins. Copied next to Kesar.x86_64 as Play_Kesar.sh. Pictures: home/kesar/pictures.
#   ./Play_Kesar.sh                      play (1600 x 900 window)
#   ./Play_Kesar.sh -kesarTour <folder>  unattended: a picture and the draw calls at every spot, then quits
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"
mkdir -p "$DIR/home/kesar"
HOME="$DIR/home" exec "$DIR/Kesar.x86_64" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -kesarSave "$DIR/home/kesar" -logFile "$DIR/home/player.log" "$@"
