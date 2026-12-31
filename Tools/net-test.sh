#!/usr/bin/env bash
# M1.5 two-process co-op test (Docs/MULTIPLAYER.md "M1.5 tests"). Runs the headless test player built by
# FPSKitBatch.BuildNetTest as separate host and client processes on the loopback, with NetProbe deciding each check:
#   host 1 + client A (identities, movement, streaming, state, money, rewards, refused requests) -> client A SIGKILLed
#   -> a client of another version (refused) -> client B (same profile: rejoin) -> host 1 closes the world (client B
#   cleans up) and reopens it twice in-process -> host 2 (new process, same world file) + client C (reload, leave)
#   -> the purchase race: race host 3 + clients R1, R2 (four rounds, four one-of-a-kind cars, a reconnect and retry)
#   -> race host 4 (a restart; both clients reconnect by themselves, retry, leave).
# --lossy puts Tools/net-proxy.py between clients and host (80 +- 20 ms each way, 5% loss each way).
# --relay "<net-proxy options>" puts the relay in with any settings (the condition matrix: delay, loss, jitter, reordering
# each alone); --seed N seeds the relay (default 1507); --tag NAME names the run folder.
#
# Heavy only in the sense of four small players at once; never run it on the laptop next to Unity. On the Studio it runs
# as a job step: fpskit-job.sh start nettest ... "sh:Tools/net-test.sh". Every process gets its own HOME and profile
# folder under the run folder, so no real save, wallet or PlayerPrefs is ever read or written. Nothing listens beyond
# 127.0.0.1. A retry after an interruption first ends the processes of the previous run that this script started (its pid
# file, checked against the binary's path), never anything else.
#   Tools/net-test.sh [--lossy | --relay "<options>"] [--seed N] [--tag NAME] [--bin <player>] [--out <folder>]
# Exit 0 only if every check passed, every process ended as expected and nothing was left running or listening.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
PROJECT_DIR="$PWD"
BIN="$PROJECT_DIR/Build/NetTest/FPSKitNetTest.x86_64"
LOSSY=0; OUT=""; RELAY_ARGS=""; SEED=1507; TAG=""
while [ $# -gt 0 ]; do
  case "$1" in
    --lossy) LOSSY=1; RELAY_ARGS="--delay-ms 80 --jitter-ms 20 --loss 0.05"; [ -n "$TAG" ] || TAG=lossy ;;
    --relay) LOSSY=1; RELAY_ARGS="$2"; shift ;;
    --seed) SEED="$2"; shift ;;
    --tag) TAG="$2"; shift
      # A longer tag lengthens every player's HOME under the run folder; with a 22-character tag ("drop-refusal2-combined")
      # client players spun at engine start-up before any game code, 3 runs of 3 (2026-12-11); "dropc" passed. Keep it short.
      [ ${#TAG} -le 12 ] || { echo "net-test: --tag '$TAG' is longer than 12 characters (long run paths hang player start-up)"; exit 3; } ;;
    --bin) BIN="$(readlink -f "$2")"; shift ;;
    --out) OUT="$2"; shift ;;
    *) echo "usage: $0 [--lossy | --relay \"<options>\"] [--seed N] [--tag NAME] [--bin <player>] [--out <folder>]"; exit 2 ;;
  esac; shift
done
PORT=47790; RELAY=47791; NOHOST=47799   # NOHOST: nothing ever listens there (the unreachable-host and cancelled-join checks)
DIAL=$PORT; [ $LOSSY = 1 ] && DIAL=$RELAY
[ -x "$BIN" ] || { echo "net-test: no test player at $BIN (run FPSKitBatch.BuildNetTest first)"; exit 2; }
STAMP="$(date -u +%Y%m%d-%H%M%S)"
[ -n "$OUT" ] || OUT="$PROJECT_DIR/Build/NetTest/runs/$STAMP${TAG:+-$TAG}-s$SEED"
mkdir -p "$OUT"; OUT="$(readlink -f "$OUT")"
PIDFILE="$PROJECT_DIR/Build/NetTest/active.pids"
SUMMARY="$OUT/summary.txt"
say() { echo "$(date -u +%H:%M:%S) $*" | tee -a "$OUT/run.txt"; }

