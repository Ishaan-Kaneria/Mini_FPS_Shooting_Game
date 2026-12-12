"""Write the schematic layouts of the proposed Kesar building set (Phase 1 of the blender-asset-creator workflow).

    python3 Tools/blender/kesar_set_layouts.py BuildingApproval/KesarBuildingSet_v1

Writes <folder>/<Type>/PLANS/layout.json for each type below. These are proposals for review at checkpoint 1, drawn and
checked by Tools/blender/set_sheet.py; nothing here is modelled. The format follows
BuildingApproval/KesarBungalow_v1/PLANS/layout.json (metres; x across the plot, y away from the street, street toward -y;
origin = front boundary centre at ground; rects [x0, y0, x1, y1] on wall centre lines) with three additions read only by
set_sheet.py: "stairs" (stair rooms and the levels they join), "use" on rooms (kitchen, shop, habitable...) and
"code_class" (the CGDCR 2017 use class that sets the stair and corridor minimums).

Every number is marked in REPORTS/SET_PROPOSAL.md as confirmed (published drawing or the CGDCR text), scaled (measured
from a published drawing with a scale bar) or estimated (design choice).
"""
import json, sys
from pathlib import Path

root = Path(sys.argv[1])

PLAYER = {"height": 1.63, "radius": 0.3, "step": 0.35, "eye": 1.48, "jump": 1.5}
NPC = {"height": 2.0, "radius": 0.4}
BARRIERS = {"parapet": 1.15, "rail": 1.15, "guard_collider_top": 2.0,
            "note": "CGDCR 2017 Part III 13.1.11: railings and parapets at least 1.15 m, perforations at most 0.15 m. The "
                    "player's feet rise 1.5 m on a jump (PlayerMotor.jumpHeight), so every barrier also gets an invisible "
                    "guard collider up to 2.0 m above its floor (the KesarBungalow convention)."}
WALLS = {"external": 0.23, "internal": 0.115}


def R(id, label, rect, kind, use=None, **kw):
    r = {"id": id, "label": label, "rect": [round(v, 3) for v in rect], "kind": kind}
    if use:
        r["use"] = use
    r.update(kw)
    return r


def O(a, b, at, w, dir, kind='open', label=None, level_a=None, **kw):
    o = {"a": a, "b": b, "at": [round(at[0], 3), round(at[1], 3)], "w": w, "dir": dir, "kind": kind}
    if label:
        o["label"] = label
    if level_a:
        o["level_a"] = level_a
    o.update(kw)
    return o


def base(name, short, plot, heights, code_class, purpose, district, section_x, explore):
    return {"name": name, "short": short, "version": "v1 (Phase 1 proposal, schematic)",
            "units": "metres; x across the plot, y away from the street (street toward -y), z up; origin = front boundary "
                     "centre at ground",
            "plot": plot, "heights": heights, "walls": WALLS, "player": PLAYER, "npc_agent": NPC, "barriers": BARRIERS,
            "code_class": code_class, "purpose": purpose, "district": district, "section_x": section_x,
            "explore": explore, "levels": [], "stairs": []}


def write(folder, L):
    p = root / folder / 'PLANS'
    p.mkdir(parents=True, exist_ok=True)
    if (p / 'layout.json').exists() and json.loads((p / 'layout.json').read_text()).get('phase', 1) >= 2:
        print(folder, 'has a Phase 2 layout (kesar_set_detail.py): left alone')
        return
    (p / 'layout.json').write_text(json.dumps(L, indent=1))
    print(folder, sum(len(lv['rooms']) for lv in L['levels']), 'spaces')


