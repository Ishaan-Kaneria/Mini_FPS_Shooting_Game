"""The Kesar inspection walkthrough's set (2026-12-09): every finished entry of the finishing-pass board on one street,
and the Blender exports for it. System Python; runs Blender one building at a time under the shared lock, waiting for
the CPU to cool between runs.

    python3 -I Tools/blender/inspection_set.py [--manifest-only] [--only id,id]

Writes Assets/FPSKit_Generated/Inspection/Source/manifest.json (read by FPSKitInspection) and, per building,
Source/<id>/<id>.fbx + <id>.json (export_inspection.py); the playable kirana and its closed neighbour come from
export_kirana_proto.py on the finishing-pass copies (Source/KiranaProto), so the approved v3 shop rules run unchanged.

The street runs west-east along plan x. North side: the D Shop-House bazaar row, fronts on y = 0 (14 plots at the
kirana prototype's 6.24 m pitch, party walls touching). South side: the bigger buildings turned to face it, their
front kerb on y = -14. Every entry keeps the board's id as its name and gets a door number as its address.
"""
import json, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FP = ROOT / 'BuildingApproval' / 'KesarFinishPass_v1'
OUT = ROOT / 'Assets' / 'FPSKit_Generated' / 'Inspection' / 'Source'
COVER = {c['id']: c for c in json.loads((FP / 'coverage.json').read_text())}
PITCH, KERB_S = 6.24, -14.0

# Board id -> (building key, title for the sign, entry door x in plan, how it can be used)
SHOP_DOOR, HOME_DOOR = -1.2, 1.8          # D Shop-House: the shop front's shutter, the home's door from the otla
V3 = 'playable: Kirana v3 (pick up, basket and put-back, fridge, self-checkout, saved profile)'
VIS = 'visual walkthrough: doors open and close; no shop interactions yet'
NORTH = [  # west to east, x = i * PITCH
    ('D_ShopHouse_kirana_a', 'kirana_proto', 'Patel Kirana (shop)', SHOP_DOOR, V3),
    ('D_ShopHouse_closed_a', 'kirana_proto', 'Closed shop (shutter down)', SHOP_DOOR, 'visual: shutter down, as approved; the soap behind it is the v3 closed-shop test'),
    ('D_ShopHouse_chai_a', 'D_ShopHouse_chai_a', 'Chai stall A', SHOP_DOOR, VIS),
    ('D_ShopHouse_chai_b', 'D_ShopHouse_chai_b', 'Chai stall B', SHOP_DOOR, VIS),
    ('D_ShopHouse_cloth_a', 'D_ShopHouse_cloth_a', 'Cloth shop', SHOP_DOOR, VIS),
    ('D_home_ambika_cloth', 'D_home_ambika_cloth', 'Ambika cloth shop and home', HOME_DOOR, VIS),
    ('D_ShopHouse_electronics_a', 'D_ShopHouse_electronics_a', 'Electronics shop', SHOP_DOOR, VIS),
    ('D_home_vani_electronics', 'D_home_vani_electronics', 'Vani electronics shop and home', HOME_DOOR, VIS),
    ('D_ShopHouse_hardware_a', 'D_ShopHouse_hardware_a', 'Hardware shop', SHOP_DOOR, VIS),
    ('D_ShopHouse_kirana_b', 'D_ShopHouse_kirana_b', 'Kirana B', SHOP_DOOR, VIS),
    ('D_ShopHouse_pharmacy_a', 'D_ShopHouse_pharmacy_a', 'Pharmacy', SHOP_DOOR, VIS),
    ('D_ShopHouse_stationery_a', 'D_ShopHouse_stationery_a', 'Stationery shop', SHOP_DOOR, VIS),
    ('D_ShopHouse_sweets_a', 'D_ShopHouse_sweets_a', 'Sweet mart', SHOP_DOOR, VIS),
    ('D_ShopHouse_tailor_a', 'D_ShopHouse_tailor_a', 'Tailor', SHOP_DOOR, VIS),
]
SOUTH = [  # west to east; (id, key, title, door x, use, plot width)
    ('G_home_chawl_three', 'G_home_chawl_three', 'G Mill Chawl (W1, E3, W5 furnished)', 0.0, VIS, 26.0),
    ('F_home_pol_house2', 'F_home_pol_house2', 'F Pol Khadki (house 2 furnished)', 0.0, VIS, 16.0),
    ('E_home_arcade_flats', 'E_home_arcade_flats', 'E Arcade Block (flats upstairs)', 0.0, VIS, 20.0),
    ('C_home_rowhouse_pair', 'C_home_rowhouse_pair', 'C Row Houses (units 1 and 2 furnished)', -11.0, VIS, 24.0),
    ('B_home_teacher', 'B_home_teacher', 'B Two-Bed House: the teacher', -2.0, VIS, 12.0),
    ('B_home_it_couple', 'B_home_it_couple', 'B Two-Bed House: the IT couple', -2.0, VIS, 12.0),
    ('KesarBungalow_finish', 'KesarBungalow_finish', 'Kesar Bungalow (finished copy)', -1.75, VIS, 15.0),
    # his approval 2026-12-10 (checkpoint 2, temporary walkthrough): the bungalow session's model, its own civic items
    ('KesarCrimeDataStation', 'KesarCrimeDataStation', 'Crime-Data Station (police)', 0.0, VIS, 28.0),
]
STATION = ROOT / 'BuildingApproval' / 'KesarCrimeDataStation_v1'
EXTRA = [('D_home_patel_kirana', 'kirana_proto', 'Patel family home (above the kirana)', HOME_DOOR, V3 + '; the TV and tiffin household items')]
GAP = 5.0
# 2026-12-11 (his approval): the kirana and the closed shop live in the walkthrough only inside the approved kirana
# prototype; these standalone exports make them shared building types too (Source/types_extra.json, read only by
# FPSKitBuildingTypes). They are never placed on the walkthrough street, and the prototype is unchanged.
TYPE_ONLY = [('D_home_patel_kirana', 'Patel Kirana (shop and home)'), ('D_ShopHouse_closed_a', 'Closed shop (to let)')]


