#!/usr/bin/env bash
# Runs on the Studio. Adds one line to ~/.lightning_studio/on_start.sh (Lightning runs it at every Studio start) that calls
# ~/FPSKitCloud/bin/on-start-recover.sh. Idempotent; keeps everything else in the file; a copy of the file is kept first.
#   bash install-on-start.sh            add the line        bash install-on-start.sh --remove     take it out again
set -euo pipefail
F="$HOME/.lightning_studio/on_start.sh"
LINE='[ -x "$HOME/FPSKitCloud/bin/on-start-recover.sh" ] && bash "$HOME/FPSKitCloud/bin/on-start-recover.sh"   # FPSKit: resume cut-off jobs'
[ -f "$F" ] || { echo "no $F (not a Lightning Studio?)"; exit 1; }
cp -p "$F" "$HOME/FPSKitCloud/Backups/on_start.sh.$(date -u +%Y%m%d-%H%M%S)"
if [ "${1:-}" = --remove ]; then grep -vF '# FPSKit: resume cut-off jobs' "$F" > "$F.tmp" && cat "$F.tmp" > "$F" && rm -f "$F.tmp"; echo "removed"; exit 0; fi
grep -qF '# FPSKit: resume cut-off jobs' "$F" && { echo "already installed"; exit 0; }
printf '\n%s\n' "$LINE" >> "$F"
echo "installed in $F"
