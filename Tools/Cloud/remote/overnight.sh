#!/usr/bin/env bash
# Runs on the Studio. The unattended overnight queue (Docs/CLOUD_DEVELOPMENT.md "Overnight queue"): one task after another,
# each Unity task through fpskit-job.sh (its lock, preflight, logs, samples, bounded retries), dependencies honoured, a
# checkpoint after every task, a report at the end. Needs nothing from the laptop.
#
#   overnight.sh start            launch detached; prints the queue id
#   overnight.sh resume <qid>     run again, skipping tasks already finished (after a Studio restart)
#   overnight.sh status [qid]     one line per task
#
# State: ~/FPSKitCloud/Jobs/<qid>/tasks.tsv (task, status, job, start, end, note). Report: ~/FPSKitCloud/Reports/<qid>.md.
set -uo pipefail
ROOT="${FPSKIT_ROOT:-$HOME/FPSKitCloud}"
BIN="$ROOT/bin"; JOBS="$ROOT/Jobs"; P="$ROOT/Project"
J="bash $BIN/fpskit-job.sh"
QLOCK="$JOBS/overnight.lock"
now() { date +%s; }

# name | depends on (comma list or -) | step timeout min | kind | what
TASKS='
wait-cold-build   | -               | 240 | shell | wait_cold
validate-cold     | wait-cold-build | 10  | shell | validate cold
warm-build        | wait-cold-build | 120 | unity | build-linux-warm FPSKitCloudBuild.Linux -- -fpskitScenes menu -fpskitOut @ROOT@/Builds/@JOB@ -fpskitReport @ROOT@/Reports/@JOB@.json
validate-warm     | warm-build      | 10  | shell | validate warm
compare-builds    | warm-build      | 5   | shell | compare_builds
asset-audit       | wait-cold-build | 60  | unity | audit FPSKitBatch.AuditAssetCost
save-prefs        | -               | 2   | shell | prefs_backup
checks            | wait-cold-build | 30  | unity | checks FPSKitBatch.CompileCheck FPSKitBatch.VerifyStatics FPSKitBatch.VerifyControls FPSKitBatch.VerifyLevels FPSKitBatch.VerifyStore FPSKitBatch.VerifyRosters FPSKitBatch.VerifySaveRename FPSKitBatch.VerifyObjectives FPSKitBatch.VerifyCombat FPSKitBatch.VerifyWounds FPSKitBatch.VerifyBomb FPSKitBatch.VerifyFlow FPSKitBatch.VerifyTerrain FPSKitBatch.VerifyReach FPSKitBatch.VerifyZone FPSKitBatch.VerifyDevices FPSKitBatch.VerifyTouch FPSKitBatch.VerifyHudLayout FPSKitBatch.VerifyFists FPSKitBatch.VerifyReplay
world-flow        | wait-cold-build | 30  | unity | worldflow FPSKitBatch.VerifyWorldFlow
continue-quit     | wait-cold-build | 30  | unity | continue FPSKitBatch.VerifyContinueA FPSKitBatch.VerifyContinueB
continue-restore  | continue-quit?  | 15  | shell | continue_restore
stream-isolated   | wait-cold-build | 150 | unity | stream FPSKitBatch.VerifyDesertStream
stream-integrated | wait-cold-build | 150 | unity | stream-int FPSKitBatch.VerifyDesertStreamIntegrated
desert-baseline   | wait-cold-build | 90  | unity | baseline FPSKitBatch.MeasureDesertBaseline
m15-compile       | wait-cold-build | 30  | shell | m15_compile
restore-prefs     | save-prefs      | 2   | shell | prefs_restore
android-install   | wait-cold-build | 60  | shell | android_install
android-build     | android-install | 240 | unity | build-android FPSKitCloudBuild.Android -- -fpskitScenes menu -fpskitOut @ROOT@/Builds/@JOB@ -fpskitReport @ROOT@/Reports/@JOB@.json
'
# "dep?" = run after it whatever its result (clean-up steps).
KEEP_GOING_KINDS="checks"

