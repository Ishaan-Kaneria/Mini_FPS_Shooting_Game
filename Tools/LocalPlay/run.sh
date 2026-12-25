#!/bin/bash
set -eu
cd "$(dirname "$0")"
export KESAR_HOME="${KESAR_PREVIEW_HOME:-$HOME/.local/share/KesarLocalPlay}"
exec bash ./Play_Kesar.sh -kesarDevTools "$@"
