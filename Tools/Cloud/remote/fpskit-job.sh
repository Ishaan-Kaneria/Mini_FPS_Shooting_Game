#!/usr/bin/env bash
# Runs on the Lightning Studio, never on the laptop. Installed to ~/FPSKitCloud/bin/ by Tools/Cloud/cloud-sync.sh and driven
# through Tools/Cloud/cloud-*.sh (Docs/CLOUD_DEVELOPMENT.md). One Unity job at a time against ~/FPSKitCloud/Project.
#
#   fpskit-job.sh preflight                       disk, memory, other Unity editors; exit 0 = a job may start
#   fpskit-job.sh start <kind> <Method>... [-- <unity args>]
#                                                 detached job, survives the SSH connection; prints the job id.
#                                                 Each Method is one Unity process, run in order; the first failure stops the job.
#                                                 @JOB@ and @ROOT@ in the Unity args become the job id and the root folder.
#                                                 A Method written sh:<command> is a shell step instead (no Unity, no Unity
#                                                 args): run by bash in the project folder with FPSKIT_JOB and FPSKIT_ROOT
#                                                 set, logged and timed like the others; exit 0 passes (M1.5 net tests).
#   fpskit-job.sh status [id]                     one line (default: the newest job)
#   fpskit-job.sh list [n]                        the newest n jobs, one line each
#   fpskit-job.sh logs <id> [lines]               the lines that matter from each step's Unity log, never the whole log
#   fpskit-job.sh stop <id>                       cancels that job only (its own process tree), TERM then KILL after 60 s
#   fpskit-job.sh interrupted                     jobs cut off by a Studio restart and not yet resumed
#   fpskit-job.sh resume <id>                     the rest of an interrupted job, same arguments and settings
#   fpskit-job.sh licence-check                   is the Unity licence activated for this machine? exit 0 yes, 5 no
#   fpskit-job.sh recover                         resume every interrupted job started with FPSKIT_AUTO_RESUME=1 (on_start.sh)
#
# Exit codes of start: 0 started, 3 another job holds the lock, 4 preflight refused, 2 usage.
set -uo pipefail
ROOT="${FPSKIT_ROOT:-$HOME/FPSKitCloud}"
UNITY="${FPSKIT_UNITY:-$HOME/UnityCloud/Editor/Unity}"
PROJECT="$ROOT/Project"
JOBS="$ROOT/Jobs"
LOGS="$ROOT/Logs"
LOCK="$JOBS/unity.lock"
MIN_DISK_GB="${FPSKIT_MIN_DISK_GB:-25}"
MIN_MEM_GB="${FPSKIT_MIN_MEM_GB:-5}"
STEP_TIMEOUT="${FPSKIT_STEP_TIMEOUT:-14400}"      # 4 h per Unity process, then it is ended as hung
SAMPLE_EVERY=5
mkdir -p "$JOBS" "$LOGS" "$ROOT/Builds" "$ROOT/Reports" "$ROOT/Artifacts" "$ROOT/Backups"

# Every process under a pid, the pid first. Unity leaves the job's session/process group, so groups are not enough.
tree() { local p; for p in "$@"; do echo "$p"; tree $(pgrep -P "$p" || true); done; }
boot_id() { cat /proc/sys/kernel/random/boot_id; }
now() { date +%s; }
kv() { [ -f "$JOBS/$1/$2" ] && cat "$JOBS/$1/$2" || echo "${3:-}"; }

# Memory the job may still use: the container's limit minus what it holds, or MemAvailable, whichever is smaller.
mem_free_mb() {
  local avail lim cur
  avail=$(awk '/MemAvailable/ {print int($2/1024)}' /proc/meminfo)
  lim=$(cat /sys/fs/cgroup/memory.max 2>/dev/null || echo max)
  cur=$(cat /sys/fs/cgroup/memory.current 2>/dev/null || echo 0)
  if [ "$lim" != "max" ]; then
    # Page cache counts in memory.current but is given back under pressure: count inactive file pages as free.
    local inact; inact=$(awk '/^inactive_file/ {print $2}' /sys/fs/cgroup/memory.stat 2>/dev/null || echo 0)
    local c=$(( (lim - cur + inact) / 1048576 ))
    [ "$c" -lt "$avail" ] && avail=$c
  fi
  echo "$avail"
}
# Bytes read and written by this container since boot (cgroup io.stat): "read write". The LVM volume and its disk report
# the same traffic, so the largest line is taken, not the sum.
io_total() { awk '{for (i = 2; i <= NF; i++) {split($i, kv, "="); if (kv[1] == "rbytes" && kv[2] + 0 > r) r = kv[2] + 0; if (kv[1] == "wbytes" && kv[2] + 0 > w) w = kv[2] + 0}} END {print r + 0, w + 0}' /sys/fs/cgroup/io.stat 2>/dev/null || echo "0 0"; }
disk_free_gb() { df -P -BG "$ROOT" | awk 'NR==2 {gsub("G","",$4); print $4}'; }
# Unity editors (not their helpers) on this machine, any project: one licence seat, one editor at a time.
editors() { pgrep -af 'Editor/Unity( |$)' 2>/dev/null | grep -vE 'AssetImportWorker|Licensing|ShaderCompiler|UnityPackageManager|pgrep' || true; }