# ------------------------------------------------------------------------------------------------- B. two-bedroom house
def two_bed():
    L = base("Kesar Two-Bed House", "B", [-6.0, 0.0, 6.0, 18.0],
             {"plinth": 0.45, "floor_to_floor": 3.0, "slab": 0.15, "front_compound_wall": 1.5,
              "side_rear_compound_wall": 1.8, "fence_solid": 0.9},
             "DW1", "A smaller detached family house (the two-bedroom type held back from the bungalow): street of the "
                    "Family Home neighbourhood. Fully explorable; owned or rented by NPC families or the player later.",
             "Family Home neighbourhood (south-west Kesar)", -2.0,
             "All of it: yard, car bay, side service passage, verandah, every room, terrace and roof.")
    site = [R('street', 'Street', [-9, -6, 9, 0], 'street'),
            R('car_bay', 'Car bay 4.5 x 5.0 (pergola)', [1.5, 0, 6, 5.0], 'paving'),
            R('front_garden', 'Front garden', [-6, 0, 1.5, 5.0], 'garden'),
            R('path', 'Path 1.2', [-2.6, 0, -1.4, 5.0], 'paving'),
            R('east_passage', 'Service passage 1.5', [4.5, 5.0, 6.0, 18.0], 'paving'),
            R('rear_yard', 'Rear yard: wash, tank, line', [-6, 14.5, 4.5, 18.0], 'paving')]
    site_o = [O('street', 'car_bay', [3.75, 0], 3.0, 'x', 'gate', 'Car gate 3.0 (sliding, inward)', leaves=1),
              O('street', 'path', [-2.0, 0], 1.0, 'x', 'gate', 'Wicket 1.0', leaves=1),
              O('path', 'front_garden', [-2.6, 2.5], 4.0, 'y'),
              O('car_bay', 'front_garden', [1.5, 2.5], 4.0, 'y'),
              O('car_bay', 'east_passage', [5.25, 5.0], 1.5, 'x'),
              O('east_passage', 'rear_yard', [4.5, 16.2], 3.5, 'y')]
    gf = [R('verandah', 'Otla verandah 7.5 x 1.8', [-6, 5.0, 1.5, 6.8], 'covered'),
          R('living', 'Living + dining', [-6, 6.8, 1.5, 11.0], 'room', 'habitable'),
          R('bed1', 'Bedroom 1 (elder)', [1.5, 5.0, 4.5, 9.5], 'room', 'habitable'),
          R('bath1', 'Bath 1', [1.5, 9.5, 4.5, 11.0], 'wet'),
          R('kitchen', 'Kitchen', [-6, 11.0, -2.0, 14.5], 'room', 'kitchen'),
          R('stair', 'Stair', [-2.0, 11.0, 0.2, 14.5], 'stair'),
          R('lobby', 'Back lobby', [0.2, 11.0, 1.5, 14.5], 'circulation'),
          R('bath_c', 'Common bath', [1.5, 11.0, 4.5, 12.8], 'wet'),
          R('utility', 'Utility / store', [1.5, 12.8, 4.5, 14.5], 'service')]
    gf_o = [O('path', 'verandah', [-2.0, 5.0], 1.2, 'x', 'steps', '3 risers 0.15', level_a='site'),
            O('verandah', 'living', [-2.0, 6.8], 1.2, 'x', 'door', 'Main door 1.2 (double)', leaves=2),
            O('living', 'bed1', [1.5, 8.0], 1.0, 'y', 'door'),
            O('bed1', 'bath1', [3.0, 9.5], 0.9, 'x', 'door'),
            O('living', 'kitchen', [-4.0, 11.0], 1.8, 'x'),
            O('living', 'stair', [-0.9, 11.0], 1.0, 'x'),
            O('living', 'lobby', [0.85, 11.0], 1.3, 'x'),
            O('lobby', 'bath_c', [1.5, 11.9], 0.9, 'y', 'door'),
            O('lobby', 'utility', [1.5, 13.6], 0.9, 'y', 'door'),
            O('utility', 'east_passage', [4.5, 13.6], 0.9, 'y', 'door', 'Service door', level_a='site'),
            O('lobby', 'rear_yard', [0.85, 14.5], 1.0, 'x', 'door', 'Back door', level_a='site'),
            O('kitchen', 'rear_yard', [-4.0, 14.5], 0.9, 'x', 'door', level_a='site')]
    ff = [R('terrace', 'Front terrace + steel canopy', [-6, 5.0, 1.5, 9.5], 'terrace'),
          R('roof_e', 'Roof over bed 1', [1.5, 5.0, 4.5, 11.0], 'terrace'),
          R('lobby_ff', 'Upper lobby', [-2.0, 9.5, 1.5, 11.0], 'circulation'),
          R('bed2', 'Bedroom 2 (master)', [-6, 9.5, -2.0, 14.5], 'room', 'habitable'),
          R('stair_ff', 'Stair', [-2.0, 11.0, 0.2, 14.5], 'stair'),
          R('bath2', 'Bath 2 + dressing', [0.2, 11.0, 2.5, 14.5], 'wet')]
    ff_o = [O('stair', 'stair_ff', [-0.9, 12.0], 1.0, 'x', 'stairlink', level_a='gf'),
            O('stair_ff', 'lobby_ff', [-0.9, 11.0], 2.2, 'x'),
            O('lobby_ff', 'bed2', [-2.0, 10.25], 1.0, 'y', 'door'),
            O('lobby_ff', 'bath2', [1.35, 11.0], 0.9, 'x', 'door'),
            O('lobby_ff', 'terrace', [-0.25, 9.5], 1.2, 'x', 'door', 'Terrace door'),
            O('terrace', 'roof_e', [1.5, 7.2], 4.0, 'y')]
    roof = [R('mumty', 'Stair cabin (mumty) + tank over', [-2.0, 11.0, 0.2, 14.5], 'stair'),
            R('roof_s', 'Roof landing', [-2.0, 9.5, 2.5, 11.0], 'terrace'),
            R('roof_terrace', 'Roof terrace (parapet 1.15)', [-6, 9.5, -2.0, 14.5], 'terrace'),
            R('roof_n', 'Roof', [0.2, 11.0, 2.5, 14.5], 'terrace')]
    roof_o = [O('stair_ff', 'mumty', [-0.9, 12.0], 1.0, 'x', 'stairlink', level_a='ff'),
              O('mumty', 'roof_s', [-0.9, 11.0], 2.2, 'x', 'door', 'Mumty door'),
              O('roof_s', 'roof_terrace', [-2.0, 10.25], 1.5, 'y'),
              O('roof_s', 'roof_n', [1.35, 11.0], 2.3, 'x')]
    L['levels'] = [
        {"id": "site", "name": "Site (street level)", "z": 0.0, "rooms": site, "openings": site_o,
         "marks": [{"label": "car 4.5 x 1.8", "rect": [2.85, 0.3, 4.65, 4.8], "kind": "car"},
                   {"label": "Neem", "at": [-4.5, 2.5], "kind": "tree", "r": 1.8}]},
        {"id": "gf", "name": "Ground floor (+0.45)", "z": 0.45, "rooms": gf, "openings": gf_o},
        {"id": "ff", "name": "First floor (+3.45)", "z": 3.45, "rooms": ff, "openings": ff_o},
        {"id": "roof", "name": "Roof (+6.45)", "z": 6.45, "rooms": roof, "openings": roof_o}]
    L['stairs'] = [{"rooms": ["stair", "stair_ff", "mumty"], "type": "dogleg", "flight_axis": "y"}]
    return L


