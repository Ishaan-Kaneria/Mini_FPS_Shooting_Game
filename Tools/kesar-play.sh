#!/usr/bin/env bash
# Starts Kesar and continues where you left off. Copied next to Kesar.x86_64 as Play_Kesar.sh. Everything it keeps is in ONE folder that
# every build uses, so a new build continues the same game: ~/.local/share/KesarGame (save/, save/backups/, save/pictures/, home/ = the
# game's settings, player.log). The main game's save, coins and settings are somewhere else and are never touched.
#   ./Play_Kesar.sh                      play (1600 x 900 window)
#   ./Play_Kesar.sh -kesarTour <folder>  unattended: a picture and the draw calls at every spot, then quits; never saves
#   KESAR_HOME=<folder> ./Play_Kesar.sh  another folder (the tests)
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"
KEEP="${KESAR_HOME:-$HOME/.local/share/KesarGame}"
mkdir -p "$KEEP/save" "$KEEP/home" || { echo "Kesar: cannot use the folder $KEEP"; exit 1; }
# two games at once would write the same save
exec 9> "$KEEP/lock"
if ! flock -n 9; then echo "Kesar is already open."; command -v notify-send > /dev/null && notify-send "Kesar" "Kesar is already open."; exit 1; fi
# the sound server is found by its socket and cookie under the REAL home and runtime folder: keep them before HOME is moved (M0 sound check)
REAL="$HOME"; RUN="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}"
[ -z "${PULSE_SERVER:-}" ] && [ -S "$RUN/pulse/native" ] && export PULSE_SERVER="unix:$RUN/pulse/native"
[ -z "${PULSE_COOKIE:-}" ] && [ -f "$REAL/.config/pulse/cookie" ] && export PULSE_COOKIE="$REAL/.config/pulse/cookie"
export HOME="$KEEP/home" XDG_CONFIG_HOME="$KEEP/home/.config" XDG_DATA_HOME="$KEEP/home/.local/share"
exec "$DIR/Kesar.x86_64" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -kesarSave "$KEEP/save" -logFile "$KEEP/player.log" "$@"
