#!/usr/bin/env bash
# FP1.5: saving in the BUILT Kesar, on the Studio, without a screen. Every start is a process of its own: a quit is a real quit, a kill is SIGKILL.
#   kesar-save.sh all|after-rebuild|"<parts>" [player folder]     parts: rhd cars drive places doors auto kills row damage safe home stutter rebuild-before jobs jobs-fp15 jobs-kills audio clock drive
# "after-rebuild" continues the save the last run left, with a Kesar that has been rebuilt since. Works only inside Build/Kesar/save-test of
# the project it lies in. Results: Build/Kesar/save-test/out/results.txt, copied to Build/Kesar/kesar-save-game.txt
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../../.." || exit 1
PARTS="${1:-all}"; B="${2:-Build/Kesar/Linux}"; W="$PWD/Build/Kesar/${KS_WORK:-save-test}"; SPOTS=Build/Kesar/save-spots.json   # KS_WORK: a work folder of its own (save-test-60...), so runs side by side share nothing
[ "$PARTS" = all ] && PARTS="places doors auto kills row damage safe home stutter rebuild-before"
[ -x "$B/Kesar.x86_64" ] && [ -f "$SPOTS" ] || { echo "[Kesar] FAIL save: no player at $B or no $SPOTS"; exit 1; }
# a home with a main game in it, as his laptop has: it must come out byte-identical, and the launcher finds its own folder by itself
MAIN="$W/home"; KG="$MAIN/.local/share/KesarGame"; SAVE="$KG/save/worlds/W-kesar"; OUT="$W/out"; M="$MAIN/.config/unity3d/DefaultCompany/FPS"
if [ "$PARTS" != after-rebuild ]; then
  [ -d "$W" ] && rm -rf "${W:?}"
  mkdir -p "$OUT" "$M/worlds/W-main"
  echo '{"version":1,"district":"desert","playSeconds":5123.5}' > "$M/world.json"; echo '{"main":1}' > "$M/worlds/W-main/manifest.json"
  echo '<unity_prefs version_major="1"><pref name="Wallet.Balance" type="int">4321</pref></unity_prefs>' > "$M/prefs"
fi
mkdir -p "$OUT"; cp "$SPOTS" "$OUT/spots.json"; R="$OUT/results.txt"; touch "$R"
sums() { (cd "$MAIN" && find . -path ./.local/share/KesarGame -prune -o -type f -print0 | sort -z | xargs -0 md5sum); }
MAIN0="$(sums)"; N=0
note() { echo "$1" >> "$R"; echo "[KesarSave] $1"; }
# one process: play "steps" [quit|die]
VIEW=(-batchmode -nographics)   # headless; part "bodyview" renders
play() {
  N=$((N + 1)); local want="${2:-quit}" t0 code; t0=$(date +%s); HOME="$MAIN" timeout "${PLAY_TIMEOUT:-240}" bash "$B/Play_Kesar.sh" "${VIEW[@]}" -kesarSaveTest "$OUT" "$1" "${EXTRA[@]}" > /dev/null 2>&1; code=$?
  if { [ "$want" = quit ] && [ $code -ne 0 ]; } || { [ "$want" = die ] && [ $code -ne 137 ]; }; then note "FAIL KS-RUN process $N ended with $code, expected $want ($1)"; tail -20 "$KG/player.log"
  # a player stopped from outside (the laptop's heat guard) quits cleanly with 0: a process must also have finished its steps
  # (2026-12-27: two impact processes killed at 104 C left no result and no failure)
  elif [ "$want" = quit ] && ! grep -qxF "END $1" "$R"; then note "FAIL KS-RUN process $N quit before finishing its steps (stopped from outside?) ($1)"; fi
  cp "$KG/player.log" "$OUT/last.log" 2>/dev/null; cp "$KG/player.log" "$OUT/process-$N.log" 2>/dev/null; echo "process $N: $1 -> $code, $(( $(date +%s) - t0 )) s"
}
nosave() { [ -d "$KG/save" ] && rm -rf "${KG:?}/save"; return 0; }
fresh() { nosave; local f; for f in ref.json first.json pair.json k.txt; do [ -f "$OUT/$f" ] && rm "${OUT:?}/$f"; done; return 0; }
has() { [[ " $PARTS " == *" $1 "* ]]; }