# ---------------------------------------------------------------- leftovers from an interrupted run (ours only)
if [ -f "$PIDFILE" ]; then
  while read -r pid what; do
    [ -n "$pid" ] && [ -d "/proc/$pid" ] || continue
    # Ours only: the test player itself (by its executable), or the relay this script starts.
    exe="$(readlink "/proc/$pid/exe" 2>/dev/null)"; cmd="$(tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null)"
    if [ "$exe" = "$BIN" ] || case "$cmd" in *net-proxy.py*"--listen $RELAY"*) true ;; *) false ;; esac; then
      say "ending a leftover $what (pid $pid) from an interrupted run"; kill -9 "$pid" 2>/dev/null
    fi
  done < "$PIDFILE"
  sleep 1
fi
: > "$PIDFILE"
for p in $PORT $RELAY; do
  if ss -Hlun "sport = :$p" 2>/dev/null | grep -q .; then say "REFUSED: UDP port $p is in use by something else"; exit 3; fi
done

# ---------------------------------------------------------------- processes
declare -A PID
start() {   # <role> <profile folder> <probe args...>
  local role="$1" dir="$2"; shift 2
  mkdir -p "$OUT/home-$role" "$dir"
  HOME="$OUT/home-$role" XDG_CONFIG_HOME="$OUT/home-$role/.config" XDG_DATA_HOME="$OUT/home-$role/.local/share" \
    "$BIN" -batchmode -nographics -logFile "$OUT/$role.log" -fpskitnetdir "$dir" -fpskitnetout "$OUT/$role.txt" "$@" \
    < /dev/null > /dev/null 2>&1 &
  PID[$role]=$!
  echo "${PID[$role]} $role" >> "$PIDFILE"
  say "started $role (pid ${PID[$role]}): $*"
}
alive() { [ -n "${PID[$1]:-}" ] && kill -0 "${PID[$1]}" 2>/dev/null; }
declare -A CODE
reap() {   # <role> <seconds>: wait for it to end; record its exit code (timeout = killed, recorded as 'timeout')
  local role="$1" t="$2" end=$(( $(date +%s) + $2 ))
  while alive "$role" && [ "$(date +%s)" -lt "$end" ]; do sleep 0.5; done
  if alive "$role"; then say "$role still running after $t s: ended"; kill -9 "${PID[$role]}" 2>/dev/null; wait "${PID[$role]}" 2>/dev/null; CODE[$role]=timeout; return 1; fi
  wait "${PID[$role]}" 2>/dev/null; CODE[$role]=$?; say "$role ended with exit ${CODE[$role]}"
}
waitfor() {   # <seconds> <description> <test command...>
  local t="$1" what="$2"; shift 2; local end=$(( $(date +%s) + t ))
  until "$@"; do [ "$(date +%s)" -ge "$end" ] && { say "gave up waiting $t s for $what"; return 1; }; sleep 0.5; done
}

# Memory: resident set of each test process every second; peaks per role and the peak of all together.
sample_memory() {
  echo "epoch,role,pid,rss_mb" > "$OUT/memory.csv"
  while [ -f "$OUT/.sampling" ]; do
    while read -r pid role; do
      [ -r "/proc/$pid/status" ] || continue
      awk -v e="$(date +%s)" -v r="$role" -v p="$pid" '/^VmRSS/ {printf "%s,%s,%s,%d\n", e, r, p, $2/1024}' "/proc/$pid/status"
    done < "$PIDFILE" >> "$OUT/memory.csv"
    sleep 1
  done
}
touch "$OUT/.sampling"; sample_memory & SAMPLER=$!

