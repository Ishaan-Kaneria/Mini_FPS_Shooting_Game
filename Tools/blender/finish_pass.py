"""Kesar finishing pass (2026-12-09): the supplied wallpapers and floors on every current home and shop, as working copies.

    python3 -I Tools/blender/finish_pass.py            writes BuildingApproval/KesarFinishPass_v1/{SHOPS,HOMES,KITS}

Sources are read, never written: the approved shop fit-outs (KesarBuildingSet_v1/FITOUTS/D_ShopHouse_*), the approved
home kits (InteriorLibrary_v1/HOMES/*.json) and the approved C/E/F/G plans. Each copy keeps its furniture, slots, item
ids, stock, doors, colliders and routes exactly; only the room finishes change (`fitout.finish`, `home.finishes`), plus
four new home kits that dress the furnished units of C, E, F and G from the shared library.

Finish fields (read by building_model.py room linings): floor_tex, wall_tex (on ALL the room's walls: his rule
2026-12-09, a room's walls alike; the older tex_walls side list is ignored), thresholds (filled in here: the floor carried through each doorway to the
wall's centre line, so a material change sits at the door, never inside a room).
"""
import json, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import building_layout as BL  # noqa: E402
import household as HH  # noqa: E402
import finish_textures as FT  # noqa: E402

ROOT = HERE.parents[1]
SET = ROOT / 'BuildingApproval' / 'KesarBuildingSet_v1'
LIBH = ROOT / 'BuildingApproval' / 'InteriorLibrary_v1' / 'HOMES'
OUT = ROOT / 'BuildingApproval' / 'KesarFinishPass_v1'

# ---------------------------------------------------------------------------------------------- shops: floors only;
# the walls behind merchandise stay the approved calm paint so labels, prices and the checkout signs read clearly
SHOP_FLOOR = {
    'kirana_a': ('kota_tex', 'classic grain-merchant kota, worn smooth'),
    'kirana_b': ('celadon_cement', 'the newer owner: cement tiles, easy to mop'),
    'chai_a': ('oxide_tex', 'red oxide, hides tea stains'),
    'chai_b': ('graphite_mosaic', 'dark mosaic under the pink walls'),
    'cloth_a': ('honey_parquet', 'warm wood where bolts are unrolled'),
    'electronics_a': ('graphite_mosaic', 'dark, technical; the white boxes stand out'),
    'hardware_a': ('kota_tex', 'rugged stone for steel and pipe'),
    'pharmacy_a': ('celadon_cement', 'pale, clean, clinical'),
    'stationery_a': ('oxide_tex', 'school-shop red oxide'),
    'sweets_a': ('travertine', 'white stone, the mithai shop look'),
    'tailor_a': ('honey_parquet', 'wood under the cutting table'),
    'closed_a': ('kota_tex', 'unchanged kota behind the shutter'),
}


def F(level, room, wall, floor=None, wall_tex=None, sides=None, dado=None, dado_h=0.1, skirting='kota_stone'):
    f = dict(level=level, room=room, wall=wall, dado=dado or wall, dado_h=dado_h, skirting=skirting)
    if floor:
        f['floor_tex'] = floor
    if wall_tex:
        f['wall_tex'] = wall_tex
        if sides:
            f['tex_walls'] = list(sides)
    return f


def dwelling(level, rooms, wall, floor):
    """Connected dry rooms of one home: one floor, one grid, the home's base paint."""
    return [F(level, r, wall, floor) for r in rooms]


def replace(fins, new):
    """Override by (level, room)."""
    d = {(f['level'], f['room']): f for f in fins}
    for f in new:
        d[(f['level'], f['room'])] = dict(d.get((f['level'], f['room']), {}), **f)
    return list(d.values())