# The older car checks were written for a whole car in every process; since ITEM-006 (2026-12-27) a continue keeps the car's damage, so they
# run with -kesarWholeCar (test runs only: places are still restored). The vehicle save parts below run without it.
EXTRA=(-kesarWholeCar)
OLD="${OLD_BUILD:-Build/Kesar/Linux-pt1a-damage-612988ce}"     # an actual older build (manifest 1, no vehicles section)
vehfile() { python3 -c 'import json,sys; m=json.load(open(sys.argv[1])); print(next((e["file"] for e in m["sections"] if e["section"]=="vehicles"),""))' "$1" 2>/dev/null; }
treesum() { (cd "$1" && find . -type f -print0 | sort -z | xargs -0 md5sum | md5sum | cut -c1-32); }

# Part "vehsave": ITEM-006 vehicle persistence (approved by Ishaan 2026-12-27). A new game: the car at its bay, whole; crashed, parked by the
# shops; continued three times (exactly as left, never worse); an origin shift; quit stopped in the car and quit moving; the newest vehicles
# file damaged (taken from the save before), then both damaged (back at its bay, told, the rest of the save kept); and an actual older
# build opening a disposable copy of the new save, which must come out byte-identical.
if has vehsave; then fresh; EXTRA_WAS=("${EXTRA[@]}"); EXTRA=(); PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=600
  play "found None;wait 2;veh-is bay-whole;crash front;veh-park;veh-mark shop"
  play "found Whole;veh-check shop"
  play "found Whole;veh-check shop;veh-mark shop-2"
  play "found Whole;veh-check shop-2;shift;veh-mark shifted"
  play "found Whole;veh-check shifted;veh-drive stop"
  play "found Whole;veh-drove stop;veh-drive moving"
  play "found Whole;veh-drove moving;veh-is record;veh-park;veh-mark before-bad;mark before-bad"
  f="$(vehfile "$SAVE/manifest.json")"; [ -n "$f" ] && note "INFO KS-VEHSAVE-size the vehicles section is $(wc -c < "$SAVE/$f") bytes for one crashed car; manifest $(grep -o '"version": *[0-9]*' "$SAVE/manifest.json" | head -1)"
  if [ -n "$f" ]; then : > "$SAVE/$f"; play "found Repaired;veh-note taken;veh-check before-bad;check KS-before-bad;veh-mark before-bad-2;mark before-bad-2"
  else note "FAIL KS-VEHSAVE-damaged no vehicles section in the save"; fi
  f="$(vehfile "$SAVE/manifest.json")"; p="$(vehfile "$SAVE/manifest.prev.json")"
  if [ -n "$f" ] && [ -n "$p" ]; then : > "$SAVE/$f"; : > "$SAVE/$p"; play "found Repaired;veh-note lost;veh-is bay-whole;check KS-before-bad-2"
  else note "FAIL KS-VEHSAVE-lost no vehicles section in the save or the save before"; fi
  play "found Whole;veh-note none;veh-is bay-whole"
  # an actual older build against a disposable copy of the new save: read-only, nothing written
  if [ -x "$OLD/Kesar.x86_64" ]; then
    DISP="$W/disposable-home"; rm -rf "$DISP"; mkdir -p "$DISP/.local/share/KesarGame"; cp -r "$KG/save" "$DISP/.local/share/KesarGame/save"
    before="$(treesum "$DISP/.local/share/KesarGame/save")"; N=$((N + 1))
    HOME="$DISP" timeout 240 bash "$OLD/Play_Kesar.sh" -batchmode -nographics -kesarSaveTest "$OUT" "found Newer;wait 3;go street;doors 2;wait 3" > /dev/null 2>&1; code=$?
    after="$(treesum "$DISP/.local/share/KesarGame/save")"
    if [ "$before" = "$after" ] && [ $code -eq 0 ]; then note "PASS KS-VEHSAVE-older-build the older build ($OLD) opened a copy of the new save read-only and wrote nothing (files identical, exit $code)"
    else note "FAIL KS-VEHSAVE-older-build the older build changed the copy of the new save or failed (exit $code, $before -> $after)"; fi
  else note "FAIL KS-VEHSAVE-older-build no older build at $OLD"; fi
  EXTRA=("${EXTRA_WAS[@]}"); PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
