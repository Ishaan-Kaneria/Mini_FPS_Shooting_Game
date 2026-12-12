#!/usr/bin/env bash
# Background Blender on two efficient CPU threads, with the project's existing heat thresholds.
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
. Tools/heat.sh
tree() {
    local item
    for item in "$@"; do
        echo "$item"
        tree $(pgrep -P "$item" || true)
    done
}
taskset -c "${BLENDER_CPUS:-8-9}" nice -n 15 /snap/blender/current/blender "$@" &
BLENDER_JOB=$!
GUARD_JOB=""
if command -v sensors >/dev/null; then
    (
        paused=0
        while kill -0 "$BLENDER_JOB" 2>/dev/null; do
            if [ "$paused" = 0 ] && heat_hot; then
                kill -STOP $(tree "$BLENDER_JOB") 2>/dev/null || true
                paused=1
                echo "blender-batch: paused for heat ($(heat_now))"
            fi
            if [ "$paused" = 1 ] && heat_cool; then
                kill -CONT $(tree "$BLENDER_JOB") 2>/dev/null || true
                paused=0
                echo "blender-batch: resumed after cooling"
            fi
            sleep 3
        done
    ) &
    GUARD_JOB=$!
fi
cleanup() {
    [ -z "$GUARD_JOB" ] || kill "$GUARD_JOB" 2>/dev/null || true
    if kill -0 "$BLENDER_JOB" 2>/dev/null; then
        local remaining
        remaining="$(tree "$BLENDER_JOB")"
        kill -TERM $remaining 2>/dev/null || true
        kill -CONT $remaining 2>/dev/null || true
        sleep 1
        kill -KILL $remaining 2>/dev/null || true
    fi
}
trap cleanup EXIT
wait "$BLENDER_JOB"
RESULT=$?
exit "$RESULT"