# ---------------------------------------------------------------------------------------------- existing five homes
HOME_FIN = {
    'D_home_patel_kirana': ('traditional grain merchants: red oxide through the home, a saffron headboard wall for the children',
        dwelling('ff', ['living', 'land_ff'], 'home_soft_peach', 'oxide_tex') +
        [F('ff', 'kitchen', 'home_warm_white', 'kota_tex', dado='home_tile_cream', dado_h=1.5)] +
        dwelling('sf', ['corr_sf', 'land_sf', 'bed1'], 'home_pistachio', 'oxide_tex') +
        [F('sf', 'bed2', 'home_warm_white', 'oxide_tex', 'saffron_ribbon', ['y1'])]),
    'D_home_ambika_cloth': ('devout cloth sellers: white travertine, a stepwell-lattice wall behind the sofa',
        [F('ff', 'living', 'home_light_cream', 'travertine', 'stepwell_wall', ['x0']), F('ff', 'land_ff', 'home_light_cream', 'travertine'),
         F('ff', 'kitchen', 'home_cream', 'kota_tex', dado='home_tile_cream', dado_h=1.5)] +
        dwelling('sf', ['corr_sf', 'land_sf', 'bed1', 'bed2', 'prayer'], 'home_beige', 'travertine')),
    'D_home_vani_electronics': ('modern electronics family: honey parquet, graphite kitchen, Peacock Arc behind the parents\' bed',
        dwelling('ff', ['living', 'land_ff'], 'home_warm_white', 'honey_parquet') +
        [F('ff', 'kitchen', 'home_warm_white', 'graphite_mosaic', dado='home_tile_cream', dado_h=1.5)] +
        dwelling('sf', ['corr_sf', 'land_sf', 'bed2'], 'home_sage', 'honey_parquet') +
        [F('sf', 'bed1', 'home_petrol_pale', 'honey_parquet', 'peacock_arc', ['y1'])]),
    'B_home_teacher': ('teacher and books: kota with a loom-weave wall behind the sofa, celadon kitchen',
        [F('gf', 'living', 'home_sage', 'kota_tex', 'loom_wall', ['x0']), F('gf', 'lobby', 'home_sage', 'kota_tex'),
         F('gf', 'bed1', 'home_soft_peach', 'kota_tex'),
         F('gf', 'kitchen', 'home_cream', 'celadon_cement', dado='home_tile_cream', dado_h=1.5),
         F('ff', 'lobby_ff', 'home_pistachio', 'kota_tex'), F('ff', 'bed2', 'home_pistachio', 'kota_tex')]),
    'B_home_it_couple': ('IT couple, futuristic tier: travertine, graphite kitchen, Saffron Ribbon at the elder\'s bedhead',
        [F('gf', 'living', 'home_warm_white', 'travertine'), F('gf', 'lobby', 'home_warm_white', 'travertine'),
         F('gf', 'bed1', 'home_warm_white', 'travertine', 'saffron_ribbon', ['y0']),
         F('gf', 'kitchen', 'home_warm_white', 'graphite_mosaic', dado='home_tile_cream', dado_h=1.5),
         F('ff', 'lobby_ff', 'home_light_aqua', 'travertine'), F('ff', 'bed2', 'home_light_aqua', 'travertine')]),
}


# ---------------------------------------------------------------------------------------------- new kits: C, E, F, G
def kit(id, label, base, hh, finishes, types=None, building=None):
    k = dict(id=id, label=label, base=base, household=hh, types=types or {}, props=[], finishes=finishes, map_extra=True)
    if building:
        k['building'] = building
    return k


def unit_rooms(u, lv, names):
    return [f'{u}_{n}' for n in names]