# Part "vehmigrate": a save made by an actual older build (no vehicles section) continued by this one: it gains the starter car once,
# after a backup that is identical to the old save, and the manifest becomes version 2; the rest of the save is as it was.
if has vehmigrate; then fresh; EXTRA_WAS=("${EXTRA[@]}"); EXTRA=()
  if [ -x "$OLD/Kesar.x86_64" ]; then
    B0="$B"; B="$OLD"; play "found None;wait 2;go street;doors 3;mark old"; B="$B0"
    rm -rf "$W/old-save"; cp -r "$SAVE" "$W/old-save"
    play "found Whole;check KS-old;veh-migrated;veh-is bay-whole"
    bk="$(cat "$OUT/veh-backup.txt" 2>/dev/null)"
    if [ -n "$bk" ] && [ -d "$bk/W-kesar" ] && diff -r "$W/old-save" "$bk/W-kesar" > /dev/null; then note "PASS KS-VEHSAVE-backup the backup made before the migration is identical to the old save ($bk)"
    else note "FAIL KS-VEHSAVE-backup the backup is missing or differs from the old save ($bk)"; fi
    v="$(grep -o '"version": *[0-9]*' "$SAVE/manifest.json" | head -1 | grep -o '[0-9]*$')"; if [ "$v" = 2 ]; then note "PASS KS-VEHSAVE-manifest the migrated save is manifest version 2"; else note "FAIL KS-VEHSAVE-manifest version $v"; fi
    play "found Whole;check KS-old;veh-is bay-whole"
  else note "FAIL KS-VEHSAVE-migrate no older build at $OLD"; fi
  EXTRA=("${EXTRA_WAS[@]}")
fi

# Delivery jobs (LIFE-008, ECON-004), the shipped design (Resources/KesarJobs.json), every press through the player's resolver. Each process is a
# full quit and continue: before collecting, while carrying, straight after a delivery, after the ending.
if has jobs; then fresh
  play "found None;wait 2;job-fresh;job-is to_pickup 0 0;job-not;job-wall;chai-poor;mark before collecting"
  play "check KS-before-collecting;job-at pickup;job-hammer 30;job-is carrying 0 0;mark carrying"
  play "check KS-carrying;job-not;job-wall;job-door;job-confirm 40;job-is to_pickup 1 40;job-pay-again;mark paid"
  play "check KS-paid;no-confirm;job-pay-again;job-at pickup;job-use;job-at dropoff;job-hammer 30;job-confirm 50;job-is to_pickup 2 90;job-at pickup;job-use;shift;far;job-at dropoff;job-use;job-confirm 60;job-is to_home 3 150;mark three delivered"
  play "check KS-three-delivered;job-at chai;job-hammer 20;job-is to_home 3 140;job-at home;job-use;job-end 150;after-end;mark after the ending"
  play "check KS-after-the-ending;after-end;job-is - 3 140;go street;doors 3;home;job-fresh"
fi
# Hints at the wrong house and before collecting (E-05, E-08), 20 quits in a row while carrying (Q-10), chai one credit short (P-05),
# and the job section damaged (K-03): it comes from the previous save, never with more credits than its stage.
if has jobs-more; then fresh
  play "found None;wait 2;job-hint own Collect the parcel;job-at pickup;job-use;job-hint other This is not;mark first"
  for i in $(seq 1 20); do play "check KS-20-$i;mark row $i"; done
  cp -r "$KG/save" "$W/jobs-good"; jcur() { find "$SAVE" -path "$SAVE/jobs.*.json" | sort | tail -1; }
  f="$(jcur)"; if [ -n "$f" ]; then : > "$f"; play "found Repaired;job-is carrying 0 0"; else note "FAIL KS-JOB-DAMAGE no jobs section in the save"; fi
  nosave; cp -r "$W/jobs-good" "$KG/save"; play "found Whole;credits 9;chai-poor"
