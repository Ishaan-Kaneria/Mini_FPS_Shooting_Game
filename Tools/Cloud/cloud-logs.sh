#!/usr/bin/env bash
# The lines that matter from a job's Unity logs (errors, [FPSKit] lines, build result), never the whole log, plus its summary.
#   Tools/Cloud/cloud-logs.sh [id] [lines per step, default 25]     (default id: the newest job)
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
id="${1:-}"; [ -n "$id" ] || id=$(cloud "ls -1 $REMOTE_ROOT/Jobs | grep -E '^[0-9]{8}-' | sort | tail -1")
job status "$id"
job logs "$id" "${2:-25}"