# The Studio's Unity licence (a serial activation) is bound to /etc/machine-id. Lightning sometimes starts the Studio in a
# new container system with a new machine id (2026-12-08: 59fe5902... -> 890a0f5f...); the activation then no longer
# matches and every Unity run fails. Never "fixed" by changing the machine id (that would get round the licensing): the
# old seat is freed in his Unity account and the licence added again in the Hub (Docs/CLOUD_DEVELOPMENT.md "Licence").
LICENCE_FILE="${FPSKIT_LICENCE_FILE:-$HOME/.config/unity3d/Unity/licenses/UnityEntitlementLicense.xml}"
licence_check() {
  local id; id="$(cat /etc/machine-id 2>/dev/null)"
  if [ ! -s "$LICENCE_FILE" ]; then echo "LICENCE: no Unity licence on this machine (machine id $id): add it in the Hub"; return 5; fi
  if [ -z "$id" ] || ! grep -q "$id" "$LICENCE_FILE"; then
    echo "LICENCE: the Unity licence was activated on another machine; this Studio's machine id is now $id. Free the old seat in the Unity account, then Hub > Settings > Licenses > Add license (private desktop: bin/desktop-up.sh + an SSH tunnel)"
    return 5
  fi
  echo "licence: activated for this machine ($id)"
}

preflight() {
  local ok=0 d m e
  d=$(disk_free_gb); m=$(mem_free_mb); e=$(editors)
  echo "disk free ${d} GB (need ${MIN_DISK_GB}), memory free ${m} MB (need $((MIN_MEM_GB * 1024))), cpus $(nproc), load $(cut -d' ' -f1-3 /proc/loadavg)"
  [ -x "$UNITY" ] || { echo "REFUSED: Unity not found at $UNITY"; ok=1; }
  [ -d "$PROJECT/Assets" ] || { echo "REFUSED: no project at $PROJECT (run Tools/Cloud/cloud-sync.sh first)"; ok=1; }
  [ "$d" -ge "$MIN_DISK_GB" ] || { echo "REFUSED: low disk"; ok=1; }
  [ "$m" -ge $((MIN_MEM_GB * 1024)) ] || { echo "REFUSED: low memory"; ok=1; }
  if [ -n "$e" ]; then echo "REFUSED: a Unity editor is already running here (one seat, one editor):"; echo "$e" | cut -c1-160; ok=1; fi
  return $ok
}

# A stream walk needs the git-ignored patch, which the Studio builds itself (it is never synced). Refused here in seconds, not
# after Unity has started, unless an earlier step of the same job builds it. The walk re-checks in detail (FPSKitSceneRegistry).
stream_preflight() {
  local built=0 m f
  for m in "$@"; do
    case "$m" in
      *BuildDesertStreamPatch) built=1 ;;
      *VerifyDesertStream*|*VerifySceneRegistry)
        [ $built = 1 ] && continue
        for f in Base T00 T01 T10 T11; do
          [ -f "$PROJECT/Assets/FPSKit_Generated/Stream/DesertStream_$f.unity" ] || {
            echo "REFUSED: $m needs the stream patch (DesertStream_$f.unity missing): put FPSKitBatch.BuildDesertStreamPatch first"; return 1; }
        done ;;
    esac
  done
}

lock_held() { ! flock -n "$LOCK" true 2>/dev/null; }

