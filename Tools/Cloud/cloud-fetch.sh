#!/usr/bin/env bash
# Brings a job's results home to Build/Cloud/<id>/ (git-ignored): the build, its JSON report, summary, resource samples and
# the full Unity logs. Never writes outside Build/Cloud/; never touches Assets/ or any source file.
#   Tools/Cloud/cloud-fetch.sh [id] [--no-build]       (default: the newest job; --no-build skips the player files)
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
id=""; nob=0; for a in "$@"; do case "$a" in --no-build) nob=1 ;; *) id="$a" ;; esac; done
[ -n "$id" ] || id=$(cloud "ls -1 $REMOTE_ROOT/Jobs | grep -E '^[0-9]{8}-' | sort | tail -1")
dst="$LOCAL_OUT/$id"; mkdir -p "$dst/logs"
R=(rsync -rlt --compress --compress-choice=zstd --compress-level=1 -e "ssh ${SSH_OPTS[*]}")
"${R[@]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Jobs/$id/" "$dst/job/"
"${R[@]}" --include="$id-*.log" --exclude='*' "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Logs/" "$dst/logs/"
"${R[@]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Reports/$id.json" "$dst/" 2>/dev/null || true
[ "$nob" = 1 ] || "${R[@]}" "$FPSKIT_CLOUD_HOST:$REMOTE_ROOT/Builds/$id/" "$dst/build/" 2>/dev/null || true
echo "cloud-fetch: $id -> ${dst#$PROJECT/} ($(du -sh "$dst" | cut -f1))"
[ -f "$dst/job/summary.txt" ] && cat "$dst/job/summary.txt"
exit 0
