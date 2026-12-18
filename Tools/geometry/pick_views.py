"""Splits the street views into files a tour can take one after another: pick_views.py <road-views.json> <out folder>.
key.json: the places that matter most; moving.json: the flicker and walkthrough steps; rest.json: the others; before.json: what the old build is asked for."""
import json, sys
from pathlib import Path
doc = json.load(open(sys.argv[1])); out = Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True); spots = doc['spots']
KEY = ['crossing', 'junction_188', 'junction_428', 'above_street', 'above_collector', 'above_arterial', 'ramp', 'thing_stop_line', 'thing_line_ends', 'thing_line ends', 'thing_damp', 'thing_wet', 'thing_moss',
       'road_arterial', 'road_street', 'road_bazaar', 'road_lane', 'lane_main_lane', 'low_arterial', 'tile_edge', 'bridge', 'thing_cracks']
BEFORE = ['crossing', 'junction_188', 'junction_428', 'above_street', 'above_collector', 'ramp', 'road_arterial', 'road_street', 'road_bazaar', 'road_lane', 'tile_edge']
moving = [s for s in spots if s['name'].startswith(('flicker_', 'walk_'))]; by = {s['name']: s for s in spots}
def put(n, l): doc['spots'] = l; json.dump(doc, open(out / n, 'w')); print(n, len(l))
put('key.json', [by[k] for k in KEY if k in by]); put('moving.json', moving)
put('rest.json', [s for s in spots if s not in moving and s['name'] not in KEY])
put('before.json', [by[k] for k in BEFORE if k in by] + [s for s in moving if s['name'].startswith('flicker_')])
