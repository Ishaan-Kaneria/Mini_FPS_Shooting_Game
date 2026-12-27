#!/bin/bash
# The start-up crash guard, verified by repeated graphical launches (Ishaan 2026-12-27: "Verify the startup crash safeguard through
# repeated graphical launches, both through the main menu and direct entry into Kesar").
#   Tools/launch-repeat.sh <player folder> [launches each way, default 10] [work name]
# Direct entry: Tools/local-check.sh part "launches" (fresh new games with a window, each quits once it stands).
# Main menu: Tools/ui-check.sh part "menu" (real key presses from the menu into a new game; UI-ENTER and UI-BATCHING), once per launch,
# in a window. Both keep their own heat guards (frozen at 85 C, stopped at 95 C), the one-game lock and an isolated HOME; nothing is
# relaxed here. Results: Build/Kesar/<work>/summary.txt.
set -uo pipefail
cd "$(dirname "$0")/.."
P="${1:?player folder}"; N="${2:-10}"; WORK="${3:-launches}"; D="Build/Kesar/$WORK"; mkdir -p "$D"; S="$D/summary.txt"; : > "$S"
retry() { local out; for _ in $(seq 90); do out=$("$@" 2>&1); echo "$out" | grep -q 'another heavy check is running' && { sleep 60; continue; }; echo "$out"; return; done; echo "gave up waiting for the lock"; }
r=$(LAUNCHES="$N" PLAY_TIMEOUT=300 retry systemd-inhibit --what=sleep:idle --why="Kesar launches" bash Tools/local-check.sh "$P" launches "$WORK-direct")
R="Build/Kesar/$WORK-direct/out/results.txt"
crash=$(grep -h -c 'Caught fatal signal' Build/Kesar/$WORK-direct/out/process-*.log 2>/dev/null | awk '{s+=$1>0} END{print s+0}')
echo "direct: $N launches; $(grep -c "^FAIL KS-RUN" "$R" 2>/dev/null; true) bad exits, $crash crashed; $(echo "$r" | tail -1)" | tee -a "$S"
ok=0; bad=0
for i in $(seq "$N"); do
  O="$D/menu-$i"; r=$(UI_PICTURES=1 PLAY_TIMEOUT=300 retry systemd-inhibit --what=sleep:idle --why="Kesar launches" bash Tools/ui-check.sh "$P" "$O" "menu")
  if grep -q '^FAIL' "$O/results.txt" 2>/dev/null || ! grep -q '^PASS UI-ENTER' "$O/results.txt" 2>/dev/null || grep -q 'Caught fatal signal' "$O/player.log" 2>/dev/null; then bad=$((bad + 1)); echo "menu $i: FAIL ($(echo "$r" | tail -1))" >> "$S"; else ok=$((ok + 1)); fi
done
echo "menu: $N launches; $ok entered the world with batching back on, $bad failed" | tee -a "$S"
