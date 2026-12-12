"""Phase 2 detailed layouts of the approved Kesar Building Set types (D Shop-House, B Two-Bed House; C Row Houses,
E Arcade Block, F Pol Khadki, G Mill Chawl from 2026-12-09).

    python3 -I Tools/blender/kesar_set_detail.py BuildingApproval/KesarBuildingSet_v1

Writes <folder>/<Type>/PLANS/layout.json in the KesarBungalow schema (rooms, openings, windows, door leaves, stairs,
barriers, furniture, anchors, routes; see BuildingApproval/KesarBungalow_v1/PLANS/layout.json) with the additions that
building_layout.py reads:
  * every level carries its own "z" (any number of storeys); "stairs" is a list (box, mid wall, landing, the side and
    direction of the first flight, the levels it serves; risers per storey follow from each storey's rise);
  * site rooms with "stepped": true become a flight of 0.15 m risers rising toward the higher level;
  * "canopies" (pergola, steel canopy) and "compound" segments are data, not code;
  * doors take "leaf_widths" and "normally_shut" (the bungalow session's 2026-12-08 convention); gates may "slide";
  * covered rooms may set "edge": "open" (an otla edge, a sitting edge 0.45 high, no balustrade);
  * furniture may set "z" (height above its floor, for wall-mounted items);
  * (2026-12-09) rooms may set "walk": false (light slots, roof space under tiles, kind "loft"); shutters may set
    "down": true (a closed shop: a solid curtain); canopies may be "tiled_roof" with a "rise"; "eye_views" lists the
    review cameras of a type (name, level, camera xy, aim xyz above that floor, lens).
No invisible guard colliders (Ishaan, 2026-12-08): barriers are real, and their jumpability is reported by the checks.

Phase 1 (approved 2026-12-08) is kept in <folder>/PHASE1_APPROVED/. Every number traced in REPORTS/PHASE2_LAYOUT.md.
"""
import json, sys
from pathlib import Path

root = Path(sys.argv[1])

PLAYER = {"height": 1.63, "radius": 0.3, "step": 0.35, "eye": 1.48, "jump": 1.5, "max_jumps": 2,
          "note": "PlayerMotor: jumpHeight 1.5 (apex rise of the feet), maxJumps 2 (a double jump reaches about 3.0 m), "
                  "fallDamage off by default."}
NAV = {"resident": {"radius": 0.3, "height": 2.0, "note": "prototype agent type, not in ProjectSettings until approved"},
       "humanoid": {"radius": 0.5, "height": 2.0, "note": "ProjectSettings/NavMeshAreas.asset agent type 0, today"}}
WALLS = {"external": 0.23, "internal": 0.115}
BARRIERS = {"parapet": 1.15, "rail": 1.15, "verandah_balustrade": 0.9, "fence_solid": 0.9, "fence_total": 1.5,
            "side_rear_wall": 1.8,
            "note": "Real heights only (no invisible guard colliders, Ishaan 2026-12-08). Parapets and rails 1.15 m with "
                    "perforations at most 0.15 m (CGDCR 2017 Part III 13.1.11); compound 1.5 m road side, 1.8 m "
                    "elsewhere (Table 13.1); gates never open onto the road (13.1.1). Jumpability per barrier is in "
                    "REPORTS/phase2_checks.md."}


def R(id, label, rect, kind, **kw):
    r = {"id": id, "label": label, "rect": [round(v, 4) for v in rect], "kind": kind}
    r.update(kw)
    return r


def O(a, b, at, w, dir, kind='open', label=None, **kw):
    o = {"a": a, "b": b, "at": [round(at[0], 4), round(at[1], 4)], "w": w, "dir": dir, "kind": kind}
    if label:
        o["label"] = label
    if kind == 'door':
        o.setdefault("leaves", 1); o.setdefault("swing", "b"); o.setdefault("head", 2.1)
        o.setdefault("hinge", "min")
    o.update(kw)
    return o


def W(at, dir, w, sill=0.9, head=2.1, kind='window'):
    return {"at": [round(at[0], 4), round(at[1], 4)], "dir": dir, "w": w, "sill": sill, "head": head, "kind": kind}


def F(type, at, rot=0, **kw):
    f = {"type": type, "at": [round(at[0], 4), round(at[1], 4)], "rot": rot}
    f.update(kw)
    return f


def A(id, level, at, label):
    return {"id": id, "level": level, "at": list(at), "label": label}


def base(name, short, plot, z, heights, code_class, purpose, district, frontage, explore, version):
    return {"name": name, "short": short, "phase": 2, "version": version,
            "units": "metres; x across the plot, y away from the street (street toward -y), z up; origin = front "
                     "boundary centre at ground",
            "plot": plot, "heights": heights, "walls": WALLS, "player": PLAYER, "npc_agent": {"height": 2.0, "radius": 0.3},
            "navigation": NAV, "barriers": BARRIERS, "code_class": code_class, "purpose": purpose, "district": district,
            "frontage": frontage, "explore": explore, "level_z": z, "levels": [], "stairs": [], "canopies": [],
            "compound": None, "anchors": [], "routes": []}


def level(id, name, z, rooms, openings, windows=(), furniture=(), **kw):
    lv = {"id": id, "name": name, "z": z, "rooms": rooms, "openings": openings, "windows": list(windows),
          "furniture": list(furniture)}
    lv.update(kw)
    return lv