fi
# Sound (M0): every demo clip in the build, the beds follow the player (street or bazaar outside, indoor upstairs), footsteps by surface, a door
# sounds. The Studio has no sound card, so this cannot prove a speaker hears it: that is his listening check (Docs/direction/m0/AUDIO.md).
if has audio; then fresh
  play "found None;wait 2;keys;audio here street|bazaar|indoor;audio street street|bazaar/stone;audio-door;audio upstairs indoor/wood;audio street street|bazaar/stone"
fi
# The car streaming proof (M1, ROADMAP_V2 section 16): every internal tile edge both ways at 60 fps, then 30 and 15 fps with a sharp turn and a
# forced origin shift mid-run, each run ending with a stop and a reverse; then out of the car, quit, and continue at the same place.
# M1 car cases (NPC-010/011, Ishaan 2026-12-23): an AI car keeping to the road's limit meets people, one case per process. The limits are
# TEST ONLY while WORLD-010 is proposed (his initial values, the keeper's allowance); the game itself never reads this line.
# M1's controllable car: right-hand drive (mirrored model, eye and way out on the right), camera, engine, steering, brakes, exit
if has rhd; then fresh; play "found None;wait 2;rhd"; fi

# Part "crash" (Ishaan's play-test 2026-12-25: a wall crash threw the mirrored car's body and interior off its chassis): the starter car
# into a solid test wall front, rear, side, at a corner, three times at one point, on its roof, front then rear; each its own process.
if has crash; then fresh
  play "found None;wait 2;crash front"
  for k in rear side corner repeat roll multi; do play "found Whole;crash $k"; done
fi

# Part "along5": the one open car case five times over (targeted repetition before a full regression, his workflow 2026-12-25).
if has along5; then fresh
  play "found None;wait 2;car along"
  for i in 2 3 4 5; do play "found Whole;car along"; done
fi

# Part "carbase": the vehicle baseline (Ishaan 2026-12-26): tyre gaps parked/driven/after leaving, acceleration, braking, turning, reverse,
# and the handbrake through a keyboard device, at 60, 30 and 15 fps. Measures; passes when every run could be made.
if has carbase; then fresh
  play "found None;wait 2;carbase 60;carbase 30;carbase 15"
fi
if has carbase30; then fresh
  play "found None;wait 2;carbase 30"
fi
if has carbase60; then fresh     # one frame rate, for tuning rounds; the full part before a commit
  play "found None;wait 2;carbase 60"
fi
# Parts "carbase15" and "deadlock1": one run each, to complete a set cut short (the three rates in one process can pass the per-process time limit).
if has carbase15; then fresh; PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=900
  play "found None;wait 2;carbase 15"
  PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
if has deadlock1; then fresh
  play "found None;wait 2;car deadlock"
fi
# Part "entity": stable ids and fresh lifetimes (2026-12-26 foundations).
if has entity; then fresh
  play "found None;wait 2;entity"
fi
# Part "combat": lane G's one damage decision (with the switch on for the check only). Not "damage": that is the damaged-save part below.
if has combat; then fresh
  play "found None;wait 2;damage"
fi
# Part "bodyview": what the camera sees of the player's body, each of the four, rendered (with graphics: pictures in out/shots).
if has bodyview; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fresh
  f=None; for b in MaleA MaleB FemaleA FemaleB; do play "found $f;wait 3;bodyview $b"; f=Whole; done
  VIEW=(-batchmode -nographics)
fi
# Part "arms": the first-person arms of each body, recorded (out/shots/video_<body>), with graphics. Part "bodyplaces": doorway, stairs,
# car for each body. Part "shadowcost": the shadow-only copy's cost.
if has arms; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fresh
  f=None; for b in MaleA MaleB FemaleA FemaleB; do play "found $f;wait 3;arms $b"; f=Whole; done
  VIEW=(-batchmode -nographics)