# ------------------------------------------------------------------------------------------------------ C. row houses
def row_houses():
    W, N = 6.0, 4
    L = base("Kesar Row Houses", "C", [-W * N / 2, 0.0, W * N / 2, 18.5],
             {"plinth": 0.45, "floor_to_floor": 3.0, "slab": 0.15, "front_compound_wall": 1.5,
              "side_rear_compound_wall": 1.8, "fence_solid": 0.9},
             "DW2", "A terrace of four attached two-bedroom houses for the Row houses district by the Solar Yard: the "
                    "cheapest way to fill a street with homes that can still be entered. Units mirror in pairs: "
                    "units 1+2 and 3+4 share one 1.6 m light court on their party wall, units 2+3 have their stairs "
                    "back to back.",
             "Row houses district (north-west Kesar, by the Solar Yard)", -10.9,
             "Proposal: units 1 and 2 open and furnished, units 3 and 4 with closed doors (scenery); every front yard, "
             "rear yard and roof reachable. See open question 3.")
    site, site_o, gf, gf_o, ff, ff_o, rf, rf_o, stairs, marks = ([] for _ in range(10))
    site.append(R('street', 'Street (9 m)', [-15, -6, 15, 0], 'street'))
    for i in range(N):
        x0 = -W * N / 2 + i * W
        m = i % 2 == 1                     # every second unit mirrored: light slots pair up, stairs meet back to back

        def XR(a, b, y0, y1):
            p, q = (x0 + W - b, x0 + W - a) if m else (x0 + a, x0 + b)
            return [p, y0, q, y1]

        def XA(a):
            return x0 + W - a if m else x0 + a
        u, first = f'u{i + 1}', i == 0
        site += [R(f'{u}_yard', f'{i + 1}: front yard 5.0', XR(0, W, 0, 5.0), 'paving'),
                 R(f"{u}_rear", "Rear yard 2.5", XR(0, W, 16.0, 18.5), 'garden')]
        site_o += [O('street', f'{u}_yard', [XA(3.5), 0], 2.6, 'x', 'gate', 'Gate 2.6' if first else None, leaves=1),
                   O('street', f'{u}_yard', [XA(1.0), 0], 1.0, 'x', 'gate', 'Wicket 1.0' if first else None, leaves=1)]
        marks.append({"label": "car" if first else "", "rect": XR(2.2, 4.0, 0.3, 4.8), "kind": "car"})
        gf += [R(f'{u}_otla', 'Otla', XR(0, W, 5.0, 6.3), 'covered'),
               R(f'{u}_living', 'Living', XR(0, W, 6.3, 9.8), 'room', 'habitable'),
               R(f'{u}_hall', 'Hall + stair foot', XR(0, W, 9.8, 11.3), 'circulation'),
               R(f'{u}_stair', 'Stair', XR(0, 2.2, 11.3, 14.6), 'stair'),
               R(f'{u}_wc', 'WC + bath', XR(2.2, 4.2, 11.3, 13.1), 'wet'),
               R(f'{u}_pass', 'Passage 1.0', XR(4.2, 5.2, 11.3, 13.1), 'circulation'),
               R(f'{u}_slot', 'Light slot', XR(5.2, W, 11.3, 13.1), 'court', walk=False),
               R(f'{u}_kitchen', 'Kitchen + dining', XR(2.2, W, 13.1, 16.0), 'room', 'kitchen'),
               R(f'{u}_store', 'Store', XR(0, 2.2, 14.6, 16.0), 'service')]
        gf_o += [O(f'{u}_yard', f'{u}_otla', [XA(3.0), 5.0], 1.5, 'x', 'steps', level_a='site'),
                 O(f'{u}_otla', f'{u}_living', [XA(3.6), 6.3], 1.0, 'x', 'door', 'Main door' if first else None),
                 O(f'{u}_living', f'{u}_hall', [XA(3.0), 9.8], 2.4, 'x'),
                 O(f'{u}_hall', f'{u}_stair', [XA(1.1), 11.3], 2.2, 'x'),
                 O(f'{u}_hall', f'{u}_wc', [XA(3.2), 11.3], 0.9, 'x', 'door'),
                 O(f'{u}_hall', f'{u}_pass', [XA(4.7), 11.3], 1.0, 'x'),
                 O(f'{u}_pass', f'{u}_kitchen', [XA(4.7), 13.1], 1.0, 'x'),
                 O(f'{u}_kitchen', f'{u}_store', [XA(2.2), 15.3], 0.9, 'y', 'door'),
                 O(f'{u}_kitchen', f'{u}_rear', [XA(4.0), 16.0], 1.0, 'x', 'door', 'Back door' if first else None,
                   level_a='site')]
        ff += [R(f'{u}_balc', 'Balcony', XR(0, W, 5.0, 6.3), 'covered'),
               R(f'{u}_bed1', 'Bedroom 1', XR(0, W, 6.3, 9.8), 'room', 'habitable'),
               R(f'{u}_land', 'Landing', XR(0, W, 9.8, 11.3), 'circulation'),
               R(f'{u}_stair_ff', 'Stair', XR(0, 2.2, 11.3, 14.6), 'stair'),
               R(f'{u}_bath', 'Bath', XR(2.2, 4.2, 11.3, 13.1), 'wet'),
               R(f'{u}_pass_ff', 'Passage 1.0', XR(4.2, 5.2, 11.3, 13.1), 'circulation'),
               R(f'{u}_void', 'Slot void', XR(5.2, W, 11.3, 13.1), 'void', walk=False),
               R(f'{u}_bed2', 'Bedroom 2', XR(2.2, W, 13.1, 16.0), 'room', 'habitable'),
               R(f'{u}_niche', 'Wardrobe', XR(0, 2.2, 14.6, 16.0), 'service')]
        ff_o += [O(f'{u}_stair', f'{u}_stair_ff', [XA(1.1), 12.5], 1.0, 'x', 'stairlink', level_a='gf'),
                 O(f'{u}_stair_ff', f'{u}_land', [XA(1.1), 11.3], 2.2, 'x'),
                 O(f'{u}_land', f'{u}_bed1', [XA(4.1), 9.8], 1.0, 'x', 'door'),
                 O(f'{u}_bed1', f'{u}_balc', [XA(3.0), 6.3], 1.0, 'x', 'door'),
                 O(f'{u}_land', f'{u}_bath', [XA(3.2), 11.3], 0.9, 'x', 'door'),
                 O(f'{u}_land', f'{u}_pass_ff', [XA(4.7), 11.3], 1.0, 'x'),
                 O(f'{u}_pass_ff', f'{u}_bed2', [XA(4.7), 13.1], 1.0, 'x', 'door'),
                 O(f'{u}_bed2', f'{u}_niche', [XA(2.2), 15.3], 0.9, 'y', 'door')]
        rf += [R(f'{u}_mumty', 'Mumty', XR(0, 2.2, 11.3, 14.6), 'stair'),
               R(f'{u}_roof', 'Roof terrace', XR(0, W, 5.0, 11.3), 'terrace'),
               R(f'{u}_roof_r', 'Roof', XR(2.2, W, 11.3, 16.0), 'terrace'),
               R(f'{u}_roof_b', 'Roof', XR(0, 2.2, 14.6, 16.0), 'terrace')]
        rf_o += [O(f'{u}_stair_ff', f'{u}_mumty', [XA(1.1), 12.5], 1.0, 'x', 'stairlink', level_a='ff'),
                 O(f'{u}_mumty', f'{u}_roof', [XA(1.1), 11.3], 2.2, 'x', 'door'),
                 O(f'{u}_roof', f'{u}_roof_r', [XA(4.1), 11.3], 3.8, 'x'),
                 O(f'{u}_roof_r', f'{u}_roof_b', [XA(2.2), 15.3], 1.4, 'y')]
        stairs.append({"rooms": [f'{u}_stair', f'{u}_stair_ff', f'{u}_mumty'], "type": "dogleg", "flight_axis": "y"})
    L['levels'] = [
        {"id": "site", "name": "Site (street level)", "z": 0.0, "rooms": site, "openings": site_o, "marks": marks},
        {"id": "gf", "name": "Ground floor (+0.45)", "z": 0.45, "rooms": gf, "openings": gf_o},
        {"id": "ff", "name": "First floor (+3.45)", "z": 3.45, "rooms": ff, "openings": ff_o},
        {"id": "roof", "name": "Roof (+6.45)", "z": 6.45, "rooms": rf, "openings": rf_o}]
    L['stairs'] = stairs
    L['party_walls'] = [[-W * N / 2 + i * W, 5.0, 16.0] for i in range(1, N)]
    return L


