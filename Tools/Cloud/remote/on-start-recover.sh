#!/usr/bin/env bash
# Runs on the Studio at every start, called from ~/.lightning_studio/on_start.sh (one line, added by
# Tools/Cloud/remote/install-on-start.sh). After a restart (2026-12-07: the Studio stopped by itself mid-job), it resumes
# work that was cut off: first every job started with FPSKIT_AUTO_RESUME=1 (from its first unfinished step), then every
# chain that has not written its report. Jobs started without auto-resume are only listed. Log: ~/FPSKitCloud/Jobs/recover.log.
# Detached and delayed, so the Studio's own start-up (and the Unity licensing client) comes first.
ROOT="${FPSKIT_ROOT:-$HOME/FPSKitCloud}"
[ -x "$ROOT/bin/fpskit-job.sh" ] || exit 0
setsid nohup bash -c '
  sleep 120
  {
    echo "== $(date -u +%F" "%H:%M) Studio started (boot $(cat /proc/sys/kernel/random/boot_id))"
    # A new machine id after a restart leaves the Unity activation stale: say so once and resume nothing (it would only fail).
    if ! bash "'"$ROOT"'/bin/fpskit-job.sh" licence-check; then echo "nothing resumed until the licence is added again"; exit 0; fi
    bash "'"$ROOT"'/bin/fpskit-job.sh" recover
    for c in $(bash "'"$ROOT"'/bin/chain-after.sh" pending 2>/dev/null); do bash "'"$ROOT"'/bin/chain-after.sh" resume "$c"; done
  } >> "'"$ROOT"'/Jobs/recover.log" 2>&1
' > /dev/null 2>&1 < /dev/null &
