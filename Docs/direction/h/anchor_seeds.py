#!/usr/bin/env python3
"""Lane H (indoor citizens, 2026-12-24): writes Assets/Resources/KesarAnchors.json, the anchor SEEDS for the sample designs.

A seed says WHICH piece of furniture an anchor belongs to (its stable part name, kind, dwelling, room, level) and roughly
WHERE it is, read from the design's approved plan (PLANS/layout.json: furniture 'at', planned footprint, level height).
A seed is never a pose: the plan's positions are the planned ones, and the model step moved some pieces (the cabinet kit,
back-to-wall, walkway fixes) and merged beds, sofas and kitchens into the packed meshes. The exact poses are MEASURED on
the Studio from the game's own geometry by FPSKitKesarAnchors.Extract (headless editor tool), which writes
KesarAnchors_Measured.json; the game only ever uses measured anchors that passed (no guessed positions).

Read-only inputs: BuildingApproval/<plan>/PLANS/layout.json (approved, never edited), BuildingApproval/KesarSet_v2/Out/<id>/
<id>.json (part names, to cross-check the naming), Tools/blender/building_layout.py (pure Python plan reader),
WorldPlan/export/m4_map.json (frozen M4: which placement uses which design), Assets/Resources/KesarJobs.json (LIFE-008 points).
Frames: plan (x across, y away from the street, z up) -> design-local Unity (X = -x, Y = z, Z = -y), the frame of
KesarBuilding and KesarDesign.full (FPSKitKesarNew: entrances (-x, 0, -y)); Docs/demo/jobs/route_lengths.py uses the same.

    python3 Docs/direction/h/anchor_seeds.py [--approval <BuildingApproval dir>] [--check]
--check only compares with the committed file (exit 1 if it would change). Deterministic: same inputs, same bytes.
"""
import argparse, ast, hashlib, json, re, subprocess, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent; REPO = HERE.parent.parent.parent
OUT = REPO / 'Assets/Resources/KesarAnchors.json'

# design id (WORLD-002) -> its Kesar asset key (FPSKitKesarNew.NewKey), approved plan, packed set export (names), dwellings
DESIGNS = [
    dict(design='design.F.pol-house2', asset='F_pol-house2', plan='KesarFinishPass_v1/HOMES/F_home_pol_house2', set='F_home_pol_house2', units='prefix'),
    dict(design='design.D.kirana-patel', asset='D_kirana-patel', plan='KesarFinishPass_v1/HOMES/D_home_patel_kirana', set=None, units='shop',
         note='Patel Kirana is Building 1 (Patel_Refined), refined after this plan; the plan is its closest approved record. Every seed must be confirmed by measurement; a piece the refined model moved or removed fails, it is never guessed.'),
    dict(design='design.D.sweets-a', asset='D_sweets-a', plan='KesarFinishPass_v1/SHOPS/D_ShopHouse_sweets_a', set='D_ShopHouse_sweets_a', units='shop'),
    dict(design='design.C.rowhouse-pair', asset='C_rowhouse-pair', plan='KesarFinishPass_v1/HOMES/C_home_rowhouse_pair', set='C_home_rowhouse_pair', units='prefix'),
    dict(design='design.bungalow.finish', asset='bungalow_finish', plan='KesarBungalow_v7_baseline', set='KesarBungalow_finish', units='one'),
    dict(design='design.B.teacher', asset='B_teacher', plan='KesarFinishPass_v1/HOMES/B_home_teacher', set='B_home_teacher', units='one'),
    dict(design='design.B.it-couple', asset='B_it-couple', plan='KesarFinishPass_v1/HOMES/B_home_it_couple', set='B_home_it_couple', units='one'),
]
# the sample placements (Ishaan 2026-12-24): the family home, the Desai house, Patel Kirana, Mehta Sweets, every delivery destination
SAMPLE = ['SLT-000003', 'SLT-000283', 'SLT-000002', 'SLT-000026', 'SLT-000315', 'SLT-000255', 'SLT-000505', 'SLT-000373']