# ------------------------------------------------------------------------------------------------- D. shop-house
def shop_house():
    L = base("Kesar Shop-House (dukaan below, ghar above)", "D", [-3.0, 0.0, 3.0, 16.0],
             {"plinth": 0.45, "floor_to_floor": 3.0, "shop_floor_to_floor": 3.3, "slab": 0.15,
              "front_compound_wall": 0.0, "side_rear_compound_wall": 1.8},
             "DW2+M1", "A narrow attached shop with the owner's home above, the unit that lines the Spice Arcade and "
                       "Scrap shops streets. Separate shop and home doors; goods and bins through a back lane.",
             "Spice Arcade and Scrap shops streets (bazaar core)", -1.1,
             "All of it: otla, shop, store, rear service yard, residential stair, both home floors, roof terrace.")
    site = [R('street', 'Bazaar street', [-6, -6, 6, 0], 'street'),
            R('front_steps', '3 steps', [-3, 0, 3, 0.8], 'paving'),
            R('rear_yard', 'Service yard: tank, meters, bins', [-3, 11.0, 3, 16.0], 'paving'),
            R('back_lane', 'Back lane 3.0', [-6, 16.0, 6, 19.0], 'street')]
    site_o = [O('street', 'front_steps', [0, 0], 6.0, 'x'),
              O('back_lane', 'rear_yard', [1.5, 16.0], 1.2, 'x', 'gate', 'Back gate 1.2 (inward)')]
    gf = [R('otla', 'Otla (shop front)', [-3, 0.8, 3, 1.8], 'covered'),
          R('shop', 'Shop 3.8 x 6.8', [-3, 1.8, 0.8, 8.6], 'room', 'shop'),
          R('hall', 'Home entrance', [0.8, 1.8, 3, 3.0], 'circulation'),
          R('stair', 'Home stair', [0.8, 3.0, 3, 6.6], 'stair'),
          R('wc_shop', 'Shop WC', [0.8, 6.6, 3, 8.6], 'wet'),
          R('store', 'Store (godown)', [-3, 8.6, 3, 11.0], 'service')]
    gf_o = [O('front_steps', 'otla', [-1.0, 0.8], 3.5, 'x', 'steps', level_a='site'),
            O('otla', 'shop', [-1.1, 1.8], 3.4, 'x', 'shutter', 'Rolling shutter 3.4'),
            O('otla', 'hall', [1.9, 1.8], 1.0, 'x', 'door', 'Home door 1.0'),
            O('hall', 'stair', [1.9, 3.0], 2.2, 'x'),
            O('shop', 'wc_shop', [0.8, 7.6], 0.9, 'y', 'door'),
            O('shop', 'store', [-1.1, 8.6], 1.2, 'x', 'door'),
            O('store', 'rear_yard', [0.0, 11.0], 1.2, 'x', 'door', 'Goods door 1.2', level_a='site')]
    ff = [R('balcony', 'Balcony', [-3, 0.8, 3, 1.8], 'covered'),
          R('living', 'Living + dining', [-3, 1.8, 0.8, 8.6], 'room', 'habitable'),
          R('land_ff', 'Landing', [0.8, 1.8, 3, 3.0], 'circulation'),
          R('stair_ff', 'Stair', [0.8, 3.0, 3, 6.6], 'stair'),
          R('bath_ff', 'Bath', [0.8, 6.6, 3, 8.6], 'wet'),
          R('kitchen', 'Kitchen', [-3, 8.6, 3, 11.0], 'room', 'kitchen')]
    ff_o = [O('stair', 'stair_ff', [1.9, 4.0], 1.0, 'x', 'stairlink', level_a='gf'),
            O('stair_ff', 'land_ff', [1.9, 3.0], 2.2, 'x'),
            O('land_ff', 'living', [0.8, 2.4], 1.0, 'y', 'door', 'Flat door'),
            O('living', 'balcony', [-1.1, 1.8], 1.2, 'x', 'door'),
            O('living', 'bath_ff', [0.8, 7.6], 0.9, 'y', 'door'),
            O('living', 'kitchen', [-1.1, 8.6], 2.0, 'x')]
    sf = [R('balcony_sf', 'Balcony', [-3, 0.8, 3, 1.8], 'covered'),
          R('bed1', 'Bedroom 1', [-3, 1.8, -0.4, 6.0], 'room', 'habitable'),
          R('corr_sf', 'Passage 1.2', [-0.4, 1.8, 0.8, 8.6], 'circulation'),
          R('land_sf', 'Landing', [0.8, 1.8, 3, 3.0], 'circulation'),
          R('stair_sf', 'Stair', [0.8, 3.0, 3, 6.6], 'stair'),
          R('bath_sf', 'Bath', [0.8, 6.6, 3, 8.6], 'wet'),
          R('bed2', 'Bedroom 2', [-3, 6.0, -0.4, 11.0], 'room', 'habitable'),
          R('study', 'Prayer room + store', [-0.4, 8.6, 3, 11.0], 'service')]
    sf_o = [O('stair_ff', 'stair_sf', [1.9, 4.0], 1.0, 'x', 'stairlink', level_a='ff'),
            O('stair_sf', 'land_sf', [1.9, 3.0], 2.2, 'x'),
            O('land_sf', 'corr_sf', [0.8, 2.4], 1.0, 'y', 'door'),
            O('corr_sf', 'bed1', [-0.4, 4.5], 1.0, 'y', 'door'),
            O('bed1', 'balcony_sf', [-1.7, 1.8], 1.0, 'x', 'door'),
            O('corr_sf', 'bath_sf', [0.8, 7.6], 0.9, 'y', 'door'),
            O('corr_sf', 'bed2', [-0.4, 7.4], 1.0, 'y', 'door'),
            O('corr_sf', 'study', [0.2, 8.6], 1.0, 'x', 'door')]
    rf = [R('mumty', 'Mumty + tank', [0.8, 1.8, 3, 6.6], 'stair'),
          R('roof_terrace', 'Roof terrace (kites, drying)', [-3, 0.8, 0.8, 11.0], 'terrace'),
          R('roof_r', 'Roof', [0.8, 6.6, 3, 11.0], 'terrace')]
    rf_o = [O('stair_sf', 'mumty', [1.9, 4.0], 1.0, 'x', 'stairlink', level_a='sf'),
            O('mumty', 'roof_terrace', [0.8, 2.4], 1.0, 'y', 'door'),
            O('roof_terrace', 'roof_r', [0.8, 8.8], 4.4, 'y')]
    L['levels'] = [
        {"id": "site", "name": "Site (street level)", "z": 0.0, "rooms": site, "openings": site_o},
        {"id": "gf", "name": "Ground floor: shop (+0.45)", "z": 0.45, "rooms": gf, "openings": gf_o},
        {"id": "ff", "name": "First floor: home (+3.75)", "z": 3.75, "rooms": ff, "openings": ff_o},
        {"id": "sf", "name": "Second floor: home (+6.75)", "z": 6.75, "rooms": sf, "openings": sf_o},
        {"id": "roof", "name": "Roof (+9.75)", "z": 9.75, "rooms": rf, "openings": rf_o}]
    L['stairs'] = [{"rooms": ["stair", "stair_ff", "stair_sf", "mumty"], "type": "dogleg", "flight_axis": "y"}]
    L['party_walls'] = [[-3.0, 0.8, 11.0], [3.0, 0.8, 11.0]]
    return L