fi
if has armsone; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fresh; play "found None;wait 3;arms ${ARMS_BODY:-MaleA};bodyview ${ARMS_BODY:-MaleA};bodyplaces ${ARMS_BODY:-MaleA}"; VIEW=(-batchmode -nographics); fi
# Part "launches": the start-up crash guard (GPU Resident Drawer made again while the city streams in, KesarGameFlow) with graphics, by
# direct entry: LAUNCHES fresh starts (a new game each, the whole city streaming in), each waits until it stands and quits; a crash is
# KS-RUN (139). The route through the main menu is Tools/ui-check.sh part "menu" (Tools/launch-repeat.sh runs both).
if has launches; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720)
  for i in $(seq "${LAUNCHES:-10}"); do fresh; play "found None;wait 6"; done
  VIEW=(-batchmode -nographics)
fi
if has bodyplaces; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fresh
  f=None; for b in MaleA MaleB FemaleA FemaleB; do play "found $f;wait 3;bodyplaces $b"; f=Whole; done
  VIEW=(-batchmode -nographics)
fi
if has shadowcost; then VIEW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fresh
  play "found None;wait 3;shadowcost"
  VIEW=(-batchmode -nographics)
fi
# Part "body": the player's own body (PT-1b Build A): a new game picks one of the four and keeps it; views and walking; the same after a quit.
if has body; then fresh
  play "found None;wait 2;body new"
  play "found Whole;body again"
fi
# Part "carground": the parked car comes to rest on its wheels (bay, flat, kerb, tile edge, slope, uneven, in and out, origin shift),
# then the bay after a continue.
if has carground; then fresh
  play "found None;wait 2;carground"
  play "found Whole;carground"
fi
# Part "impacts": the damage authority, every kind of blow at 5/20/40/60/100 km/h (Ishaan 2026-12-26).
if has impacts; then fresh; PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=900
  play "found None;wait 2;impact head;impact offset;impact glance;impact side"
  play "found Whole;impact rear;impact wheel;impact car"     # the first process saved: this one continues it
  PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
# Part "impacts-fps": every kind again at 30 and at 15 frames a second.
if has impacts-fps; then fresh; PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=1500
  play "found None;wait 2;impact head 30;impact offset 30;impact glance 30;impact side 30;impact rear 30;impact wheel 30;impact car 30"
  play "found Whole;impact head 15;impact offset 15;impact glance 15;impact side 15;impact rear 15;impact wheel 15;impact car 15"
  PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
# Part "impacts-head": one kind, for a quick look at where a blow lands.
if has impacts-head; then fresh; PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=600
  play "found None;wait 2;impact head;impact offset"
  PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
# Part "impacts-redo": only the kinds that need a second look, with head for the glance comparison.
if has impacts-redo; then fresh; PLAY_TIMEOUT_WAS=${PLAY_TIMEOUT:-240}; PLAY_TIMEOUT=900
  play "found None;wait 2;impact head;impact offset;impact glance;impact side"
  PLAY_TIMEOUT=$PLAY_TIMEOUT_WAS
fi
# Part "parked": the starter car is still there after a fresh start and a continue (Ishaan 2026-12-25, "there is no car"), with the locator on.
if has parked; then fresh
  EXTRA_WAS=("${EXTRA[@]}"); EXTRA+=(-kesarDevTools)
  play "found None;wait 2;parked"
  play "found Whole;parked"
  EXTRA=("${EXTRA_WAS[@]}")
fi

# Part "deadlock5": the deadlock case five times (it failed twice on 2026-12-25: a back-off with a walker beside the body).
if has deadlock5; then fresh
  play "found None;wait 2;car deadlock"
  for i in 2 3 4 5; do play "found Whole;car deadlock"; done
fi

if has cars; then fresh
  play "found None;wait 2;car still"
  for c in several crossing along away wall narrow two-cars junction horn reverse deadlock; do play "found Whole;car $c"; done
  EXTRA=()
fi