# furniture type (or library model) -> anchor kind and seats. Bathrooms, cupboards, planters and the like get none (no anchors
# in a room whose door is shut for privacy: the desert rule, POPULATION_HOUSEHOLDS.md 5.4 item 5).
KIND = {
    'sofa3': ('sit_sofa', 3), 'sofa_3seat': ('sit_sofa', 3), 'armchair': ('sit_sofa', 1), 'armchair_set': ('sit_sofa', 1),
    'chair': ('sit_chair', 1), 'dining_chair': ('sit_chair', 1), 'stool': ('sit_chair', 1), 'stool_plastic': ('sit_chair', 1),
    'bench': ('sit_bench', 2), 'bench_steel': ('sit_bench', 2), 'swing': ('sit_swing', 2), 'jhula': ('sit_swing', 2),
    'floor_cushion': ('sit_floor', 1), 'charpai': ('sleep_charpai', 1), 'bed_double': ('sleep_bed', 2),
    'stove_platform': ('cook', 1), 'counter_w': ('cook', 1), 'counter_n': ('cook', 1),
    'wash_sink': ('wash', 1), 'pooja_shelf': ('pray', 1), 'wall_screen': ('tv', 0),
    'gaddi': ('keeper_seat', 1), 'shop_counter': ('keeper_stand', 1), 'sweets_display': ('keeper_stand', 1),
    'chai_prep_counter': ('keeper_stand', 1),
}
# how each kind is measured on the game geometry (FPSKitKesarAnchors.Extract): the band of surface heights above the floor that
# belongs to the piece (m), the smallest top it may have (m2), the posture, how its facing is found, and the gap to stand in.
# Tunables as data (CLAUDE.md "Content is data"); the numbers are first values for the Studio run, read from the plan sizes.
KINDS = [
    dict(kind='sit_sofa', low=0.30, high=0.60, area=0.35, posture='sit', facing='away_from_back', approach=0.40, clip='Life_SitSofa'),
    dict(kind='sit_chair', low=0.35, high=0.62, area=0.08, posture='sit', facing='away_from_back', approach=0.40, clip='Life_SitChair'),
    dict(kind='sit_bench', low=0.30, high=0.60, area=0.25, posture='sit', facing='open_side', approach=0.40, clip='Life_SitChair'),
    dict(kind='sit_swing', low=0.30, high=0.80, area=0.25, posture='sit', facing='open_side', approach=0.40, clip='Life_SitChair'),
    dict(kind='sit_floor', low=0.02, high=0.30, area=0.12, posture='sit', facing='open_side', approach=0.35, clip='Life_SitFloor'),
    dict(kind='sleep_bed', low=0.30, high=0.75, area=1.60, posture='lie', facing='bed', approach=0.40, clip='Life_Sleep'),
    dict(kind='sleep_charpai', low=0.25, high=0.65, area=0.90, posture='lie', facing='bed', approach=0.40, clip='Life_Sleep'),
    dict(kind='cook', low=0.75, high=1.05, area=0.30, posture='stand', facing='toward_piece', approach=0.35, clip='Life_Cook'),
    dict(kind='wash', low=0.55, high=1.00, area=0.08, posture='stand', facing='toward_piece', approach=0.35, clip='Life_Wash'),
    dict(kind='pray', low=0.70, high=1.70, area=0.03, posture='stand', facing='toward_piece', approach=0.40, clip=''),
    dict(kind='keeper_seat', low=0.05, high=0.45, area=0.50, posture='sit', facing='toward_street', approach=0.40, clip='Life_SitFloor'),
    dict(kind='keeper_stand', low=0.75, high=1.15, area=0.40, posture='stand', facing='behind_toward_street', approach=0.35, clip='Life_Keeper'),
    dict(kind='tv', low=0.0, high=0.0, area=0.0, posture='target', facing='wall', approach=0.0, clip=''),
    dict(kind='recipient_wait', low=0.0, high=0.0, area=0.0, posture='stand', facing='toward_door', approach=0.0, clip='Idle_Breathing'),
]


def unity(x, y, z):
    return [round(-x, 4) + 0.0, round(z, 4) + 0.0, round(-y, 4) + 0.0]


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()[:16]


def furniture_table(src):
    tree = ast.parse(src.read_text())
    for node in tree.body:
        if isinstance(node, ast.Assign) and any(getattr(t, 'id', '') == 'FURNITURE' for t in node.targets):
            return ast.literal_eval(node.value)
    raise SystemExit('no FURNITURE table in ' + str(src))