NEW_KITS = [
    kit('C_home_rowhouse_pair', 'Row houses: the Desai family (unit 1) and the Shahs (unit 2)',
        'BuildingApproval/KesarBuildingSet_v1/C_RowHouses',
        dict(members='unit 1: parents, grandmother, a boy; unit 2: a young couple and a baby', occupation='solar-yard technicians',
             income='middle', taste='unit 1 traditional, unit 2 young and bright', wear=0.3, tier='moderate'),
        [F('gf', 'u1_living', 'home_soft_peach', 'kota_tex', 'stepwell_wall', ['x0']), F('gf', 'u1_hall', 'home_soft_peach', 'kota_tex'),
         F('gf', 'u1_pass', 'home_soft_peach', 'kota_tex'),
         F('gf', 'u1_kitchen', 'home_cream', 'celadon_cement', dado='home_tile_cream', dado_h=1.5),
         F('ff', 'u1_bed1', 'home_pistachio', 'kota_tex'), F('ff', 'u1_land', 'home_pistachio', 'kota_tex'),
         F('ff', 'u1_pass_ff', 'home_pistachio', 'kota_tex'), F('ff', 'u1_bed2', 'home_pistachio', 'kota_tex'),
         F('gf', 'u2_living', 'home_warm_white', 'honey_parquet'), F('gf', 'u2_hall', 'home_warm_white', 'honey_parquet'),
         F('gf', 'u2_pass', 'home_warm_white', 'honey_parquet'),
         F('gf', 'u2_kitchen', 'home_warm_white', 'graphite_mosaic', dado='home_tile_cream', dado_h=1.5),
         F('ff', 'u2_bed1', 'home_light_aqua', 'honey_parquet'), F('ff', 'u2_land', 'home_warm_white', 'honey_parquet'),
         F('ff', 'u2_pass_ff', 'home_warm_white', 'honey_parquet'),
         F('ff', 'u2_bed2', 'home_warm_white', 'honey_parquet', 'saffron_ribbon', ['y1'])],
        types={'sofa3': {'params': {'fabric': 'cotton_maroon'}}}),
    kit('E_home_arcade_flats', 'Arcade flats: the Mehtas (first floor west) and a newer flat (second floor east)',
        'BuildingApproval/KesarBuildingSet_v1/E_ArcadeBlock',
        dict(members='first floor: an older couple and their son; second floor: two young professionals',
             occupation='kirana owner below; app designers', income='middle / comfortable', taste='settled / new and bold',
             wear=0.25, tier='advanced'),
        [F('gf', 'shopA', 'paint_green', 'kota_tex', dado='paint_green', dado_h=1.0),
         F('gf', 'shopB', 'paint_cream', 'honey_parquet', dado='paint_pink', dado_h=1.0),
         F('ff', 'ff_w_living', 'home_soft_peach', 'oxide_tex'), F('ff', 'ff_w_lob', 'home_soft_peach', 'oxide_tex'),
         F('ff', 'ff_w_bed1', 'home_pistachio', 'oxide_tex'), F('ff', 'ff_w_bed2', 'home_dusty_blue', 'oxide_tex'),
         F('ff', 'ff_w_kitchen', 'home_cream', 'kota_tex', dado='home_tile_cream', dado_h=1.5),
         F('sf', 'sf_e_living', 'home_warm_white', 'travertine', 'peacock_arc', ['x1']),
         F('sf', 'sf_e_lob', 'home_warm_white', 'travertine'), F('sf', 'sf_e_bed1', 'home_warm_white', 'travertine'),
         F('sf', 'sf_e_bed2', 'home_light_aqua', 'travertine'),
         F('sf', 'sf_e_kitchen', 'home_warm_white', 'graphite_mosaic', dado='home_tile_cream', dado_h=1.5)]),
    kit('F_home_pol_house2', 'Pol house 2: the Trivedi joint family', 'BuildingApproval/KesarBuildingSet_v1/F_PolKhadki',
        dict(members='grandparents, two brothers, their wives, three children', occupation='brass merchants', income='middle',
             taste='old-city traditional', wear=0.45, tier='minimal'),
        [F('gf', 'h2_delo', 'home_light_cream', 'kota_tex'), F('gf', 'h2_gal', 'home_light_cream', 'kota_tex'),
         F('gf', 'h2_parsal', 'home_light_cream', 'kota_tex', 'stepwell_wall', ['x1']),
         F('gf', 'h2_ordo', 'home_soft_peach', 'oxide_tex'),
         F('gf', 'h2_rasodu', 'home_cream', 'oxide_tex', dado='home_tile_cream', dado_h=1.2),
         F('ff', 'h2_front', 'home_pistachio', 'oxide_tex'), F('ff', 'h2_land', 'home_pistachio', 'oxide_tex'),
         F('ff', 'h2_gal_ff', 'home_pistachio', 'oxide_tex'),
         F('ff', 'h2_meda', 'home_light_cream', 'oxide_tex', 'neem_silhouette', ['x1'])]),
    kit('G_home_chawl_three', 'Chawl homes: W1 (ground), E3 (first), W5 (second)', 'BuildingApproval/KesarBuildingSet_v1/G_MillChawl',
        dict(members='mill families of four to five', occupation='mill and loading-yard workers', income='low', taste='practical, bright',
             wear=0.55, tier='minimal'),
        [F('gf', 'gf_w1_room', 'home_dusty_blue', 'kota_tex'), F('gf', 'gf_w1_kit', 'home_cream', 'kota_tex', dado='home_tile_cream', dado_h=1.2),
         F('ff', 'ff_e3_room', 'home_light_cream', 'celadon_cement', 'indigo_ikat', ['y1']),
         F('ff', 'ff_e3_kit', 'home_cream', 'celadon_cement', dado='home_tile_cream', dado_h=1.2),
         F('sf', 'sf_w5_room', 'home_soft_peach', 'oxide_tex'), F('sf', 'sf_w5_kit', 'home_cream', 'oxide_tex', dado='home_tile_cream', dado_h=1.2)]),
]


