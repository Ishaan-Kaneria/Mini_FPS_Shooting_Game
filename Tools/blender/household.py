"""Household kits (Kesar Building Set, 2026-12-09): one building's approved plan, furnished for one family.

A home = kit (what is there: occupation, income) + palette (taste) + wear (upkeep, age) + tier (the 2300 layer:
minimal / moderate / advanced / highly futuristic, his decision of 2026-12-08). All of it is data on the layout, so one
plan gives many homes and the plan's checks stay the approved ones:

  * furniture stays where the approved plan put it (same type, place and turn); the kit only picks the library piece
    and its finish (wood, fabric, sheet, wear), always inside the plan's blocking box;
  * props sit on furniture tops (a pressure cooker on the counter, a trunk on the almirah, a charge dock on the shoe
    rack), never on the floor, so routes and clearances do not change;
  * room finishes paint chosen rooms (skirting, dado, wall) through building_model.py's room linings.

    python3 -I Tools/blender/household.py <home.json> [...]     writes BuildingApproval/KesarBuildingSet_v1/HOMES/<id>/PLANS

Kit fields: id, label, base (a building or fitted-shop folder), household{members, occupation, income, taste, wear,
tier}, types{type: {lib?, params}}, props[{level, on, n, lib, dx, dy, dz, turn, lib_params}], finishes[{level, room,
wall, dado, dado_h, skirting}].
"""
import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))
import building_layout as BL  # noqa: E402

# the bungalow's family defaults (kesar_bungalow.py LIB_MAP, same ids): a kit overrides the params per home
DEFAULT = {
    'sofa3': ('sofa_3seat', dict(wood='sheesham_honey', fabric='cotton_mustard', wear=0.2)),
    'armchair': ('armchair_set', dict(wood='sheesham_honey', fabric='cotton_mustard', wear=0.2)),
    'bed_double': ('bed_double', dict(wood='sheesham_teak', sheet='jaipuri_red', fabric='cotton_maroon', wear=0.15)),
    'dining_table': ('dining_table_6', dict(wood='sheesham_honey', wear=0.1)),
    'chair': ('dining_chair', dict(wood='sheesham_honey', fabric='cotton_beige', wear=0.1)),
    'coffee_table': ('coffee_table', dict(wood='sheesham_honey', wear=0.15)),
    'wall_screen': ('tv_wall', {}),
    'rug': ('rug_dhurrie', dict(colour='red_dhurrie')),
    'nightstand': ('nightstand', dict(wood='sheesham_teak', wear=0.2)),
    'dresser': ('dresser_mirror', dict(wood='sheesham_teak', wear=0.2)),
    'desk': ('study_desk', dict(wood='mango_natural', wear=0.2)),
    'bookshelf': ('bookshelf_open', dict(wood='mango_natural', wear=0.2)),
    'floor_cushion': ('floor_cushion', dict(fabric='cotton_maroon')),
    'pooja_shelf': ('pooja_mandir_wall', dict(wood='sheesham_honey')),
    'outdoor_table': ('table_garden_round', dict(colour='plastic_white')),
    'swing': ('jhula', dict(wood='sheesham_teak', fabric='cotton_maroon')),
    'planter': ('planter_pot', dict(kind='terracotta')),
    'charpai': ('charpai', dict(wood='mango_natural')),
    'shoe_cabinet': ('shoe_cabinet', dict(wood='painted_white')),
    'basin': ('basin_mirror_a', {}),
    'shower': ('shower_set_a', {}),
    'shelves': ('store_rack_steel', {}),
    'washing_machine': ('washing_machine_front', {}),
    'wash_sink': ('wash_sink_chokdi', {}),
    'counter_w': ('kitchen_platform_a', dict(sink=False)),
    'counter_n': ('kitchen_platform_a', dict(sink=True)),
    'fridge': ('fridge_single', {}),
    'wardrobe': ('almirah_steel', {}),
    'wc': ('wc_western', {}),
}
# extra pieces for the building set's later plans (C, E, F, G; 2026-12-09): only for a kit that sets "map_extra", so
# the approved homes dress exactly as before
EXTRA = {
    'almirah_steel': ('almirah_steel', dict(finish='almirah_grey')), 'trunk_box': ('steel_trunk', dict(width=0.9, depth=0.5)),
    'matka_stand': ('matka_stand', {}), 'stool': ('stool_plastic', {}), 'stove_platform': ('kitchen_platform_a', dict(sink=False, shelves=1)),
    'kirana_rack': ('kirana_rack', {}), 'cloth_rack': ('cloth_rack', {}), 'garment_rail': ('garment_rail', {}),
    'visi_cooler': ('visi_cooler', {}), 'sack_open': ('sack_open', {}), 'shop_counter': ('shop_counter_a', {}),
}
SIZED = {   # pieces sized to the plan's blocking box: param names for (x, y)
    'kitchen_platform_a': ('width', None), 'sofa_3seat': ('width', 'depth'), 'bed_double': ('width', 'length'),
    'dining_table_6': ('width', 'depth'), 'rug_dhurrie': ('width', 'depth'), 'jhula': ('width', 'depth'), 'charpai': ('width', 'length'),
}
TOP = {   # the real top of each piece (m above its base): where a prop sits
    'kitchen_platform_a': 0.9, 'shoe_cabinet': 0.9, 'nightstand': 0.5, 'dining_table_6': 0.75, 'study_desk': 0.75,
    'dresser_mirror': 0.8, 'coffee_table': 0.4, 'almirah_steel': 1.8, 'fridge_single': 1.5, 'store_rack_steel': 2.0,
    'bookshelf_open': 1.8, 'tv_unit': 0.45, 'pooja_mandir_wall': 0.03, 'charpai': 0.45, 'bed_double': 0.55,
    'table_garden_round': 0.72, 'washing_machine_front': 0.85,
}
TIERS = ('minimal', 'moderate', 'advanced', 'highly_futuristic')


