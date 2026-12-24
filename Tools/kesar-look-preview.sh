#!/usr/bin/env bash
# Kesar atmosphere approval pictures on HIS LAPTOP (workstream B, B3, 2026-12-24). Only when Ishaan has scheduled and approved
# the run: nothing starts this automatically. Real player pictures from identical cameras (WORLD-009 proposed; his rule:
# visual approval only from player screenshots, never headless tests).
#
#   Tools/kesar-look-preview.sh --dry-run      print the commands and the current power/heat readings, run nothing
#   Tools/kesar-look-preview.sh                the 8 previews  -> Build/Kesar/looks-preview/
#   Tools/kesar-look-preview.sh --full         the 40 pictures (8 places x his 5 looks) -> Build/Kesar/looks-full/
#
# Previews (8): long_street in m0, afternoon, heavy_haze, sunset, night (the same camera through all five: the far haze, the sky
# colour and the hour); bazaar in m0, afternoon, heavy_haze (a narrow street, where the near 10-60 m haze must now show).
#
# Same for every picture: the launcher's 1600 x 900 window (checked afterwards in tour.json), quality tier 1 (Medium), the same
# graphics API (the launcher's default), the cameras of ONE cameras.json (written by the first new-build run; the M0 player is
# shot from that same file with -kesarSpots), a fresh settings folder per run.
# Heat: refuses on battery or with a busy Unity, starts each run only below START_BELOW (85 C), kills the player above STOP_AT
# (95 C), waits to cool between runs. Held-look runs are capped at 30 fps by the player (-kesarFps; vsync off, since with vsync
# on Unity ignores the cap). The M0 player predates the cap and runs uncapped: it is kept to one short run.
# Env: KESAR_NEW (default Build/Kesar/Linux, must contain stage B2), KESAR_M0 (default Build/Kesar/Linux-m0), START_BELOW, STOP_AT, FPS.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
ROOT="$PWD"; MODE=preview; DRY=0
for a in "$@"; do case "$a" in --dry-run) DRY=1 ;; --full) MODE=full ;; -h|--help) sed -n 2,22p "$0"; exit 0 ;; *) echo "unknown option $a"; exit 2 ;; esac; done
NEW="${KESAR_NEW:-Build/Kesar/Linux}"; M0="${KESAR_M0:-Build/Kesar/Linux-m0}"; START_BELOW="${START_BELOW:-85}"; STOP_AT="${STOP_AT:-95}"; FPS="${FPS:-30}"
W=1600; H=900; TIER=1; RUN_LIMIT=600
ALL=family_home,bazaar,long_street,police_station,rooftop,riverbank,home_interior,landmark_view
if [ $MODE = full ]; then
  OUT="$ROOT/Build/Kesar/looks-full"
  RUNS=("afternoon:$ALL" "heavy_haze:$ALL" "sunset:$ALL" "night:$ALL" "m0:$ALL")
else
  OUT="$ROOT/Build/Kesar/looks-preview"
  RUNS=("afternoon:long_street,bazaar" "heavy_haze:long_street,bazaar" "sunset:long_street" "night:long_street" "m0:long_street,bazaar")
fi
CAMS="$OUT/runs/afternoon/cameras.json"   # the first run writes it; every later run (M0 included) reads the same cameras