def sources():
    s = {e[1]: None for e in NORTH + SOUTH}
    s.update({k: None for k, _ in TYPE_ONLY})
    for k in s:
        if k == 'kirana_proto':
            continue
        if k == 'KesarCrimeDataStation':
            s[k] = (STATION / 'MODEL' / 'v1.blend', STATION)
            continue
        if k == 'KesarBungalow_finish':
            s[k] = (FP / 'BUNGALOW' / 'MODEL' / 'KesarBungalow_finish.blend', ROOT / 'BuildingApproval' / 'KesarBungalow_v7_baseline')
        else:
            d = FP / ('SHOPS' if k.startswith('D_ShopHouse') else 'HOMES') / k
            s[k] = (next((d / 'MODEL').glob('*.blend')), d)
    return s


def manifest():
    ents, buildings = [], {}
    for i, (eid, key, title, door, use) in enumerate(NORTH):
        x = i * PITCH
        if key != 'kirana_proto':
            buildings[key] = dict(x=x, y=0.0, rot=0)
        ents.append(dict(id=eid, building=key, title=title, address=f'{i + 1} Bazaar Row (north)', door_x=door + (x if key == 'kirana_proto' else 0.0),
                         use=use, side='north'))
    ents.insert(1, dict(id=EXTRA[0][0], building='kirana_proto', title=EXTRA[0][2], address='1 Bazaar Row (north), upstairs',
                        door_x=EXTRA[0][3], use=EXTRA[0][4], side='north'))
    ents[2]['door_x'] = SHOP_DOOR + PITCH          # the closed neighbour sits one plot east inside the kirana prototype
    x = -35.0
    for j, (eid, key, title, door, use, w) in enumerate(SOUTH):
        x += w / 2
        front = -2.0 if key.startswith('E_') else 0.0
        buildings[key] = dict(x=x, y=KERB_S + front, rot=180)
        ents.append(dict(id=eid, building=key, title=title, address=f'{2 * j + 2} Mill Road (south)', door_x=door, use=use, side='south'))
        x += w / 2 + GAP
    for e in ents:
        c = COVER.get(e['id'])
        e['finishes'] = [f for f in (c or {}).get('finishes', []) if f[2] or f[3]] if c else []
        if c and c.get('group') == 'shop':
            e['finishes'] = [['gf', 'shop', c.get('floor'), None]]
        if e['id'] == 'KesarBungalow_finish':
            e['finishes'] = [['gf', 'bed1', None, 'loom_wall'], ['gf', 'bed2', None, 'neem_silhouette'], ['ff', 'bed3', None, 'indigo_ikat'],
                             ['gf', 'dining', 'ivory_terrazzo', 'monsoon_lotus']]
        e['rooms_of'] = 'D_home_patel_kirana' if e['id'] == 'D_ShopHouse_kirana_a' else e['id']
        if e['building'] == 'kirana_proto':
            cx = PITCH if e['id'] == 'D_ShopHouse_closed_a' else 0.0
            e['plot_x'] = [cx - 3.0, cx + 3.0]
        else:
            j = OUT / e['building'] / f"{e['building']}.json"
            pl = json.loads(j.read_text())['plot'] if j.is_file() else [-3.0, 0.0, 3.0, 0.0]
            e['plot_x'] = [pl[0], pl[2]]
        e['note'] = (c or {}).get('note', 'bungalow: Loom, Neem Silhouette and Indigo Ikat bedroom walls; lotus and terrazzo kept')
        if e['id'] == 'KesarCrimeDataStation':
            e['note'] = 'checkpoint 2, approved for the walkthrough 2026-12-10; finish pass to come (sign, terminals, listening wall)'
        e['board'] = 'yes' if (c or e['id'] in ('KesarBungalow_finish', 'KesarCrimeDataStation')) else 'NO'
    buildings['kirana_proto'] = dict(x=0.0, y=0.0, rot=0, rooms=kirana_rooms())
    # one JsonUtility-friendly file for Unity: buildings as a list, each with its exported rooms, hinges and routes
    blist = []
    for key, b in buildings.items():
        b = dict(b, key=key, fbx=f'{key}/{key}.fbx' if key != 'kirana_proto' else 'KiranaProto/KiranaProto.fbx',
                 title=next(e['title'] for e in ents if e['building'] == key))
        blist.append(fill(key, b))
    for e in ents:
        e['finishes'] = [dict(level=f[0], room=f[1], floor=f[2] or '', wall=f[3] or '') for f in e['finishes']]
    return dict(entries=ents, buildings=blist, kerb_south=KERB_S, pitch=PITCH,
                coverage_ids=sorted(list(COVER) + ['KesarBungalow_finish', 'KesarCrimeDataStation']))