# ------------------------------------------------------------------------------------- E. arcade block: shops + flats
def arcade_block():
    L = base("Kesar Arcade Block (shops below, flats above)", "E", [-10.0, 0.0, 10.0, 16.0],
             {"plinth": 0.45, "floor_to_floor": 3.0, "shop_floor_to_floor": 3.6, "slab": 0.15,
              "front_compound_wall": 0.0, "side_rear_compound_wall": 1.8},
             "DW3+M1", "A G+2 block on the main bazaar: four shops behind a public arcade, a residents' lobby and stair, "
                       "two two-bedroom flats per floor, a shared roof terrace and a service yard. Gives Kesar's centre "
                       "its continuous covered shopfront and many NPC homes in one asset.",
             "Spice Arcade (main bazaar by the Old Stepwell)", -8.2,
             "Arcade, all four shops (two furnished, two shuttered), lobby, stair, landings, roof, service yard; one flat "
             "per floor open (see open question 3).")
    site = [R('street', 'Main bazaar street', [-13, -6, 13, 0], 'street'),
            R('kerb', 'Arcade steps + ramp', [-10, 0, 10, 0.6], 'paving'),
            R('yard', 'Service yard: goods, meters, bins, battery', [-10, 9.0, 10, 16.0], 'paving'),
            R('back_lane', 'Service lane 4.0', [-13, 16.0, 13, 20.0], 'street')]
    site_o = [O('street', 'kerb', [0, 0], 20.0, 'x'),
              O('back_lane', 'yard', [6.0, 16.0], 3.0, 'x', 'gate', 'Service gate 3.0 (inward)', leaves=2)]
    gf = [R('arcade', 'Public arcade 2.4 (colonnade)', [-10, 0.6, 10, 2.4], 'covered'),
          R('shopA', 'Shop A', [-10, 2.4, -5.65, 9.0], 'room', 'shop'),
          R('shopB', 'Shop B', [-5.65, 2.4, -1.3, 9.0], 'room', 'shop'),
          R('lobby', 'Residents lobby', [-1.3, 2.4, 1.3, 5.0], 'circulation'),
          R('stair', 'Common stair', [-1.3, 5.0, 1.3, 9.0], 'stair'),
          R('shopC', 'Shop C', [1.3, 2.4, 5.65, 9.0], 'room', 'shop'),
          R('shopD', 'Shop D', [5.65, 2.4, 10, 9.0], 'room', 'shop')]
    gf_o = [O('kerb', 'arcade', [-4.0, 0.6], 8.0, 'x', 'steps', '3 risers', level_a='site'),
            O('kerb', 'arcade', [6.0, 0.6], 1.5, 'x', 'steps', 'Ramp 1:12', level_a='site'),
            O('arcade', 'lobby', [0, 2.4], 1.2, 'x', 'door', 'Lobby door 1.2', leaves=2),
            O('lobby', 'stair', [0, 5.0], 2.6, 'x')]
    for s, cx in (('shopA', -7.8), ('shopB', -3.5), ('shopC', 3.5), ('shopD', 7.8)):
        gf_o += [O('arcade', s, [cx, 2.4], 3.4, 'x', 'shutter', 'Shutter 3.4' if s == 'shopA' else None),
                 O(s, 'yard', [cx, 9.0], 1.0, 'x', 'door', 'Goods door' if s == 'shopA' else None, level_a='site')]

    def flat(lv, z_id, sx):
        """One two-bedroom flat; sx = -1 west, +1 east (mirrored about x = 0)."""
        def XR(a, b, y0, y1):
            p, q = sorted((sx * a, sx * b))
            return [p, y0, q, y1]
        f = f'{z_id}_{"w" if sx < 0 else "e"}'
        rooms = [R(f'{f}_balc', 'Balcony', XR(1.3, 10, 0.6, 2.4), 'covered'),
                 R(f'{f}_living', 'Living + dining', XR(1.3, 6.4, 2.4, 6.0), 'room', 'habitable'),
                 R(f'{f}_bed1', 'Bedroom 1', XR(6.4, 10, 2.4, 6.0), 'room', 'habitable'),
                 R(f'{f}_kitchen', 'Kitchen', XR(1.3, 3.6, 6.0, 9.0), 'room', 'kitchen'),
                 R(f'{f}_bath', 'Bath', XR(3.6, 5.2, 6.0, 9.0), 'wet'),
                 R(f'{f}_lob', 'Lobby', XR(5.2, 6.4, 6.0, 9.0), 'circulation'),
                 R(f'{f}_bed2', 'Bedroom 2', XR(6.4, 10, 6.0, 9.0), 'room', 'habitable')]
        ops = [O(f'land_{z_id}', f'{f}_living', [sx * 1.3, 4.6], 1.0, 'y', 'door', 'Flat door' if sx < 0 else None),
               O(f'{f}_living', f'{f}_balc', [sx * 3.8, 2.4], 1.2, 'x', 'door'),
               O(f'{f}_living', f'{f}_bed1', [sx * 6.4, 4.2], 1.0, 'y', 'door'),
               O(f'{f}_living', f'{f}_kitchen', [sx * 2.45, 6.0], 1.2, 'x'),
               O(f'{f}_living', f'{f}_lob', [sx * 5.8, 6.0], 1.2, 'x'),
               O(f'{f}_lob', f'{f}_bath', [sx * 5.2, 7.6], 0.9, 'y', 'door'),
               O(f'{f}_lob', f'{f}_bed2', [sx * 6.4, 7.6], 1.0, 'y', 'door')]
        return rooms, ops

    levels = [{"id": "site", "name": "Site (street level)", "z": 0.0, "rooms": site, "openings": site_o},
              {"id": "gf", "name": "Ground floor: arcade + shops (+0.45)", "z": 0.45, "rooms": gf, "openings": gf_o}]
    stair_rooms = ['stair']
    prev = 'gf'
    for z_id, z, nm in (('ff', 4.05, 'First floor: flats (+4.05)'), ('sf', 7.05, 'Second floor: flats (+7.05)')):
        rooms = [R(f'land_{z_id}', 'Landing', [-1.3, 2.4, 1.3, 5.0], 'circulation'),
                 R(f'stair_{z_id}', 'Stair', [-1.3, 5.0, 1.3, 9.0], 'stair'),
                 R(f'win_{z_id}', 'Common balcony', [-1.3, 0.6, 1.3, 2.4], 'covered')]
        ops = [O(stair_rooms[-1], f'stair_{z_id}', [0, 7.0], 1.2, 'x', 'stairlink', level_a=prev),
               O(f'stair_{z_id}', f'land_{z_id}', [0, 5.0], 2.6, 'x'),
               O(f'land_{z_id}', f'win_{z_id}', [0, 2.4], 1.2, 'x')]
        for sx in (-1, 1):
            r, o = flat(None, z_id, sx)
            rooms += r; ops += o
        levels.append({"id": z_id, "name": nm, "z": z, "rooms": rooms, "openings": ops})
        stair_rooms.append(f'stair_{z_id}')
        prev = z_id
    rf = [R('mumty', 'Mumty', [-1.3, 2.4, 1.3, 9.0], 'stair'),
          R('roof_w', 'Shared roof terrace (no partitions)', [-10, 0.6, -1.3, 9.0], 'terrace'),
          R('roof_e', 'Roof terrace: tanks, solar', [1.3, 0.6, 10, 9.0], 'terrace')]
    rf_o = [O('stair_sf', 'mumty', [0, 7.0], 1.2, 'x', 'stairlink', level_a='sf'),
            O('mumty', 'roof_w', [-1.3, 3.8], 1.0, 'y', 'door'),
            O('mumty', 'roof_e', [1.3, 3.8], 1.0, 'y', 'door')]
    levels.append({"id": "roof", "name": "Roof (+10.05)", "z": 10.05, "rooms": rf, "openings": rf_o})
    stair_rooms.append('mumty')
    L['levels'] = levels
    L['stairs'] = [{"rooms": stair_rooms, "type": "dogleg", "flight_axis": "y"}]
    L['party_walls'] = [[-10.0, 0.6, 9.0], [10.0, 0.6, 9.0]]
    return L