if [ $LOSSY = 1 ]; then
  python3 "$PROJECT_DIR/Tools/net-proxy.py" --listen $RELAY --target $PORT $RELAY_ARGS --seed "$SEED" --stats "$OUT/relay.txt" --trace "$OUT/relay-trace.txt" \
    > "$OUT/relay.log" 2>&1 &
  PID[relay]=$!; echo "${PID[relay]} relay" >> "$PIDFILE"; say "relay on 127.0.0.1:$RELAY -> $PORT ($RELAY_ARGS, seed $SEED; pid ${PID[relay]})"
fi
say "test player $BIN ($(stat -c %s "$BIN") bytes), run folder $OUT, clients dial 127.0.0.1:$DIAL"

# ---------------------------------------------------------------- the run
T0=$(date +%s)
start host1 "$OUT/host" -fpskitnet host -fpskitnetphase 1
waitfor 90 "host 1 to come up" grep -q "host up" "$OUT/host1.txt" 2>/dev/null
LISTEN="$(ss -Hlunp 2>/dev/null | grep ":$PORT " || true)"
say "listening on $PORT: ${LISTEN:-nothing}"
# The stall watchdog's end conditions, beside the main run (direct, never through the relay: nothing listens on NOHOST).
start unreachable "$OUT/unreachable" -fpskitnet unreachable -fpskitnetport $NOHOST
start cancel "$OUT/cancel" -fpskitnet cancel -fpskitnetport $NOHOST
start clientA "$OUT/client" -fpskitnet client -fpskitnetphase A -fpskitnetport $DIAL
waitfor 300 "client A to finish phase A" test -f "$OUT/client/phaseA.done"
alive clientA && { kill -9 "${PID[clientA]}"; wait "${PID[clientA]}" 2>/dev/null; CODE[clientA]=sigkill; say "client A killed with SIGKILL"; }
start bad "$OUT/bad" -fpskitnet badclient -fpskitnetport $DIAL
reap bad 60
start clientB "$OUT/client" -fpskitnet client -fpskitnetphase B -fpskitnetport $DIAL
reap host1 300
reap clientB 60
start host2 "$OUT/host" -fpskitnet host -fpskitnetphase 2
waitfor 90 "host 2 to come up" grep -q "9a" "$OUT/host2.txt" 2>/dev/null
start clientC "$OUT/client" -fpskitnet client -fpskitnetphase C -fpskitnetport $DIAL
reap clientC 120
reap host2 180
# The purchase race: two race clients against a race host, then the same clients against a restarted race host.
start host3 "$OUT/race" -fpskitnet host -fpskitnetphase 3
waitfor 90 "the race host to come up" grep -q "race host up" "$OUT/host3.txt" 2>/dev/null
start r1 "$OUT/r1" -fpskitnet client -fpskitnetphase R -fpskitnetport $DIAL
start r2 "$OUT/r2" -fpskitnet client -fpskitnetphase R -fpskitnetport $DIAL
reap host3 300
start host4 "$OUT/race" -fpskitnet host -fpskitnetphase 4
reap r1 240
reap r2 60
reap host4 120
reap unreachable 120
reap cancel 60
T1=$(date +%s)

if [ -n "${PID[relay]:-}" ]; then kill -TERM "${PID[relay]}" 2>/dev/null; wait "${PID[relay]}" 2>/dev/null; fi
rm -f "$OUT/.sampling"; wait "$SAMPLER" 2>/dev/null
sleep 1