field() { echo "$1" | cut -d'|' -f"$2" | sed 's/^ *//; s/ *$//'; }
state() { awk -F'\t' -v t="$1" '$1 == t {s = $2} END {print s}' "$Q/tasks.tsv"; }
mark() { printf '%s\t%s\t%s\t%s\t%s\t%s\n' "$1" "$2" "${3:-}" "${4:-}" "${5:-}" "${6:-}" >> "$Q/tasks.tsv"; }
log() { echo "$(date -u +%FT%TZ) $*" >> "$Q/queue.log"; }

# Starts a fpskit job (waiting while another holds the Unity lock, at most 4 h) and waits for it; echoes the job id.
run_job() {
  local timeout_min="$1"; shift
  local out rc id waited=0
  while :; do
    out=$(FPSKIT_STEP_TIMEOUT=$((timeout_min * 60)) FPSKIT_KEEP_GOING="$KG" $J start "$@" 2>&1); rc=$?
    [ "$rc" = 3 ] && [ "$waited" -lt 240 ] && { sleep 60; waited=$((waited + 1)); continue; }
    break
  done
  [ "$rc" = 0 ] || { echo "start refused (exit $rc): $(echo "$out" | tail -2 | tr '\n' ' ')" >&2; return 1; }
  id=$(echo "$out" | tail -1); echo "$id"
  while :; do st=$(cat "$JOBS/$id/status" 2>/dev/null); case "$st" in queued|running) sleep "${FPSKIT_POLL:-30}" ;; *) break ;; esac
    kill -0 "$(cat "$JOBS/$id/runner.pid" 2>/dev/null || echo 0)" 2>/dev/null || { [ "$(cat "$JOBS/$id/status")" = running ] && echo interrupted > "$JOBS/$id/status"; break; }
  done
  [ "$(cat "$JOBS/$id/status")" = passed ]
}

