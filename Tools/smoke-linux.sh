#!/usr/bin/env bash
# Headless smoke test of a Linux player build (FPSKitCloudBuild.Linux, e.g. `cloud-build.sh linux menu`): it must start,
# run its start-up hooks and the first scene for --seconds without an exception or crash, open no network socket of any
# kind while nobody chose multiplayer (CLAUDE.md "Platforms": offline play never leaves the device), and end cleanly on
# SIGTERM with nothing left running. The player gets its own HOME, so no real save, wallet or PlayerPrefs is touched.
# On the Studio it runs as a job step: "sh:Tools/smoke-linux.sh <player>".
#   Tools/smoke-linux.sh <FPSKit.x86_64> [--seconds N] [--out <folder>]
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
BIN="${1:-}"; shift || true
SECS=30; OUT=""
while [ $# -gt 0 ]; do case "$1" in --seconds) SECS="$2"; shift ;; --out) OUT="$2"; shift ;; *) echo "unknown $1"; exit 2 ;; esac; shift; done
[ -x "$BIN" ] || { echo "smoke: no player at '$BIN'"; exit 2; }
BIN="$(readlink -f "$BIN")"
[ -n "$OUT" ] || OUT="$(dirname "$BIN")/smoke-$(date -u +%Y%m%d-%H%M%S)"
mkdir -p "$OUT/home"; OUT="$(readlink -f "$OUT")"
LOG="$OUT/player.log"; R="$OUT/summary.txt"; : > "$R"
pass() { echo "PASS $*" | tee -a "$R"; }
fail() { echo "FAIL $*" | tee -a "$R"; }

HOME="$OUT/home" XDG_CONFIG_HOME="$OUT/home/.config" XDG_DATA_HOME="$OUT/home/.local/share" \
  "$BIN" -batchmode -nographics -logFile "$LOG" < /dev/null > /dev/null 2>&1 &
PID=$!
echo "smoke: $BIN (pid $PID), $SECS s, run folder $OUT"
peak=0; sockets=""
for ((i = 0; i < SECS; i++)); do
  sleep 1
  kill -0 $PID 2>/dev/null || break
  rss=$(awk '/^VmRSS/ {print int($2/1024)}' /proc/$PID/status 2>/dev/null || echo 0); [ "${rss:-0}" -gt "$peak" ] && peak=$rss
  s=$(ss -Hanp 2>/dev/null | grep -E "pid=$PID[,)]" || true); [ -n "$s" ] && sockets="$s"
done
if kill -0 $PID 2>/dev/null; then
  pass "alive: still running after $SECS s"
  kill -TERM $PID; t0=$(date +%s)
  for ((i = 0; i < 30; i++)); do kill -0 $PID 2>/dev/null || break; sleep 0.5; done
  if kill -0 $PID 2>/dev/null; then fail "quit: still running 15 s after SIGTERM (killed)"; kill -9 $PID; wait $PID 2>/dev/null
  else wait $PID; code=$?; pass "quit: ended $(( $(date +%s) - t0 )) s after SIGTERM (exit $code)"; fi
else
  wait $PID; code=$?; fail "alive: the player ended by itself after about $i s (exit $code)"
fi
left=""; for p in /proc/[0-9]*; do [ "$(readlink "$p/exe" 2>/dev/null)" = "$BIN" ] && left="$left ${p#/proc/}"; done
[ -n "$left" ] && fail "cleanup: player processes still running:$left" || pass "cleanup: no player process left"
[ -z "$sockets" ] && pass "offline: no network socket opened at start-up (sampled every second)" || fail "offline: the player opened sockets: $sockets"
[ -s "$LOG" ] && pass "log: $(wc -l < "$LOG") lines" || fail "log: no player log"
ex=$(grep -aE "Exception|Crash!!!|Segmentation fault|Received signal SIG(SEGV|ABRT|BUS)|NullReference|MissingReference|Shader .* is not supported" "$LOG" | sort | uniq -c | sort -rn | head -10)
[ -z "$ex" ] && pass "errors: no exception or crash in the log" || fail "errors: $(echo "$ex" | head -3 | tr -s ' ' | tr '\n' ';')"
grep -aq "Loading player data\|Initialize engine version" "$LOG" && pass "boot: the engine started ($(grep -aom1 'Initialize engine version: [^ ]*' "$LOG"))" || fail "boot: no engine start line"
echo "info: memory peak ${peak} MB resident" | tee -a "$R"
F=$(grep -c "^FAIL" "$R"); P=$(grep -c "^PASS" "$R")
echo "smoke: $P passed, $F failed" | tee -a "$R"
[ "$F" = 0 ]
