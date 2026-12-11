#!/usr/bin/env bash
# Runs on the Studio, detached. Lets the laptop shut down while work continues: waits for a running job to end, checks its
# APK if it built one, applies files staged for the project, then runs the follow-up Unity jobs one at a time and writes
# one report.
#
#   setsid nohup bash chain-after.sh <job id to wait for> <chain id> > Jobs/<chain id>.out 2>&1 < /dev/null &
#   bash chain-after.sh resume <chain id>      continue a chain after a Studio restart (the same, detached)
#   bash chain-after.sh pending                chains not finished (Reports/<chain>/done missing)
#
# Resumable (2026-12-07, after a Studio restart cut a chain off): every finished stage leaves Reports/<chain>/stage_<name>;
# rerunning skips those. Its Unity jobs are started with FPSKIT_AUTO_RESUME=1, and a job cut off mid-way is resumed from
# its first unfinished step (fpskit-job.sh resume), never rerun from the start. ~/.lightning_studio/on_start.sh calls
# `fpskit-job.sh recover` and then `chain-after.sh resume` for every unfinished chain.
#
# Staged files: ~/FPSKitCloud/Pending/<chain id>/ (same relative paths as the project), applied with each overwritten file
# moved to Backups/<chain id>/ first. If they do not compile, the previous files are put back and the checks still run on
# the code that was there, and the report says so. Never deletes the Library or any cache; one Unity process at a time.
set -uo pipefail
ROOT="${FPSKIT_ROOT:-$HOME/FPSKitCloud}"; PROJECT="$ROOT/Project"; JOBS="$ROOT/Jobs"
JOB="bash $ROOT/bin/fpskit-job.sh"

if [ "${1:-}" = pending ]; then
  for d in "$ROOT"/Reports/chain-*/; do [ -f "$d/args" ] && [ ! -f "$d/done" ] && basename "$d"; done; exit 0
fi
if [ "${1:-}" = resume ]; then
  CHAIN="${2:?usage: chain-after.sh resume <chain id>}"; A="$ROOT/Reports/$CHAIN/args"
  [ -f "$A" ] || { echo "no chain $CHAIN"; exit 1; }
  pgrep -af "chain-after.sh [^ ]+ $CHAIN\$" | grep -v " resume $CHAIN\$" | grep -q . && { echo "chain $CHAIN is already running"; exit 0; }
  cd "$ROOT" && setsid nohup bash "$ROOT/bin/chain-after.sh" "$(cat "$A")" "$CHAIN" >> "$JOBS/$CHAIN.out" 2>&1 < /dev/null &
  echo "chain $CHAIN resumed"; exit 0
fi

WAIT_JOB="$1"; CHAIN="$2"
PENDING="$ROOT/Pending/$CHAIN"; BACKUP="$ROOT/Backups/$CHAIN"; OUT="$ROOT/Reports/$CHAIN"
mkdir -p "$OUT"; echo "$WAIT_JOB" > "$OUT/args"
REPORT="$OUT/report.md"
say() { echo "$(date -u +%F' '%H:%M) $*" | tee -a "$OUT/timeline.txt" >&2; }
done_stage() { [ -f "$OUT/stage_$1" ]; }
mark() { date -u +%F' '%H:%M > "$OUT/stage_$1"; }