# --- shell tasks ---------------------------------------------------------------------------------------------------
wait_cold() {   # the cold build started before the queue: wait for it, record its id
  local id; id=$(ls -1 "$JOBS" | grep -E '^[0-9]{8}-[0-9]{6}-build-linux$' | sort | head -1)
  [ -n "$id" ] || { echo "no cold build job found"; return 1; }
  echo "$id" > "$Q/cold_job"
  while :; do st=$(cat "$JOBS/$id/status"); case "$st" in queued|running) kill -0 "$(cat "$JOBS/$id/runner.pid")" 2>/dev/null || { echo "cold build runner gone"; return 1; }; sleep 60 ;; *) break ;; esac; done
  echo "cold build $id: $st"; [ "$st" = passed ]
}
validate() {    # cold|warm: files present, report says Succeeded, the player starts headless and survives 45 s
  local id; id=$( [ "$1" = cold ] && cat "$Q/cold_job" || cat "$Q/job_warm-build" )
  local b="$ROOT/Builds/$id"; local f="$b/FPSKit.x86_64"
  for x in "$f" "$b/UnityPlayer.so" "$b/FPSKit_Data/globalgamemanagers" "$ROOT/Reports/$id.json"; do [ -e "$x" ] || { echo "missing $x"; return 1; }; done
  grep -q '"result":"Succeeded"' "$ROOT/Reports/$id.json" || { echo "report is not Succeeded"; return 1; }
  echo "files: $(find "$b" -type f | wc -l), $(du -sh "$b" | cut -f1)"
  # A disposable profile: the player's prefs live under ~/.config/unity3d on the Studio (backed up by save-prefs).
  timeout 45 "$f" -batchmode -nographics -logFile "$Q/smoke-$1.log" > /dev/null 2>&1; local rc=$?
  if grep -aqE "Crash!!!|Segmentation fault|Caught fatal signal" "$Q/smoke-$1.log"; then echo "player crashed (exit $rc)"; return 1; fi
  [ "$rc" = 124 ] || [ "$rc" = 0 ] || { echo "player exited $rc within 45 s"; return 1; }
  echo "player ran headless for 45 s without a crash (exit $rc)"
}
compare_builds() { python3 "$BIN/overnight-report.py" builds "$ROOT" "$(cat "$Q/cold_job")" "$(cat "$Q/job_warm-build")" > "$Q/builds.md"; cat "$Q/builds.md"; }
prefs_backup() {  # the Studio's own PlayerPrefs + world save (no player data lives here; kept anyway)
  local c="$HOME/.config/unity3d/DefaultCompany"; [ -d "$c" ] || { echo "no prefs yet"; return 0; }
  tar -C "$HOME/.config/unity3d" -czf "$Q/prefs-before.tgz" DefaultCompany && echo "saved $(du -h "$Q/prefs-before.tgz" | cut -f1)"
}
prefs_restore() {
  [ -f "$Q/prefs-before.tgz" ] || { echo "nothing to restore"; return 0; }
  rm -rf "$HOME/.config/unity3d/DefaultCompany"; tar -C "$HOME/.config/unity3d" -xzf "$Q/prefs-before.tgz" && echo restored
}
continue_restore() {  # continue-test.sh's last step: put back the save VerifyContinueA borrowed, if B did not
  [ -f "$P/Library/FPSKitTestBackup/wallet.txt" ] || { echo "no backup left: nothing to restore"; return 0; }
  KG=0 run_job 15 continue-restore FPSKitBatch.RestoreContinueBackup > "$Q/job_continue-restore-unity"
}
m15_compile() {   # M1.5 drafts (never compiled): compile-only, in the Studio copy, then removed again
  local src="$ROOT/Artifacts/m15-drafts" rt="$P/Assets/Scripts/Runtime/M15Draft" ed="$P/Assets/Scripts/Editor/M15Draft"
  [ -d "$src" ] || { echo "no drafts"; return 1; }
  mkdir -p "$rt" "$ed"; cp "$src"/NetIds.cs "$src"/CoopWorld.cs "$src"/CoopSession.cs "$src"/NetProbe.cs "$rt"/; cp "$src"/FPSKitNetTest.cs "$ed"/
  KG=0 run_job 30 m15-compile FPSKitBatch.CompileCheck > "$Q/job_m15-compile-unity"; local rc=$?
  mkdir -p "$ROOT/Logs"; cp "$ROOT/Logs/$(cat "$Q/job_m15-compile-unity")-1.log" "$Q/m15-compile.log" 2>/dev/null
  grep -aE "error CS[0-9]+" "$Q/m15-compile.log" | sed 's/.*Assets/Assets/' | sort -u | head -40 > "$Q/m15-errors.txt"
  rm -rf "$rt" "$rt.meta" "$ed" "$ed.meta"
  KG=0 run_job 30 m15-uncompile FPSKitBatch.CompileCheck > /dev/null || echo "WARNING: the project did not compile again after removing the drafts"
  [ "$rc" = 0 ] && echo "drafts compile cleanly" || { echo "drafts do not compile: $(wc -l < "$Q/m15-errors.txt") distinct errors (m15-errors.txt)"; return 1; }
}
android_install() { bash "$BIN/install-android.sh"; }