# ---------------------------------------------------------------------------------------------- thresholds
def thresholds(L, fins):
    """For each door or open way between two finished rooms (or a finished room and an unfinished one), a strip across
    the wall's thickness, given to one side only (the opening's `a` room when it is finished, else `b`)."""
    have = {(f['level'], f['room']) for f in fins}
    out = {k: [] for k in have}
    for lv in L['levels']:
        for o in lv.get('openings', []):
            if o['kind'] not in ('door', 'open'):
                continue
            ka, kb = (lv['id'], o['a']), (lv['id'], o['b'])
            own = ka if ka in have else kb if kb in have else None
            if own is None:
                continue
            c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
            line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
            h = BL.EXT / 2 + 0.01
            r = [c - o['w'] / 2, line - h, c + o['w'] / 2, line + h]
            out[own].append([round(v, 4) for v in (r if o['dir'] == 'x' else [r[1], r[0], r[3], r[2]])])
    for f in fins:
        f['thresholds'] = out[(f['level'], f['room'])]
    return fins


def check_rooms(L, fins, name):
    rooms = {(lv['id'], r['id']) for lv in L['levels'] for r in lv['rooms']}
    bad = [(f['level'], f['room']) for f in fins if (f['level'], f['room']) not in rooms]
    if bad:
        raise SystemExit(f'{name}: no such room(s) {bad}')
    for f in fins:
        for k in ('floor_tex', 'wall_tex'):
            if f.get(k) and f[k] not in FT.TEX:
                raise SystemExit(f'{name}: unknown texture {f[k]}')