def fill(key, b):
    """One manifest building: its exported rooms, hinges, picks, shop, garments and routes."""
    j = OUT / key / f'{key}.json'
    if key != 'kirana_proto' and j.is_file():
        d = json.loads(j.read_text())
        b['rooms'] = [dict(r, building=b['title'], board_id=key) for r in d['rooms']]
        b['hinges'] = [dict(name=h['name'], shut=h['shut'], open_deg=h['open_deg'], kind=h.get('kind', 'hinge'), locked=h.get('locked', False))
                       for h in d['hinges']]
        b['picks'] = [dict(p, access=p['access'], facing=p.get('facing', [0, 0])) for p in d.get('picks', [])]
        if d.get('shop'):
            b['shop'] = d['shop']
        b['garments'] = d.get('garments', [])
        b['interior'] = d.get('interior', [])
        b['routes'] = [dict(label=r['label'], pts=[v for p in r['points'] for v in p]) for r in d.get('routes', [])]
        b['front'] = d['front']
        b['mats'] = d.get('mats', [])
    b.setdefault('rooms', []); b.setdefault('hinges', []); b.setdefault('picks', []); b.setdefault('garments', []); b.setdefault('interior', []); b.setdefault('routes', []); b.setdefault('front', -2.0); b.setdefault('mats', [])
    return b


