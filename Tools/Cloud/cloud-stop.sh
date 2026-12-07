#!/usr/bin/env bash
# Cancels one cloud job: its own Unity process tree only (TERM, then KILL after 60 s). Never touches other processes.
#   Tools/Cloud/cloud-stop.sh <id>
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
job stop "${1:?job id (Tools/Cloud/cloud-status.sh lists them)}"