job_status() { $JOB status "$1" | head -1 | awk '{print $2}' | tr -d ,; }
follow() {     # the job, or the job that resumed it, to the end of the line
  local id="$1"
  while [ -f "$JOBS/$id/resumed_by" ]; do id=$(cat "$JOBS/$id/resumed_by"); done
  echo "$id"
}
wait_job() {   # until the job (or its resumption) has ended; prints the id that ended
  local id; id=$(follow "$1")
  while :; do
    id=$(follow "$id")
    [ -f "$JOBS/$id/ended" ] && break
    if [ "$(job_status "$id")" = interrupted ]; then   # cut off and not resumed yet (resume is locked: one resumer wins)
      r=$($JOB resume "$id" 2>&1 | tail -1); say "$id was interrupted: $r"
    fi
    sleep 60
  done
  echo "$id"
}
run_job() {    # <kind> <methods...> [-- args]: start (or continue) the chain's job of this kind, wait; prints the final id
  local kind="$1"; shift
  local id=""
  if [ -f "$OUT/job_$kind" ]; then id=$(cat "$OUT/job_$kind"); say "continuing $kind job $id"
  else
    local out rc
    for _ in $(seq 1 120); do
      out=$(FPSKIT_KEEP_GOING=1 FPSKIT_STEP_TIMEOUT=9000 FPSKIT_AUTO_RESUME=1 $JOB start "$kind" "$@" 2>&1); rc=$?
      id=$(echo "$out" | tail -1)
      [ $rc = 0 ] && [[ "$id" =~ ^[0-9]{8}-[0-9]{6}- ]] && break
      id=""
      [ $rc = 3 ] || { say "start $kind refused (exit $rc): $(echo "$out" | grep -m1 REFUSED || echo "$out" | tail -1)"; break; }
      sleep 60   # busy: another job holds the Unity lock
    done
    [ -n "$id" ] || { echo refused > "$OUT/status_$kind"; echo none; return; }
    echo "$id" > "$OUT/job_$kind"
  fi
  id=$(wait_job "$id"); job_status "$id" > "$OUT/status_$kind"
  echo "$id"
}
# The build's artifact: cloud-build.sh writes it to Builds/<job>/ (-fpskitOut @ROOT@/Builds/@JOB@); a build started another
# way names its folder in the job's args. (2026-12-07: looking in Project/Build/Cloud/Android missed the APK.)
artifact_of() {
  local id="$1" dir
  dir=$(grep -A1 -x -- '-fpskitOut' "$JOBS/$id/args" 2>/dev/null | tail -1)
  case "$dir" in /*) ;; "") dir="$ROOT/Builds/$id" ;; *) dir="$PROJECT/$dir" ;; esac
  find "$dir" "$ROOT/Builds/$id" -maxdepth 1 \( -name '*.apk' -o -name '*.aab' \) 2>/dev/null | head -1
}

# 0. The job we follow.
if ! done_stage waited; then
  say "chain $CHAIN: waiting for $WAIT_JOB"
  w=$(wait_job "$WAIT_JOB"); say "$WAIT_JOB ended (as $w): $(job_status "$w")"
  $JOB status "$w" > "$OUT/followed-job.txt" 2>&1
  cp -f "$ROOT/Reports/$w.json" "$OUT/" 2>/dev/null
  echo "$w" > "$OUT/followed-job-id"; mark waited
fi

# 1. Its APK, if it built one (no Unity needed).
if ! done_stage apk; then
  apk=$(artifact_of "$(cat "$OUT/followed-job-id")")
  if [ -n "$apk" ]; then
    bash "$ROOT/bin/verify-apk.sh" "$apk" > "$OUT/apk.txt" 2>&1; say "APK check exit $? on $apk ($(tail -1 "$OUT/apk.txt"))"
  else say "no APK or AAB from $(cat "$OUT/followed-job-id")"; echo "no APK" > "$OUT/apk.txt"; fi
  mark apk
fi

# 2. Apply the staged files (old copies kept), install the new runner, compile.
code_note="no staged files"
if [ -d "$PENDING" ]; then
  if ! done_stage applied; then
    mkdir -p "$BACKUP"
    ( cd "$PENDING" && find . -type f ) | sed 's|^\./||' > "$OUT/applied-files.txt"
    rsync -a --backup --backup-dir="$BACKUP" "$PENDING/" "$PROJECT/"
    for t in fpskit-job.sh verify-apk.sh chain-after.sh on-start-recover.sh install-on-start.sh; do   # renamed over: this
      [ -f "$PROJECT/Tools/Cloud/remote/$t" ] || continue                                                  # script keeps reading
      install -m 755 "$PROJECT/Tools/Cloud/remote/$t" "$ROOT/bin/.$t.new" && mv -f "$ROOT/bin/.$t.new" "$ROOT/bin/$t"   # its old copy
    done
    say "applied $(wc -l < "$OUT/applied-files.txt") staged files (previous versions in $BACKUP)"; mark applied
  fi
  code_note="new code (staged files) compiled and was used"
  if ! done_stage compiled; then
    cid=$(run_job compile FPSKitBatch.CompileCheck -- -buildTarget Linux64)
    if [ "$(cat "$OUT/status_compile" 2>/dev/null)" != passed ]; then
      say "staged code did not compile ($(cat "$OUT/status_compile" 2>/dev/null), job $cid): putting the previous files back"
      grep -ah "error CS" "$ROOT"/Logs/"$cid"-*.log 2>/dev/null | sort -u | head -20 > "$OUT/compile-errors.txt"
      rsync -a "$BACKUP/" "$PROJECT/"
      while read -r f; do [ -e "$BACKUP/$f" ] || rm -f "$PROJECT/$f"; done < "$OUT/applied-files.txt"   # files that were new
      echo "STAGED CODE DID NOT COMPILE (see compile-errors.txt); checks ran on the previous code" > "$OUT/code_note"
    fi
    mark compiled
  fi
  [ -f "$OUT/code_note" ] && code_note=$(cat "$OUT/code_note")
fi

# 3. Regression checks, then both full stream walks (desktop target, as every earlier run; a missing patch is rebuilt first).
if ! done_stage final; then
  pre=()
  for t in Base T00 T01 T10 T11; do
    [ -f "$PROJECT/Assets/FPSKit_Generated/Stream/DesertStream_$t.unity" ] || { pre=(FPSKitBatch.BuildDesertStreamPatch); break; }
  done
  rid=$(run_job final "${pre[@]}" FPSKitBatch.VerifySceneRegistry FPSKitBatch.VerifyStatics FPSKitBatch.VerifyReplay \
        FPSKitBatch.VerifyWorldFlow FPSKitBatch.VerifyDesertStream FPSKitBatch.VerifyDesertStreamIntegrated -- -buildTarget Linux64)
  say "final checks job $rid: $(cat "$OUT/status_final" 2>/dev/null)"
  cp -f "$PROJECT"/Build/StreamTest/*.txt "$OUT/" 2>/dev/null
  mark final
fi

# 4. One report.
{
  echo "# Chain $CHAIN (Studio, after $WAIT_JOB)"; echo
  echo "Code: $code_note."; echo
  echo "## Followed job"; echo; echo '```'; cat "$OUT/followed-job.txt" 2>/dev/null; echo '```'; echo
  echo "## APK check"; echo; echo '```'; cat "$OUT/apk.txt" 2>/dev/null; echo '```'; echo
  for k in compile final; do
    [ -f "$OUT/job_$k" ] || continue
    echo "## Job $k"; echo; echo '```'
    id=$(cat "$OUT/job_$k"); while :; do $JOB status "$id" 2>&1; [ -f "$JOBS/$id/resumed_by" ] || break; id=$(cat "$JOBS/$id/resumed_by"); done
    echo '```'; echo
  done
  for f in stream.txt stream_integrated.txt; do [ -f "$OUT/$f" ] && { echo "## $f"; echo; echo '```'; cat "$OUT/$f"; echo '```'; echo; }; done
  echo "## Timeline"; echo; echo '```'; cat "$OUT/timeline.txt"; echo '```'
  echo; echo "Logs: ~/FPSKitCloud/Logs/<job>-<n>.log. Staged files: $PENDING. Previous versions: $BACKUP."
} > "$REPORT"
say "report: $REPORT"
touch "$OUT/done"