def rot_local(f, dx, dy):
    a = math.radians(f.get('rot', 0))
    return [round(f['at'][0] + dx * math.cos(a) - dy * math.sin(a), 4), round(f['at'][1] + dx * math.sin(a) + dy * math.cos(a), 4)]


def apply(L, kit):
    L = json.loads(json.dumps(L))
    hh = kit['household']
    assert hh['tier'] in TIERS, hh['tier']
    swapped = 0
    DEF = dict(DEFAULT, **EXTRA) if kit.get('map_extra') else DEFAULT
    for lv in L['levels']:
        for f in lv.get('furniture', []):
            if 'slot' in f or f['type'] not in DEF:              # the shop fit-out keeps its own pieces
                continue
            lib, prm = DEF[f['type']]
            o = kit.get('types', {}).get(f['type'], {})
            lib = o.get('lib', f.get('lib') or lib)
            p = dict(prm if lib == DEF[f['type']][0] else {})
            p.update(f.get('lib_params', {})); p.update(o.get('params', {}))
            if 'wear' in p and 'wear' not in o.get('params', {}):
                p['wear'] = round(max(p['wear'], hh.get('wear', 0.0)), 2)
            sx, sy, _, _ = BL.FURNITURE[f['type']]
            kx, ky = SIZED.get(lib, (None, None))
            if kx and kx not in p:
                p[kx] = sx
            if ky and ky not in p:
                p[ky] = sy
            f['lib'], f['lib_params'] = lib, p
            swapped += 1
    placed = []
    for pr in kit.get('props', []):
        lv = next(l for l in L['levels'] if l['id'] == pr['level'])
        on = [f for f in lv.get('furniture', []) if f['type'] == pr['on'] and 'slot' not in f]
        if pr.get('n', 0) >= len(on):
            raise SystemExit(f"{kit['id']}: no {pr['on']} #{pr.get('n', 0)} on {pr['level']}")
        f = on[pr.get('n', 0)]
        sx, sy, _, _ = BL.FURNITURE[f['type']]
        if abs(pr.get('dx', 0.0)) > sx / 2 or abs(pr.get('dy', 0.0)) > sy / 2:
            raise SystemExit(f"{kit['id']}: {pr['lib']} at ({pr.get('dx')}, {pr.get('dy')}) is off the {pr['on']} ({sx} x {sy})")
        top = TOP.get(f.get('lib'), BL.FURNITURE[f['type']][2])
        p = dict(lib=pr['lib'], at=rot_local(f, pr.get('dx', 0.0), pr.get('dy', 0.0)), rot=(f.get('rot', 0) + pr.get('turn', 0)) % 360,
                 z=round(f.get('z', 0.0) + top + pr.get('dz', 0.0), 3), on=f"{f['type']}", home=kit['id'])
        if pr.get('lib_params'):
            p['lib_params'] = pr['lib_params']
        lv.setdefault('props', []).append(p); placed.append(p)
    L['name'] = f"{L['name'].split(' (')[0]} (home: {kit['label']})" if not L.get('fitout') else f"{L['name'][:-1]}; home: {kit['label']})"
    L['home'] = dict(id=kit['id'], building=kit.get('building') or Path(kit['base']).name.split('_')[0] + '_' + Path(kit['base']).name.split('_')[1], label=kit['label'], household=hh, finishes=[dict(f, conduit=False) for f in kit.get('finishes', [])],
                     furniture_dressed=swapped, props=len(placed))
    return L


def main(paths):
    for kp in paths:
        kit = json.loads(Path(kp).read_text())
        base = ROOT / kit['base']
        L = json.loads((base / 'PLANS' / 'layout.json').read_text())
        out = ROOT / 'BuildingApproval' / 'KesarBuildingSet_v1' / 'HOMES' / kit['id']
        (out / 'PLANS').mkdir(parents=True, exist_ok=True); (out / 'REPORTS').mkdir(exist_ok=True)
        H = apply(L, kit)
        (out / 'PLANS' / 'layout.json').write_text(json.dumps(H, indent=1))
        (out / 'PLANS' / 'routes.json').write_text((base / 'PLANS' / 'routes.json').read_text())
        print('home', out.relative_to(ROOT), 'dressed', H['home']['furniture_dressed'], 'props', H['home']['props'])


if __name__ == '__main__':
    main(sys.argv[1:])