def lib_for(src):
    tree = ast.parse(src.read_text())
    for node in tree.body:
        if isinstance(node, ast.Assign) and any(getattr(t, 'id', '') == 'LIB_FOR' for t in node.targets):
            return ast.literal_eval(node.value)
    raise SystemExit('no LIB_FOR table in ' + str(src))


def main():
    ap = argparse.ArgumentParser()
    main_checkout = Path(subprocess.run(['git', '-C', str(REPO), 'rev-parse', '--path-format=absolute', '--git-common-dir'], capture_output=True, text=True).stdout.strip()).parent
    ap.add_argument('--approval', default=str((REPO / 'BuildingApproval') if (REPO / 'BuildingApproval').is_dir() else main_checkout / 'BuildingApproval'))
    ap.add_argument('--check', action='store_true')
    args = ap.parse_args(); BA = Path(args.approval)
    tools = REPO / 'Tools/blender' if (REPO / 'Tools/blender/building_layout.py').is_file() else main_checkout / 'Tools/blender'
    sys.path.insert(0, str(tools)); import building_layout as BL
    FURN = furniture_table(tools / 'building_layout.py'); LIBS = lib_for(tools / 'building_model.py')
    m4 = json.loads((REPO / 'WorldPlan/export/m4_map.json').read_text()); slots = {s['id']: s for s in m4['slots']}
    jobs = json.loads((REPO / 'Assets/Resources/KesarJobs.json').read_text())
    problems, out_designs = [], []

    for D in DESIGNS:
        plan = BA / D['plan'] / 'PLANS/layout.json'
        if not plan.is_file(): plan = BA / D['plan'] / 'layout.json'
        L = json.loads(plan.read_text()); H = BL.Building(L); order = [lv['id'] for lv in L['levels']]
        names = set()
        if D['set']:
            sj = BA / 'KesarSet_v2/Out' / D['set'] / (D['set'] + '.json')
            J = json.loads(sj.read_text()); names |= {s['name'] for s in J.get('slots', [])} | {s['name'] for s in J.get('stores', [])} | {m['name'] for m in J.get('movers', [])}
            shop_rect = (J.get('shop') or {}).get('rect')
        else:
            shop_rect = None
        tag = {lid: {'site': 'ST', 'roof': 'RF'}.get(lid, lid.upper()) for lid in order}
        rooms = {lid: lv['rooms'] for lid, lv in ((lv['id'], lv) for lv in L['levels'])}

        def room_at(lid, x, y):
            hits = [r for r in rooms[lid] if r['rect'][0] - 1e-3 <= x <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= y <= r['rect'][3] + 1e-3]
            hits.sort(key=lambda r: (r['rect'][2] - r['rect'][0]) * (r['rect'][3] - r['rect'][1]))
            return hits[0] if hits else None

        def unit_of(lid, rid, x, y):
            if D['units'] == 'prefix':
                m = re.match(r'^(h\d+|u\d+)_', rid); return m.group(1) if m else 'shared'
            if D['units'] == 'shop':
                if lid == 'gf' and rid in ('shop', 'store', 'wc_shop', 'otla'): return 'shop'
                return 'home' if lid != 'site' else 'shared'
            return 'home' if lid != 'site' else 'shared'

        anchors, dwell = [], {}
        for lv in L['levels']:
            lid = lv['id']; z = H.z[lid]
            def plan_box(f):                                            # building_layout.Building.furniture, for one record (tolerant of types it lacks)
                sx, sy, h_, _ = FURN.get(f['type'], FURN.get(f.get('lib', ''), (0.6, 0.6, 0.6, True))); rot = f.get('rot', 0) % 360
                w, d = (sx, sy) if rot in (0, 180) else (sy, sx); x_, y_ = f['at']
                return dict(rect=[x_ - w / 2, y_ - d / 2, x_ + w / 2, y_ + d / 2], h=h_, w=w, d=d, rot=rot)
            planned = {id(f): plan_box(f) for f in lv.get('furniture', []) or []}
            stoves = [f for f in (lv.get('furniture') or []) if f.get('type') == 'gas_stove_2b']
            for i, f in enumerate(lv.get('furniture', []) or [], start=1):
                t = f['type']; lib = f.get('lib') or LIBS.get(t, t)
                k = KIND.get(t) or KIND.get(lib)
                if not k: continue
                kind, seats = k; x, y = f['at']; r = room_at(lid, x, y)
                if r is None: problems.append(f"{D['design']} {lid} {t} {i}: in no room"); continue
                if r['kind'] == 'wet': continue                                     # bathrooms get no anchors
                if kind == 'cook' and t in ('counter_w', 'counter_n') and stoves:
                    # the platform under the stove is the cooking place (the other run is a worktop)
                    p = planned[id(f)]['rect']
                    if not any(p[0] - .05 <= s['at'][0] <= p[2] + .05 and p[1] - .05 <= s['at'][1] <= p[3] + .05 for s in stoves): continue
                part = f"{tag[lid]}_{lib}_{i:02d}"
                named = part in names if names else None
                unit = unit_of(lid, r['id'], x, y); sx, sy, hgt, _ = FURN.get(t, FURN.get(lib, (0.6, 0.6, 0.6, True)))
                pr = planned[id(f)]
                stove = None
                if kind == 'cook' and stoves:
                    s = next(s for s in stoves if pr['rect'][0] - .05 <= s['at'][0] <= pr['rect'][2] + .05 and pr['rect'][1] - .05 <= s['at'][1] <= pr['rect'][3] + .05)
                    stove = unity(s['at'][0], s['at'][1], z)
                a = dict(id=f"{unit}/{part}", part=part, kind=kind, seats=seats, unit=unit, room=r['id'], roomKind=r['kind'], level=lid, levelY=round(z, 4),
                         seed=unity(x, y, z), planMin=unity(pr['rect'][2], pr['rect'][3], z), planMax=unity(pr['rect'][0], pr['rect'][1], z + pr['h']),
                         rotHint=int(pr['rot']), sizeHint=[round(pr['w'], 3), round(pr['h'], 3), round(pr['d'], 3)], mount=round(f.get('z', 0.0), 3), lookAt='', near=stove or [],
                         partNamed='separate' if named else ('merged' if named is False else 'unknown'))
                if D['units'] == 'shop' and kind in ('keeper_seat', 'keeper_stand') and unit != 'shop': continue
                anchors.append(a); dwell.setdefault(unit, set()).add(r['id'])
        # a sofa or armchair watches the screen of its own room (the target is measured as well)
        for a in anchors:
            if a['kind'] == 'sit_sofa':
                tv = [b for b in anchors if b['kind'] == 'tv' and b['level'] == a['level'] and b['room'] == a['room']]
                if tv: a['lookAt'] = tv[0]['id']
        # dwellings, their entry doors and the recipient's waiting place just inside (POPULATION_HOUSEHOLDS.md 5.5; LIFE-008 r3 request)
        units = []
        every = {m.group(1) for rs in rooms.values() for r in rs for m in [re.match(r'^(h\d+|u\d+)_', r['id'])] if m} if D['units'] == 'prefix' else {'home'} | ({'shop'} if D['units'] == 'shop' else set())
        for u in sorted({a['unit'] for a in anchors} | every):
            if u in ('shared',): continue
            entry = None
            for lv in L['levels']:
                for o in lv.get('openings', []) or []:
                    if o.get('kind') not in ('door', 'shutter'): continue
                    ra = next((r for r in rooms[lv['id']] if r['id'] == o['a']), None); rb = next((r for r in rooms[lv['id']] if r['id'] == o['b']), None)
                    if not ra or not rb: continue
                    ua, ub = unit_of(lv['id'], ra['id'], 0, 0), unit_of(lv['id'], rb['id'], 0, 0)
                    outside = lambda r: r['kind'] in ('covered', 'paving', 'street', 'garden', 'court') and r['id'] not in ('chowk',)
                    if D['units'] == 'shop' and u == 'home': ok = outside(ra) and rb['id'] == 'hall'
                    elif D['units'] == 'shop' and u == 'shop': ok = outside(ra) and rb['id'] == 'shop'
                    elif D['units'] == 'prefix': ok = ra['id'] == f'{u}_otla' and ub == u
                    else: ok = outside(ra) and rb['kind'] in ('circulation', 'room') and lv['id'] != 'site'
                    if ok and entry is None: entry = (lv['id'], o, ra, rb)
            if entry is None: problems.append(f"{D['design']} {u}: no entry door found in the plan"); continue
            lid, o, ra, rb = entry; z = H.z[lid]; (ox, oy) = o['at']; cx, cy = BL.centre(rb['rect'])
            if o['dir'] == 'x': nx, ny = 0.0, (1.0 if cy > oy else -1.0)
            else: nx, ny = (1.0 if cx > ox else -1.0), 0.0
            depth = (rb['rect'][3] - rb['rect'][1]) if o['dir'] == 'x' else (rb['rect'][2] - rb['rect'][0]); step = max(0.45, min(0.8, depth / 2))
            wx, wy = ox + nx * step, oy + ny * step
            name = ('Shutter_' if o['kind'] == 'shutter' else 'Door_') + f"{o['a']}-{o['b']}"
            rec = dict(unit=u, label=rb['id'], entryLevel=lid, entry=name, doorAt=unity(ox, oy, z), rooms=sorted(dwell.get(u, set())))
            units.append(rec)
            if u != 'shop':
                anchors.append(dict(id=f"{u}/recipient", part=name, kind='recipient_wait', seats=1, unit=u, room=rb['id'], roomKind=rb['kind'], level=lid, levelY=round(z, 4),
                                    seed=unity(wx, wy, z), planMin=[], planMax=[], rotHint=0, sizeHint=[], mount=0.0, lookAt='', near=unity(ox, oy, z), partNamed='door'))
        out_designs.append(dict(design=D['design'], asset=D['asset'], plan=str(plan.relative_to(BA.parent)), planSha=sha(plan), note=D.get('note', ''),
                                dwellings=units, anchors=anchors))

    # sample placements: which design, and each delivery's LIFE-008 hand-over point in that design's local frame
    places = []
    for sid in SAMPLE:
        s = slots[sid]; d = next((x for x in out_designs if x['design'] == s['design']), None)
        if d is None: problems.append(f'{sid}: design {s["design"]} is not in the sample'); continue
        uses = []
        def point_uses(where, p, job):
            lx, ly, lz = p['design_local']; uses.append(dict(job=job, use=where, point=unity(lx, ly, lz)))
        if jobs['start']['slot'] == sid: point_uses('start', jobs['start']['point'], '')
        if jobs['ending']['go_to'] == sid: point_uses('ending', jobs['ending']['point'], '')
        for j in jobs['jobs']:
            if j['pickup']['slot'] == sid: point_uses('pickup', j['pickup']['point'], j['id'])
            if j['dropoff']['slot'] == sid: point_uses('dropoff', j['dropoff']['point'], j['id'])
        places.append(dict(placement=sid, key=s['key'], design=s['design'], name=s['key'], points=uses))

    doc = {
        '_about': 'Lane H anchor SEEDS (2026-12-24, generated by Docs/direction/h/anchor_seeds.py from the approved plans; never edit by hand). '
                  'Per design (WORLD-002): every copy of a type shares them; a copy changes only through overrides by its placement id (WORLD-003). '
                  'Coordinates are design-local Unity metres (X = -plan x, Y = height, Z = -plan y; the street is toward +Z), the frame of KesarBuilding. '
                  'A seed is the PLANNED place of its furniture, not a pose: FPSKitKesarAnchors.Extract measures each one on the game geometry and writes '
                  'KesarAnchors_Measured.json; only measured anchors that passed are ever used (KesarAnchors.Usable).',
        'version': 1,
        'frame': 'design-local Unity: X = -plan x, Y = plan z, Z = -plan y; yaw 0 = +Z (toward the street), 90 = +X',
        'agent': dict(radius=0.3, height=1.8, climb=0.3, note='resident agent of the plans (navigation.resident: 0.3 m); the measured walk uses it'),
        'kinds': KINDS,
        'designs': out_designs,
        'placements': places,
        'overrides': [],
        'problems': problems,
    }
    text = json.dumps(doc, indent=1, ensure_ascii=False) + '\n'
    if args.check:
        same = OUT.is_file() and OUT.read_text() == text
        print('anchor_seeds: ' + ('unchanged' if same else 'WOULD CHANGE')); sys.exit(0 if same else 1)
    OUT.write_text(text)
    n = sum(len(d['anchors']) for d in out_designs)
    print(f'anchor_seeds: {len(out_designs)} designs, {n} anchor seeds, {len(places)} placements, {len(problems)} notes -> {OUT.relative_to(REPO)}')
    for p in problems: print('  note:', p)


if __name__ == '__main__':
    main()