def types_extra():
    return dict(buildings=[fill(k, dict(x=0.0, y=0.0, rot=0, key=k, fbx=f'{k}/{k}.fbx', title=t)) for k, t in TYPE_ONLY])


LEVEL_NAME = {'site': 'Site', 'gf': 'Ground floor', 'ff': 'First floor', 'sf': 'Second floor', 'roof': 'Roof'}


def kirana_rooms():
    """The kirana prototype holds two plots (the Patel kirana and home, the closed shop one plot east): their rooms for the
    walkthrough's where-am-I line, from the finishing-pass plans, in the prototype's plan coordinates."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import building_layout as BL
    out = []
    for folder, dx, bname, bid in ((FP / 'HOMES/D_home_patel_kirana', 0.0, 'Patel Kirana and home', 'D_home_patel_kirana'),
                                   (FP / 'SHOPS/D_ShopHouse_closed_a', PITCH, 'Closed shop', 'D_ShopHouse_closed_a')):
        L = json.loads((folder / 'PLANS/layout.json').read_text())
        H = BL.Building(L)
        for lv in L['levels']:
            lid = lv['id']
            z0, z1 = H.z.get(lid, 0.0), H.top.get(lid, H.z.get(lid, 0.0) + 3.0)
            for r in lv['rooms']:
                x0, y0, x1, y1 = r['rect']
                out.append(dict(building=bname, board_id=bid, level=lid, level_name=LEVEL_NAME.get(lid, lid), id=r['id'],
                                label=r.get('label', r['id']), kind=r['kind'], rect=[x0 + dx, y0, x1 + dx, y1], z0=round(z0, 3), z1=round(z1, 3)))
    return out


def hot():
    try:
        t = subprocess.run(['sensors'], capture_output=True, text=True).stdout
        return int(float(next(l for l in t.splitlines() if 'Package id 0' in l).split('+')[1].split('°')[0]))
    except Exception:  # noqa: BLE001
        return 0


def blender(args, log):
    while hot() > 82:
        time.sleep(20)
    cmd = ['flock', '/run/user/1000/fpskit-blender.lock', 'bash', 'Tools/blender-batch.sh', '--background', '--factory-startup',
           '--threads', '2', '--python'] + args
    with open(log, 'w') as f:
        return subprocess.run(cmd, cwd=ROOT, stdout=f, stderr=subprocess.STDOUT).returncode


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    m = manifest()
    have = {e['id'] for e in m['entries']}
    if have != set(m['coverage_ids']):
        raise SystemExit(f'coverage mismatch: missing {set(m["coverage_ids"]) - have}, extra {have - set(m["coverage_ids"])}')
    (OUT / 'manifest.json').write_text(json.dumps(m, indent=1))
    (OUT / 'types_extra.json').write_text(json.dumps(types_extra(), indent=1))
    print(len(m['entries']), 'entries,', len(m['buildings']), 'buildings')
    if '--manifest-only' in sys.argv:
        return
    only = set(sys.argv[sys.argv.index('--only') + 1].split(',')) if '--only' in sys.argv else None
    logs = ROOT / 'Build' / 'logs'
    if not only or 'kirana_proto' in only:
        rc = blender(['Tools/blender/export_kirana_proto.py', '--', str(OUT / 'KiranaProto'),
                      '--home', str(FP / 'HOMES/D_home_patel_kirana/MODEL/home_patel_kirana.blend'),
                      '--closed', str(FP / 'SHOPS/D_ShopHouse_closed_a/MODEL/ShopHouse_closed_a.blend'), '--clip'], logs / 'ins_kirana_proto.log')
        print('kirana_proto exit', rc, flush=True)
    for key, src in sources().items():
        if key == 'kirana_proto' or (only and key not in only):
            continue
        blend, plan = src
        rc = blender(['Tools/blender/export_inspection.py', '--', str(OUT / key), key, str(blend), str(plan)], logs / f'ins_{key}.log')
        print(key, 'exit', rc, flush=True)


if __name__ == '__main__':
    main()