# ---------------------------------------------------------------------------------------------- street palettes
# (Inspection v4 repair, his brief 2026-12-09): Codex's Finishes_v3 colours on the frontages, one coherent palette per
# building so each reads from the street; no two neighbours alike (north row in plot order, then the south row).
# bath: the household's tile (Bath Jade or Bath Pearl) on every wet room's walls to 2.1 m.
PALETTE = {
    'D_ShopHouse_kirana_a': ('jaipur_rose', 'basalt_plinth', 'bath_pearl'), 'D_home_patel_kirana': ('jaipur_rose', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_closed_a': ('pista_facade', 'porch_brick', 'bath_jade'),
    'D_ShopHouse_chai_a': ('marigold_ochre', 'porch_brick', 'bath_jade'),
    'D_ShopHouse_chai_b': ('blue_courtyard', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_cloth_a': ('jaipur_rose', 'porch_brick', 'bath_jade'), 'D_home_ambika_cloth': ('pista_facade', 'basalt_plinth', 'bath_jade'),
    'D_ShopHouse_electronics_a': ('blue_courtyard', 'porch_brick', 'bath_pearl'), 'D_home_vani_electronics': ('marigold_ochre', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_hardware_a': ('pista_facade', 'porch_brick', 'bath_jade'),
    'D_ShopHouse_kirana_b': ('jaipur_rose', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_pharmacy_a': ('blue_courtyard', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_stationery_a': ('marigold_ochre', 'porch_brick', 'bath_jade'),
    'D_ShopHouse_sweets_a': ('pista_facade', 'basalt_plinth', 'bath_pearl'),
    'D_ShopHouse_tailor_a': ('jaipur_rose', 'porch_brick', 'bath_jade'),
    'G_home_chawl_three': ('marigold_ochre', 'basalt_plinth', 'bath_jade'),
    'F_home_pol_house2': ('blue_courtyard', 'porch_brick', 'bath_pearl'),
    'E_home_arcade_flats': ('pista_facade', 'basalt_plinth', 'bath_jade'),
    'C_home_rowhouse_pair': ('jaipur_rose', 'porch_brick', 'bath_pearl'),
    'B_home_teacher': ('pista_facade', 'porch_brick', 'bath_jade'),
    'B_home_it_couple': ('blue_courtyard', 'basalt_plinth', 'bath_pearl'),
}
REPAIRS = {}


def write(folder, L, routes_src):
    """Writes the copy's plans with its street palette and the plan repairs (plan_repair.py: door swings that would lie
    across a player route, route legs through walls or side-on across steps)."""
    import plan_repair as PR
    (folder / 'PLANS').mkdir(parents=True, exist_ok=True); (folder / 'REPORTS').mkdir(exist_ok=True)
    R = json.loads((routes_src / 'PLANS' / 'routes.json').read_text())
    REPAIRS[folder.name] = PR.repair(L, R)
    pal = PALETTE.get(folder.name)
    if pal:
        L['palette'] = dict(facade=pal[0], plinth=pal[1], bath=pal[2])
    (folder / 'PLANS' / 'layout.json').write_text(json.dumps(L, indent=1))
    (folder / 'PLANS' / 'routes.json').write_text(json.dumps(R, indent=1))
    (folder / 'REPORTS' / 'plan_repairs.json').write_text(json.dumps(REPAIRS[folder.name], indent=1))


def main():
    if FT.missing():
        raise SystemExit(f'missing textures: {FT.missing()}')
    cover = []
    # shops
    for v, (floor, why) in SHOP_FLOOR.items():
        src = SET / 'FITOUTS' / f'D_ShopHouse_{v}'
        L = json.loads((src / 'PLANS' / 'layout.json').read_text())
        fin = dict(L['fitout']['finish'], floor_tex=floor)
        check_rooms(L, [fin], v)
        L['fitout']['finish'] = thresholds(L, [fin])[0]
        L['finish_pass'] = dict(source=str(src.relative_to(ROOT)), note=why)
        write(OUT / 'SHOPS' / src.name, L, src)
        cover.append(dict(group='shop', id=src.name, source=str(src.relative_to(ROOT)), floor=floor, walls='approved paint (calm)', note=why))
    # existing homes: their approved kit with the new finishes, on the refreshed shop where they live above one
    for hid, (why, fins) in HOME_FIN.items():
        k = json.loads((LIBH / f'{hid}.json').read_text())
        k['finishes'] = replace(k['finishes'], fins)
        base = ROOT / k['base']
        if base.parent.name == 'FITOUTS':
            base = OUT / 'SHOPS' / base.name
        L = HH.apply(json.loads((base / 'PLANS' / 'layout.json').read_text()), k)
        check_rooms(L, L['home']['finishes'], hid)
        L['home']['finishes'] = thresholds(L, L['home']['finishes'])
        L['finish_pass'] = dict(source=f'InteriorLibrary_v1/HOMES/{hid}.json', note=why)
        (OUT / 'KITS').mkdir(parents=True, exist_ok=True)
        (OUT / 'KITS' / f'{hid}.json').write_text(json.dumps(k, indent=1))
        write(OUT / 'HOMES' / hid, L, base)
        cover.append(dict(group='home', id=hid, base=str(base.relative_to(ROOT)), note=why,
                          finishes=[(f['level'], f['room'], f.get('floor_tex'), f.get('wall_tex')) for f in L['home']['finishes']]))
    for k in NEW_KITS:
        base = ROOT / k['base']
        L = HH.apply(json.loads((base / 'PLANS' / 'layout.json').read_text()), k)
        check_rooms(L, L['home']['finishes'], k['id'])
        L['home']['finishes'] = thresholds(L, L['home']['finishes'])
        L['finish_pass'] = dict(source=k['base'], note=k['label'])
        (OUT / 'KITS' / f"{k['id']}.json").write_text(json.dumps(k, indent=1))
        write(OUT / 'HOMES' / k['id'], L, base)
        cover.append(dict(group='home', id=k['id'], base=k['base'], note=k['label'],
                          finishes=[(f['level'], f['room'], f.get('floor_tex'), f.get('wall_tex')) for f in L['home']['finishes']]))
    for c in cover:
        c['plan_repairs'] = REPAIRS.get(c['id'], [])
        if c['id'] in PALETTE:
            c['palette'] = PALETTE[c['id']]
    (OUT / 'coverage.json').write_text(json.dumps(cover, indent=1))
    print(len(cover), 'variants ->', OUT.relative_to(ROOT))


if __name__ == '__main__':
    main()