hottest() { local m=0 z t v; for z in /sys/class/thermal/thermal_zone*; do t=$(cat "$z/type" 2>/dev/null); case "$t" in x86_pkg_temp|TCPU|acpitz|coretemp|k10temp|cpu*) v=$(( $(cat "$z/temp" 2>/dev/null || echo 0) / 1000 )); [ $v -gt $m ] && m=$v ;; esac; done; echo $m; }
on_mains() { local p; for p in /sys/class/power_supply/*; do [ "$(cat "$p/type" 2>/dev/null)" = Mains ] && [ "$(cat "$p/online" 2>/dev/null)" = 1 ] && return 0; done; return 1; }

player_cmd() {   # look places -> the command line of one run
  local look=$1 pick=$2 dir="$OUT/runs/$1" home="$OUT/home-$1" b="$NEW" extra="-kesarLook $1 -kesarFps $FPS"
  if [ "$look" = m0 ]; then b="$M0"; extra="-kesarSpots $CAMS"; fi
  echo "KESAR_HOME=$home timeout $RUN_LIMIT bash $ROOT/$b/Play_Kesar.sh -kesarTour $dir -kesarTier $TIER -kesarPick $pick $extra"
}

echo "[looks] mode $MODE: ${#RUNS[@]} player runs -> $OUT"
echo "[looks] now: $(on_mains && echo 'on mains' || echo 'ON BATTERY'), hottest CPU sensor $(hottest) C (start below $START_BELOW C, stop at $STOP_AT C)"
if [ $DRY = 1 ]; then for r in "${RUNS[@]}"; do player_cmd "${r%%:*}" "${r#*:}"; done; echo "[looks] dry run: nothing started"; exit 0; fi

# ---- refusals before anything starts
on_mains || { echo "[looks] REFUSED: on battery (benchmarks need mains)"; exit 1; }
pgrep -f "Unity/Hub/Editor|/Editor/Unity |Kesar.x86_64" > /dev/null && { echo "[looks] REFUSED: Unity or Kesar is already running (one heavy job at a time)"; exit 1; }
for b in "$NEW" "$M0"; do [ -x "$b/Kesar.x86_64" ] && [ -f "$b/Play_Kesar.sh" ] || { echo "[looks] REFUSED: no player at $b"; exit 1; }; done
[ "$(hottest)" -lt "$START_BELOW" ] || { echo "[looks] REFUSED: $(hottest) C, start below $START_BELOW C"; exit 1; }

INHIBIT=(); command -v systemd-inhibit > /dev/null && INHIBIT=(systemd-inhibit --what=sleep:idle:handle-lid-switch --why="Kesar approval pictures")
rm -rf "$OUT"; mkdir -p "$OUT/runs"; T0=$SECONDS; FAILS=()

for r in "${RUNS[@]}"; do
  look="${r%%:*}"; pick="${r#*:}"; dir="$OUT/runs/$look"; home="$OUT/home-$look"
  # cool down first (at most 10 min), never start hot
  for w in $(seq 1 60); do [ "$(hottest)" -lt "$START_BELOW" ] && break; [ $w = 1 ] && echo "[looks] cooling: $(hottest) C"; sleep 10; done
  [ "$(hottest)" -lt "$START_BELOW" ] || { echo "[looks] STOPPED: still $(hottest) C after 10 min"; FAILS+=("$look:hot"); break; }
  on_mains || { echo "[looks] STOPPED: the charger came out"; FAILS+=("$look:battery"); break; }
  if [ "$look" = m0 ] && [ ! -f "$CAMS" ]; then echo "[looks] SKIP m0: no cameras.json from the afternoon run"; FAILS+=("m0:cameras"); continue; fi
  echo "[looks] run $look ($pick), $(hottest) C"; rm -rf "$home" "$dir"; mkdir -p "$dir"; t=$SECONDS
  if [ "$look" = m0 ]; then extra=(-kesarSpots "$CAMS"); b="$M0"; else extra=(-kesarLook "$look" -kesarFps "$FPS"); b="$NEW"; fi
  KESAR_HOME="$home" "${INHIBIT[@]}" timeout "$RUN_LIMIT" bash "$ROOT/$b/Play_Kesar.sh" -kesarTour "$dir" -kesarTier "$TIER" -kesarPick "$pick" "${extra[@]}" &
  pid=$!; hot=0
  while kill -0 $pid 2> /dev/null; do
    if [ "$(hottest)" -ge "$STOP_AT" ]; then hot=1; echo "[looks] KILLED $look at $(hottest) C"; pkill -f "$ROOT/$b/Kesar.x86_64"; sleep 2; kill $pid 2> /dev/null; fi
    on_mains || { echo "[looks] KILLED $look: the charger came out"; pkill -f "$ROOT/$b/Kesar.x86_64"; hot=1; }
    sleep 2
  done
  wait $pid; code=$?; cp "$home/player.log" "$dir/player.log" 2> /dev/null; rm -rf "$home"
  n=$(ls "$dir"/*.png 2> /dev/null | wc -l); want=$(echo "$pick" | tr ',' '\n' | wc -l)
  size=$(python3 -c "import json,sys; d=json.load(open(sys.argv[1])); print(f\"{d['width']}x{d['height']} {d['quality']}\")" "$dir/tour.json" 2> /dev/null || echo "no tour.json")
  note=""; [ "$size" = "${W}x${H} Medium" ] || note=" (expected ${W}x${H} Medium)"
  if [ "$look" != m0 ] && ! grep -q "\[KesarSky\] look $look" "$dir/player.log" 2> /dev/null; then note="$note (this player has no -kesarLook: build it after stage B2)"; fi
  grep -q "\[KesarSky\] FAIL look" "$dir/player.log" 2> /dev/null && note="$note (look refused: a release player?)"
  echo "[looks] $look: exit $code, $n of $want pictures, $size$note, $((SECONDS - t)) s"
  [ $hot = 0 ] && [ $code = 0 ] && [ "$n" = "$want" ] && [ -z "$note" ] || FAILS+=("$look")
  [ $hot = 1 ] && break
  for p in $(echo "$pick" | tr ',' ' '); do [ -f "$dir/$p.png" ] && cp "$dir/$p.png" "$OUT/${p}__${look}.png"; done
done

# ---- the contact sheet: a row per place, a column per look
python3 - "$OUT" "$MODE" << 'PY'
import os, sys, html
out, mode = sys.argv[1], sys.argv[2]
looks = ["m0", "afternoon", "heavy_haze", "sunset", "night"]
pics = sorted(f for f in os.listdir(out) if f.endswith(".png") and "__" in f)
places = []
for f in pics:
    p = f.split("__")[0]
    if p not in places: places.append(p)
rows = []
for p in places:
    cells = []
    for l in looks:
        f = f"{p}__{l}.png"
        cells.append(f'<td><a href="{f}"><img src="{f}"></a><br>{html.escape(l)}</td>' if os.path.exists(os.path.join(out, f)) else "<td></td>")
    rows.append(f"<tr><th>{html.escape(p)}</th>{''.join(cells)}</tr>")
page = f"""<!DOCTYPE html><html><head><meta charset="utf-8"><title>Kesar looks ({mode})</title>
<style>body{{background:#1b1b1b;color:#ddd;font:14px sans-serif}}td,th{{padding:4px;text-align:center;vertical-align:top}}img{{width:320px}}</style></head>
<body><h3>Kesar atmosphere, {mode}: identical cameras, 1600x900, Medium. Experimental (WORLD-009 proposed).</h3>
<table><tr><th></th>{''.join(f'<th>{l}</th>' for l in looks)}</tr>{''.join(rows)}</table></body></html>"""
open(os.path.join(out, "index.html"), "w").write(page)
print(f"[looks] contact sheet: {os.path.join(out, 'index.html')} ({len(pics)} pictures)")
PY

M=$(( (SECONDS - T0) / 60 )); S=$(( (SECONDS - T0) % 60 ))
if [ ${#FAILS[@]} = 0 ]; then echo "[looks] PASS $MODE: $(ls "$OUT"/*__*.png 2> /dev/null | wc -l) pictures in ${M} min ${S} s, hottest now $(hottest) C"
else echo "[looks] FAIL $MODE (${FAILS[*]}): $(ls "$OUT"/*__*.png 2> /dev/null | wc -l) pictures in ${M} min ${S} s, hottest now $(hottest) C"; exit 1; fi