# ================================================================================================ D. shop-house
def shop_house():
    z = {"site": 0.0, "gf": 0.45, "ff": 3.75, "sf": 6.75, "roof": 9.75}
    L = base("Kesar Shop-House (dukaan below, ghar above)", "D", [-3.0, 0.0, 3.0, 16.0], z,
             {"plinth": 0.45, "slab": 0.15, "parapet": 1.15, "lintel": 2.1, "window_sill": 0.9, "mumty_clear": 2.4,
              "water_tank": 1.2, "shop_storey": 3.3, "home_storey": 3.0, "shutter_head": 2.7},
             "DW2+M1",
             "A narrow attached shop with the owner's home on the two floors above: the unit that lines the Spice "
             "Arcade and Scrap shops streets. The shop and the home have separate street doors and never share a room "
             "(Compact House lesson); goods, water and bins come through the back lane.",
             "Spice Arcade and Scrap shops streets (bazaar core)",
             {"street": "south (-y)", "party_walls": ["west x=-3.0", "east x=+3.0"], "back_lane": "north (+y)",
              "note": "Built to repeat side by side: no windows on the party walls; light from the front and the back."},
             "All of it: footway, otla, shop, godown, service yard, back lane gate, home stair, both home floors, the "
             "wash balcony, the roof terrace.", "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    # ---- site
    site = [R('carriageway', 'Bazaar street (carriageway)', [-7, -7, 7, -2.0], 'street'),
            R('footway', 'Footway 2.0 (kept clear: steps and otla stay inside the plot)', [-7, -2.0, 7, 0.0], 'paving'),
            R('front_steps', '3 steps 0.15', [-3.0, 0.0, 3.0, 0.8], 'paving', stepped=True),
            R('rear_yard', 'Service yard: meters, bins, tap, handcart', [-3.0, 11.0, 3.0, 16.0], 'paving'),
            R('back_steps', '', [-0.75, 11.0, 0.75, 11.8], 'paving', stepped=True),
            R('back_lane', 'Back lane 3.0 (service)', [-7, 16.0, 7, 19.0], 'street')]
    site_o = [O('carriageway', 'footway', [0, -2.0], 14.0, 'x'),
              O('footway', 'front_steps', [0, 0.0], 6.0, 'x'),
              O('rear_yard', 'back_steps', [0, 11.8], 1.5, 'x'),
              O('back_lane', 'rear_yard', [1.6, 16.0], 1.2, 'x', 'gate', 'Back gate 1.2 (opens into the yard)',
                leaves=1, swing='b', hinge='max', head=None)]
    site_f = [F('bins', [-2.3, 15.4], 180), F('handcart', [-1.8, 13.4], 90), F('meter_board', [2.86, 12.6], 270, z=1.0),
              F('wash_sink', [2.6, 14.6], 270), F('tactile_strip', [1.8, -1.0], 90)]
    # ---- ground floor: shop + home entrance
    gf = [R('otla', 'Otla (shop front, sitting edge)', [-3.0, 0.8, 3.0, 1.8], 'covered', edge='open'),
          R('shop', 'Shop', [-3.0, 1.8, 0.6, 8.6], 'room', use='shop'),
          R('hall', 'Home entrance', [0.6, 1.8, 3.0, 3.0], 'circulation'),
          R('stair', 'Home stair', [0.6, 3.0, 3.0, 6.6], 'stair'),
          R('wc_shop', 'Shop WC', [0.6, 6.6, 3.0, 8.6], 'wet'),
          R('store', 'Godown (store)', [-3.0, 8.6, 3.0, 11.0], 'service')]
    gf_o = [O('front_steps', 'otla', [0, 0.8], 6.0, 'x', 'steps', level_a='site'),
            O('otla', 'shop', [-1.2, 1.8], 3.0, 'x', 'shutter', 'Rolling shutter 3.0 (rolled up by day)', head=2.7),
            O('otla', 'hall', [1.8, 1.8], 1.0, 'x', 'door', 'Home door 1.0 (carved, separate from the shop)',
              hinge='min', swing='b'),
            O('hall', 'stair', [2.37, 3.0], 1.0, 'x', 'open', 'Stair foot', head=2.1),
            O('shop', 'wc_shop', [0.6, 7.6], 0.9, 'y', 'door', hinge='max'),
            O('shop', 'store', [-1.2, 8.6], 1.2, 'x', 'door', 'Godown door 1.2 (two leaves)', leaves=2),
            O('store', 'back_steps', [0.0, 11.0], 1.2, 'x', 'door', 'Goods door 1.2 (two leaves)', leaves=2,
              level_a='site', swing='a')]
    gf_w = [W([-2.0, 11.0], 'x', 1.0, 1.8, 2.4, 'vent'), W([2.0, 11.0], 'x', 1.0, 1.8, 2.4, 'vent')]
    gf_f = [F('shop_counter', [-1.85, 3.25], 180), F('gaddi', [-1.85, 4.15], 0), F('voice_box', [2.45, 1.72], 0, z=1.2),
            F('spice_display', [-2.3, 2.35], 0),
            F('shop_shelf', [-2.66, 5.75], 90), F('shop_shelf', [-2.66, 7.6], 90), F('shop_shelf', [0.315, 6.0], 270),
            F('sign_board', [-1.2, 0.86], 0, z=2.75),
            F('shoe_cabinet', [0.83, 2.4], 90), F('meter_board', [0.71, 2.75], 90, z=1.1),
            F('wc', [2.55, 8.15], 180), F('basin', [2.65, 7.0], 270),
            F('sack_stack', [-2.35, 9.4], 0), F('sack_stack', [-2.35, 10.4], 0), F('shelves', [2.3, 10.6], 180),
            F('shelves', [1.2, 10.6], 180), F('sack_stack', [-1.25, 10.4], 0)]
    # ---- first floor: living, kitchen, wash balcony
    ff = [R('balcony', 'Balcony (jali parapet 1.15)', [-3.0, 0.8, 3.0, 1.8], 'covered'),
          R('living', 'Living + dining', [-3.0, 1.8, 0.6, 8.6], 'room', use='habitable'),
          R('land_ff', 'Landing', [0.6, 1.8, 3.0, 3.0], 'circulation'),
          R('stair_ff', 'Stair', [0.6, 3.0, 3.0, 6.6], 'stair'),
          R('bath_ff', 'Bath + WC (exhaust duct)', [0.6, 6.6, 3.0, 8.6], 'wet'),
          R('kitchen', 'Kitchen', [-3.0, 8.6, 3.0, 11.0], 'room', use='kitchen'),
          R('chokdi', 'Wash balcony (chokdi)', [-3.0, 11.0, 3.0, 12.8], 'terrace')]
    ff_o = [O('stair', 'stair_ff', [1.8, 4.8], 2.4, 'x', 'stairlink', level_a='gf'),
            O('stair_ff', 'land_ff', [1.8, 3.0], 2.4, 'x', 'open'),
            O('land_ff', 'living', [0.6, 2.4], 0.9, 'y', 'door', 'Flat door 0.9', hinge='min', swing='b'),
            O('living', 'balcony', [-1.9, 1.8], 1.2, 'x', 'door', 'Balcony door 1.2 (glazed pair)', leaves=2),
            O('living', 'bath_ff', [0.6, 7.6], 0.9, 'y', 'door', hinge='max'),
            O('living', 'kitchen', [-1.2, 8.6], 2.0, 'x', 'open', head=2.1),
            O('kitchen', 'chokdi', [2.2, 11.0], 0.9, 'x', 'door', 'Back door 0.9', swing='b')]
    ff_w = [W([-0.15, 1.8], 'x', 0.9), W([1.8, 1.8], 'x', 1.0, 1.0, 2.1), W([-1.7, 11.0], 'x', 1.5, 1.05, 2.1),
            W([0.6, 11.0], 'x', 0.9, 1.05, 2.1)]
    ff_f = [F('swing', [-1.9, 3.0], 0), F('sofa3', [-2.45, 4.6], 270), F('coffee_table', [-1.45, 4.6], 90),
            F('wall_screen', [0.53, 4.6], 90, z=1.0), F('dining_table', [-1.2, 7.1], 90),
            F('chair', [-1.95, 6.6], 90), F('chair', [-1.95, 7.6], 90), F('chair', [-0.45, 6.6], 270),
            F('chair', [-0.45, 7.6], 270), F('pooja_shelf', [-2.86, 6.9], 270, z=1.2),
            F('counter_w', [-1.6675, 10.585], 0), F('counter_n', [0.62, 10.585], 0), F('fridge', [2.45, 9.0], 270),
            F('wc', [2.55, 8.15], 180), F('basin', [2.65, 7.0], 270), F('shower', [1.5, 8.05], 0),
            F('wash_sink', [-2.55, 11.6], 90), F('washing_machine', [-1.75, 11.6], 0),
            F('clothes_line', [0.4, 12.4], 0), F('ac_unit', [1.0, 11.3], 0, z=2.2)]
    # ---- second floor: bedrooms
    sf = [R('balcony_sf', 'Balcony (jali parapet 1.15)', [-3.0, 0.8, 3.0, 1.8], 'covered'),
          R('bed1', 'Bedroom 1 (parents)', [-3.0, 1.8, -0.6, 6.0], 'room', use='habitable'),
          R('corr_sf', 'Passage 1.2', [-0.6, 1.8, 0.6, 8.6], 'circulation'),
          R('land_sf', 'Landing', [0.6, 1.8, 3.0, 3.0], 'circulation'),
          R('stair_sf', 'Stair', [0.6, 3.0, 3.0, 6.6], 'stair'),
          R('bath_sf', 'Bath + WC (exhaust duct)', [0.6, 6.6, 3.0, 8.6], 'wet'),
          R('bed2', 'Bedroom 2 (children, study)', [-3.0, 6.0, -0.6, 11.0], 'room', use='habitable'),
          R('prayer', 'Prayer room + store', [-0.6, 8.6, 3.0, 11.0], 'service')]
    sf_o = [O('stair_ff', 'stair_sf', [1.8, 4.8], 2.4, 'x', 'stairlink', level_a='ff'),
            O('stair_sf', 'land_sf', [1.8, 3.0], 2.4, 'x', 'open'),
            O('land_sf', 'corr_sf', [0.6, 2.4], 0.9, 'y', 'door', 'Door 0.9', hinge='min', swing='b'),
            O('corr_sf', 'bed1', [-0.6, 3.4], 0.9, 'y', 'door', hinge='min'),
            O('bed1', 'balcony_sf', [-1.3, 1.8], 0.9, 'x', 'door', 'Balcony door 0.9'),
            O('corr_sf', 'bath_sf', [0.6, 7.6], 0.9, 'y', 'door', hinge='max'),
            O('corr_sf', 'bed2', [-0.6, 7.2], 0.9, 'y', 'door', hinge='min'),
            O('corr_sf', 'prayer', [0.0, 8.6], 0.9, 'x', 'door')]
    sf_w = [W([-2.4, 1.8], 'x', 0.8), W([0.0, 1.8], 'x', 0.8), W([1.8, 1.8], 'x', 1.0, 1.0, 2.1),
            W([-1.8, 11.0], 'x', 1.5), W([1.8, 11.0], 'x', 0.9, 1.05, 2.1)]
    sf_f = [F('bed_double', [-1.75, 4.94], 0), F('wardrobe', [-2.585, 2.85], 270),
            F('bed_double', [-1.8, 9.88], 180), F('desk', [-2.55, 7.0], 270), F('chair', [-2.0, 7.0], 90),
            F('bookshelf', [-1.2, 6.24], 0),
            F('wc', [2.55, 8.15], 180), F('basin', [2.65, 7.0], 270), F('shower', [1.5, 8.05], 0),
            F('pooja_shelf', [1.2, 10.75], 0, z=0.9), F('floor_cushion', [1.2, 9.9], 0), F('shelves', [2.55, 9.8], 270)]
    # ---- roof
    rf = [R('mumty', 'Stair cabin (mumty), tank over', [0.6, 2.0, 3.0, 6.6], 'stair'),
          R('roof_terrace', 'Roof terrace (kites, drying, summer sleeping)', [-3.0, 0.8, 0.6, 11.0], 'terrace'),
          R('roof_f', 'Roof over the balcony', [0.6, 0.8, 3.0, 2.0], 'terrace'),
          R('roof_r', 'Roof', [0.6, 6.6, 3.0, 11.0], 'terrace')]
    rf_o = [O('stair_sf', 'mumty', [1.8, 4.8], 2.4, 'x', 'stairlink', level_a='sf'),
            O('mumty', 'roof_terrace', [0.6, 2.5], 0.9, 'y', 'door', 'Roof door 0.9', hinge='min', swing='b'),
            O('roof_terrace', 'roof_f', [0.6, 1.4], 1.2, 'y'),
            O('roof_terrace', 'roof_r', [0.6, 8.8], 4.4, 'y')]
    rf_w = [W([1.8, 2.0], 'x', 0.9, 1.2, 2.0, 'jali')]
    rf_f = [F('charpai', [-2.1, 5.0], 0), F('clothes_line', [-1.2, 9.6], 0), F('solar_rack', [1.8, 9.3], 0),
            F('awg_unit', [1.8, 7.4], 0), F('water_tank', [1.8, 5.0], 0, on='mumty_roof'),
            F('planter', [-2.6, 1.2], 0), F('planter', [2.6, 1.2], 0)]
    L['levels'] = [
        level('site', 'Site (street level)', z['site'], site, site_o, (), site_f),
        level('gf', 'Ground floor: shop (+0.45, storey 3.3)', z['gf'], gf, gf_o, gf_w, gf_f),
        level('ff', 'First floor: home (+3.75)', z['ff'], ff, ff_o, ff_w, ff_f),
        level('sf', 'Second floor: home (+6.75)', z['sf'], sf, sf_o, sf_w, sf_f),
        level('roof', 'Roof (+9.75)', z['roof'], rf, rf_o, rf_w, rf_f)]
    L['stairs'] = [{"id": "home_stair", "rooms": ["stair", "stair_ff", "stair_sf", "mumty"],
                    "levels": ["gf", "ff", "sf", "roof"], "box": [0.6, 3.0, 3.0, 6.6], "mid_wall": [1.75, 1.85],
                    "landing": [5.5, 6.6], "tread": 0.27, "first_flight": "east", "climb": "+y",
                    "solid_below": "gf",
                    "note": "Dog-leg, the residents' own stair (never through the shop). East flight climbs north from "
                            "the hall, half landing at the back, west flight returns south to each floor's landing. "
                            "Shop storey 3.3 m = 20 risers of 0.165; home storeys 3.0 m = 18 of 0.167; treads 0.27."}]
    L['compound'] = [{"from": [-3.0, 11.0], "to": [-3.0, 16.0], "kind": "compound", "h": 1.8},
                     {"from": [3.0, 11.0], "to": [3.0, 16.0], "kind": "compound", "h": 1.8},
                     {"from": [-3.0, 16.0], "to": [3.0, 16.0], "kind": "compound", "h": 1.8}]
    L['anchors'] = [A('shopkeeper', 'gf', (-1.85, 5.0), 'Shopkeeper (sits on the gaddi)'),
                    A('customer_1', 'gf', (-1.6, 2.5), 'Customer at the counter'),
                    A('customer_2', 'gf', (-0.2, 1.3), 'Customer on the otla'),
                    A('porter', 'site', (0.0, 13.2), 'Porter: goods in from the back lane'),
                    A('cook', 'ff', (-1.0, 10.0), 'Cooking'), A('wash', 'ff', (-2.55, 12.3), 'Washing (chokdi)'),
                    A('meal', 'ff', (-2.5, 7.1), 'Family meal (at the table)'), A('sleep_parents', 'sf', (-1.6, 3.45), 'Parents sleep (at the bed)'),
                    A('study', 'sf', (-2.0, 7.0), 'Child studies'), A('prayer', 'sf', (1.2, 9.9), 'Prayer'),
                    A('kites', 'roof', (-1.2, 3.5), 'Kites, drying, summer sleeping'),
                    A('coop_1', 'site', (-2.0, -1.0), 'Co-op arrival (footway)'),
                    A('coop_2', 'site', (0.0, -1.0), 'Co-op arrival (footway)')]
    L['routes'] = [
        {"agent": "player", "label": "Player: footway -> home door -> stair -> both floors -> roof",
         "from": ["site", [1.8, -1.0]], "via": [["gf", [1.8, 2.4]], ["ff", [-1.2, 5.6]], ["sf", [0.0, 5.0]]],
         "to": ["roof", [-1.2, 5.0]]},
        {"agent": "player", "label": "Player: footway -> otla -> shop -> godown -> yard -> back lane",
         "from": ["site", [-1.2, -1.0]], "via": [["gf", [-1.2, 1.3]], ["gf", [-0.3, 6.0]], ["gf", [0.0, 9.8]],
                                                ["site", [1.0, 13.0]]], "to": ["site", [1.6, 17.5]]},
        {"agent": "npc", "label": "Resident (porter): back lane -> yard -> goods door -> shop -> otla -> footway",
         "from": ["site", [1.6, 17.5]], "via": [["site", [1.0, 13.0]], ["gf", [0.0, 9.8]], ["gf", [-0.3, 6.0]]],
         "to": ["site", [-1.2, -1.0]]},
        {"agent": "npc", "label": "Resident: kitchen -> stair -> home door -> shop (morning opening)",
         "from": ["ff", [-1.0, 10.0]], "via": [["ff", [-0.5, 3.0]], ["gf", [1.8, 2.4]], ["gf", [-1.2, 1.3]]],
         "to": ["gf", [-1.0, 5.6]]}]
    return L


# ================================================================================================ B. two-bedroom house
def two_bed():
    z = {"site": 0.0, "gf": 0.45, "ff": 3.45, "roof": 6.45}
    L = base("Kesar Two-Bed House", "B", [-6.0, 0.0, 6.0, 18.0], z,
             {"plinth": 0.45, "slab": 0.15, "parapet": 1.15, "lintel": 2.1, "window_sill": 0.9, "mumty_clear": 2.4,
              "water_tank": 1.2, "pergola_soffit": 2.4, "terrace_canopy_soffit": 2.7},
             "DW1",
             "A modest detached house for a family of four on a 12 x 18 m plot: Shoonya House scale. Differs from the "
             "bungalow by plan (no court: a single-loaded strip with a side service passage), section (first floor set "
             "back behind a big front terrace under a steel canopy), entrance (sliding car gate, pergola car bay, open "
             "otla edge) and finish (exposed brick piers and jali against lime plaster).",
             "Family Home neighbourhood streets",
             {"street": "south (-y)", "detached": True, "service": "east side passage 2.0 to the rear yard"},
             "All of it: yard, car bay, side service passage, otla, every room, the front terrace, the roof.",
             "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    site = [R('street', 'Street', [-9, -6, 9, 0], 'street'),
            R('car_bay', 'Car bay 4.5 x 5.0 under a pergola', [1.5, 0.0, 6.0, 5.0], 'paving'),
            R('front_garden', 'Front garden', [-6.0, 0.0, 1.5, 5.0], 'garden'),
            R('path', 'Path 1.2', [-2.6, 0.0, -1.4, 4.2], 'paving'),
            R('steps', '3 steps 0.15', [-2.75, 4.2, -1.25, 5.0], 'paving', stepped=True),
            R('east_passage', 'Service passage 2.0', [4.0, 5.0, 6.0, 18.0], 'paving'),
            R('rear_yard', 'Rear yard: wash, line, sump', [-6.0, 14.5, 4.0, 18.0], 'paving'),
            R('back_steps_k', '', [-3.5, 14.5, -2.2, 15.3], 'paving', stepped=True),
            R('back_steps_l', '', [0.2, 14.5, 1.5, 15.3], 'paving', stepped=True),
            R('service_steps', '', [4.0, 13.05, 4.8, 14.15], 'paving', stepped=True)]
    site_o = [O('street', 'car_bay', [3.75, 0.0], 3.0, 'x', 'gate', 'Car gate 3.0 (slides inward along the wall)',
                slide=True, leaves=1, normally_shut=[True], head=None),
              O('street', 'path', [-2.0, 0.0], 1.0, 'x', 'gate', 'Wicket gate 1.0 (opens inward)', leaves=1,
                hinge='min', swing='b', head=None),
              O('path', 'front_garden', [-2.6, 2.0], 3.6, 'y'), O('path', 'front_garden', [-1.4, 2.0], 3.6, 'y'),
              O('path', 'steps', [-2.0, 4.2], 1.2, 'x'),
              O('car_bay', 'front_garden', [1.5, 2.5], 4.6, 'y'),
              O('car_bay', 'east_passage', [5.0, 5.0], 2.0, 'x'),
              O('east_passage', 'rear_yard', [4.0, 16.25], 3.5, 'y'),
              O('east_passage', 'service_steps', [4.8, 13.6], 1.1, 'y'),
              O('rear_yard', 'back_steps_k', [-2.85, 15.3], 1.3, 'x'),
              O('rear_yard', 'back_steps_l', [0.85, 15.3], 1.3, 'x')]
    site_f = [F('charge_post', [5.75, 4.6], 270), F('voice_box', [-2.65, 0.12], 0, z=1.2),
              F('tactile_strip', [-2.0, 2.1], 0), F('sump_lid', [-5.2, 16.6], 0),
              F('wash_sink', [-5.55, 15.2], 90), F('washing_machine', [-5.55, 15.95], 90), F('clothes_line', [-2.4, 17.3], 0), F('bench', [2.6, 17.55], 0),
              F('planter', [-5.5, 0.5], 0), F('shrub', [-0.2, 0.6], 0), F('shrub', [-5.4, 4.3], 0),
              F('bicycle', [5.3, 9.0], 90), F('bins', [5.3, 6.2], 90)]
    gf = [R('otla', 'Otla verandah (open sitting edge)', [-6.0, 5.0, 1.5, 6.8], 'covered', edge='open'),
          R('living', 'Living + dining', [-6.0, 6.8, 1.5, 11.0], 'room', use='habitable'),
          R('bed1', 'Bedroom 1 (elder)', [1.5, 5.0, 4.0, 9.5], 'room', use='habitable'),
          R('bath1', 'Bath 1', [1.5, 9.5, 4.0, 11.0], 'wet'),
          R('kitchen', 'Kitchen', [-6.0, 11.0, -2.2, 14.5], 'room', use='kitchen'),
          R('stair', 'Stair (brick jali)', [-2.2, 11.0, 0.2, 14.5], 'stair'),
          R('lobby', 'Back lobby', [0.2, 11.0, 1.5, 14.5], 'circulation'),
          R('bath_c', 'Common bath', [1.5, 11.0, 4.0, 12.8], 'wet'),
          R('utility', 'Utility / store', [1.5, 12.8, 4.0, 14.5], 'service')]
    gf_o = [O('steps', 'otla', [-2.0, 5.0], 1.5, 'x', 'steps', level_a='site'),
            O('otla', 'living', [-2.0, 6.8], 1.2, 'x', 'door', 'Main door 0.9 + 0.3 (the small leaf bolted)',
              leaves=2, leaf_widths=[0.9, 0.3], normally_shut=[False, True]),
            O('living', 'bed1', [1.5, 8.6], 0.9, 'y', 'door', hinge='min'),
            O('bed1', 'bath1', [2.2, 9.5], 0.8, 'x', 'door', hinge='min'),
            O('living', 'kitchen', [-4.0, 11.0], 1.8, 'x', 'open', head=2.1),
            O('living', 'stair', [-0.4, 11.0], 1.0, 'x', 'open', 'Stair foot', head=2.1),
            O('living', 'lobby', [0.85, 11.0], 1.0, 'x', 'open', head=2.1),
            O('lobby', 'bath_c', [1.5, 11.9], 0.8, 'y', 'door', hinge='min'),
            O('lobby', 'utility', [1.5, 13.7], 0.9, 'y', 'door', hinge='min'),
            O('utility', 'service_steps', [4.0, 13.6], 0.9, 'y', 'door', 'Service door 0.9 (opens out over its steps)', level_a='site', swing='b'),
            O('lobby', 'back_steps_l', [0.85, 14.5], 0.9, 'x', 'door', 'Back door 0.9', level_a='site', swing='a'),
            O('kitchen', 'back_steps_k', [-2.85, 14.5], 0.9, 'x', 'door', 'Kitchen door 0.9', level_a='site', swing='a')]
    gf_w = [W([-4.6, 6.8], 'x', 1.8), W([0.4, 6.8], 'x', 0.9), W([2.75, 5.0], 'x', 1.5), W([4.0, 7.2], 'y', 1.2),
            W([-6.0, 9.0], 'y', 1.5), W([4.0, 10.25], 'y', 0.6, 1.5, 2.1, 'vent'), W([-6.0, 12.75], 'y', 1.2, 1.05, 2.1),
            W([-1.0, 14.5], 'x', 0.9, 1.2, 2.4, 'jali'), W([4.0, 11.9], 'y', 0.6, 1.5, 2.1, 'vent'),
            W([2.8, 14.5], 'x', 0.9, 1.2, 2.1)]
    gf_f = [F('swing', [-4.4, 5.85], 0), F('planter', [1.1, 5.4], 0),
            F('sofa3', [-5.45, 8.9], 270), F('coffee_table', [-4.4, 8.9], 90), F('armchair', [-3.3, 7.6], 180),
            F('rug', [-4.3, 8.9], 90), F('wall_screen', [-2.15, 10.9], 180, z=1.0), F('pooja_shelf', [1.38, 7.4], 90, z=1.2),
            F('dining_table', [-1.0, 8.6], 0), F('chair', [-1.6, 7.85], 0), F('chair', [-0.4, 7.85], 0),
            F('chair', [-1.6, 9.35], 180), F('chair', [-0.4, 9.35], 180), F('shoe_cabinet', [0.9, 7.12], 180),
            F('bed_double', [2.9, 6.3], 180), F('nightstand', [1.83, 5.4], 180), F('wardrobe', [3.585, 8.4], 90),
            F('wc', [3.6, 10.6], 0), F('basin', [2.0, 10.7], 90), F('shower', [2.7, 10.4], 0),
            F('counter_w', [-4.6675, 14.085], 0, note='L counter along the back wall'), F('counter_n', [-5.585, 12.4], 90),
            F('fridge', [-2.75, 11.6], 270),
            F('wc', [3.5, 11.45], 90), F('basin', [2.0, 12.55], 180),
            F('shelves', [2.75, 14.15], 180)]
    ff = [R('terrace', 'Front terrace under a steel canopy', [-6.0, 5.0, 1.5, 9.5], 'terrace'),
          R('roof_e', 'Roof over bedroom 1', [1.5, 5.0, 4.0, 11.0], 'terrace'),
          R('roof_ne', 'Roof over the back rooms', [2.5, 11.0, 4.0, 14.5], 'terrace'),
          R('lobby_ff', 'Upper lobby', [-2.2, 9.5, 1.5, 11.0], 'circulation'),
          R('bed2', 'Bedroom 2 (master)', [-6.0, 9.5, -2.2, 14.5], 'room', use='habitable'),
          R('stair_ff', 'Stair', [-2.2, 11.0, 0.2, 14.5], 'stair'),
          R('bath2', 'Bath 2 + dressing', [0.2, 11.0, 2.5, 14.5], 'wet')]
    ff_o = [O('stair', 'stair_ff', [-1.0, 12.5], 2.4, 'x', 'stairlink', level_a='gf'),
            O('stair_ff', 'lobby_ff', [-1.0, 11.0], 2.4, 'x', 'open'),
            O('lobby_ff', 'bed2', [-2.2, 10.25], 0.9, 'y', 'door', hinge='min'),
            O('lobby_ff', 'bath2', [1.0, 11.0], 0.8, 'x', 'door', hinge='max'),
            O('lobby_ff', 'terrace', [-0.6, 9.5], 1.2, 'x', 'door', 'Terrace door 1.2 (glazed pair)', leaves=2,
              swing='a'),
            O('terrace', 'roof_e', [1.5, 7.2], 4.4, 'y', 'open', 'Step-free to the roof over bedroom 1'),
            O('roof_e', 'roof_ne', [3.25, 11.0], 1.5, 'x', 'open')]
    ff_w = [W([-3.8, 9.5], 'x', 1.8, 0.45, 2.1, 'window'), W([-6.0, 12.5], 'y', 1.5), W([-4.0, 14.5], 'x', 1.2),
            W([1.5, 10.25], 'y', 0.9, 1.0, 2.1), W([1.6, 14.5], 'x', 0.6, 1.5, 2.1, 'vent'),
            W([-1.0, 14.5], 'x', 0.9, 1.2, 2.4, 'jali')]
    ff_f = [F('charpai', [-4.5, 6.2], 90), F('outdoor_table', [-2.0, 7.0], 0), F('chair', [-2.6, 7.0], 90),
            F('chair', [-1.4, 7.0], 270), F('planter', [-5.6, 5.4], 0), F('planter', [1.1, 5.4], 0),
            F('swing', [-4.2, 8.8], 0),
            F('bed_double', [-4.6, 12.9], 0), F('nightstand', [-5.65, 13.95], 0), F('wardrobe', [-2.785, 12.5], 90),
            F('desk', [-5.58, 10.3], 90), F('dresser', [-3.4, 14.16], 180),
            F('wc', [2.05, 14.05], 180), F('basin', [0.65, 12.4], 90), F('shower', [1.9, 11.5], 0),
            F('ac_unit', [3.7, 12.4], 270), F('awg_unit', [3.25, 13.6], 0)]
    rf = [R('mumty', 'Stair cabin (mumty), tank over', [-2.2, 11.0, 0.2, 14.5], 'stair'),
          R('roof_s', 'Roof landing', [-2.2, 9.5, 2.5, 11.0], 'terrace'),
          R('roof_terrace', 'Roof terrace (parapet 1.15)', [-6.0, 9.5, -2.2, 14.5], 'terrace'),
          R('roof_n', 'Roof', [0.2, 11.0, 2.5, 14.5], 'terrace')]
    rf_o = [O('stair_ff', 'mumty', [-1.0, 12.5], 2.4, 'x', 'stairlink', level_a='ff'),
            O('mumty', 'roof_s', [-1.6, 11.0], 0.9, 'x', 'door', 'Roof door 0.9', hinge='max', swing='b'),
            O('roof_s', 'roof_terrace', [-2.2, 10.25], 1.5, 'y'),
            O('roof_s', 'roof_n', [1.35, 11.0], 2.3, 'x')]
    rf_w = [W([-1.0, 14.5], 'x', 0.9, 1.2, 2.0, 'jali')]
    rf_f = [F('water_tank', [-1.0, 12.75], 0, on='mumty_roof'), F('solar_rack', [-4.1, 12.3], 0),
            F('solar_rack', [-4.1, 13.6], 0), F('clothes_line', [-4.1, 10.4], 0), F('charpai', [1.35, 12.7], 0)]
    L['levels'] = [
        level('site', 'Site (street level)', z['site'], site, site_o, (), site_f,
              trees=[{"at": [-4.5, 2.3], "r": 1.8, "h": 6.0, "label": "Neem"}],
              marks=[{"label": "car 4.5 x 1.8 (scale)", "rect": [2.85, 0.3, 4.65, 4.8], "kind": "car"}]),
        level('gf', 'Ground floor (+0.45)', z['gf'], gf, gf_o, gf_w, gf_f),
        level('ff', 'First floor (+3.45)', z['ff'], ff, ff_o, ff_w, ff_f),
        level('roof', 'Roof (+6.45)', z['roof'], rf, rf_o, rf_w, rf_f)]
    L['stairs'] = [{"id": "stair", "rooms": ["stair", "stair_ff", "mumty"], "levels": ["gf", "ff", "roof"],
                    "box": [-2.2, 11.0, 0.2, 14.5], "mid_wall": [-1.05, -0.95], "landing": [13.4, 14.5],
                    "tread": 0.27, "first_flight": "east", "climb": "+y", "solid_below": "gf",
                    "note": "Dog-leg in a brick jali tower at the back: east flight climbs north from the living room, "
                            "half landing at the back wall (jali light), west flight returns south. 18 risers of 0.167."}]
    L['canopies'] = [{"id": "pergola", "label": "Car bay pergola (steel + creeper)", "level": "site",
                      "rect": [1.6, 0.4, 5.9, 4.9], "soffit": 2.4, "kind": "pergola",
                      "posts": [[1.75, 0.55], [5.75, 0.55], [1.75, 4.75], [5.75, 4.75]]},
                     {"id": "terrace_canopy", "label": "Steel canopy over the front terrace (Shoonya roof)",
                      "level": "ff", "rect": [-6.0, 5.0, 1.5, 9.5], "soffit": 2.7, "kind": "steel_canopy",
                      "posts": [[-5.85, 5.15], [-2.2, 5.15], [1.35, 5.15]]}]
    L['compound'] = None    # plot boundary: 1.5 m front (0.9 solid + grille), 1.8 m sides and rear
    L['anchors'] = [A('resident_elder', 'gf', (3.0, 7.2), 'Elder (bedroom 1)'),
                    A('resident_couple', 'ff', (-4.6, 11.45), 'Couple (bedroom 2, at the bed)'),
                    A('otla_sit', 'gf', (-3.3, 5.9), 'Evening on the otla (by the swing)'),
                    A('cook', 'gf', (-4.6, 13.3), 'Cooking'), A('meal', 'gf', (-1.0, 8.6), 'Family meal'),
                    A('wash', 'site', (-5.0, 15.2), 'Washing'), A('terrace_sit', 'ff', (-2.0, 7.6), 'Terrace sitting'),
                    A('roof_dry', 'roof', (-4.1, 10.8), 'Drying, solar cleaning'),
                    A('coop_1', 'site', (-3.0, -1.5), 'Co-op arrival'), A('coop_2', 'site', (-1.0, -1.5), 'Co-op arrival'),
                    A('coop_3', 'site', (3.0, -1.5), 'Co-op arrival')]
    L['routes'] = [
        {"agent": "player", "label": "Player: street -> wicket -> otla -> living -> stair -> terrace -> roof",
         "from": ["site", [-2.0, -1.2]], "via": [["gf", [-2.0, 8.0]], ["ff", [-1.0, 10.2]], ["ff", [-2.0, 7.6]]],
         "to": ["roof", [-4.0, 11.5]]},
        {"agent": "npc", "label": "Resident: car bay -> side passage -> service door -> lobby -> kitchen -> back yard -> gate",
         "from": ["site", [3.75, 2.5]], "via": [["site", [5.25, 10.0]], ["gf", [0.85, 13.0]], ["gf", [-4.0, 12.6]],
                                                ["site", [-2.0, 16.0]]], "to": ["site", [-2.0, -1.2]]}]
    return L


# ================================================================================================ shared helpers (C, E, F, G)
def mrot(rot, m):
    """Rotation of a piece of furniture in a unit mirrored across x."""
    return (360 - rot) % 360 if (m and rot in (90, 270)) else rot


def gaps_x(x0, x1, y0, y1, holes):
    """Rects covering [x0, x1] x [y0, y1] except the x intervals in holes (sorted, inside)."""
    out, u = [], x0
    for a, b in sorted(holes):
        if a - u > 1e-6:
            out.append([u, y0, a, y1])
        u = b
    if x1 - u > 1e-6:
        out.append([u, y0, x1, y1])
    return out


def stair_spec(sid, rooms, levels, box, first='east', note=''):
    """The set's standard dog-leg: 2.2-2.6 wide, climbs +y from its foot at the south end, half landing 1.1 at the back,
    returns south; arrival on the upper floor at the south end on the second flight's side."""
    cx = (box[0] + box[2]) / 2
    return {"id": sid, "rooms": rooms, "levels": levels, "box": box, "mid_wall": [round(cx - 0.05, 4), round(cx + 0.05, 4)],
            "landing": [round(box[3] - 1.1, 4), box[3]], "tread": 0.27, "first_flight": first, "climb": "+y",
            "solid_below": levels[0], "note": note}


HOUSE_H = {"plinth": 0.45, "slab": 0.15, "parapet": 1.15, "lintel": 2.1, "window_sill": 0.9, "mumty_clear": 2.4,
           "water_tank": 1.2}


# ================================================================================================ C. row houses
def row_houses():
    z = {"site": 0.0, "gf": 0.45, "ff": 3.45, "roof": 6.45}
    UW, N = 6.0, 4
    L = base("Kesar Row Houses", "C", [-UW * N / 2, 0.0, UW * N / 2, 18.5], z, dict(HOUSE_H), "DW2",
             "A terrace of four attached two-bedroom houses for the Row houses district by the Solar Yard. Units mirror "
             "in pairs: units 1+2 and 3+4 share a light slot on their party wall, units 2+3 have their stairs back to "
             "back. Roofs are separate (a 1.15 rail on each party line) with a 1.0 m opening between the paired units "
             "(Ishaan 2026-12-08: separate, with some connections).",
             "Row houses district (north-west Kesar, by the Solar Yard)",
             {"street": "south (-y)", "party_walls": ["west x=-12", "east x=+12"],
              "note": "Ends repeat as further terraces; no windows on the end walls."},
             "Every front yard, otla, rear yard and roof; units 1 and 2 open and furnished; units 3 and 4 complete "
             "inside but their doors are shut (scenery, openable later).",
             "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    site = [R('street', 'Street (9 m)', [-15, -6, 15, 0], 'street')]
    site_o, site_f, gf, gf_o, gf_w, gf_f, ff, ff_o, ff_w, ff_f, rf, rf_o, rf_f = ([] for _ in range(13))
    stairs, marks, comp = [], [], []
    for i in range(N):
        x0 = -UW * N / 2 + i * UW
        m = i % 2 == 1
        u, first, open_ = f'u{i + 1}', i == 0, i < 2

        def XR(a, b, ya, yb):
            p, q = (x0 + UW - b, x0 + UW - a) if m else (x0 + a, x0 + b)
            return [p, ya, q, yb]

        def XA(a):
            return x0 + UW - a if m else x0 + a

        def FF(t, a, y, rot=0, **kw):
            return F(t, [XA(a), y], mrot(rot, m), **kw)
        shut = [] if open_ else [True]
        # site: front yard (car), entrance steps, rear yard and its back steps
        site += [R(f'{u}_yard', f'Unit {i + 1}: front yard 4.2 (car)' if first else '', XR(0, UW, 0, 4.2), 'paving'),
                 R(f'{u}_bed_w', 'Planting bed' if first else '', XR(0, 2.25, 4.2, 5.0), 'garden'),
                 R(f'{u}_bed_e', '', XR(3.75, UW, 4.2, 5.0), 'garden'),
                 R(f'{u}_steps', '3 steps 0.15' if first else '', XR(2.25, 3.75, 4.2, 5.0), 'paving', stepped=True),
                 R(f'{u}_rear', 'Rear yard: wash, line' if first else '', XR(0, UW, 16.8, 18.5), 'garden'),
                 R(f'{u}_rear_w', '', XR(0, 2.3, 16.0, 16.8), 'paving'),
                 R(f'{u}_rear_e', '', XR(3.3, UW, 16.0, 16.8), 'paving'),
                 R(f'{u}_bsteps', '', XR(2.3, 3.3, 16.0, 16.8), 'paving', stepped=True)]
        site_o += [O('street', f'{u}_yard', [XA(3.5), 0], 2.6, 'x', 'gate', 'Car gate 2.6 (opens inward)' if first else None,
                     leaves=2, swing='b', head=None, normally_shut=[True, True]),
                   O('street', f'{u}_yard', [XA(1.0), 0], 1.0, 'x', 'gate', 'Wicket 1.0 (inward)' if first else None,
                     leaves=1, swing='b', head=None, hinge='max' if m else 'min'),
                   O(f'{u}_yard', f'{u}_steps', [XA(3.0), 4.2], 1.5, 'x'),
                   O(f'{u}_rear', f'{u}_bsteps', [XA(2.8), 16.8], 1.0, 'x')]
        marks.append({"label": "car 4.5 x 1.8 (scale)" if first else "", "rect": XR(2.6, 4.4, 0.1, 4.1), "kind": "car"})
        # ground floor
        gf += [R(f'{u}_otla', 'Otla (sitting edge)' if first else '', XR(0, UW, 5.0, 6.3), 'covered', edge='open'),
               R(f'{u}_living', 'Living', XR(0, UW, 6.3, 9.8), 'room', use='habitable'),
               R(f'{u}_hall', 'Hall + stair foot', XR(0, UW, 9.8, 11.3), 'circulation'),
               R(f'{u}_stair', 'Stair', XR(0, 2.2, 11.3, 14.9), 'stair'),
               R(f'{u}_wc', 'WC + bath', XR(2.2, 4.2, 11.3, 13.1), 'wet'),
               R(f'{u}_pass', 'Passage 1.0', XR(4.2, 5.2, 11.3, 13.1), 'circulation'),
               R(f'{u}_slot', 'Light slot (shared)' if not m else '', XR(5.2, UW, 11.3, 13.1), 'court', walk=False),
               R(f'{u}_kitchen', 'Kitchen + dining', XR(2.2, UW, 13.1, 16.0), 'room', use='kitchen'),
               R(f'{u}_store', 'Store', XR(0, 2.2, 14.9, 16.0), 'service')]
        gf_o += [O(f'{u}_steps', f'{u}_otla', [XA(3.0), 5.0], 1.5, 'x', 'steps', level_a='site'),
                 O(f'{u}_otla', f'{u}_living', [XA(3.6), 6.3], 1.0, 'x', 'door', 'Main door 1.0' if first else None,
                   normally_shut=shut or [False], hinge='max' if m else 'min'),
                 O(f'{u}_living', f'{u}_hall', [XA(3.0), 9.8], 2.4, 'x', 'open', head=2.1),
                 O(f'{u}_hall', f'{u}_stair', [XA(1.65), 11.3], 1.0, 'x', 'open', 'Stair foot' if first else None, head=2.1),
                 O(f'{u}_hall', f'{u}_wc', [XA(3.2), 11.3], 0.9, 'x', 'door', hinge='max' if m else 'min'),
                 O(f'{u}_hall', f'{u}_pass', [XA(4.7), 11.3], 1.0, 'x', 'open', head=2.1),
                 O(f'{u}_pass', f'{u}_kitchen', [XA(4.7), 13.1], 1.0, 'x', 'open', head=2.1),
                 O(f'{u}_kitchen', f'{u}_store', [XA(2.2), 15.45], 0.9, 'y', 'open', 'Store (curtain)' if first else None, head=2.1),
                 O(f'{u}_kitchen', f'{u}_bsteps', [XA(2.8), 16.0], 0.9, 'x', 'door', 'Back door 0.9' if first else None,
                   level_a='site', swing='a', normally_shut=shut or [False], hinge='min' if m else 'max')]
        gf_w += [W([XA(1.3), 6.3], 'x', 1.5, 0.9, 2.1), W([XA(5.0), 6.3], 'x', 1.0, 0.9, 2.1),
                 W([XA(4.5), 16.0], 'x', 1.2, 1.05, 2.1), W([XA(5.2), 12.2], 'y', 0.6, 1.5, 2.1, 'vent'),
                 W([XA(1.1), 16.0], 'x', 0.6, 1.5, 2.1, 'vent')]
        ff += [R(f'{u}_balc', 'Balcony (parapet 1.15)' if first else '', XR(0, UW, 5.0, 6.3), 'covered'),
               R(f'{u}_bed1', 'Bedroom 1', XR(0, UW, 6.3, 9.8), 'room', use='habitable'),
               R(f'{u}_land', 'Landing', XR(0, UW, 9.8, 11.3), 'circulation'),
               R(f'{u}_stair_ff', 'Stair', XR(0, 2.2, 11.3, 14.9), 'stair'),
               R(f'{u}_bath', 'Bath', XR(2.2, 4.2, 11.3, 13.1), 'wet'),
               R(f'{u}_pass_ff', 'Passage 1.0', XR(4.2, 5.2, 11.3, 13.1), 'circulation'),
               R(f'{u}_void', '', XR(5.2, UW, 11.3, 13.1), 'void', walk=False),
               R(f'{u}_bed2', 'Bedroom 2', XR(2.2, UW, 13.1, 16.0), 'room', use='habitable'),
               R(f'{u}_niche', 'Wardrobe store', XR(0, 2.2, 14.9, 16.0), 'service')]
        ff_o += [O(f'{u}_stair', f'{u}_stair_ff', [XA(1.1), 13.1], 2.2, 'x', 'stairlink', level_a='gf'),
                 O(f'{u}_stair_ff', f'{u}_land', [XA(1.1), 11.3], 2.2, 'x', 'open'),
                 O(f'{u}_land', f'{u}_bed1', [XA(4.1), 9.8], 0.9, 'x', 'door', hinge='max' if m else 'min'),
                 O(f'{u}_bed1', f'{u}_balc', [XA(3.0), 6.3], 1.0, 'x', 'door'),
                 O(f'{u}_land', f'{u}_bath', [XA(3.2), 11.3], 0.9, 'x', 'door', hinge='max' if m else 'min'),
                 O(f'{u}_land', f'{u}_pass_ff', [XA(4.7), 11.3], 1.0, 'x', 'open', head=2.1),
                 O(f'{u}_pass_ff', f'{u}_bed2', [XA(4.7), 13.1], 0.9, 'x', 'door', hinge='min' if m else 'max', swing='a'),
                 O(f'{u}_bed2', f'{u}_niche', [XA(2.2), 15.45], 0.9, 'y', 'open', 'Wardrobe niche (curtain)' if first else None, head=2.1)]
        ff_w += [W([XA(1.3), 6.3], 'x', 1.2), W([XA(5.0), 6.3], 'x', 0.9), W([XA(4.5), 16.0], 'x', 1.5),
                 W([XA(5.2), 12.2], 'y', 0.6, 1.5, 2.1, 'vent')]
        rf += [R(f'{u}_mumty', 'Stair cabin' if first else '', XR(0, 2.2, 11.3, 14.9), 'stair'),
               R(f'{u}_roof', 'Roof terrace (kites, drying)' if first else '', XR(0, UW, 5.0, 11.3), 'terrace'),
               R(f'{u}_roof_r', 'Roof' if first else '', XR(2.2, 5.2, 11.3, 16.0), 'terrace'),
               R(f'{u}_roof_k', '', XR(5.2, UW, 13.1, 16.0), 'terrace'),
               R(f'{u}_rvoid', '', XR(5.2, UW, 11.3, 13.1), 'void', walk=False),
               R(f'{u}_roof_b', '', XR(0, 2.2, 14.9, 16.0), 'terrace')]
        rf_o += [O(f'{u}_stair_ff', f'{u}_mumty', [XA(1.1), 13.1], 2.2, 'x', 'stairlink', level_a='ff'),
                 O(f'{u}_mumty', f'{u}_roof', [XA(0.6 if not m else 0.6), 11.3], 0.9, 'x', 'door', 'Roof door 0.9' if first else None,
                   swing='b'),
                 O(f'{u}_roof', f'{u}_roof_r', [XA(3.7), 11.3], 3.0, 'x', 'open'),
                 O(f'{u}_roof_r', f'{u}_roof_k', [XA(5.2), 14.55], 2.9, 'y', 'open'),
                 O(f'{u}_roof_r', f'{u}_roof_b', [XA(2.2), 15.45], 1.1, 'y', 'open')]
        stairs.append(stair_spec(f'{u}_stair', [f'{u}_stair', f'{u}_stair_ff', f'{u}_mumty'], ['gf', 'ff', 'roof'],
                                 XR(0, 2.2, 11.3, 14.9), first='west' if m else 'east',
                                 note='Dog-leg 2.2 x 3.6 at the party wall; 18 risers of 0.167, treads 0.27.' if first else ''))
        if open_:                                   # furnished: units 1 and 2
            site_f += [FF('wash_sink', 0.4, 17.3, 90), FF('clothes_line', 3.2, 18.1, 0), FF('planter', 0.6, 4.6),
                       FF('planter', 5.4, 4.6)]
            gf_f += [FF('swing', 1.4, 5.85, 0), FF('planter', 5.5, 5.4),
                     FF('sofa3', 0.6, 8.0, 90), FF('coffee_table', 1.6, 8.0, 90), FF('rug', 2.2, 8.0, 90),
                     FF('armchair', 2.0, 6.85, 180), FF('wall_screen', 5.9, 8.0, 270, z=1.0),
                     FF('pooja_shelf', 5.9, 9.3, 270, z=1.2), FF('shoe_cabinet', 4.8, 6.6, 180),
                     FF('wc', 3.8, 12.7, 0), FF('basin', 2.55, 12.5, 90), FF('shower', 2.75, 11.95, 0),
                     FF('counter_w', 4.6, 15.57, 0), FF('fridge', 5.58, 13.6, 270), FF('outdoor_table', 3.2, 13.9),
                     FF('chair', 2.6, 13.9, 90), FF('chair', 3.8, 13.9, 270)]
            ff_f += [FF('bed_double', 1.2, 8.0, 90), FF('nightstand', 0.4, 9.2, 90), FF('wardrobe', 5.6, 8.0, 270),
                     FF('planter', 0.5, 5.5), FF('chair', 5.3, 5.6, 180),
                     FF('wc', 3.8, 12.7, 0), FF('basin', 2.55, 12.5, 90), FF('shower', 2.75, 11.95, 0),
                     FF('bed_double', 4.5, 14.88, 0), FF('desk', 2.56, 14.2, 90)]
            rf_f += [FF('charpai', 2.5, 8.0, 0), FF('clothes_line', 3.6, 5.6, 0), FF('water_tank', 1.1, 13.1, on='mumty_roof'),
                     FF('solar_rack', 4.6, 14.0, 90)]
        else:
            rf_f += [FF('water_tank', 1.1, 13.1, on='mumty_roof'), FF('solar_rack', 4.6, 14.0, 90)]
    # roofs: a 1.15 rail on each party line; units 1+2 and 3+4 keep a 1.0 m opening between them, 2+3 are closed
    for k, xp in enumerate((-6.0, 0.0, 6.0)):
        a, b = (f'u{k + 1}_roof', f'u{k + 2}_roof')
        if xp == 0.0:
            rf_o.append(O(a, b, [xp, 8.15], 6.3, 'y', 'rail', 'Party rail 1.15 (closed: units 2 | 3)'))
        else:
            rf_o += [O(a, b, [xp, 6.25], 2.5, 'y', 'rail', 'Party rail 1.15 with a 1.0 opening (paired units)' if k == 0 else None),
                     O(a, b, [xp, 8.0], 1.0, 'y', 'open', 'Neighbours\' opening 1.0' if k == 0 else None),
                     O(a, b, [xp, 9.9], 2.8, 'y', 'rail')]
        if xp == 0.0:
            rf_o.append(O('u2_roof_b', 'u3_roof_b', [xp, 15.45], 1.1, 'y', 'rail'))
        else:
            rf_o.append(O(f'u{k + 1}_roof_k', f'u{k + 2}_roof_k', [xp, 14.55], 2.9, 'y', 'rail'))
    # compound: fence 1.5 on the street, 1.8 between yards and at the back
    comp.append({"from": [-12.0, 0.0], "to": [12.0, 0.0], "kind": "fence"})
    for xp in (-12.0, -6.0, 0.0, 6.0, 12.0):
        comp += [{"from": [xp, 0.0], "to": [xp, 5.0], "kind": "compound", "h": 1.8},
                 {"from": [xp, 16.0], "to": [xp, 18.5], "kind": "compound", "h": 1.8}]
    comp.append({"from": [-12.0, 18.5], "to": [12.0, 18.5], "kind": "compound", "h": 1.8})
    L['levels'] = [
        level('site', 'Site (street level)', z['site'], site, site_o, (), site_f, marks=marks),
        level('gf', 'Ground floor (+0.45)', z['gf'], gf, gf_o, gf_w, gf_f),
        level('ff', 'First floor (+3.45)', z['ff'], ff, ff_o, ff_w, ff_f),
        level('roof', 'Roof (+6.45)', z['roof'], rf, rf_o, (), rf_f)]
    L['stairs'] = stairs
    L['compound'] = comp
    L['anchors'] = [A('resident_u1', 'ff', (-9.4, 8.0), 'Unit 1 couple (bedroom 1, at the bed)'),
                    A('cook_u1', 'gf', (-7.4, 15.0), 'Unit 1 cooking'), A('otla_u1', 'gf', (-9.0, 5.7), 'Unit 1 evening on the otla'),
                    A('resident_u2', 'ff', (-3.3, 15.4), 'Unit 2 bedroom 2'), A('cook_u2', 'gf', (-4.6, 15.0), 'Unit 2 cooking'),
                    A('wash_u1', 'site', (-11.0, 17.3), 'Unit 1 washing'), A('roof_u1', 'roof', (-8.5, 6.5), 'Kites, drying'),
                    A('neighbours', 'roof', (-6.0, 8.0), 'Neighbours meet at the roof opening'),
                    A('coop_1', 'site', (-11.0, -1.5), 'Co-op arrival'), A('coop_2', 'site', (-5.0, -1.5), 'Co-op arrival'),
                    A('coop_3', 'site', (1.0, -1.5), 'Co-op arrival')]
    L['routes'] = [
        {"agent": "player", "label": "Player: street -> wicket -> otla -> living -> stair -> bedroom 2 -> roof -> unit 2 roof",
         "from": ["site", [-11.0, -1.2]], "via": [["gf", [-8.4, 8.0]], ["ff", [-7.6, 13.5]], ["roof", [-8.5, 10.0]]],
         "to": ["roof", [-4.0, 10.0]]},
        {"agent": "player", "label": "Player: unit 2 front -> kitchen -> back door -> rear yard",
         "from": ["site", [-1.0, -1.2]], "via": [["gf", [-3.0, 8.0]], ["gf", [-4.6, 14.3]]], "to": ["site", [-3.0, 17.6]]},
        {"agent": "npc", "label": "Resident: unit 1 kitchen -> hall -> otla -> wicket -> street",
         "from": ["gf", [-7.4, 14.6]], "via": [["gf", [-8.4, 10.5]], ["gf", [-9.0, 5.7]], ["site", [-11.0, 2.0]]],
         "to": ["site", [-11.0, -1.2]]}]
    L['eye_views'] = [
        ('Eye_Street_Terrace', 'site', (-3.0, -5.4), (-6.0, 8.0, 3.2), 20),
        ('Eye_Unit1_Yard_and_Otla', 'site', (-11.2, 0.8), (-8.5, 6.0, 1.4), 17),
        ('Int_U1_Living', 'gf', (-6.6, 6.7), (-11.4, 9.0, 1.0), 15),
        ('Int_U1_Hall_and_Stair', 'gf', (-7.6, 7.0), (-10.0, 14.5, 1.6), 15),
        ('Int_U1_Kitchen', 'gf', (-6.4, 13.5), (-8.8, 16.0, 1.0), 15),
        ('Int_U1_Bedroom1', 'ff', (-6.5, 9.4), (-11.4, 7.0, 0.8), 15),
        ('Int_U2_Bedroom2', 'ff', (-5.6, 13.4), (-1.0, 15.8, 0.8), 15),
        ('Int_Roofs_and_Opening', 'roof', (-11.4, 5.4), (0.0, 9.0, 1.0), 16)]
    return L


# ================================================================================================ E. arcade block
def arcade_block():
    z = {"site": 0.0, "gf": 0.45, "ff": 4.05, "sf": 7.05, "roof": 10.05}
    H = dict(HOUSE_H, shop_storey=3.6, home_storey=3.0, shutter_head=2.7)
    L = base("Kesar Arcade Block (shops below, flats above)", "E", [-10.0, 0.0, 10.0, 16.0], z, H, "DW3+M1",
             "A G+2 block on the main bazaar: four shops behind a public arcade, a residents' lobby and common stair, "
             "two two-bedroom flats per floor and a shared roof terrace, with a service yard on the back lane. The "
             "arcade and its steps stay inside the plot so the 2.0 m footway is never blocked (Ishaan 2026-12-08).",
             "Spice Arcade (main bazaar by the Old Stepwell)",
             {"street": "south (-y)", "party_walls": ["west x=-10", "east x=+10"], "back_lane": "north (+y)",
              "note": "Built to repeat along the bazaar: no windows on the party walls."},
             "Arcade, shops A and B (open, furnished), shops C and D (shutters down), lobby, stair, every landing and "
             "common balcony, one flat per floor open (first floor west, second floor east), the roof, the yard.",
             "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    SHOPS = (('shopA', 'Shop A: kirana', -10.0, -5.65, True), ('shopB', 'Shop B: cloth', -5.65, -1.3, True),
             ('shopC', 'Shop C (shutter down)', 1.3, 5.65, False), ('shopD', 'Shop D (shutter down)', 5.65, 10.0, False))
    holes = [((a + b) / 2 - 0.65, (a + b) / 2 + 0.65) for _, _, a, b, _ in SHOPS]
    site = [R('carriageway', 'Bazaar street (carriageway)', [-13, -7, 13, -2.0], 'street'),
            R('footway', 'Footway 2.0 (kept clear)', [-13, -2.0, 13, 0.0], 'paving'),
            R('front_steps', '3 steps 0.15 along the arcade', [-10.0, 0.0, 10.0, 0.8], 'paving', stepped=True),
            R('yard', 'Service yard: goods, meters, bins, battery', [-10.0, 10.4, 10.0, 16.0], 'paving'),
            R('back_lane', 'Service lane 4.0', [-13, 16.0, 13, 20.0], 'street')]
    for k, r in enumerate(gaps_x(-10.0, 10.0, 9.6, 10.4, holes)):
        site.append(R(f'yard_s{k}', '', r, 'paving'))
    site_o = [O('carriageway', 'footway', [0, -2.0], 26.0, 'x'), O('footway', 'front_steps', [0, 0.0], 20.0, 'x'),
              O('back_lane', 'yard', [6.0, 16.0], 3.0, 'x', 'gate', 'Service gate 3.0 (opens into the yard)', leaves=2,
                swing='b', head=None)]
    gf = [R('arcade', 'Public arcade 2.4 (colonnade)', [-10.0, 0.8, 10.0, 3.2], 'covered', edge='open'),
          R('lobby', 'Residents lobby', [-1.3, 3.2, 1.3, 5.4], 'circulation'),
          R('stair', 'Common stair', [-1.3, 5.4, 1.3, 9.6], 'stair')]
    gf_o = [O('front_steps', 'arcade', [0, 0.8], 20.0, 'x', 'steps', level_a='site'),
            O('arcade', 'lobby', [0, 3.2], 1.2, 'x', 'door', 'Lobby door 1.2 (two leaves)', leaves=2),
            O('lobby', 'stair', [0.65, 5.4], 1.1, 'x', 'open', 'Stair foot', head=2.1)]
    gf_w, gf_f = [], []
    site_f = [F('bins', [-9.3, 15.4], 180), F('bins', [-8.1, 15.4], 180), F('handcart', [-5.0, 13.0], 90),
              F('meter_board', [-9.86, 12.0], 270, z=1.0), F('meter_board', [-9.86, 13.0], 270, z=1.0),
              F('solar_rack', [8.6, 11.2], 0, note='battery cabinet + inverter'), F('bicycle', [3.0, 15.4], 0),
              F('tap_stand', [-1.0, 15.7], 180), F('tactile_strip', [0.0, -1.0], 90)]
    for k, (sid, label, a, b, open_) in enumerate(SHOPS):
        cx = (a + b) / 2
        st = f'{sid}_steps'
        site.append(R(st, '', [cx - 0.65, 9.6, cx + 0.65, 10.4], 'paving', stepped=True))
        site_o.append(O('yard', st, [cx, 10.4], 1.3, 'x'))
        gf.append(R(sid, label, [a, 3.2, b, 9.6], 'room', use='shop'))
        gf_o += [O('arcade', sid, [cx, 3.2], 3.4, 'x', 'shutter', 'Shutter 3.4 (rolled up)' if k == 0 else
                   ('Shutter 3.4 (down: closed shop)' if k == 2 else None), head=2.7, **({} if open_ else {'down': True})),
                 O(sid, st, [cx, 9.6], 1.0, 'x', 'door', 'Goods door 1.0' if k == 0 else None, level_a='site', swing='a',
                   normally_shut=[not open_])]
        gf_w.append(W([cx - 1.4 if cx < 0 else cx + 1.4, 9.6], 'x', 0.9, 1.8, 2.4, 'vent'))
    gf_f += [F('column', [x, 1.0]) for x in (-9.8, -5.65, -1.3, 1.3, 5.65, 9.8)]
    gf_f += [F('sign_board', [cx, 3.03], 0, z=2.8) for cx in (-7.825, -3.475, 3.475, 7.825)]
    # shop A (kirana): counter at the front, keeper on the gaddi, racks round the walls, sacks
    gf_f += [F('shop_counter', [-6.9, 4.2], 180), F('gaddi', [-6.9, 5.05], 0), F('spice_display', [-9.4, 3.95], 90),
             F('kirana_rack', [-9.63, 6.6], 90), F('kirana_rack', [-6.0, 6.8], 270), F('sack_open', [-8.2, 4.4]),
             F('sack_open', [-8.75, 4.4]), F('sack_stack', [-9.2, 8.2], 0), F('visi_cooler', [-6.0, 8.7], 270),
             F('shelves', [-9.3, 9.25], 180)]
    # shop B (cloth): stacked cloth racks, a garment rail, the gaddi counter for unrolling bolts
    gf_f += [F('cloth_rack', [-5.36, 6.4], 90), F('cloth_rack', [-1.65, 6.4], 270), F('gaddi', [-3.5, 7.2], 0),
             F('shop_counter', [-3.5, 6.0], 180), F('garment_rail', [-4.6, 8.6], 90), F('stool', [-3.5, 5.2])]
    gf_f += [F('meter_board', [-1.16, 4.6], 90, z=1.1), F('voice_box', [0.9, 3.0], 0, z=1.2)]
    levels = [level('site', 'Site (street level)', z['site'], site, site_o, (), site_f),
              level('gf', 'Ground floor: arcade + shops (+0.45, storey 3.6)', z['gf'], gf, gf_o, gf_w, gf_f)]

    def flat(lv, sx, furnished):
        """One two-bedroom flat in the east frame (a = |x|), mirrored to the west for sx = -1."""
        m = sx < 0

        def XR(a, b, ya, yb):
            p, q = sorted((sx * a, sx * b))
            return [p, ya, q, yb]

        def FF(t, a, y, rot=0, **kw):
            return F(t, [sx * a, y], mrot(rot, m), **kw)
        f = f'{lv}_{"w" if m else "e"}'
        rooms = [R(f'{f}_balc', 'Balcony (parapet 1.15)', XR(1.3, 10, 0.8, 3.2), 'covered'),
                 R(f'{f}_living', 'Living + dining', XR(1.3, 6.4, 3.2, 6.6), 'room', use='habitable'),
                 R(f'{f}_bed1', 'Bedroom 1', XR(6.4, 10, 3.2, 6.6), 'room', use='habitable'),
                 R(f'{f}_kitchen', 'Kitchen', XR(1.3, 3.6, 6.6, 9.6), 'room', use='kitchen'),
                 R(f'{f}_bath', 'Bath', XR(3.6, 5.2, 6.6, 9.6), 'wet'),
                 R(f'{f}_lob', 'Lobby', XR(5.2, 6.4, 6.6, 9.6), 'circulation'),
                 R(f'{f}_bed2', 'Bedroom 2', XR(6.4, 10, 6.6, 9.6), 'room', use='habitable')]
        shut = [not furnished]
        ops = [O(f'land_{lv}', f'{f}_living', [sx * 1.3, 4.3], 1.0, 'y', 'door', 'Flat door 1.0' if furnished else None,
                 normally_shut=shut, hinge='min'),
               O(f'{f}_living', f'{f}_balc', [sx * 3.8, 3.2], 1.2, 'x', 'door', leaves=2),
               O(f'{f}_living', f'{f}_bed1', [sx * 6.4, 6.0], 0.9, 'y', 'door', hinge='max'),
               O(f'{f}_living', f'{f}_kitchen', [sx * 2.45, 6.6], 1.2, 'x', 'open', head=2.1),
               O(f'{f}_living', f'{f}_lob', [sx * 5.8, 6.6], 1.0, 'x', 'open', head=2.1),
               O(f'{f}_lob', f'{f}_bath', [sx * 5.2, 7.6], 0.8, 'y', 'door'),
               O(f'{f}_lob', f'{f}_bed2', [sx * 6.4, 7.2], 0.9, 'y', 'door')]
        win = [W([sx * 8.2, 3.2], 'x', 1.5), W([sx * 2.45, 9.6], 'x', 1.2, 1.05, 2.1),
               W([sx * 4.4, 9.6], 'x', 0.6, 1.5, 2.1, 'vent'), W([sx * 8.2, 9.6], 'x', 1.5)]
        fur = []
        if furnished:
            fur = [FF('sofa3', 5.9, 4.3, 270), FF('coffee_table', 4.95, 4.3, 270), FF('wall_screen', 1.4, 5.6, 90, z=1.0),
                   FF('outdoor_table', 3.0, 5.7),
                   FF('chair', 2.45, 5.7, 90), FF('chair', 3.55, 5.7, 270),
                   FF('counter_n', 2.45, 9.18, 0), FF('fridge', 3.18, 8.2, 270),
                   FF('wc', 4.4, 9.12, 0), FF('basin', 3.9, 7.2, 90), FF('shower', 4.65, 7.1, 0),
                   FF('bed_double', 8.85, 4.9, 270), FF('wardrobe', 8.6, 6.24, 0), FF('nightstand', 9.6, 3.85, 0),
                   FF('bed_double', 8.85, 8.3, 270), FF('desk', 7.1, 9.17, 0), FF('chair', 7.1, 8.62, 180),
                   FF('charpai', 6.0, 2.0, 90), FF('planter', 9.5, 1.2), FF('clothes_line', 3.6, 1.2, 0),
                   FF('ac_unit', 9.5, 2.9, 0, z=2.2)]
        return rooms, ops, win, fur

    prev, stair_rooms = 'gf', ['stair']
    for lv, nm, open_side in (('ff', 'First floor: flats (+4.05)', -1), ('sf', 'Second floor: flats (+7.05)', 1)):
        rooms = [R(f'land_{lv}', 'Landing', [-1.3, 3.2, 1.3, 5.4], 'circulation'),
                 R(f'stair_{lv}', 'Stair', [-1.3, 5.4, 1.3, 9.6], 'stair'),
                 R(f'win_{lv}', 'Common balcony', [-1.3, 0.8, 1.3, 3.2], 'covered')]
        ops = [O(stair_rooms[-1], f'stair_{lv}', [0, 7.5], 2.6, 'x', 'stairlink', level_a=prev),
               O(f'stair_{lv}', f'land_{lv}', [0, 5.4], 2.6, 'x', 'open'),
               O(f'land_{lv}', f'win_{lv}', [0, 3.2], 1.2, 'x', 'open', head=2.1)]
        wins, furn = [], [F('planter', [0.0, 1.2], 0)]
        for sx in (-1, 1):
            r, o, w, f = flat(lv, sx, sx == open_side)
            rooms += r; ops += o; wins += w; furn += f
        levels.append(level(lv, nm, z[lv], rooms, ops, wins, furn))
        stair_rooms.append(f'stair_{lv}')
        prev = lv
    rf = [R('mumty', 'Stair cabin (mumty), tanks over', [-1.3, 5.4, 1.3, 9.6], 'stair'),
          R('roof_c', 'Roof landing', [-1.3, 0.8, 1.3, 5.4], 'terrace'),
          R('roof_w', 'Shared roof terrace (drying, sleeping)', [-10.0, 0.8, -1.3, 9.6], 'terrace'),
          R('roof_e', 'Roof terrace: solar, tanks', [1.3, 0.8, 10.0, 9.6], 'terrace')]
    rf_o = [O('stair_sf', 'mumty', [0, 7.5], 2.6, 'x', 'stairlink', level_a='sf'),
            O('mumty', 'roof_c', [-0.65, 5.4], 0.9, 'x', 'door', 'Roof door 0.9', swing='b', hinge='min'),
            O('roof_c', 'roof_w', [-1.3, 3.1], 4.6, 'y', 'open'), O('roof_c', 'roof_e', [1.3, 3.1], 4.6, 'y', 'open')]
    rf_f = [F('water_tank', [0.0, 7.5], 0, on='mumty_roof'),
            F('solar_rack', [4.0, 5.0], 0), F('solar_rack', [6.6, 5.0], 0), F('solar_rack', [4.0, 7.6], 0),
            F('solar_rack', [6.6, 7.6], 0), F('awg_unit', [9.2, 8.8], 0),
            F('clothes_line', [-5.0, 7.5], 0), F('clothes_line', [-5.0, 8.6], 0), F('charpai', [-8.0, 3.0], 0),
            F('charpai', [-6.6, 3.0], 0), F('planter', [-9.5, 1.2], 0)]
    levels.append(level('roof', 'Roof (+10.05)', z['roof'], rf, rf_o, (), rf_f))
    stair_rooms.append('mumty')
    L['levels'] = levels
    L['stairs'] = [stair_spec('common_stair', stair_rooms, ['gf', 'ff', 'sf', 'roof'], [-1.3, 5.4, 1.3, 9.6],
                              note='Common dog-leg 2.6 x 4.2 behind the lobby. Shop storey 3.6 m = 22 risers of 0.164; '
                                   'home storeys 3.0 m = 18 of 0.167; treads 0.27.')]
    L['compound'] = [{"from": [-10.0, 9.6], "to": [-10.0, 16.0], "kind": "compound", "h": 1.8},
                     {"from": [10.0, 9.6], "to": [10.0, 16.0], "kind": "compound", "h": 1.8},
                     {"from": [-10.0, 16.0], "to": [10.0, 16.0], "kind": "compound", "h": 1.8}]
    L['anchors'] = [A('kirana_keeper', 'gf', (-6.9, 5.8), 'Kirana keeper (behind the counter)'),
                    A('kirana_customer', 'gf', (-6.9, 3.5), 'Customer at the kirana counter'),
                    A('cloth_keeper', 'gf', (-3.0, 8.1), 'Cloth seller (on the gaddi)'),
                    A('cloth_customer', 'gf', (-4.4, 5.2), 'Customer at the cloth counter'),
                    A('arcade_1', 'gf', (-3.0, 2.0), 'Arcade: passers-by'), A('arcade_2', 'gf', (4.0, 2.0), 'Arcade: sitting by the closed shop'),
                    A('porter', 'site', (-5.0, 12.0), 'Porter: goods in from the back lane'),
                    A('cook_ff', 'ff', (-2.45, 8.4), 'Cooking (first floor west)'),
                    A('meal_ff', 'ff', (-3.0, 4.9), 'Meal (first floor west)'),
                    A('sleep_sf', 'sf', (7.4, 4.9), 'Sleeping (second floor east)'),
                    A('roof_dry', 'roof', (-5.0, 6.8), 'Drying, sleeping on the roof'),
                    A('coop_1', 'site', (-4.0, -1.0), 'Co-op arrival (footway)'), A('coop_2', 'site', (0.0, -1.0), 'Co-op arrival'),
                    A('coop_3', 'site', (4.0, -1.0), 'Co-op arrival')]
    L['routes'] = [
        {"agent": "player", "label": "Player: footway -> arcade -> lobby -> stair -> both flats' floors -> roof",
         "from": ["site", [0.0, -1.0]], "via": [["gf", [0.0, 2.0]], ["gf", [0.0, 4.2]], ["ff", [-4.0, 4.4]],
                                                ["sf", [4.0, 4.4]]], "to": ["roof", [-5.0, 4.0]]},
        {"agent": "player", "label": "Player: arcade -> kirana -> goods door -> yard -> back lane",
         "from": ["gf", [-7.8, 2.0]], "via": [["gf", [-7.8, 7.0]], ["site", [-7.8, 12.0]]], "to": ["site", [6.0, 18.0]]},
        {"agent": "npc", "label": "Porter: back lane -> yard -> cloth shop goods door -> arcade -> footway",
         "from": ["site", [6.0, 18.0]], "via": [["site", [-3.5, 11.5]], ["gf", [-3.5, 8.6]], ["gf", [-2.4, 4.5]],
                                                ["gf", [-3.5, 2.0]]], "to": ["site", [-3.5, -1.0]]},
        {"agent": "npc", "label": "Resident: first floor west kitchen -> stair -> lobby -> arcade -> kirana",
         "from": ["ff", [-2.45, 8.4]], "via": [["ff", [0.0, 4.2]], ["gf", [0.0, 4.2]], ["gf", [-3.0, 2.0]]],
         "to": ["gf", [-6.9, 3.5]]}]
    L['eye_views'] = [
        ('Eye_Bazaar_Street', 'site', (6.5, -6.2), (-2.0, 5.0, 4.0), 20),
        ('Eye_Under_the_Arcade', 'gf', (9.0, 2.0), (-9.0, 2.0, 1.4), 17),
        ('Int_Kirana_from_the_Shutter', 'gf', (-7.8, 3.3), (-8.0, 9.4, 1.1), 15),
        ('Int_Cloth_Shop', 'gf', (-2.2, 3.4), (-4.6, 9.3, 1.1), 15),
        ('Int_Lobby_and_Stair', 'gf', (-0.6, 3.4), (0.6, 9.4, 1.8), 15),
        ('Int_First_West_Living', 'ff', (-1.6, 4.5), (-6.2, 3.4, 1.0), 15),
        ('Int_First_West_Kitchen', 'ff', (-2.4, 6.9), (-2.4, 9.6, 1.0), 15),
        ('Int_Second_East_Bedroom', 'sf', (6.8, 6.2), (9.6, 3.6, 0.8), 15),
        ('Int_Roof_Terrace', 'roof', (-9.4, 1.2), (6.0, 8.0, 1.2), 16),
        ('Eye_Service_Yard', 'site', (6.0, 15.6), (-4.0, 9.6, 2.0), 18)]
    return L


# ================================================================================================ F. pol khadki
def pol_khadki():
    z = {"site": 0.0, "gf": 0.45, "ff": 3.45, "roof": 6.45}
    HW = 16.0 / 3
    L = base("Kesar Pol Khadki (three pol houses round a gated court)", "F", [-8.0, 0.0, 8.0, 20.0], z,
             dict(HOUSE_H, pitched_roof_rise=1.0), "DW2",
             "The old core round the Old Stepwell: a lane gate (khadki) into a small shared court with a bird feeder "
             "(chabutro) and a hand pump, and three narrow, deep pol houses on it, each following otla - delo - chowk - "
             "parsal - ordo / rasodu, with a first-floor agashi (open terrace) at the back that runs across all three. "
             "Houses 1 and 3 have clay-tiled roofs front and back; house 2 has a flat roof terrace (Ishaan 2026-12-08: "
             "pol roofs tiled, some flat).",
             "Old core round the Old Stepwell",
             {"street": "south (-y)", "party_walls": ["west x=-8", "east x=+8"],
              "note": "Backs onto other pols at y = 20: no windows there; light from the court and each chowk."},
             "Gate, court, all three otlas and the agashis; house 2 fully open and furnished; houses 1 and 3 complete "
             "inside with their doors shut (scenery, openable later).",
             "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    holes = [(-8.0 + i * HW + HW / 2 - 0.75, -8.0 + i * HW + HW / 2 + 0.75) for i in range(3)]
    site = [R('street', 'Pol lane (gali) 3.0', [-11, -3.0, 11, 0], 'street'),
            R('court', 'Khadki court: chabutro, hand pump', [-8.0, 0.0, 8.0, 6.2], 'paving')]
    for k, r in enumerate(gaps_x(-8.0, 8.0, 6.2, 7.0, holes)):
        site.append(R(f'court_s{k}', '', r, 'paving'))
    site_o = [O('street', 'court', [0, 0], 1.8, 'x', 'gate', 'Khadki gate 1.8 (double, opens inward)', leaves=2,
                swing='b', head=None)]
    site_f = [F('chabutro', [-4.0, 3.6]), F('hand_pump', [4.5, 3.4]), F('bench', [-6.9, 1.0], 90),
              F('planter', [7.5, 0.5]), F('bicycle', [6.9, 2.0], 90), F('tactile_strip', [0.0, -1.5], 90)]
    gf, gf_o, gf_w, gf_f, ff, ff_o, ff_w, ff_f, rf, rf_o, rf_f, stairs, cans = ([] for _ in range(13))
    for i in range(3):
        x0 = -8.0 + i * HW
        h, open_, flat_roof = f'h{i + 1}', i == 1, i == 1
        SX = HW - 2.4                                  # the stair's west side

        def XR(a, b, ya, yb):
            return [x0 + a, ya, x0 + b, yb]

        def XA(a):
            return x0 + a

        def FF(t, a, y, rot=0, **kw):
            return F(t, [x0 + a, y], rot, **kw)
        shut = [not open_]
        site.append(R(f'{h}_steps', '3 steps 0.15' if i == 0 else '', XR(HW / 2 - 0.75, HW / 2 + 0.75, 6.2, 7.0), 'paving',
                      stepped=True))
        site_o.append(O('court', f'{h}_steps', [XA(HW / 2), 6.2], 1.5, 'x'))
        gf += [R(f'{h}_otla', 'Otla' if i == 0 else '', XR(0, HW, 7.0, 8.2), 'covered', edge='open'),
               R(f'{h}_delo', 'Delo (entry)' if i == 0 else '', XR(0, HW, 8.2, 9.6), 'circulation'),
               R(f'{h}_gal', 'Gallery' if i == 0 else '', XR(0, 1.2, 9.6, 13.2), 'circulation'),
               R(f'{h}_chowk', 'Chowk (open to the sky)' if i == 0 else '', XR(1.2, SX, 9.6, 13.2), 'court'),
               R(f'{h}_stair', 'Stair' if i == 0 else '', XR(SX, HW, 9.6, 13.2), 'stair'),
               R(f'{h}_parsal', 'Parsal (family hall)' if i == 0 else '', XR(0, HW, 13.2, 16.0), 'room', use='habitable'),
               R(f'{h}_ordo', 'Ordo (inner room)' if i == 0 else '', XR(0, 2.8, 16.0, 20.0), 'room', use='habitable'),
               R(f'{h}_rasodu', 'Rasodu (kitchen)' if i == 0 else '', XR(2.8, HW, 16.0, 18.0), 'room', use='kitchen'),
               R(f'{h}_bath', 'Bath' if i == 0 else '', XR(2.8, HW, 18.0, 20.0), 'wet')]
        gf_o += [O(f'{h}_steps', f'{h}_otla', [XA(HW / 2), 7.0], 1.5, 'x', 'steps', level_a='site'),
                 O(f'{h}_otla', f'{h}_delo', [XA(1.6), 8.2], 1.0, 'x', 'door', 'Carved door 1.0' if i == 0 else None,
                   normally_shut=shut),
                 O(f'{h}_delo', f'{h}_gal', [XA(0.6), 9.6], 1.0, 'x', 'open', head=2.1),
                 O(f'{h}_delo', f'{h}_chowk', [XA((1.2 + SX) / 2), 9.6], 1.5, 'x', 'open', head=2.1),
                 O(f'{h}_delo', f'{h}_stair', [XA(HW - 0.6), 9.6], 1.0, 'x', 'open', 'Stair foot' if i == 0 else None, head=2.1),
                 O(f'{h}_gal', f'{h}_chowk', [XA(1.2), 11.4], 3.2, 'y', 'open', 'Gallery open to the chowk' if i == 0 else None,
                   head=2.4),
                 O(f'{h}_gal', f'{h}_parsal', [XA(0.6), 13.2], 1.0, 'x', 'open', head=2.1),
                 O(f'{h}_chowk', f'{h}_parsal', [XA((1.2 + SX) / 2), 13.2], 1.5, 'x', 'open', head=2.1),
                 O(f'{h}_parsal', f'{h}_ordo', [XA(1.4), 16.0], 0.9, 'x', 'door'),
                 O(f'{h}_parsal', f'{h}_rasodu', [XA(4.0), 16.0], 0.9, 'x', 'door'),
                 O(f'{h}_rasodu', f'{h}_bath', [XA(4.0), 18.0], 0.8, 'x', 'door')]
        gf_w += [W([XA(3.8), 8.2], 'x', 1.0, 0.9, 2.1, 'jali')]
        ff += [R(f'{h}_front', 'Front room (jharokha)' if i == 0 else '', XR(0, SX, 7.0, 9.6), 'room', use='habitable'),
               R(f'{h}_land', 'Landing' if i == 0 else '', XR(SX, HW, 7.0, 9.6), 'circulation'),
               R(f'{h}_stair_ff', 'Stair' if i == 0 else '', XR(SX, HW, 9.6, 13.2), 'stair'),
               R(f'{h}_gal_ff', 'Gallery (rail 1.15)' if i == 0 else '', XR(0, 1.2, 9.6, 13.2), 'circulation'),
               R(f'{h}_void', '', XR(1.2, SX, 9.6, 13.2), 'void', walk=False),
               R(f'{h}_meda', 'Meda (upper room)' if i == 0 else '', XR(0, HW, 13.2, 16.0), 'room', use='habitable'),
               R(f'{h}_agashi', 'Agashi (open terrace, runs across all three)' if i == 0 else '', XR(0, HW, 16.0, 20.0),
                 'terrace')]
        ff_o += [O(f'{h}_stair', f'{h}_stair_ff', [XA(HW - 1.2), 11.4], 2.4, 'x', 'stairlink', level_a='gf'),
                 O(f'{h}_stair_ff', f'{h}_land', [XA(HW - 1.2), 9.6], 2.4, 'x', 'open'),
                 O(f'{h}_land', f'{h}_front', [XA(SX), 8.0], 0.9, 'y', 'door'),
                 O(f'{h}_front', f'{h}_gal_ff', [XA(0.6), 9.6], 0.9, 'x', 'door'),
                 O(f'{h}_gal_ff', f'{h}_void', [XA(1.2), 11.4], 3.6, 'y', 'rail', 'Rail 1.15 over the chowk' if i == 0 else None),
                 O(f'{h}_gal_ff', f'{h}_meda', [XA(0.6), 13.2], 0.9, 'x', 'door'),
                 O(f'{h}_meda', f'{h}_agashi', [XA(2.6), 16.0], 1.0, 'x', 'door', 'Agashi door 1.0' if i == 0 else None)]
        ff_w += [W([XA(1.47), 7.0], 'x', 1.6, 0.45, 2.1, 'window'), W([XA(HW - 1.2), 7.0], 'x', 0.9),
                 W([XA((1.2 + SX) / 2), 9.6], 'x', 1.0), W([XA((1.2 + SX) / 2), 13.2], 'x', 1.2),
                 W([XA(4.3), 16.0], 'x', 1.0)]
        stair_rooms, stair_levels = [f'{h}_stair', f'{h}_stair_ff'], ['gf', 'ff']
        if flat_roof:
            rf += [R(f'{h}_mumty', 'Stair cabin', XR(SX, HW, 9.6, 13.2), 'stair'),
                   R(f'{h}_roof_f', 'Flat roof terrace', XR(0, HW, 7.0, 9.6), 'terrace'),
                   R(f'{h}_roof_g', '', XR(0, 1.2, 9.6, 13.2), 'terrace'),
                   R(f'{h}_rvoid', '', XR(1.2, SX, 9.6, 13.2), 'void', walk=False),
                   R(f'{h}_roof_b', 'Roof over the meda', XR(0, HW, 13.2, 16.0), 'terrace')]
            rf_o += [O(f'{h}_stair_ff', f'{h}_mumty', [XA(HW - 1.2), 11.4], 2.4, 'x', 'stairlink', level_a='ff'),
                     O(f'{h}_mumty', f'{h}_roof_f', [XA(HW - 1.8), 9.6], 0.9, 'x', 'door', 'Roof door 0.9', swing='b', hinge='max'),
                     O(f'{h}_roof_f', f'{h}_roof_g', [XA(0.6), 9.6], 1.2, 'x', 'open'),
                     O(f'{h}_roof_g', f'{h}_roof_b', [XA(0.6), 13.2], 1.2, 'x', 'open')]
            stair_rooms.append(f'{h}_mumty'); stair_levels.append('roof')
        else:                                          # closed roof space under the tiles (not walkable)
            rf += [R(f'{h}_loft_f', '', XR(0, HW, 7.0, 9.6), 'loft', walk=False),
                   R(f'{h}_loft_g', '', XR(0, 1.2, 9.6, 13.2), 'loft', walk=False),
                   R(f'{h}_rvoid', '', XR(1.2, SX, 9.6, 13.2), 'void', walk=False),
                   R(f'{h}_loft_s', '', XR(SX, HW, 9.6, 13.2), 'loft', walk=False),
                   R(f'{h}_loft_b', '', XR(0, HW, 13.2, 16.0), 'loft', walk=False)]
            for part, ya, yb in (('front', 7.0, 9.6), ('back', 13.2, 16.0)):
                cans.append({"id": f'{h}_tiles_{part}', "label": f'House {i + 1}: clay-tiled roof ({part})', "level": "ff",
                             "rect": XR(0, HW, ya, yb), "soffit": 3.0, "kind": "tiled_roof", "rise": 1.0, "posts": []})
        stairs.append(stair_spec(f'{h}_stair', stair_rooms, stair_levels, XR(SX, HW, 9.6, 13.2),
                                 note='Dog-leg 2.4 x 3.6 beside the chowk; 18 risers of 0.167, treads 0.27.' if i == 1 else ''))
        if open_:
            gf_f += [FF('bench', 4.2, 7.85, 0), FF('planter', 0.5, 7.4), FF('shoe_cabinet', 0.45, 8.9, 90),
                     FF('swing', 3.6, 14.6, 0), FF('rug', 2.6, 14.4, 0), FF('pooja_shelf', HW - 0.2, 14.0, 270, z=1.2),
                     FF('floor_cushion', 1.0, 14.0), FF('tulsi', 2.07, 11.4),
                     FF('bed_double', 1.4, 18.85, 0), FF('almirah_steel', 0.37, 16.9, 90), FF('trunk_box', 2.45, 16.8, 90),
                     FF('stove_platform', 4.95, 17.15, 270), FF('matka_stand', 3.2, 17.6),
                     FF('wc', 5.0, 19.55, 0), FF('shower', 3.5, 19.3, 0), FF('basin', 3.1, 18.6, 90)]
            ff_f += [FF('charpai', 1.2, 8.9, 90), FF('floor_cushion', 0.8, 7.6),
                     FF('bed_double', 3.9, 14.85, 0), FF('wardrobe', 0.42, 14.9, 90),
                     FF('clothes_line', 2.6, 18.6, 0), FF('charpai', 1.0, 18.2, 0), FF('tulsi', 4.5, 17.0)]
            rf_f += [FF('water_tank', HW - 1.2, 11.4, on='mumty_roof'), FF('charpai', 4.6, 8.1, 0),
                     FF('clothes_line', 2.6, 14.6, 0)]
        else:
            gf_f += [FF('bench', 4.2, 7.85, 0)] if i == 0 else [FF('planter', 4.6, 7.5), FF('planter', 0.5, 7.5)]
            ff_f += [FF('clothes_line', 2.6, 18.6, 0), FF('planter', 4.8, 19.4)]
    L['levels'] = [
        level('site', 'Lane, gate and khadki court (street level)', z['site'], site, site_o, (), site_f),
        level('gf', 'Ground floor (+0.45)', z['gf'], gf, gf_o, gf_w, gf_f),
        level('ff', 'First floor + agashi (+3.45)', z['ff'], ff, ff_o, ff_w, ff_f),
        level('roof', 'Roof (+6.45): house 2 flat, houses 1 and 3 tiled', z['roof'], rf, rf_o, (), rf_f)]
    L['stairs'] = stairs
    L['canopies'] = cans + [{"id": "khadki", "label": "Khadki gateway roof", "level": "site", "rect": [-1.3, 0.0, 1.3, 1.6],
                             "soffit": 2.7, "kind": "slab", "posts": [[-1.2, 0.12], [1.2, 0.12], [-1.2, 1.48], [1.2, 1.48]]}]
    L['compound'] = [{"from": [-8.0, 0.0], "to": [8.0, 0.0], "kind": "compound", "h": 1.5},
                     {"from": [-8.0, 0.0], "to": [-8.0, 7.0], "kind": "compound", "h": 1.8},
                     {"from": [8.0, 0.0], "to": [8.0, 7.0], "kind": "compound", "h": 1.8}]
    x2 = -8.0 + HW
    L['anchors'] = [A('otla_sit', 'gf', (x2 + 4.2, 7.4), 'Evening on the otla bench'),
                    A('cook', 'gf', (x2 + 4.3, 17.15), 'Cooking (rasodu)'),
                    A('sleep', 'gf', (x2 + 1.4, 17.5), 'Elder sleeps (ordo)'),
                    A('prayer', 'gf', (x2 + 4.75, 13.8), 'Prayer (parsal)'),
                    A('swing', 'gf', (x2 + 3.6, 15.3), 'On the swing (parsal)'),
                    A('agashi', 'ff', (x2 + 2.6, 17.5), 'Agashi: drying, talk across the terraces'),
                    A('feed_birds', 'site', (-4.0, 2.7), 'Feeding birds at the chabutro'),
                    A('pump', 'site', (4.5, 2.6), 'Water at the hand pump'),
                    A('coop_1', 'site', (-3.0, -1.5), 'Co-op arrival (lane)'), A('coop_2', 'site', (0.0, -1.5), 'Co-op arrival'),
                    A('coop_3', 'site', (3.0, -1.5), 'Co-op arrival')]
    L['routes'] = [
        {"agent": "player", "label": "Player: lane -> khadki -> court -> house 2 delo -> chowk -> stair -> front room -> meda -> roof",
         "from": ["site", [0.0, -1.5]], "via": [["site", [0.0, 4.0]], ["gf", [x2 + 1.6, 9.0]], ["gf", [x2 + 2.07, 10.4]],
                                                ["ff", [x2 + 1.8, 7.8]], ["ff", [x2 + 1.7, 14.0]]],
         "to": ["roof", [x2 + 3.2, 8.0]]},
        {"agent": "player", "label": "Player: house 2 agashi -> across to house 1's agashi",
         "from": ["ff", [x2 + 2.6, 17.5]], "via": [], "to": ["ff", [-5.3, 17.5]]},
        {"agent": "npc", "label": "Resident: rasodu -> parsal -> chowk -> delo -> otla -> court -> lane",
         "from": ["gf", [x2 + 4.3, 17.15]], "via": [["gf", [x2 + 3.7, 14.5]], ["gf", [x2 + 1.6, 9.0]], ["site", [0.0, 4.0]]],
         "to": ["site", [0.0, -1.5]]}]
    L['eye_views'] = [
        ('Eye_Pol_Lane_and_Khadki', 'site', (3.5, -2.6), (0.0, 5.0, 2.5), 20),
        ('Eye_Khadki_Court', 'site', (-6.8, 0.8), (2.0, 8.0, 3.0), 17),
        ('Int_H2_Delo_to_Chowk', 'gf', (x2 + 0.5, 8.5), (x2 + 2.2, 13.0, 1.6), 15),
        ('Int_H2_Chowk_Looking_Up', 'gf', (x2 + 2.2, 9.9), (x2 + 2.0, 12.8, 4.5), 15),
        ('Int_H2_Parsal_Swing', 'gf', (x2 + 0.4, 13.5), (x2 + 4.0, 15.6, 1.0), 15),
        ('Int_H2_Rasodu', 'gf', (x2 + 3.1, 16.3), (x2 + 5.0, 17.6, 0.9), 15),
        ('Int_H2_Front_Room_Jharokha', 'ff', (x2 + 2.6, 9.3), (x2 + 0.6, 7.0, 1.0), 15),
        ('Int_H2_Meda', 'ff', (x2 + 0.5, 13.5), (x2 + 4.3, 15.8, 0.8), 15),
        ('Int_Agashi_Terraces', 'ff', (7.6, 19.6), (-7.0, 16.5, 1.0), 16),
        ('Int_H2_Roof_and_Tiled_Roofs', 'roof', (x2 + 5.0, 7.3), (-7.0, 12.0, 1.0), 16)]
    return L


# ================================================================================================ G. mill chawl
def mill_chawl():
    z = {"site": 0.0, "gf": 0.45, "ff": 3.45, "sf": 6.45, "roof": 9.45}
    UW, NU, Y0 = 3.6, 6, 4.0
    YE = Y0 + NU * UW                                   # 25.6, the north end of the bars
    L = base("Kesar Mill Chawl (workers' tenement round a court)", "G", [-13.0, 0.0, 13.0, 32.5], z, dict(HOUSE_H),
             "DW2",
             "Two G+2 bars of one-room homes facing each other across a long shared court, 1.5 m galleries along the "
             "court (Ishaan 2026-12-08), a stair at the north end of each bar, a shared wash and toilet block between "
             "them and a common roof: the Mill tenements of south-west Kesar, home to the city's poorest NPCs "
             "(36 homes).",
             "Mill tenements (south-west Kesar)",
             {"street": "south (-y)", "detached": True, "service": "rear service strip, sweeper door from the wash block"},
             "Gate, front yard, court, every gallery, both stairs, the wash block and the roof; three homes open and "
             "furnished (one per floor: ground W1, first E3, second W5), the other 33 complete with their doors shut.",
             "v1 Phase 2 (detailed layout; Phase 1 approved 2026-12-08)")
    OPEN = {('gf', 'w', 0), ('ff', 'e', 2), ('sf', 'w', 4)}
    site = [R('street', 'Street', [-16, -6, 16, 0], 'street'),
            R('front_yard', 'Front yard: bicycles, tap', [-13, 0, 13, 3.2], 'paving'),
            R('court', 'Shared court 8.0 x 21.6', [-4.0, Y0, 4.0, 22.6], 'paving'),
            R('court_n1', '', [-3.2, 22.6, 3.2, 24.1], 'paving'),
            R('court_n2', '', [-4.0, 24.1, 4.0, 24.8], 'paving'),
            R('wsteps', '', [-0.75, 24.8, 0.75, 25.6], 'paving', stepped=True),
            R('court_n3', '', [-4.0, 24.8, -0.75, 25.6], 'paving'), R('court_n4', '', [0.75, 24.8, 4.0, 25.6], 'paving'),
            R('sw_steps', '', [-0.75, 29.3, 0.75, 30.1], 'paving', stepped=True),
            R('svc_w', '', [-4.0, 29.3, -0.75, 30.1], 'paving'), R('svc_e', '', [0.75, 29.3, 4.0, 30.1], 'paving'),
            R('svc_pass', 'Service passage', [-4.0, 30.1, 4.0, 30.8], 'paving'),
            R('rear_strip', 'Rear service strip', [-13, 30.8, 13, 32.5], 'paving')]
    for k, r in enumerate(gaps_x(-13.0, 13.0, 3.2, Y0, [(-5.5, -4.0), (4.0, 5.5)])):
        site.append(R(f'yard_s{k}', '', r, 'paving'))
    site_o = [O('street', 'front_yard', [0, 0], 3.0, 'x', 'gate', 'Chawl gate 3.0 (double, opens inward)', leaves=2,
                swing='b', head=None)]
    site_f = [F('bicycle', [-10.0, 1.5], 0), F('bicycle', [-8.0, 1.5], 0), F('bicycle', [9.0, 1.5], 0),
              F('tap_stand', [11.6, 2.8], 0), F('charpai', [-2.0, 10.0], 0), F('bench', [2.6, 14.0], 90),
              F('tap_stand', [-2.5, 21.0], 0), F('clothes_line', [0.0, 7.0], 0), F('clothes_line', [0.0, 17.0], 0),
              F('planter', [3.4, 4.6]), F('bins', [-12.2, 31.7], 180), F('bins', [12.2, 31.7], 180)]
    levels = [level('site', 'Site (street level)', z['site'], site, site_o, (), site_f)]
    gfw_f = []
    stair_rooms = {'w': [], 'e': []}
    for lv in ('gf', 'ff', 'sf'):
        rooms, ops, wins, furn = [], [], [], []
        if lv == 'gf':
            rooms.append(R('wash', 'Wash + toilet block (shared)', [-4.0, YE, 4.0, 29.3], 'wet'))
            ops += [O('wsteps', 'wash', [0, YE], 1.0, 'x', 'door', 'Wash block door 1.0', level_a='site', swing='b'),
                    O('wash', 'sw_steps', [0, 29.3], 0.9, 'x', 'door', 'Sweeper door 0.9', level_a='site', swing='a')]
            wins += [W([-1.2, 29.3], 'x', 0.6, 1.6, 2.2, 'vent'), W([1.2, 29.3], 'x', 0.6, 1.6, 2.2, 'vent')]
            furn += [F('tap_stand', [-2.5, 26.05], 180), F('tap_stand', [2.5, 26.05], 180),
                     F('wc', [-3.3, 28.85], 0), F('wc', [-2.3, 28.85], 0), F('wc', [2.3, 28.85], 0), F('wc', [3.3, 28.85], 0)]
        elif lv == 'ff':
            rooms += [R('void_ff', '', [-4.0, Y0, 4.0, YE], 'void', walk=False),
                      R('wash_roof', '', [-4.0, YE, 4.0, 29.3], 'loft', walk=False)]
        else:
            rooms.append(R('void_sf', '', [-4.0, Y0, 4.0, YE], 'void', walk=False))
        for side, sx in (('w', -1), ('e', 1)):
            m = sx < 0

            def XR(a, b, ya, yb):
                p, q = sorted((sx * a, sx * b))
                return [p, ya, q, yb]

            def FF(t, a, y, rot=0, **kw):
                return F(t, [sx * a, y], mrot(rot, m), **kw)
            g, ld, st = f'{lv}_gal_{side}', f'{lv}_land_{side}', f'{lv}_stair_{side}'
            lbl = side == 'w'
            if lv == 'gf':
                rooms.append(R(g, 'Gallery 1.5 (plinth edge)' if lbl else '', XR(4.0, 5.5, Y0, YE), 'covered', edge='open'))
                site += [R(f'fsteps_{side}', '', XR(4.0, 5.5, 3.2, Y0), 'paving', stepped=True),
                         R(f'csteps_{side}', '', XR(3.2, 4.0, 22.6, 24.1), 'paving', stepped=True),
                         R(f'yard_n_{side}', 'Drying yard' if lbl else '', XR(6.6, 13.0, YE, 30.8), 'paving')]
                ops += [O(f'fsteps_{side}', g, [sx * 4.75, Y0], 1.5, 'x', 'steps', level_a='site'),
                        O(f'csteps_{side}', g, [sx * 4.0, 23.35], 1.5, 'y', 'steps', level_a='site'),
                        O(ld, st, [sx * 4.65, 27.1], 1.1, 'x', 'open', 'Stair foot' if lbl else None, head=2.1)]
            else:
                rooms.append(R(g, 'Gallery 1.5 (parapet 1.15)' if lbl else '', XR(4.0, 5.5, Y0, YE), 'covered'))
                prev = 'gf' if lv == 'ff' else 'ff'
                ops += [O(f'{prev}_stair_{side}', st, [sx * 5.3, 28.95], 2.6, 'x', 'stairlink', level_a=prev),
                        O(st, ld, [sx * 5.3, 27.1], 2.6, 'x', 'open')]
            rooms += [R(ld, 'Landing' if lbl else '', XR(4.0, 6.6, YE, 27.1), 'circulation'),
                      R(st, 'Stair' if lbl else '', XR(4.0, 6.6, 27.1, 30.8), 'stair')]
            ops.append(O(g, ld, [sx * 4.75, YE], 1.5, 'x', 'open', head=2.1))
            stair_rooms[side].append(st)
            for k in range(NU):
                ya, yb = Y0 + k * UW, Y0 + (k + 1) * UW
                u = f'{lv}_{side}{k + 1}'
                open_ = (lv, side, k) in OPEN
                first = k == 0 and lbl
                rooms += [R(f'{u}_room', 'Room 4.5 x 3.6' if first else ('Home (open)' if open_ else ''), XR(5.5, 10.0, ya, yb),
                            'room', use='habitable'),
                          R(f'{u}_kit', 'Kitchenette 3.0 x 3.6' if first else '', XR(10.0, 13.0, ya, yb), 'room', use='kitchen')]
                ops += [O(g, f'{u}_room', [sx * 5.5, ya + 1.8], 0.9, 'y', 'door', normally_shut=[not open_], hinge='min'),
                        O(f'{u}_room', f'{u}_kit', [sx * 10.0, ya + 1.8], 1.0, 'y', 'open', head=2.1)]
                wins += [W([sx * 5.5, ya + 0.7], 'y', 0.9), W([sx * 13.0, ya + 1.8], 'y', 1.0, 1.05, 2.1)]
                if open_:
                    furn += [FF('mat_bed', 8.4, ya + 0.6, 90), FF('almirah_steel', 6.9, yb - 0.37, 0),
                             FF('trunk_box', 9.2, yb - 0.32, 0), FF('floor_cushion', 8.0, ya + 2.2),
                             FF('pooja_shelf', 7.8, yb - 0.13, 0, z=1.3),
                             FF('stove_platform', 12.55, ya + 1.8, 270), FF('matka_stand', 10.5, ya + 0.4),
                             FF('stool', 11.0, ya + 2.9)]
            if lv != 'gf':
                furn += [FF('planter', 4.3, Y0 + 0.4)]
        names = {'gf': 'Ground floor (+0.45)', 'ff': 'First floor (+3.45)', 'sf': 'Second floor (+6.45)'}
        levels.append(level(lv, names[lv], z[lv], rooms, ops, wins, furn))
    rf, rf_o, rf_f, stairs = [], [], [], []
    for side, sx in (('w', -1), ('e', 1)):
        def XR(a, b, ya, yb):
            p, q = sorted((sx * a, sx * b))
            return [p, ya, q, yb]
        lbl = side == 'w'
        rf += [R(f'mumty_{side}', 'Stair cabin' if lbl else '', XR(4.0, 6.6, 27.1, 30.8), 'stair'),
               R(f'rland_{side}', '', XR(4.0, 6.6, YE, 27.1), 'terrace'),
               R(f'roof_{side}', 'Common roof (drying, summer sleeping)' if lbl else '', XR(4.0, 13.0, Y0, YE), 'terrace')]
        rf_o += [O(f'sf_stair_{side}', f'mumty_{side}', [sx * 5.3, 28.95], 2.6, 'x', 'stairlink', level_a='sf'),
                 O(f'mumty_{side}', f'rland_{side}', [sx * 5.9, 27.1], 0.9, 'x', 'door', 'Roof door 0.9' if lbl else None,
                   swing='b'),
                 O(f'rland_{side}', f'roof_{side}', [sx * 5.3, YE], 2.6, 'x', 'open')]
        rf_f += [F('water_tank', [sx * 5.3, 28.95], 0, on='mumty_roof')]
        stairs.append(stair_spec(f'stair_{side}', stair_rooms[side] + [f'mumty_{side}'], ['gf', 'ff', 'sf', 'roof'],
                                 XR(4.0, 6.6, 27.1, 30.8), first='east' if side == 'w' else 'west',
                                 note='Dog-leg 2.6 x 3.7 at the north end of the bar; 18 risers of 0.167, treads 0.27.'
                                 if lbl else ''))
    rf_f += [F('clothes_line', [-8.5, 8.0], 0), F('clothes_line', [-8.5, 10.0], 0), F('clothes_line', [-8.5, 12.0], 0),
             F('charpai', [-10.5, 18.0], 0), F('charpai', [-8.8, 18.0], 0), F('mat_bed', [-6.6, 20.0], 0),
             F('solar_rack', [8.5, 8.0], 0), F('solar_rack', [8.5, 10.0], 0), F('solar_rack', [11.0, 8.0], 0),
             F('solar_rack', [11.0, 10.0], 0), F('clothes_line', [8.5, 18.0], 0)]
    levels.append(level('roof', 'Roof (+9.45)', z['roof'], rf, rf_o, (), rf_f))
    L['levels'] = levels
    L['stairs'] = stairs
    L['compound'] = [{"from": [-13.0, 0.0], "to": [13.0, 0.0], "kind": "fence"},
                     {"from": [-13.0, 0.0], "to": [-13.0, Y0], "kind": "compound", "h": 1.8},
                     {"from": [13.0, 0.0], "to": [13.0, Y0], "kind": "compound", "h": 1.8},
                     {"from": [-13.0, YE], "to": [-13.0, 32.5], "kind": "compound", "h": 1.8},
                     {"from": [13.0, YE], "to": [13.0, 32.5], "kind": "compound", "h": 1.8},
                     {"from": [-13.0, 32.5], "to": [13.0, 32.5], "kind": "compound", "h": 1.8}]
    L['anchors'] = [A('home_w1', 'gf', (-7.5, 5.8), 'Home W1 (ground): family'), A('cook_w1', 'gf', (-11.8, 5.8), 'Cooking W1'),
                    A('home_e3', 'ff', (7.5, 13.0), 'Home E3 (first): family'), A('home_w5', 'sf', (-7.5, 20.2), 'Home W5 (second)'),
                    A('court_talk', 'site', (-2.0, 11.4), 'Court: elders on the charpai'),
                    A('tap', 'site', (-2.5, 20.5), 'Court tap: filling pots'),
                    A('wash', 'gf', (2.5, 26.7), 'Wash block'),
                    A('gallery_talk', 'ff', (4.75, 14.0), 'Neighbours on the first-floor gallery'),
                    A('roof_dry', 'roof', (-6.5, 10.0), 'Drying clothes on the roof'),
                    A('coop_1', 'site', (-3.0, -1.5), 'Co-op arrival'), A('coop_2', 'site', (0.0, -1.5), 'Co-op arrival'),
                    A('coop_3', 'site', (3.0, -1.5), 'Co-op arrival')]
    L['routes'] = [
        {"agent": "player", "label": "Player: street -> gate -> west gallery -> stair -> first and second galleries -> roof",
         "from": ["site", [0.0, -1.5]], "via": [["site", [-4.75, 2.0]], ["gf", [-4.75, 10.0]], ["gf", [-4.75, 26.3]],
                                                ["ff", [-4.75, 14.0]], ["sf", [-4.75, 20.0]]], "to": ["roof", [-9.0, 15.0]]},
        {"agent": "player", "label": "Player: east gallery -> court steps -> court -> wash block",
         "from": ["gf", [4.75, 8.0]], "via": [["site", [0.0, 23.3]]], "to": ["gf", [2.0, 27.0]]},
        {"agent": "npc", "label": "Resident: home W5 (second floor) -> gallery -> stair -> court -> gate -> street",
         "from": ["sf", [-7.5, 20.2]], "via": [["sf", [-4.75, 20.0]], ["gf", [-4.75, 24.0]], ["site", [-2.0, 15.0]],
                                               ["site", [0.0, 2.0]]], "to": ["site", [0.0, -1.5]]}]
    L['eye_views'] = [
        ('Eye_Chawl_Street', 'site', (7.0, -5.5), (0.0, 12.0, 4.0), 20),
        ('Eye_Court_Length', 'site', (0.0, 4.6), (0.0, 25.0, 3.5), 17),
        ('Int_GF_Gallery', 'gf', (-4.75, 4.4), (-4.75, 25.0, 1.2), 17),
        ('Int_Home_W1', 'gf', (-5.9, 6.9), (-12.6, 4.4, 0.9), 15),
        ('Int_Home_W1_Kitchenette', 'gf', (-9.6, 6.3), (-12.8, 5.6, 0.9), 15),
        ('Int_FF_Gallery_and_Rail', 'ff', (4.75, 25.0), (3.0, 4.5, 0.8), 17),
        ('Int_Home_E3', 'ff', (5.9, 13.9), (12.6, 11.5, 0.9), 15),
        ('Int_Home_W5', 'sf', (-5.9, 21.1), (-12.6, 18.6, 0.9), 15),
        ('Int_Wash_Block', 'gf', (0.0, 25.9), (-3.0, 29.0, 0.8), 15),
        ('Int_Common_Roof', 'roof', (-12.4, 4.6), (-5.0, 24.0, 1.0), 16)]
    return L


TYPES = (('D_ShopHouse', shop_house), ('B_TwoBedHouse', two_bed), ('C_RowHouses', row_houses),
         ('E_ArcadeBlock', arcade_block), ('F_PolKhadki', pol_khadki), ('G_MillChawl', mill_chawl))
if __name__ == '__main__':
    for folder, fn in TYPES:
        L = fn()
        p = root / folder / 'PLANS'
        p.mkdir(parents=True, exist_ok=True)
        (p / 'layout.json').write_text(json.dumps(L, indent=1))
        print(folder, sum(len(lv['rooms']) for lv in L['levels']), 'spaces',
              sum(len(lv['furniture']) for lv in L['levels']), 'furniture')
