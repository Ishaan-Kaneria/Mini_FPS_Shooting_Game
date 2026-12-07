# Sourced by Tools/Cloud/cloud-*.sh (Docs/CLOUD_DEVELOPMENT.md). Laptop side only.
#
# The SSH destination is not in git: it comes from FPSKIT_CLOUD_HOST, else Tools/Cloud/cloud.local.conf (git-ignored), which
# holds one line, FPSKIT_CLOUD_HOST=<user>@ssh.lightning.ai. The key itself stays in ~/.ssh (its config entry for
# ssh.lightning.ai picks it). Connections are shared for 10 minutes (ControlMaster), so a status check costs one round trip.
set -euo pipefail
CLOUD_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$(cd "$CLOUD_DIR/../.." && pwd)"
[ -f "$CLOUD_DIR/cloud.local.conf" ] && . "$CLOUD_DIR/cloud.local.conf"
: "${FPSKIT_CLOUD_HOST:?set FPSKIT_CLOUD_HOST or write it to Tools/Cloud/cloud.local.conf}"
REMOTE_ROOT="${FPSKIT_CLOUD_ROOT:-/teamspace/studios/this_studio/FPSKitCloud}"
LOCAL_OUT="$PROJECT/Build/Cloud"
SSH_OPTS=(-o BatchMode=yes -o ConnectTimeout=20 -o ControlMaster=auto -o "ControlPath=$HOME/.ssh/cm-fpskit-%C" -o ControlPersist=600)

# Runs a command on the Studio under bash (its login shell is zsh). Exit 255 = no connection.
cloud() {
  local rc=0
  ssh "${SSH_OPTS[@]}" "$FPSKIT_CLOUD_HOST" "bash -lc $(printf '%q' "$*")" || rc=$?
  if [ "$rc" = 255 ]; then
    echo "cloud: cannot reach the Studio (asleep, stopped, or no network). Nothing was run, here or there." >&2
    echo "cloud: start it from the Lightning page, then retry. Heavy Unity work is NOT moved back to the laptop automatically." >&2
  fi
  return "$rc"
}
job() { cloud "bash $REMOTE_ROOT/bin/fpskit-job.sh $*"; }

# One licence seat: no cloud editor while an editor for this project runs on the laptop (override: FPSKIT_CLOUD_ALLOW_LOCAL_EDITOR=1).
refuse_if_local_editor() {
  [ "${FPSKIT_CLOUD_ALLOW_LOCAL_EDITOR:-0}" = 1 ] && return 0
  if pgrep -af unity 2>/dev/null | grep -iF -- "-projectpath $PROJECT" | grep -viE 'AssetImportWorker|unity-batch' | grep -q .; then
    echo "cloud: a Unity editor is open on this laptop. One Student seat, one editor at a time: close it first" >&2
    echo "cloud: (or set FPSKIT_CLOUD_ALLOW_LOCAL_EDITOR=1 if your licence allows both)." >&2
    exit 5
  fi
}