# The drive proof (Ishaan 2026-12-24): every route at 60, 30 and 15 fps under WORLD-010's limits, the AI driver giving way to people;
# one origin shift at 30 and at 15. Parts drive60 / drive30 / drive15, or drive for all three; each run its own process.
ROUTES="station-e station-w mill-e mill-w vav-e vav-w pol-n pol-s bazaar-n bazaar-s ghat-n ghat-s turn"
drive_at() {  # $1 fps, $2 "last" when this is the last rate (its last drive then gets out and marks the place for the after-check)
  local r x first=1
  for r in $ROUTES; do
    x=""; [ "$1" = 30 ] && [ "$r" = station-w ] && x=" shift"; [ "$1" = 15 ] && [ "$r" = mill-e ] && x=" shift"
    [ "${2:-}" = last ] && [ "$r" = turn ] && x="$x;drive-out;mark after driving"
    if [ "$first" = 1 ]; then play "found None;wait 2;drive $r $1$x"; first=0; else play "found Whole;drive $r $1$x"; fi
  done
}
if has drive || has drive60 || has drive30 || has drive15; then fresh; PLAY_TIMEOUT=400   # up to 300 s of driving each (a bazaar crawled through)
  L60=""; L30=""; L15=""
  if has drive || has drive15; then L15=last; elif has drive30; then L30=last; else L60=last; fi
  if has drive || has drive60; then drive_at 60 $L60; fi
  if has drive || has drive30; then drive_at 30 $L30; fi
  if has drive || has drive15; then drive_at 15 $L15; fi
  play "check KS-after-driving"
  PLAY_TIMEOUT=240
fi
# Part "bazaar": only the two bazaar routes at 60, 30 and 15 fps, for the per-minute record of an overrun (PT-1a report, Ishaan 2026-12-24).
if has bazaar; then fresh; PLAY_TIMEOUT=400; first=1
  for f in 60 30 15; do for r in bazaar-n bazaar-s; do
    if [ "$first" = 1 ]; then play "found None;wait 2;drive $r $f"; first=0; else play "found Whole;drive $r $f"; fi
  done; done
  PLAY_TIMEOUT=240
fi
# The world clock (TIME-001 rate from the rule, TIME-003 runs through the pause, TIME-004 stands still while closed and resumes exactly).
if has clock; then fresh
  play "found None;wait 1;clock-is new;clock-rate 8;clock-keep"
  sleep 8; play "found Whole;clock-resumed;clock-rate 4;sky-pause"
fi
# An FP1.5 save (made by the FP1.5 build itself, which has no jobs), continued by this one: a fresh first day at the same place.
if has jobs-fp15; then fresh; F15="${FP15_BUILD:-Build/Kesar/Linux-fp15}"
  if [ -x "$F15/Kesar.x86_64" ]; then B0="$B"; B="$F15"; play "found None;go street;doors 4;wait 2"; B="$B0"; play "found Whole;job-fresh;clock-is old-save"; else note "FAIL KS-FP15-JOURNEY no FP1.5 build at $F15"; fi