# ---------------------------------------------------------------- results
LEFT=""; while read -r pid role; do [ -d "/proc/$pid" ] && LEFT="$LEFT $role:$pid"; done < "$PIDFILE"
PORTS="$(ss -Hlun 2>/dev/null | grep -E ":($PORT|$RELAY) " || true)"
{
  echo "M1.5 net test $STAMP$([ $LOSSY = 1 ] && echo ' (lossy: 80 +- 20 ms, 5% loss each way)'), $((T1 - T0)) s"
  for f in host1 clientA bad clientB host2 clientC host3 r1 r2 host4 unreachable cancel; do
    [ -f "$OUT/$f.txt" ] || { echo "FAIL run: no report from $f"; continue; }
    sed "s/^/[$f] /" "$OUT/$f.txt" | grep -E "^\[$f\] (PASS|FAIL)"
  done
  for r in host1:0 bad:0 clientB:0 host2:0 clientC:0 clientA:sigkill host3:0 r1:0 r2:0 host4:0 unreachable:0 cancel:0; do
    role="${r%%:*}"; want="${r#*:}"; got="${CODE[$role]:-not run}"
    [ "$got" = "$want" ] && echo "PASS run-$role: ended as expected ($got)" || echo "FAIL run-$role: ended with '$got', expected '$want'"
  done
  for f in host1 bad clientB host2 clientC host3 r1 r2 host4 unreachable cancel; do grep -q "^END" "$OUT/$f.txt" 2>/dev/null || echo "FAIL run-end-$f: no END line (did not finish its steps)"; done
  [ -z "$LEFT" ] && echo "PASS run-cleanup: no test process left running" || echo "FAIL run-cleanup: still running:$LEFT"
  [ -z "$PORTS" ] && echo "PASS run-ports: nothing left listening on $PORT/$RELAY" || echo "FAIL run-ports: still bound: $PORTS"
  case "$LISTEN" in *127.0.0.1:$PORT*|"") ;; *) echo "FAIL run-loopback: the host listened beyond the loopback: $LISTEN" ;; esac
  [ -n "$LISTEN" ] && case "$LISTEN" in *127.0.0.1:$PORT*) echo "PASS run-loopback: the host listened on 127.0.0.1:$PORT only" ;; esac
  [ -f "$OUT/relay.txt" ] && echo "relay: $(cat "$OUT/relay.txt")"
  awk -F, 'NR>1 {k=$1; s[k]+=$4; if ($4>p[$2]) p[$2]=$4} END {for (r in p) printf "memory peak %s: %d MB\n", r, p[r]; m=0; for (k in s) if (s[k]>m) m=s[k]; printf "memory peak all test processes together: %d MB\n", m}' "$OUT/memory.csv" | sort
  grep -h "RTT" "$OUT/host1.txt" "$OUT/clientA.txt" 2>/dev/null | sed 's/^/info: /'
} > "$SUMMARY"
: > "$PIDFILE"
# 8e: when the relay was told to drop the first refusal (--relay "... --drop-first another-version"), the reason must
# still have reached the player (8c) through the resend while the host held the connection open.
if grep -q "DROPPED-FIRST" "$OUT/relay-trace.txt" 2>/dev/null; then
  if grep -q "PASS 8c" "$SUMMARY"; then echo "PASS 8e: the first refusal was dropped by the relay and the player still saw the reason" >> "$SUMMARY"
  else echo "FAIL 8e: the first refusal was dropped by the relay and the player did not see the reason" >> "$SUMMARY"; fi
fi
grep -ah "\[CoopTrace\].*refus" "$OUT/host1.log" 2>/dev/null | sed "s/^/refusal [host1] /" >> "$SUMMARY"
P=$(grep -c "^PASS" "$SUMMARY"); F=$(grep -c "^FAIL\|\] FAIL" "$SUMMARY"); C=$(grep -c "\] PASS" "$SUMMARY")
echo "checks: $((P + C)) passed, $F failed" >> "$SUMMARY"
# Joins (information, not checks): attempts and time to connect per join, every stalled attempt the watchdog abandoned,
# and every late event from an abandoned attempt that was ignored. A passing run may never exercise the watchdog.
for f in clientA clientB clientC bad r1 r2 unreachable cancel; do
  [ -f "$OUT/$f.log" ] || continue
  grep -a "\[CoopTrace\]" "$OUT/$f.log" | grep -E "client start|welcomed after|stalled|ignored a late" | sed "s/^/join [$f] /"
done >> "$SUMMARY"
echo "joins: $(grep -c "welcomed after" "$SUMMARY") welcomed, $(grep -c "] .*stalled after" "$SUMMARY") stalled attempts abandoned, $(grep -c "ignored a late" "$SUMMARY") late events ignored" >> "$SUMMARY"
cat "$SUMMARY"
[ "$F" = 0 ] && [ $((P + C)) -gt 0 ]