# --------------------------------------------------------------------------------------- F. pol cluster (khadki)
def pol_cluster():
    HW = 16.0 / 3
    L = base("Kesar Pol Khadki (three pol houses round a gated court)", "F", [-8.0, 0.0, 8.0, 20.0],
             {"plinth": 0.45, "floor_to_floor": 3.0, "slab": 0.15, "front_compound_wall": 0.0,
              "side_rear_compound_wall": 0.0, "pitched_roof_rise": 1.6},
             "DW2", "The old core round the Old Stepwell: a lane gate (khadki) into a small shared court with a bird "
                    "feeder (chabutro) and a hand pump, and three narrow, deep pol houses on it, each following the "
                    "otla - entry - chowk - parsal - ordo sequence, with an open roof terrace (agashi) at the back and "
                    "tiled pitched roofs at the front.",
             "Old core round the Old Stepwell", -6.0,
             "Gate, court and all three otlas; house 2 (middle) fully open and furnished; houses 1 and 3 closed "
             "(see open question 3).")
    site = [R('street', 'Pol lane (gali) 3.0', [-11, -3.0, 11, 0], 'street'),
            R('gate_pass', 'Khadki gateway', [-1.0, 0, 1.0, 2.5], 'covered'),
            R('court', 'Khadki court: chabutro, hand pump', [-8, 2.5, 8, 7.0], 'paving'),
            R('nbr_w', 'Neighbour (blank wall)', [-8, 0, -1.0, 2.5], 'service'),
            R('nbr_e', 'Neighbour (blank wall)', [1.0, 0, 8, 2.5], 'service')]
    site_o = [O('street', 'gate_pass', [0, 0], 1.8, 'x', 'gate', 'Khadki gate 1.8 (double, inward)', leaves=2),
              O('gate_pass', 'court', [0, 2.5], 2.0, 'x')]
    gf, gf_o, ff, ff_o, rf, rf_o, stairs = ([] for _ in range(7))
    for i in range(3):
        x0 = -8.0 + i * HW
        h = f'h{i + 1}'
        def XR(a, b, y0, y1):
            return [x0 + a, y0, x0 + b, y1]
        def XA(a):
            return x0 + a
        W = HW
        gf += [R(f'{h}_otla', 'Otla', XR(0, W, 7.0, 8.2), 'covered'),
               R(f'{h}_delo', 'Delo (entry)', XR(0, W - 1.1, 8.2, 10.0), 'circulation'),
               R(f'{h}_stair', 'Stair', XR(W - 1.1, W, 8.2, 12.6), 'stair'),
               R(f'{h}_gal', 'Gallery', XR(0, 1.2, 10.0, 12.6), 'circulation'),
               R(f'{h}_chowk', 'Chowk (open)', XR(1.2, W - 1.1, 10.0, 12.6), 'court'),
               R(f'{h}_parsal', 'Parsal', XR(0, W, 12.6, 15.6), 'room', 'habitable'),
               R(f'{h}_ordo', 'Ordo', XR(0, 2.8, 15.6, 20.0), 'room', 'habitable'),
               R(f'{h}_rasodu', 'Rasodu (kitchen)', XR(2.8, W, 15.6, 18.0), 'room', 'kitchen'),
               R(f'{h}_bath', 'Bath', XR(2.8, W, 18.0, 20.0), 'wet')]
        gf_o += [O('court', f'{h}_otla', [XA(W / 2), 7.0], 1.5, 'x', 'steps', level_a='site'),
                 O(f'{h}_otla', f'{h}_delo', [XA(1.6), 8.2], 1.0, 'x', 'door', 'Carved door 1.0' if i == 0 else None),
                 O(f'{h}_delo', f'{h}_gal', [XA(0.6), 10.0], 1.2, 'x'),
                 O(f'{h}_delo', f'{h}_chowk', [XA(2.6), 10.0], 2.4, 'x'),
                 O(f'{h}_gal', f'{h}_parsal', [XA(0.6), 12.6], 1.2, 'x'),
                 O(f'{h}_chowk', f'{h}_parsal', [XA(2.6), 12.6], 2.4, 'x'),
                 O(f'{h}_parsal', f'{h}_stair', [XA(W - 0.55), 12.6], 1.0, 'x'),
                 O(f'{h}_parsal', f'{h}_ordo', [XA(1.4), 15.6], 1.0, 'x', 'door'),
                 O(f'{h}_parsal', f'{h}_rasodu', [XA(4.0), 15.6], 1.0, 'x', 'door'),
                 O(f'{h}_rasodu', f'{h}_bath', [XA(4.0), 18.0], 0.9, 'x', 'door')]
        ff += [R(f'{h}_front', 'Front room (jharokha)', XR(0, W - 1.1, 7.0, 10.0), 'room', 'habitable'),
               R(f'{h}_land', 'Landing', XR(W - 1.1, W, 7.0, 8.2), 'circulation'),
               R(f'{h}_stair_ff', 'Stair', XR(W - 1.1, W, 8.2, 12.6), 'stair'),
               R(f'{h}_gal_ff', 'Gallery', XR(0, 1.2, 10.0, 12.6), 'circulation'),
               R(f'{h}_void', 'Chowk void', XR(1.2, W - 1.1, 10.0, 12.6), 'void'),
               R(f'{h}_meda', 'Upper room (meda)', XR(0, W, 12.6, 15.6), 'room', 'habitable'),
               R(f'{h}_agashi', 'Agashi (roof terrace)', XR(0, W, 15.6, 20.0), 'terrace')]
        ff_o += [O(f'{h}_stair', f'{h}_stair_ff', [XA(W - 0.55), 10.0], 1.0, 'x', 'stairlink', level_a='gf'),
                 O(f'{h}_stair_ff', f'{h}_land', [XA(W - 0.55), 8.2], 1.0, 'x'),
                 O(f'{h}_land', f'{h}_front', [XA(W - 1.1), 7.6], 1.0, 'y', 'door'),
                 O(f'{h}_front', f'{h}_gal_ff', [XA(0.6), 10.0], 1.2, 'x', 'door'),
                 O(f'{h}_gal_ff', f'{h}_meda', [XA(0.6), 12.6], 1.2, 'x', 'door'),
                 O(f'{h}_meda', f'{h}_agashi', [XA(2.6), 15.6], 1.0, 'x', 'door')]
        stairs.append({"rooms": [f'{h}_stair', f'{h}_stair_ff'], "type": "straight", "flight_axis": "y"})
    rf.append(R('roofs', 'Tiled pitched roofs (not walkable)', [-8, 7.0, 8, 15.6], 'void'))
    L['levels'] = [
        {"id": "site", "name": "Lane, gate and khadki court (street level)", "z": 0.0, "rooms": site, "openings": site_o,
         "marks": [{"label": "Chabutro", "at": [-4.0, 4.7], "kind": "tree", "r": 0.8},
                   {"label": "Hand pump", "at": [4.5, 4.0], "kind": "note"}]},
        {"id": "gf", "name": "Ground floor (+0.45)", "z": 0.45, "rooms": gf, "openings": gf_o},
        {"id": "ff", "name": "First floor (+3.45)", "z": 3.45, "rooms": ff, "openings": ff_o},
        {"id": "roof", "name": "Roof (+6.45)", "z": 6.45, "rooms": rf, "openings": rf_o}]
    L['stairs'] = stairs
    L['party_walls'] = [[-8.0 + HW, 7.0, 20.0], [-8.0 + 2 * HW, 7.0, 20.0]]
    L['pitched_roofs'] = [{"rect": [-8, 7.0, 8, 15.6], "eave": 6.45, "ridge_axis": "x", "rise": 1.6}]
    return L