fi
# A payment killed at every step of its save: the next start finds it either not paid and still carrying, or paid, delivered and the next stage.
if has jobs-kills; then fresh
  steps=("section:meta" "section:jobs" "half:jobs" "section:characters/C-local" "folders" "manifest-write" "manifest-half" "previous-write" "previous-half" "previous-swap" "manifest-swap" "manifest-sync" "cleanup" "done")
  play "found None;wait 2;job-ready;pay-kill ${steps[0]}" die; for ((i = 1; i < ${#steps[@]}; i++)); do play "whole;job-ready;pay-kill ${steps[$i]}" die; done; play "whole"
fi

if has places; then fresh
  play "found None;at-home;go street;money;mark street"
  prev=street; for s in upstairs roof stairs doorway lane edge; do play "check KS-$prev;go $s;mark $s"; prev=$s; done
  play "check KS-$prev;go street;shift;mark street, after the world was re-centred"
  play "check KS-shifted;shift;mark street, re-centred again after continuing"; play "check KS-shifted-2;once"
fi
if has doors; then fresh; play "go upstairs;doors 14;mark doors"; play "check KS-doors;far;doors 9;mark doors again"; play "check KS-doors-2"; fi
if has auto; then fresh
  play "go street;doors 4;mark start"; play "pause" die; play "check KS-pause;door-die" die; play "check KS-door"; play "minute-die" die; play "check KS-minute"
fi
if has kills; then
  # two extra: the very first save there ever was, killed. Then the twenty
  fresh; play "killat first half:characters/C-local" die; play "whole"; fresh; play "killat first manifest-half" die; play "whole"
  steps=("section:meta" "half:meta" "section:roster" "half:ledger" "section:story" "section:characters/C-local" "half:characters/C-local" "section:buildings/*" "half:buildings/*" "folders" "manifest-write" "manifest-half" "previous-write" "previous-half" "previous-swap" "manifest-swap" "manifest-sync" "cleanup" "cleanup-half" "done")
  play "killat ${steps[0]}" die; for ((i = 1; i < ${#steps[@]}; i++)); do play "whole;killat ${steps[$i]}" die; done; play "whole"
fi
if has row; then fresh
  play "go street;doors 6;go lane;mark first"; for i in $(seq 1 20); do play "check KS-20-$i;mark row $i"; done
fi
if has damage; then
  fresh; play "go upstairs;doors 6;wait 1;mark damage"; play "check KS-base"; cp -r "$KG/save" "$W/good"
  cur() { find "$SAVE" -path "$SAVE/$1.*.json" | sort | tail -1; }
  again() { nosave; cp -r "$W/good" "$KG/save"; }
  again; : > "$SAVE/manifest.json"; play "found Previous;check KS-index-empty"
  again; rm "${SAVE:?}/manifest.json"; play "found Previous;check KS-index-missing"
  again; head -c 300 "$W/good/worlds/W-kesar/manifest.json" > "$SAVE/manifest.json"; play "found Previous;check KS-index-cut"
  again; echo '{"version":1,"worldId":"W-kesar","seq":3}' > "$SAVE/manifest.json"; play "found Previous;check KS-index-wrong"
  again; : > "$(cur characters/C-local)"; play "found Repaired;check KS-place-empty"
  again; echo '{"region":"R_08_13"}' > "$(cur 'buildings/*')"; play "found Repaired;check KS-doors-wrong"
  again; f="$(cur meta)"; [ -n "$f" ] && rm "$f"; play "found Repaired;check KS-meta-missing"
  again; rm "${SAVE:?}/manifest.prev.json"; play "found Whole;check KS-previous-missing"
  again; for f in "$SAVE"/characters/*.json; do echo x > "$f"; done; play "found Repaired;at-home"
  again; echo x > "$SAVE/manifest.json"; echo x > "$SAVE/manifest.prev.json"; play "found Unreadable;at-home"
  k=$(find "$SAVE/damaged" -type f 2>/dev/null | wc -l); [ "$k" -ge 10 ] && note "PASS KS-KEPT the damaged save is kept ($k files)" || note "FAIL KS-KEPT the damaged save is not there ($k files)"
fi
if has safe; then fresh; play "go street;bad"; fi
if has home; then fresh; play "go roof;doors 5;money;wait 3;mark roof"; play "home"; play "check KS-home;found Whole"; fi
if has stutter; then fresh; play "go street;doors 12;stutter 45"; fi
if has rebuild-before; then fresh; play "go upstairs;doors 14;mark before the rebuild"; play "check KS-before-rebuild"; fi
if has after-rebuild; then play "check KS-REBUILT;found Whole"; fi

if [ "$(sums)" == "$MAIN0" ]; then note "PASS KS-MAIN-GAME the main game's save, coins and settings are byte-identical, and nothing was added beside them ($(echo "$MAIN0" | wc -l) files)"
else note "FAIL KS-MAIN-GAME the main game's folder changed"; diff <(echo "$MAIN0") <(sums); fi
P=$(grep -c "^PASS" "$R"); F=$(grep -c "^FAIL" "$R"); grep "^FAIL" "$R"; cp "$R" Build/Kesar/kesar-save-game.txt
echo "[Kesar] $([ "$F" = 0 ] && echo PASS || echo FAIL) save in the built game ($PARTS): $P passed, $F failed, $N processes"; [ "$F" = 0 ]
