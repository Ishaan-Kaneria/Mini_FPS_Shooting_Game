#!/usr/bin/env bash
# Starts the Kesar kirana prototype with its own HOME next to the build, so its test profile, Unity's window prefs and
# logs never touch the real game's save or settings. Copied next to KesarKirana.x86_64 as Play_KesarKirana.sh.
#   ./Play_KesarKirana.sh            (keeps the test profile between runs: quit and relaunch to test persistence)
#   ./Play_KesarKirana.sh --fresh    (starts a new test profile; the old one is kept as kirana_profile.json.old)
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export XAUTHORITY="${XAUTHORITY:-$HOME/.Xauthority}"
PROFILE="$DIR/home/profile"
mkdir -p "$PROFILE"
if [ "${1:-}" = "--fresh" ]; then
    [ -f "$PROFILE/kirana_profile.json" ] && mv "$PROFILE/kirana_profile.json" "$PROFILE/kirana_profile.json.old"
    shift
fi
HOME="$DIR/home" exec "$DIR/KesarKirana.x86_64" -kpProfile "$PROFILE" -logFile "$DIR/home/player.log" "$@"