# --- the queue ------------------------------------------------------------------------------------------------------
run_queue() {
  exec 8>"$QLOCK"; flock -n 8 || { echo "another overnight queue is running"; exit 3; }
  echo running > "$Q/status"; log "queue start (pid $$, boot $(cut -c1-8 /proc/sys/kernel/random/boot_id))"
  echo "$TASKS" | grep -v '^\s*$' | while IFS= read -r line; do
    t=$(field "$line" 1); deps=$(field "$line" 2); tmo=$(field "$line" 3); kind=$(field "$line" 4); what=$(field "$line" 5)
    case "$(state "$t")" in passed|failed|skipped) continue ;; esac      # checkpoint: done before a restart
    skip=""
    if [ "$deps" != "-" ]; then for d in ${deps//,/ }; do
      if [ "${d%\?}" != "$d" ]; then [ -n "$(state "${d%\?}")" ] || skip="${d%\?} did not run"; continue; fi
      [ "$(state "$d")" = passed ] || skip="needs $d ($(state "$d"))"; done; fi
    [ -n "$skip" ] && { mark "$t" skipped "" "" "" "$skip"; log "$t skipped: $skip"; continue; }
    s=$(now); log "$t start"; mark "$t" running "" "$s"
    if [ "$kind" = unity ]; then
      KG=0; case " $KEEP_GOING_KINDS " in *" ${what%% *} "*) KG=1 ;; esac
      # shellcheck disable=SC2086
      id=$(run_job "$tmo" $what 2> "$Q/$t.err"); rc=$?
      echo "$id" > "$Q/job_$t"; note="job $id: $(cat "$JOBS/$id/status" 2>/dev/null || head -c 200 "$Q/$t.err")"
    else
      timeout $((tmo * 60)) bash -c "source '$0' _lib; $what" > "$Q/$t.out" 2>&1; rc=$?; id=""
      note=$(tail -1 "$Q/$t.out" | cut -c1-200)
    fi
    st=$([ "$rc" = 0 ] && echo passed || echo failed); mark "$t" "$st" "$id" "$s" "$(now)" "$note"; log "$t $st: $note"
  done
  log "queue end"; python3 "$BIN/overnight-report.py" final "$ROOT" "$QID" > "$ROOT/Reports/$QID.md" 2> "$Q/report.err"
  echo finished > "$Q/status"; log "report: $ROOT/Reports/$QID.md"
}

case "${1:-}" in
  _lib) ;;                                   # sourced by the shell tasks for the functions above
  start) QID="overnight-$(date -u +%Y%m%d-%H%M)"; Q="$JOBS/$QID"; mkdir -p "$Q"
         flock -n "$QLOCK" true || { echo "another overnight queue is running"; exit 3; }
         printf 'task\tstatus\tjob\tstart\tend\tnote\n' > "$Q/tasks.tsv"
         QID="$QID" Q="$Q" setsid nohup bash "$0" _run "$QID" > "$Q/runner.log" 2>&1 < /dev/null &
         echo "$!" > "$Q/runner.pid"; echo "$QID" ;;
  resume) QID="${2:?qid}"; Q="$JOBS/$QID"; [ -d "$Q" ] || { echo "no queue $QID"; exit 1; }
          awk -F'\t' '$2 == "running" {next} {print}' "$Q/tasks.tsv" > "$Q/tasks.tmp" && mv "$Q/tasks.tmp" "$Q/tasks.tsv"
          setsid nohup bash "$0" _run "$QID" >> "$Q/runner.log" 2>&1 < /dev/null & echo "$!" > "$Q/runner.pid"; echo "resumed $QID" ;;
  _run) QID="$2"; Q="$JOBS/$QID"; export QID Q; run_queue ;;
  status) QID="${2:-$(ls -1 "$JOBS" | grep '^overnight-' | sort | tail -1)}"; Q="$JOBS/$QID"
          echo "$QID: $(cat "$Q/status" 2>/dev/null || echo '?')$(kill -0 "$(cat "$Q/runner.pid" 2>/dev/null || echo 0)" 2>/dev/null && echo ' (runner alive)' || echo ' (runner not running)')"
          awk -F'\t' 'NR > 1 {last[$1] = $2 "\t" $6; if (!($1 in seen)) {order[++n] = $1; seen[$1] = 1}} END {for (i = 1; i <= n; i++) {split(last[order[i]], a, "\t"); printf "  %-18s %-8s %s\n", order[i], a[1], substr(a[2], 1, 110)}}' "$Q/tasks.tsv"
          [ -f "$ROOT/Reports/$QID.md" ] && echo "report: $ROOT/Reports/$QID.md" ;;
  *) sed -n '2,10p' "$0" ;;
esac