# --------------------------------------------------------------------------------------------- G. mill chawl
def mill_chawl():
    UW, NU = 3.6, 6
    L = base("Kesar Mill Chawl (workers' tenement round a court)", "G", [-13.0, 0.0, 13.0, 32.5],
             {"plinth": 0.45, "floor_to_floor": 3.0, "slab": 0.15, "front_compound_wall": 1.5,
              "side_rear_compound_wall": 1.8, "fence_solid": 0.9},
             "DW2", "Two G+2 bars of one-room homes facing each other across a long shared court, galleries along the "
                    "court, a stair at the end of each bar, a shared wash and toilet block and a common roof: the Mill "
                    "tenements of south-west Kesar, home to the city's poorest NPCs (36 homes).",
             "Mill tenements (south-west Kesar)", -7.75,
             "Gate, front yard, court, all galleries, both stairs, the wash block and the roof; three homes open and "
             "furnished (one per floor), the rest with closed doors (see open question 3).")
    y0 = 4.0
    site = [R('street', 'Street', [-16, -6, 16, 0], 'street'),
            R('front_yard', 'Front yard: bicycles, tap', [-13, 0, 13, y0], 'paving'),
            R('court', 'Shared court 8.0 x 21.6', [-4.0, y0, 4.0, y0 + NU * UW], 'paving'),
            R('wash', 'Wash + toilet block', [-4.0, y0 + NU * UW, 4.0, y0 + NU * UW + 3.7], 'wet'),
            R('svc_pass', 'Service passage', [-4.0, 29.3, 4.0, 30.8], 'paving'),
            R('rear_strip', 'Rear service strip', [-13, 30.8, 13, 32.5], 'paving')]
    site_o = [O('street', 'front_yard', [0, 0], 3.0, 'x', 'gate', 'Chawl gate 3.0 (double, inward)', leaves=2),
              O('front_yard', 'court', [0, y0], 8.0, 'x'),
              O('court', 'wash', [0, y0 + NU * UW], 2.0, 'x', 'door', 'Wash block'),
              O('wash', 'svc_pass', [0, 29.3], 1.2, 'x', 'door', 'Sweeper door'),
              O('svc_pass', 'rear_strip', [0, 30.8], 8.0, 'x')]
    levels = [{"id": "site", "name": "Site (street level)", "z": 0.0, "rooms": site, "openings": site_o}]
    stairs = []
    for lv, z in (('gf', 0.45), ('ff', 3.45), ('sf', 6.45)):
        rooms, ops = [], []
        for side, sx in (('w', -1), ('e', 1)):
            def XR(a, b, ya, yb):
                p, q = sorted((sx * a, sx * b))
                return [p, ya, q, yb]
            g = f'{lv}_gal_{side}'
            rooms.append(R(g, 'Gallery 1.5' if side == 'w' else 'Gallery', XR(4.0, 5.5, y0, y0 + NU * UW), 'circulation'))
            st, ld = f'{lv}_stair_{side}', f'{lv}_land_{side}'
            rooms += [R(ld, 'Landing', XR(4.0, 6.6, y0 + NU * UW, y0 + NU * UW + 1.5), 'circulation'),
                      R(st, 'Stair', XR(4.0, 6.6, y0 + NU * UW + 1.5, y0 + NU * UW + 5.2), 'stair')]
            ops += [O(g, ld, [sx * 4.75, y0 + NU * UW], 1.5, 'x'), O(ld, st, [sx * 5.3, y0 + NU * UW + 1.5], 2.6, 'x')]
            if lv == 'gf':
                ops += [O('court', g, [sx * 4.0, y0 + 2.0], 1.5, 'y', 'steps', level_a='site'),
                        O('court', g, [sx * 4.0, y0 + 19.6], 1.5, 'y', 'steps', level_a='site')]
            else:
                rooms.append(R(f'{lv}_void_{side}', '', XR(0.0, 4.0, y0, y0 + NU * UW), 'void'))
                prev = 'gf' if lv == 'ff' else 'ff'
                ops.append(O(f'{prev}_stair_{side}', st, [sx * 5.3, y0 + NU * UW + 1.8], 1.2, 'x', 'stairlink',
                             level_a=prev))
            for k in range(NU):
                ya, yb = y0 + k * UW, y0 + (k + 1) * UW
                u = f'{lv}_{side}{k + 1}'
                rooms += [R(f'{u}_room', 'Room 3.6 x 4.5' if k == 0 and side == 'w' else '', XR(5.5, 10.0, ya, yb),
                            'room', 'habitable'),
                          R(f'{u}_kit', 'Kitchenette 3.6 x 3.0' if k == 0 and side == 'w' else '',
                            XR(10.0, 13.0, ya, yb), 'room', 'kitchen')]
                ops += [O(g, f'{u}_room', [sx * 5.5, (ya + yb) / 2], 1.0, 'y', 'door'),
                        O(f'{u}_room', f'{u}_kit', [sx * 10.0, (ya + yb) / 2], 1.0, 'y')]
        nm = {'gf': 'Ground floor (+0.45)', 'ff': 'First floor (+3.45)', 'sf': 'Second floor (+6.45)'}[lv]
        levels.append({"id": lv, "name": nm, "z": z, "rooms": rooms, "openings": ops})
    rf = []
    rf_o = []
    for side, sx in (('w', -1), ('e', 1)):
        def XR(a, b, ya, yb):
            p, q = sorted((sx * a, sx * b))
            return [p, ya, q, yb]
        rf += [R(f'mumty_{side}', 'Mumty', XR(4.0, 6.6, y0 + NU * UW, y0 + NU * UW + 5.2), 'stair'),
               R(f'roof_{side}', 'Common roof (drying, sleeping)', XR(4.0, 13.0, y0, y0 + NU * UW), 'terrace')]
        rf_o += [O(f'sf_stair_{side}', f'mumty_{side}', [sx * 5.3, y0 + NU * UW + 1.8], 1.2, 'x', 'stairlink',
                   level_a='sf'),
                 O(f'mumty_{side}', f'roof_{side}', [sx * 4.75, y0 + NU * UW], 1.5, 'x', 'door')]
        stairs.append({"rooms": [f'gf_stair_{side}', f'ff_stair_{side}', f'sf_stair_{side}', f'mumty_{side}'],
                       "type": "dogleg", "flight_axis": "y"})
    levels.append({"id": "roof", "name": "Roof (+9.45)", "z": 9.45, "rooms": rf, "openings": rf_o})
    L['levels'] = levels
    L['stairs'] = stairs
    return L


for folder, fn in (('B_TwoBedHouse', two_bed), ('C_RowHouses', row_houses), ('D_ShopHouse', shop_house),
                   ('E_ArcadeBlock', arcade_block), ('F_PolKhadki', pol_cluster), ('G_MillChawl', mill_chawl)):
    write(folder, fn())