start() {
  [ $# -ge 2 ] || { echo "usage: start <kind> <Method>... [-- args]"; exit 2; }
  local kind="$1"; shift
  local methods=() args=()
  while [ $# -gt 0 ] && [ "$1" != "--" ]; do methods+=("$1"); shift; done
  [ $# -gt 0 ] && shift
  args=("$@")
  [ ${#methods[@]} -gt 0 ] || { echo "no Unity method given"; exit 2; }
  stream_preflight "${methods[@]}" || exit 4
  if lock_held; then
    echo "BUSY: job $(cat "$JOBS/current" 2>/dev/null || echo '?') holds the Unity lock; one heavy job at a time"; exit 3
  fi
  preflight || exit 4
  licence_check > /dev/null || { licence_check; exit 4; }
  local id; id="$(date +%Y%m%d-%H%M%S)-$kind"
  local d="$JOBS/$id"; mkdir -p "$d"
  printf '%s\n' "${methods[@]}" > "$d/methods"
  : > "$d/args"; for a in "${args[@]}"; do a="${a//@JOB@/$id}"; a="${a//@ROOT@/$ROOT}"; printf '%s\n' "$a" >> "$d/args"; done
  echo "$kind" > "$d/kind"; boot_id > "$d/boot_id"; now > "$d/created"; echo queued > "$d/status"
  # Settings kept with the job, so `resume` runs the rest exactly as it would have run (2026-12-07).
  { echo "FPSKIT_KEEP_GOING=${FPSKIT_KEEP_GOING:-0}"; echo "FPSKIT_STEP_TIMEOUT=${FPSKIT_STEP_TIMEOUT:-$STEP_TIMEOUT}"
    echo "FPSKIT_AUTO_RESUME=${FPSKIT_AUTO_RESUME:-0}"; } > "$d/env"
  [ -n "${FPSKIT_RESUMED_FROM:-}" ] && echo "$FPSKIT_RESUMED_FROM" > "$d/resumed_from"
  setsid nohup bash "$0" _run "$id" > "$d/runner.log" 2>&1 < /dev/null &
  echo "$!" > "$d/runner.pid"
  echo "$id"
}

sampler() {   # <job dir>: one line per SAMPLE_EVERY s until the job ends
  # Two CPU figures: ours (this container's cgroup, % of all its cpus) and the whole VM's (/proc/stat), which also counts
  # Lightning's own services outside the container (measured 2026-12-06: VM 62% busy while we used 7%).
  local d="$1" prev_t prev_i prev_u t i u ncpu; ncpu=$(nproc)
  read -r _ a b c idle w x y z _ < /proc/stat; prev_t=$((a+b+c+idle+w+x+y+z)); prev_i=$((idle+w))
  prev_u=$(awk '/usage_usec/ {print $2}' /sys/fs/cgroup/cpu.stat); local pt; pt=$(date +%s%N)
  echo "epoch,our_cpu_pct,vm_cpu_busy_pct,container_anon_mb,job_rss_mb,disk_free_gb" > "$d/usage.csv"
  while [ -f "$d/sampling" ]; do
    sleep "$SAMPLE_EVERY"
    read -r _ a b c idle w x y z _ < /proc/stat; t=$((a+b+c+idle+w+x+y+z)); i=$((idle+w))
    local busy=0; [ $((t - prev_t)) -gt 0 ] && busy=$(( 100 * ((t - prev_t) - (i - prev_i)) / (t - prev_t) ))
    prev_t=$t; prev_i=$i
    u=$(awk '/usage_usec/ {print $2}' /sys/fs/cgroup/cpu.stat); local nt; nt=$(date +%s%N)
    local ours=$(( (u - prev_u) * 100000 / ((nt - pt) * ncpu) )); prev_u=$u; pt=$nt
    local sid rss=0; sid=$(cat "$d/unity.pgid" 2>/dev/null || true)
    [ -n "$sid" ] && rss=$(ps -o rss= -p "$(tree "$sid" | paste -sd,)" 2>/dev/null | awk '{s+=$1} END {print int(s/1024)}')
    # Anonymous memory (what the processes really hold); memory.current also counts file cache, which is given back.
    local cg; cg=$(awk '/^anon / {print int($2/1048576)}' /sys/fs/cgroup/memory.stat 2>/dev/null || echo 0)
    echo "$(now),$ours,$busy,$cg,${rss:-0},$(disk_free_gb)" >> "$d/usage.csv"
    now > "$d/heartbeat"
  done
}

classify() {  # <log> <exit>: passed | transient | licence | compile | failed
  local log="$1" code="$2"
  [ "$code" = 0 ] && { echo passed; return; }
  if grep -aqE "Scripts have compiler errors|error CS[0-9]+" "$log" 2>/dev/null; then echo compile; return; fi
  # "Access token is unavailable" is in every Unity log, passing ones too: never a reason on its own. A licence refusal is
  # a stale activation when this machine's id is not in the licence file (Lightning moved the Studio to a new container
  # system, 2026-12-08): that ends the job. With the activation still matching, it is the licensing client not ready yet
  # just after a start: transient, retried once 30 s later.
  if grep -aqiE "No valid Unity Editor license|License is not active|licen[cs]e.*(expired|invalid|revoked)" "$log" 2>/dev/null; then
    if licence_check > /dev/null; then echo transient; else echo licence; fi; return
  fi
  if grep -aqE "Timed-out waiting for HandshakeResponse|Failed to connect to (the )?Licensing|LicensingClient.*(timed out|failed to start)|Unable to start (the )?Unity Package Manager|Package Manager .*(timed out|connection refused)" "$log" 2>/dev/null; then echo transient; return; fi
  echo failed
}

_run() {
  local id="$1"; local d="$JOBS/$1"
  exec 9>"$LOCK"
  if ! flock -n 9; then echo refused-busy > "$d/status"; now > "$d/ended"; return 3; fi
  echo "$id" > "$JOBS/current"
  echo running > "$d/status"; now > "$d/started"; touch "$d/sampling"
  cd "$PROJECT"            # every tool writes Build/... relative to the working directory
  io_total > "$d/io_start"
  sampler "$d" & local sp=$!
  mapfile -t methods < "$d/methods"; mapfile -t args < "$d/args"
  local overall=passed n=0
  : > "$d/steps"
  for m in "${methods[@]}"; do
    n=$((n + 1))
    [ -f "$d/cancel" ] && { overall=cancelled; break; }
    case "$m" in sh:*) ;; FPSKit.EditorTools.*) ;; FPSKit*) m="FPSKit.EditorTools.$m" ;; esac
    local attempt=0 cls code t0 log
    while :; do
      attempt=$((attempt + 1)); log="$LOGS/$id-$n.log"; [ "$attempt" -gt 1 ] && log="$LOGS/$id-$n.a$attempt.log"   # keep attempt 1's log
      echo "$n $m" > "$d/current_step"
      t0=$(now)
      if [ "${m#sh:}" != "$m" ]; then
        FPSKIT_JOB="$id" FPSKIT_ROOT="$ROOT" setsid timeout --signal=TERM --kill-after=120 "$STEP_TIMEOUT" \
          bash -c "${m#sh:}" < /dev/null > "$log" 2>&1 &
      else
        setsid timeout --signal=TERM --kill-after=120 "$STEP_TIMEOUT" \
          "$UNITY" -batchmode -nographics -projectPath "$PROJECT" -executeMethod "$m" -logFile "$log" "${args[@]}" < /dev/null > /dev/null 2>&1 &
      fi
      local up=$!; echo "$up" > "$d/unity.pgid"
      wait "$up"; code=$?
      rm -f "$d/unity.pgid"
      if [ "${m#sh:}" != "$m" ]; then cls=passed; [ "$code" = 0 ] || cls=failed; else cls=$(classify "$log" "$code"); fi
      [ "$code" = 124 ] && cls=timeout
      [ -f "$d/cancel" ] && cls=cancelled
      echo "$n|$m|exit $code|$cls|$(( $(now) - t0 )) s|attempt $attempt" >> "$d/steps"
      # Bounded retry: transient licensing / package-manager start-up failures only, once. Never a compile or build failure.
      if [ "$cls" = transient ] && [ "$attempt" -lt 2 ]; then sleep 30; continue; fi
      break
    done
    if [ "$cls" != passed ]; then
      # FPSKIT_KEEP_GOING=1 (test suites): later independent checks still run; never after a compile or licence failure.
      # A start-up failure still there after its retry (licensing, package manager) would fail every later step the same way.
      if [ "${FPSKIT_KEEP_GOING:-0}" = 1 ] && [ "$cls" != compile ] && [ "$cls" != licence ] && [ "$cls" != transient ] && [ "$cls" != cancelled ]; then overall=failed; continue; fi
      overall="$cls"; break
    fi
  done
  rm -f "$d/sampling"; wait "$sp" 2>/dev/null
  io_total > "$d/io_end"
  echo "$overall" > "$d/status"; now > "$d/ended"
  summarise "$id" > "$d/summary.txt"
  rm -f "$JOBS/current"
}

summarise() {
  local id="$1"; local d="$JOBS/$1"
  local s e; s=$(kv "$id" started 0); e=$(kv "$id" ended "$(now)")
  echo "job $id: $(kv "$id" status) in $(( e - s )) s"
  sed 's/|/  /g' "$d/steps" 2>/dev/null
  [ -f "$d/usage.csv" ] && awk -F, 'NR>1 {n++; c+=$2; if($2>pc)pc=$2; v+=$3; if($4>pm)pm=$4; if($5>pr)pr=$5; if(NR==2)d0=$6; d1=$6} END {if(n) printf "our cpu avg %d%% peak %d%% of %d cpus (whole VM avg %d%%), container anon memory peak %d MB, Unity tree RSS peak %d MB, disk free %s -> %s GB (%d samples)\n", c/n, pc, '"$(nproc)"', v/n, pm, pr, d0, d1, n}' "$d/usage.csv"
  [ -f "$d/io_start" ] && [ -f "$d/io_end" ] && echo "$(cat "$d/io_start") $(cat "$d/io_end")" | awk '{printf "disk read %.2f GB, written %.2f GB\n", ($3 - $1) / 1073741824, ($4 - $2) / 1073741824}'
  du -sh "$PROJECT/Library" 2>/dev/null | awk '{print "Library " $1}'
}

status_line() {
  local id="$1" d="$JOBS/$1" st; st=$(kv "$id" status '?')
  if [ "$st" = running ] || [ "$st" = queued ]; then
    if [ "$(kv "$id" boot_id)" != "$(boot_id)" ]; then st="interrupted (the Studio restarted)";
    elif ! kill -0 "$(kv "$id" runner.pid 0)" 2>/dev/null; then st="interrupted (runner gone)"; fi
  fi
  local s; s=$(kv "$id" started "$(kv "$id" created 0)")
  local e; e=$(kv "$id" ended "$(now)")
  [ -f "$d/resumed_by" ] && st="$st, resumed as $(kv "$id" resumed_by)"
  [ -f "$d/resumed_from" ] && st="$st (resumes $(kv "$id" resumed_from))"
  printf '%s  %-10s %4d min  %s\n' "$id" "$st" $(( (e - s) / 60 )) "$( [ "$st" = running ] && cut -d' ' -f2 "$d/current_step" 2>/dev/null | sed 's/FPSKit.EditorTools.//')"
}

newest() { ls -1 "$JOBS" | grep -E '^[0-9]{8}-' | sort | tail -n "${1:-1}"; }

# ------------------------------------------------------------------ recovery after a Studio restart (2026-12-07)
# The Studio can stop on its own (2026-12-07: at 06:44, 4 min after a 2 h build, cause not recorded). Job state is on
# the persistent disk, so nothing is lost but the step that was running. Commands:
#   interrupted                list jobs that were running when the Studio stopped and have not been resumed
#   resume <id>                start a new job with the same kind, arguments and settings, from the first step that has
#                              no result (steps already passed or failed keep their results in the old job)
#   recover                    resume every interrupted job that was started with FPSKIT_AUTO_RESUME=1, oldest first,
#                              one at a time (run by ~/.lightning_studio/on_start.sh; log in Jobs/recover.log)
is_interrupted() {
  local id="$1" st; st=$(kv "$id" status)
  [ "$st" = running ] || [ "$st" = queued ] || return 1
  [ -f "$JOBS/$id/resumed_by" ] && return 1
  [ "$(kv "$id" boot_id)" != "$(boot_id)" ] || ! kill -0 "$(kv "$id" runner.pid 0)" 2>/dev/null
}
interrupted() { for id in $(newest 200); do is_interrupted "$id" && echo "$id"; done; }
resume() {
  local id="${1:?usage: resume <job id>}"; local d="$JOBS/$1"
  [ -d "$d" ] || { echo "no job $id"; return 1; }
  exec 8>"$JOBS/resume.lock"; flock 8   # on_start's recover and a chain may both try: one resumes, the other sees it done
  is_interrupted "$id" || { echo "job $id is not interrupted ($(kv "$id" status)); nothing to resume"; return 1; }
  mapfile -t methods < "$d/methods"; mapfile -t args < "$d/args"
  local done_n; done_n=$(cut -d'|' -f1 "$d/steps" 2>/dev/null | sort -u | grep -c . || true)   # a retried step has two lines
  local rest=("${methods[@]:$done_n}")
  if [ ${#rest[@]} -eq 0 ]; then echo interrupted-finished > "$d/status"; now > "$d/ended"; echo "job $id had finished every step"; return 0; fi
  local new
  new=$( set -a; [ -f "$d/env" ] && . "$d/env"; set +a; FPSKIT_RESUMED_FROM="$id" start "$(kv "$id" kind job)" "${rest[@]}" -- "${args[@]}" ) || { echo "$new"; return 3; }
  new=$(echo "$new" | tail -1)
  echo interrupted > "$d/status"; now > "$d/ended"; echo "$new" > "$d/resumed_by"
  echo "resumed $id as $new: ${#rest[@]} of ${#methods[@]} steps (from $(echo "${rest[0]}" | sed 's/FPSKit.EditorTools.//'))"
}
# the newest job of the same kind started after <id> (not one resumed from it), or nothing
superseded() {
  local id="$1" k other; k=$(kv "$id" kind job)
  for other in $(newest 200); do
    [[ "$other" > "$id" ]] || continue; [ "$(kv "$other" kind job)" = "$k" ] || continue
    [ "$(kv "$other" resumed_from "")" = "$id" ] && continue
    echo "$other"; return 0
  done; return 1
}
recover() {
  local id
  for id in $(interrupted); do
    if [ "$(grep -s '^FPSKIT_AUTO_RESUME=' "$JOBS/$id/env" | cut -d= -f2)" = 1 ]; then
      while lock_held; do sleep 60; done
      # a job of the same kind started after it supersedes it (newer code): never resumed by itself (2026-12-24, lane I P1:
      # 095653 came back as 121221 after its replacement 100756 had finished, 100 Studio minutes on old code). Checked after the wait.
      if superseded "$id" > /dev/null; then echo "$(date -u +%F' '%H:%M) $id interrupted, NOT resumed: superseded by $(superseded "$id") (resume it by hand if it is still wanted)"; continue; fi
      echo "$(date -u +%F' '%H:%M) $(resume "$id")"
      sleep 20   # let the new job take the lock before the next is considered
    else echo "$(date -u +%F' '%H:%M) $id interrupted, not auto-resumed (resume it with: fpskit-job.sh resume $id)"; fi
  done
}

case "${1:-}" in
  preflight) preflight ;;
  licence-check) licence_check ;;
  start) shift; start "$@" ;;
  _run) shift; _run "$@" ;;
  status) id="${2:-$(newest)}"; [ -n "$id" ] && [ -d "$JOBS/$id" ] || { echo "no jobs"; exit 1; }; status_line "$id"
          st=$(kv "$id" status); [ "$st" != running ] && [ "$st" != queued ] && [ -f "$JOBS/$id/summary.txt" ] && cat "$JOBS/$id/summary.txt"
          exit 0 ;;
  list) for id in $(newest "${2:-10}"); do status_line "$id"; done ;;
  interrupted) interrupted ;;
  resume) shift; resume "$@" ;;
  recover) recover ;;
  logs) id="${2:?id}"; lines="${3:-25}"
        for log in "$LOGS/$id"-*.log; do [ -f "$log" ] || continue
          echo "== $(basename "$log") ($(du -h "$log" | cut -f1))"
          grep -anE "error CS[0-9]+|\[FPSKitBatch\]|\[FPSKit\]|FAILED|Aborting|Scripts have compiler errors|Build (succeeded|failed)|Exiting batchmode|Exception:|[Ll]icen[cs]e (error|is not)|No valid Unity|out of memory|Killed" "$log" | cut -c1-220 | tail -n "$lines"
        done ;;
  stop) id="${2:?id}"; d="$JOBS/$id"; [ -d "$d" ] || { echo "no job $id"; exit 1; }
        touch "$d/cancel"
        pg=$(cat "$d/unity.pgid" 2>/dev/null || true)
        if [ -n "$pg" ] && kill -0 "$pg" 2>/dev/null; then
          pids=$(tree "$pg"); kill -TERM $pids 2>/dev/null
          for _ in $(seq 60); do kill -0 $pids 2>/dev/null || break; sleep 1; done
          kill -KILL $pids 2>/dev/null
          echo "stopped job $id (process group $pg)"
        else echo "job $id: no Unity process running; marked cancelled"; fi ;;
  *) sed -n '2,16p' "$0"; exit 2 ;;
esac
