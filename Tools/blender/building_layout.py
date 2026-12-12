"""General, pure-Python reading of a building layout (BuildingApproval/<Asset>/PLANS/layout.json).

The KesarBuildingSet generalisation of the bungalow session's house_layout.py (BuildingApproval/CONVENTIONS.md). Same
conventions, same derived pieces (walls, slabs, stairs, door leaves, collision boxes, furniture), for any number of
storeys and stairs. No bpy, no PIL: used by building_check.py (system Python) and building_model.py (Blender's Python).

What is general here (and hardcoded for the bungalow in house_layout.py):
  * levels: every level has its own "z"; a storey's top is the next level's z minus the slab; the first level after
    "site" is the plinth; the last level's enclosed rooms (stair cabins) rise mumty_clear;
  * stairs: "stairs" is a list of dog-legs (box, mid wall, landing, first-flight side, climb direction, levels served);
    risers per storey follow from each storey's rise (even count, riser at most 0.175) unless "risers" is given;
  * entrance steps: site rooms with "stepped": true rise toward the opening that joins them to a floor (x or y);
  * canopies (pergola, steel canopy) and their posts, and compound segments, come from the data;
  * covered rooms with "edge": "open" (an otla's sitting edge) get no balustrade; "shutter" openings are open gaps with
    a header; furniture may carry "z" (wall-mounted) or "on": "mumty_roof".
A legacy layout (the bungalow's: a single "stair" dict, no per-level z) is read exactly as house_layout.py reads it;
building_check.py --regress proves that against the bungalow's House for every piece.

Conventions: metres; x across the plot, y away from the street (street toward -y), z up; rect = [x0, y0, x1, y1].
"""
import json, math
from pathlib import Path

ENCLOSED = {'room', 'wet', 'circulation', 'service', 'stair'}
OPEN_SPACE = {'covered', 'terrace'}
EXT, INT = 0.23, 0.115
GAP_KINDS = {'door', 'open', 'rail', 'steps', 'gate', 'shutter'}

# type: (size x, size y, height, blocks movement). rot 0 = back toward +y; rot 90 turns it counter-clockwise.
# The first block is the bungalow's (house_layout.FURNITURE, unchanged); the second is the building set's.
FURNITURE = {
    'bed_double': (1.6, 2.0, 0.55, True), 'nightstand': (0.45, 0.4, 0.5, True), 'wardrobe': (1.6, 0.6, 2.1, True),
    'sofa3': (2.0, 0.85, 0.8, True), 'armchair': (0.8, 0.8, 0.8, True), 'coffee_table': (1.0, 0.55, 0.4, True),
    'rug': (2.4, 1.8, 0.01, False), 'wall_screen': (1.2, 0.06, 0.7, False), 'dining_table': (1.8, 0.9, 0.75, True),
    'chair': (0.45, 0.45, 0.9, True), 'pooja_shelf': (0.6, 0.25, 0.6, False), 'fridge': (0.7, 0.7, 1.8, True),
    'counter_w': (2.435, 0.6, 0.9, True), 'counter_n': (2.14, 0.6, 0.9, True), 'shelves': (1.0, 0.4, 2.0, True),
    'wc': (0.4, 0.65, 0.8, True), 'basin': (0.5, 0.4, 0.85, True), 'shower': (0.9, 0.9, 0.02, False),
    'tulsi': (0.6, 0.6, 0.9, True), 'swing': (1.4, 0.6, 0.5, True), 'planter': (0.5, 0.5, 0.6, True),
    'shoe_cabinet': (0.8, 0.35, 0.9, True), 'floor_cushion': (0.6, 0.6, 0.2, False), 'desk': (1.2, 0.6, 0.75, True),
    'bookshelf': (1.0, 0.35, 1.8, True), 'dresser': (1.0, 0.45, 0.8, True), 'outdoor_table': (0.6, 0.6, 0.7, True),
    'charpai': (0.9, 1.9, 0.45, True), 'solar_canopy': (6.8, 5.6, 2.6, False), 'awg_unit': (0.8, 0.8, 1.4, True),
    'ac_unit': (0.8, 0.3, 0.6, True), 'water_tank': (1.5, 1.5, 1.2, False), 'wash_sink': (0.6, 0.5, 0.85, True),
    'washing_machine': (0.6, 0.6, 0.85, True), 'clothes_line': (3.4, 0.1, 1.8, False), 'charge_post': (0.3, 0.25, 1.3, True),
    'voice_box': (0.25, 0.15, 0.35, False), 'tactile_strip': (0.4, 5.0, 0.01, False), 'sump_lid': (0.8, 0.8, 0.03, False),
    'shrub': (0.9, 0.9, 0.9, True), 'bench': (1.5, 0.45, 0.45, True),
    # building set
    'shop_counter': (2.0, 0.6, 0.95, True), 'gaddi': (2.0, 0.9, 0.35, True), 'spice_display': (1.2, 0.6, 0.8, True),
    'sack_stack': (1.0, 0.7, 0.9, True), 'shop_shelf': (1.8, 0.45, 2.2, True), 'sign_board': (3.0, 0.08, 0.6, False),
    'meter_board': (0.6, 0.15, 0.8, False), 'handcart': (1.6, 0.8, 0.9, True), 'bins': (1.0, 0.5, 1.0, True),
    'solar_rack': (2.0, 1.1, 1.0, True), 'bicycle': (1.7, 0.5, 1.0, True),
    # interior library pilot (Tools/blender/interior_library_set.py): on platforms and shelves, so not blocking
    'gas_stove_2b': (0.7, 0.4, 0.1, False), 'stock_block_tins': (1.7, 0.38, 0.38, False),
    'stock_block_packets': (1.7, 0.38, 0.38, False), 'stock_block_cloth': (1.7, 0.38, 0.38, False),
    'chai_stove_bench': (1.4, 0.6, 0.9, True),
    'sack_open': (0.5, 0.5, 0.7, True), 'visi_cooler': (0.6, 0.61, 1.85, True), 'crate_stack': (0.45, 0.32, 0.6, True),
    'stool': (0.32, 0.32, 0.42, True), 'matka_stand': (0.45, 0.45, 0.85, True), 'kirana_rack': (1.8, 0.46, 2.4, True),
    'chai_prep_counter': (1.68, 0.66, 0.85, True), 'freezer_chest': (0.91, 0.61, 0.85, True),
    'cloth_rack': (1.8, 0.46, 2.4, True), 'garment_rail': (1.5, 0.5, 1.7, True), 'hardware_bins': (1.0, 0.45, 1.0, True),
    'pipe_bundle': (0.3, 0.6, 2.2, True), 'sweets_display': (2.0, 0.68, 1.05, True), 'repair_bench': (1.6, 0.6, 0.8, True),
    'sewing_table': (1.1, 0.55, 0.78, True), 'dress_form': (0.5, 0.45, 1.6, True), 'photocopier': (1.05, 0.64, 1.05, True),
    'fridge_single': (0.6, 0.65, 1.5, True), 'almirah_steel': (0.9, 0.5, 1.8, True),
    # building set, phase 2 (C, E, F, G)
    'column': (0.3, 0.3, 3.45, True), 'hand_pump': (0.4, 0.6, 1.0, True), 'chabutro': (1.0, 1.0, 2.6, True),
    'tap_stand': (1.6, 0.4, 0.9, True), 'trunk_box': (0.9, 0.5, 0.5, True), 'mat_bed': (1.0, 1.9, 0.1, False),
    'stove_platform': (1.5, 0.6, 0.8, True),
}


def load(folder):
    return json.loads((Path(folder) / 'PLANS' / 'layout.json').read_text())


class Stair:
    """One dog-leg stair stacked over `levels`. Flights run along y; the mid wall runs along y between them.
    Side A (first flight) climbs in direction `s` (-1: toward -y, the bungalow's; +1: toward +y) from its foot to the
    half landing at the far end of the box, side B returns to the next floor beside the foot."""

    def __init__(self, B, spec, legacy=False):
        self.B, self.spec, self.legacy = B, spec, legacy
        self.id = spec.get('id', 'stair')
        self.box = spec['box']
        self.mid = spec['mid_wall']
        self.la = spec['landing']
        self.tread = spec['tread']
        self.levels = spec.get('levels') or ['gf', 'ff', 'roof']
        self.rooms = spec.get('rooms') or []
        self.s = -1 if spec.get('climb', '-y') == '-y' else 1
        sb = self.box
        if legacy:
            tw, te, tl = INT, EXT, EXT
        else:
            lo = self.levels[0]
            ym = (sb[1] + sb[3]) / 2
            tw = self._t(lo, sb[0] - 0.05, ym)
            te = self._t(lo, sb[2] + 0.05, ym)
            tl = self._t(lo, (sb[0] + sb[2]) / 2, sb[1] - 0.05 if self.s < 0 else sb[3] + 0.05)
        self.tw, self.te, self.tl = tw, te, tl
        east = (self.mid[1], sb[2] - te / 2)
        west = (sb[0] + tw / 2, self.mid[0])
        self.xA, self.xB = (east, west) if spec.get('first_flight', 'east') == 'east' else (west, east)
        self.x_in = (sb[0] + tw / 2, sb[2] - te / 2)
        if self.s < 0:
            self.la_in, self.y_outer, self.y_far = self.la[1], sb[1] + tl / 2, sb[3]
        else:
            self.la_in, self.y_outer, self.y_far = self.la[0], sb[3] - tl / 2, sb[1]
        self.storeys = []
        for lo, hi in zip(self.levels, self.levels[1:]):
            if legacy:
                nt = spec['risers_per_storey']; r = B.h['floor_to_floor'] / nt
            else:
                rise = B.z[hi] - B.z[lo]
                nt = spec.get('risers') or 2 * math.ceil(rise / 0.175 / 2 - 1e-9)
                r = rise / nt
            n = nt // 2
            self.storeys.append(dict(lo=lo, hi=hi, nt=nt, n=n, r=r, base=B.z[lo],
                                     foot_y=self.la_in - self.s * (n - 1) * self.tread))

    def _t(self, lid, x, y):
        n = self.B.space_at(lid, x, y)
        return INT if (n is not None and n['kind'] in ENCLOSED) else EXT

    def y_at(self, k):
        """y of the k-th tread edge from the landing toward the foot."""
        return self.la_in - self.s * k * self.tread

    def flights(self):
        out = []
        t, s = self.tread, self.s
        for k, st in enumerate(self.storeys):
            n, r, zb, y_foot = st['n'], st['r'], st['base'], st['foot_y']
            treads = []
            for i in range(1, n):                        # side A: from the foot toward the landing
                ya, yb = y_foot + s * i * t, y_foot + s * (i - 1) * t
                treads.append(('A', self.xA[0], min(ya, yb), self.xA[1], max(ya, yb), zb + i * r))
            land = ('L', self.x_in[0], min(self.y_outer, self.la_in), self.x_in[1], max(self.y_outer, self.la_in), zb + n * r)
            for j in range(1, n):                        # side B: from the landing back toward the foot end
                ya, yb = self.la_in - s * (j - 1) * t, self.la_in - s * j * t
                treads.append(('B', self.xB[0], min(ya, yb), self.xB[1], max(ya, yb), zb + n * r + j * r))
            yt = self.la_in - s * (n - 1) * t
            top = ('T', self.xB[0], min(yt, self.y_far), self.xB[1], max(yt, self.y_far), zb + 2 * n * r)
            solid = (k == 0) if self.legacy else (st['lo'] == self.spec.get('solid_below', self.levels[0]))
            out.append(dict(stair=self.id, storey=(st['lo'], st['hi']), base=zb, treads=treads, landing=land, top=top,
                            solid=solid, foot_y=y_foot, n=n, nt=st['nt'], r=r))
        return out

    def well(self, lid):
        """Rectangles cut from the slab of `lid` over this stair (none on its lowest level)."""
        if lid not in self.levels or lid == self.levels[0]:
            return []
        i = self.levels.index(lid)
        below = self.storeys[i - 1]
        above = self.storeys[i] if i < len(self.storeys) else below
        yA, yB = above['foot_y'], self.la_in - self.s * (below['n'] - 1) * self.tread
        if self.legacy or abs(yA - yB) < 1e-9:
            y0, y1 = sorted((self.y_outer, yA))
            return [[self.x_in[0], y0, self.x_in[1], y1]]
        out = []
        for (x0, x1), yy in ((self.xA, yA), (self.xB, yB)):
            y0, y1 = sorted((self.y_outer, yy))
            xa = self.x_in[0] if x0 < self.mid[0] else (self.mid[0] + self.mid[1]) / 2
            xb = (self.mid[0] + self.mid[1]) / 2 if x0 < self.mid[0] else self.x_in[1]
            out.append([xa, y0, xb, y1])
        return out


class Building:
    def __init__(self, L):
        self.L = L
        self.h = L['heights']
        self.levels = {lv['id']: lv for lv in L['levels']}
        self.order = [lv['id'] for lv in L['levels']]
        self.floors = [i for i in self.order if i != 'site']
        self.space = {}
        for lv in L['levels']:
            for r in lv['rooms']:
                self.space[r['id']] = (lv['id'], r)
        self.legacy = 'stair' in L and 'stairs' not in L
        s = self.h['slab']
        if self.legacy:
            p, f = self.h['plinth'], self.h['floor_to_floor']
            self.z = {'site': 0.0, 'gf': p, 'ff': p + f, 'roof': p + 2 * f}
            self.top = {'gf': p + f - s, 'ff': p + 2 * f - s, 'roof': p + 2 * f + self.h['mumty_clear']}
        else:
            self.z = {lv['id']: lv['z'] for lv in L['levels']}
            self.top = {}
            for a, b in zip(self.floors, self.floors[1:] + [None]):
                self.top[a] = self.z[b] - s if b else self.z[a] + self.h['mumty_clear']
        self.first = self.floors[0]
        self.last = self.floors[-1]
        self.stairs = [Stair(self, L['stair'], legacy=True)] if self.legacy else [Stair(self, sp) for sp in L.get('stairs', [])]
        if self.stairs:                                   # the bungalow's names, for its tools
            st = self.stairs[0]
            self.stair_box, self.tread = st.box, st.tread
            self.r, self.foot_y = st.storeys[0]['r'], st.storeys[0]['foot_y']

    # ------------------------------------------------------------------ spaces
    def space_at(self, level, x, y, kinds=None):
        best = None
        for r in self.levels[level]['rooms']:
            a = r['rect']
            if a[0] < x < a[2] and a[1] < y < a[3] and (kinds is None or r['kind'] in kinds):
                if best is None or area(a) < area(best['rect']):
                    best = r
        return best

    def overlaps(self):
        bad = []
        for lid in self.floors:
            rs = self.levels[lid]['rooms']
            for i, a in enumerate(rs):
                for b in rs[i + 1:]:
                    A, Bx = a['rect'], b['rect']
                    if min(A[2], Bx[2]) - max(A[0], Bx[0]) > 1e-6 and min(A[3], Bx[3]) - max(A[1], Bx[1]) > 1e-6:
                        bad.append((lid, a['id'], b['id']))
        return bad

    def level_of_room(self, rid):
        return self.space[rid][0]

    # ------------------------------------------------------------------ walls
    def _edges(self, lid, r):
        x0, y0, x1, y1 = r['rect']
        xs = sorted({c for q in self.levels[lid]['rooms'] for c in (q['rect'][0], q['rect'][2])})
        ys = sorted({c for q in self.levels[lid]['rooms'] for c in (q['rect'][1], q['rect'][3])})
        out = []
        for axis, line, lo, hi, cuts, off in (('x', y0, x0, x1, xs, -1), ('x', y1, x0, x1, xs, 1),
                                              ('y', x0, y0, y1, ys, -1), ('y', x1, y0, y1, ys, 1)):
            pts = [lo] + [c for c in cuts if lo + 1e-6 < c < hi - 1e-6] + [hi]
            for u, v in zip(pts, pts[1:]):
                m = (u + v) / 2
                px, py = (m, line + off * 0.05) if axis == 'x' else (line + off * 0.05, m)
                out.append((axis, line, u, v, self.space_at(lid, px, py)))
        return out

    def _gaps(self, lid, axis, line, kinds):
        g = []
        for o in self.levels[lid]['openings']:
            if o['kind'] in kinds and o['dir'] == axis and abs((o['at'][1] if axis == 'x' else o['at'][0]) - line) < 1e-6:
                c = o['at'][0] if axis == 'x' else o['at'][1]
                g.append((c - o['w'] / 2, c + o['w'] / 2, o))
        return g

    def _windows(self, lid, axis, line):
        g = []
        for w in self.levels[lid].get('windows', []) or []:
            if w['dir'] == axis and abs((w['at'][1] if axis == 'x' else w['at'][0]) - line) < 1e-6:
                c = w['at'][0] if axis == 'x' else w['at'][1]
                g.append((c - w['w'] / 2, c + w['w'] / 2, w))
        return g

    def walls(self):
        """Wall, sill, header, parapet, balustrade and rail pieces: dicts with level, axis, line, u, v, t, z0, z1, kind.
        `solid` pieces are what the collision uses (window gaps filled: windows are closed)."""
        pieces, seen = [], set()
        for lid in self.floors:
            z0 = self.z[lid]
            for r in self.levels[lid]['rooms']:
                if r['kind'] not in ENCLOSED and r['kind'] not in OPEN_SPACE:
                    continue
                if lid == self.last and r['kind'] == 'terrace' or r['kind'] in OPEN_SPACE:
                    top_kind = 'balustrade' if (lid == self.first and r['kind'] == 'covered') else 'parapet'
                    if r.get('edge') == 'open':
                        continue                       # an otla's sitting edge: no balustrade
                else:
                    top_kind = None
                for axis, line, u, v, n in self._edges(lid, r):
                    key = (lid, axis, round(line, 4), round(u, 4), round(v, 4))
                    if top_kind is None:
                        if n is not None and n['kind'] in ENCLOSED:
                            if key in seen:
                                continue
                            t = INT
                        else:
                            t = EXT
                        seen.add(key)
                        kind, za, zb = 'wall', z0, self.top[lid]
                    else:
                        if n is not None and (n['kind'] in ENCLOSED or n['kind'] in OPEN_SPACE or n['kind'] == 'court'):
                            continue
                        if key in seen:
                            continue
                        seen.add(key)
                        t = EXT if n is None else INT
                        kind = top_kind
                        za, zb = z0, z0 + (self.L['barriers']['verandah_balustrade'] if kind == 'balustrade' else self.h['parapet'])
                    pieces += self._cut(lid, axis, line, u, v, t, kind, za, zb)
            for o in self.levels[lid]['openings']:
                if o['kind'] == 'rail':
                    c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
                    line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
                    pieces.append(dict(level=lid, axis=o['dir'], line=line, u=c - o['w'] / 2, v=c + o['w'] / 2, t=0.06,
                                       z0=z0, z1=z0 + self.L['barriers']['rail'], kind='rail', solid=True))
        # stairs: mid wall from the lowest floor to a rail's height above the top; rail at the top landing's well edge
        for st in self.stairs:
            ya, yb = sorted((st.la_in, st.y_far))
            lv = st.levels
            spans = [(a, self.z[a], self.z[b]) for a, b in zip(lv, lv[1:])] + [(lv[-1], self.z[lv[-1]], self.z[lv[-1]] + self.h['parapet'])]
            for k, (lid, za, zb) in enumerate(spans):
                u, v = ya, yb
                if k == len(spans) - 1:                      # the top guard: the mid wall ends at the rail line, flush with
                    fy = st.storeys[-1]['foot_y']            # the exposed stair edge (v3 left a 0.34 m nib past the rail)
                    if ya < fy < yb:
                        u, v = (fy, yb) if abs(fy - ya) < abs(fy - yb) else (ya, fy)
                pieces.append(dict(level=lid, axis='y', line=(st.mid[0] + st.mid[1]) / 2, u=u, v=v, t=st.mid[1] - st.mid[0],
                                   z0=za, z1=zb, kind='mid_wall', solid=True))
            top = lv[-1]
            pieces.append(dict(level=top, axis='x', line=st.storeys[-1]['foot_y'], u=st.xA[0], v=st.xA[1], t=0.06,
                               z0=self.z[top], z1=self.z[top] + self.L['barriers']['rail'], kind='rail', solid=True))
        # compound walls
        b = self.L['barriers']
        segs = self.L.get('compound')
        if segs is None:                                  # no segments given: the plot boundary (the bungalow's rule)
            px0, py0, px1, py1 = self.L['plot']
            segs = [dict(axis='x', line=py0, lo=px0, hi=px1, front=True), dict(axis='x', line=py1, lo=px0, hi=px1),
                    dict(axis='y', line=px0, lo=py0, hi=py1), dict(axis='y', line=px1, lo=py0, hi=py1)]
        else:
            segs = [dict(axis='x' if abs(s['from'][1] - s['to'][1]) < 1e-9 else 'y',
                         line=s['from'][1] if abs(s['from'][1] - s['to'][1]) < 1e-9 else s['from'][0],
                         lo=min(s['from'][0], s['to'][0]) if abs(s['from'][1] - s['to'][1]) < 1e-9 else min(s['from'][1], s['to'][1]),
                         hi=max(s['from'][0], s['to'][0]) if abs(s['from'][1] - s['to'][1]) < 1e-9 else max(s['from'][1], s['to'][1]),
                         front=s.get('kind') == 'fence', h=s.get('h'))
                    for s in (segs or [])]
        for sg in segs:
            axis, line, lo, hi, front = sg['axis'], sg['line'], sg['lo'], sg['hi'], sg.get('front', False)
            gaps = sorted(g for g in self._gaps('site', axis, line, {'gate'}) if g[1] > lo + 1e-6 and g[0] < hi - 1e-6)
            u = lo
            for a, c, o in gaps + [(hi, hi, None)]:
                if a - u > 1e-6:
                    if front:
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=EXT, z0=0.0, z1=b['fence_solid'], kind='fence_base', solid=True))
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=0.05, z0=b['fence_solid'], z1=b['fence_total'], kind='grille', solid=True))
                    else:
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=EXT, z0=0.0, z1=sg.get('h') or b['side_rear_wall'], kind='compound', solid=True))
                u = c
        self._extend_joins(pieces)
        return pieces

    def _cut(self, lid, axis, line, u, v, t, kind, za, zb):
        out = []
        gaps = [(a, c, o) for a, c, o in self._gaps(lid, axis, line, GAP_KINDS) if c > u + 1e-6 and a < v - 1e-6]
        wins = [(a, c, w) for a, c, w in self._windows(lid, axis, line) if c > u + 1e-6 and a < v - 1e-6] if kind == 'wall' else []
        cuts = sorted([(a, c, 'gap', o) for a, c, o in gaps] + [(a, c, 'win', w) for a, c, w in wins], key=lambda q: (q[0], q[1], q[2]))
        pos = u
        for a, c, what, o in cuts:
            a, c = max(a, u), min(c, v)
            if a - pos > 1e-6:
                out.append(dict(level=lid, axis=axis, line=line, u=pos, v=a, t=t, z0=za, z1=zb, kind=kind, solid=True))
            if what == 'gap':
                head = o.get('head')
                if kind == 'wall' and head:
                    out.append(dict(level=lid, axis=axis, line=line, u=a, v=c, t=t, z0=za + head, z1=zb, kind='header', solid=True, jamb=True))
            else:
                w = o
                out.append(dict(level=lid, axis=axis, line=line, u=a, v=c, t=t, z0=za, z1=za + w['sill'], kind='sill', solid=True, jamb=True))
                out.append(dict(level=lid, axis=axis, line=line, u=a, v=c, t=t, z0=za + w['head'], z1=zb, kind='header', solid=True, jamb=True))
                out.append(dict(level=lid, axis=axis, line=line, u=a, v=c, t=t, z0=za + w['sill'], z1=za + w['head'], kind='window_fill', solid=True, jamb=True, window=w))
            pos = max(pos, c)
        if v - pos > 1e-6:
            out.append(dict(level=lid, axis=axis, line=line, u=pos, v=v, t=t, z0=za, z1=zb, kind=kind, solid=True))
        return out

    def _extend_joins(self, pieces):
        """Each end of a wall-like piece that meets another piece is pushed in by half a thickness, so walls overlap at
        corners and T-joins (no gaps for light or for a capsule); ends at an opening or window stay put."""
        def pt(p, end):
            c = p['u'] if end == 0 else p['v']
            return (c, p['line']) if p['axis'] == 'x' else (p['line'], c)

        def dist(q, p):
            x, y = q
            if p['axis'] == 'x':
                cx = min(max(x, p['u']), p['v'])
                return math.hypot(x - cx, y - p['line'])
            cy = min(max(y, p['u']), p['v'])
            return math.hypot(x - p['line'], y - cy)

        grow_ = []
        for i, p in enumerate(pieces):
            if p.get('jamb') or p['kind'] in ('window_fill',):
                grow_.append((0.0, 0.0)); continue
            g = []
            for end in (0, 1):
                q = pt(p, end)
                ext = 0.0
                for j, o in enumerate(pieces):
                    if i == j or o['kind'] in ('window_fill',) or o['level'] != p['level']:
                        continue
                    if o['z1'] <= p['z0'] + 1e-6 or o['z0'] >= p['z1'] - 1e-6:
                        continue
                    if o['axis'] != p['axis'] and dist(q, o) < o['t'] / 2 + 0.02:
                        ext = max(ext, o['t'] / 2)
                g.append(ext)
            grow_.append(tuple(g))
        for p, (a, b) in zip(pieces, grow_):
            p['u'] -= a; p['v'] += b

    # ------------------------------------------------------------------ slabs
    def slab_rects(self, lid):
        """Rectangles making the floor slab of a level (the plinth for the first floor), and its z range."""
        add, sub = [], []
        if lid == self.first:
            for r in self.levels[lid]['rooms']:
                add.append(grow(r['rect'], EXT / 2))
            z = (0.0, self.z[lid])
        else:
            for r in self.levels[lid]['rooms']:
                if r['kind'] == 'void':
                    sub.append(grow(r['rect'], -EXT / 2)); continue
                add.append(grow(r['rect'], EXT / 2))
            if self.legacy:
                sb = self.stair_box
                sub.append([sb[0] + INT / 2, sb[1] + EXT / 2, sb[2] - EXT / 2, self.foot_y])
            else:
                for st in self.stairs:
                    sub += st.well(lid)
            z = (self.z[lid] - self.h['slab'], self.z[lid])
        return merge_rects(add, sub), z

    def stair_cabins(self):
        """(stair, rect) of each stair's room on its top level: the mumty, roofed at top + slab."""
        out = []
        for st in self.stairs:
            rid = 'mumty' if self.legacy else (st.rooms[-1] if st.rooms else None)
            if rid and rid in self.space and (self.legacy or self.space[rid][0] == self.last):   # a stair ending below the roof has no cabin
                out.append((st, self.space[rid][1]['rect']))
        return out

    def mumty_roof(self):
        rects = [grow(r, EXT / 2) for _, r in self.stair_cabins()]
        top = self.top[self.last]
        return rects, (top, top + self.h['slab'])

    def flights(self):
        return [f for st in self.stairs for f in st.flights()]

    # ------------------------------------------------------------------ doors and gates
    def _gate_height(self, o):
        for s in self.L.get('compound') or []:
            horiz = abs(s['from'][1] - s['to'][1]) < 1e-9
            line = s['from'][1] if horiz else s['from'][0]
            if (o['dir'] == 'x') == horiz and abs((o['at'][1] if horiz else o['at'][0]) - line) < 1e-6 and s.get('h'):
                return s['h'] - 0.05
        return self.L['barriers']['fence_total'] - 0.05

    def leaves(self):
        out = []
        for lid in self.order:
            for o in self.levels[lid]['openings']:
                if o['kind'] not in ('door', 'gate'):
                    continue
                n = o.get('leaves', 1)
                c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
                line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
                lo, hi = c - o['w'] / 2, c + o['w'] / 2
                bl, b = self.space[o['b']]
                bc = centre(b['rect'])
                bside = 1 if (bc[1] if o['dir'] == 'x' else bc[0]) > line else -1
                into = bside if o.get('swing', 'b') == 'b' else -bside
                zl = self.z[lid]
                height = (o.get('head') or 2.1) - 0.02 if o['kind'] == 'door' else self._gate_height(o)
                ends = [lo, hi] if n == 2 else ([lo] if o.get('hinge', 'min') == 'min' else [hi])
                widths = o.get('leaf_widths') or [o['w'] / n] * len(ends)
                shut = o.get('normally_shut') or [False] * len(ends)
                for e, wd, ns in zip(ends, widths, shut):
                    sign = 1 if e == lo else -1
                    lf = dict(level=lid, id=f"{o['a']}-{o['b']}", kind=o['kind'], axis=o['dir'], line=line,
                              hinge=e, sign=sign, width=wd, into=into, z0=zl + (0.02 if o['kind'] == 'door' else 0.05),
                              height=height, a=o['a'], b=o['b'], normally_shut=ns)
                    if o.get('slide'):
                        lf['slide'] = True
                    out.append(lf)
        return out

    # ------------------------------------------------------------------ furniture
    def furniture(self, lid):
        out = []
        for f in self.levels[lid].get('furniture', []) or []:
            sx, sy, h, blocks = FURNITURE[f['type']]
            if f['type'] == 'bed_double':                      # v5d: a narrow room's 1.50 m queen bed collides as 1.50 m
                p_ = f.get('lib_params') or {}                 # v5f: the bed collides over its posts (frame + 0.11 m)
                if 'width' in p_: sx = p_['width'] + 0.11
                if 'length' in p_: sy = p_['length'] + 0.011
            rot = f.get('rot', 0) % 360
            w, d = (sx, sy) if rot in (0, 180) else (sy, sx)
            x, y = f['at']
            z0 = self.z[lid] + f.get('z', 0.0)
            if f.get('on') == 'mumty_roof':
                z0, blocks = self.top[self.last] + self.h['slab'], False
            elif f.get('z', 0.0) > 0:
                blocks = False
            out.append(dict(f, rect=[x - w / 2, y - d / 2, x + w / 2, y + d / 2], h=h, blocks=blocks, w=w, d=d, rot=rot, z0=z0))
        return out

    @staticmethod
    def openable(f):
        """v5f (his ruling 2026-12-10): a cupboard, almirah, fridge or shoe cabinet whose doors open with E (the cabinet kit)
        collides as its carcass, not one solid box: the door leaves carry their own colliders and must be aimed at."""
        return f['type'] in ('wardrobe', 'almirah_steel', 'fridge', 'shoe_cabinet') or f.get('lib') in ('almirah_steel', 'fridge_single')

    @staticmethod
    def carcass_boxes(f, za, T=0.03):
        """Back, both sides, top and base of an openable piece, open at its front (local -y; the back is local +y, as in
        cabinet_kit.carcass), turned to its rotation. The full footprint stays for layout and clearance (furniture())."""
        W, D, h = f['w'] / 2, f['d'] / 2, f['h']
        if f['rot'] in (90, 270):
            W, D = D, W                                   # furniture() swapped them to the world axes
        local = [(-W, D - T, 0.0, W, D, h),               # back
                 (-W, -D, 0.0, -W + T, D, h),             # sides
                 (W - T, -D, 0.0, W, D, h),
                 (-W, -D, h - T, W, D, h),                # top
                 (-W, -D + 0.03, 0.0, W, D, 0.10)]        # base and plinth
        cx, cy = f['at']; r = f['rot']
        out = []
        for x0, y0, z0, x1, y1, z1 in local:
            pts = []
            for x, y in ((x0, y0), (x1, y1)):
                if r == 0: X, Y = x, y
                elif r == 90: X, Y = -y, x
                elif r == 180: X, Y = -x, -y
                else: X, Y = y, -x
                pts.append((cx + X, cy + Y))
            out.append((min(p[0] for p in pts), min(p[1] for p in pts), za + z0, max(p[0] for p in pts), max(p[1] for p in pts), za + z1))
        return out

    def canopy_posts(self):
        posts = []
        for lid in self.floors:
            for f in self.furniture(lid):
                if f['type'] == 'solar_canopy':
                    x0, y0, x1, y1 = f['rect']
                    for x in (x0 + 0.1, (x0 + x1) / 2, x1 - 0.1):
                        for y in (y0 + 0.1, y1 - 0.1):
                            posts.append((lid, x, y))
        return posts

    def canopies(self):
        """(id, level, rect, soffit z, posts) of each canopy; the bungalow's porch canopy for a legacy layout."""
        if self.legacy or ('canopies' not in self.L and 'porch_canopy_soffit' in self.h):
            return [('porch', 'site', [1.5, 0.8, 5.5, 6.0], self.h['porch_canopy_soffit'], [])]
        out = []
        for c in self.L.get('canopies', []) or []:
            out.append((c['id'], c['level'], c['rect'], self.z[c['level']] + c['soffit'], c.get('posts', []), c.get('kind'), c.get('rise')))
        return out

    # ------------------------------------------------------------------ entrance steps
    def stepped(self):
        """Stepped site rooms: (room id, rect, axis, rising sign, risers, rise)."""
        rooms = [r for r in self.levels['site']['rooms'] if r.get('stepped')]
        if not rooms and self.legacy:
            rooms = [self.space[i][1] for i in ('steps', 'back_steps') if i in self.space]
        out = []
        for r in rooms:
            x0, y0, x1, y1 = r['rect']
            best = None
            for lid in self.floors:
                for o in self.levels[lid]['openings']:
                    if r['id'] not in (o['a'], o['b']):
                        continue
                    if o['dir'] == 'x':
                        line = o['at'][1]
                        if abs(line - y1) < 1e-6: best = ('y', 1, lid)
                        elif abs(line - y0) < 1e-6: best = ('y', -1, lid)
                    else:
                        line = o['at'][0]
                        if abs(line - x1) < 1e-6: best = ('x', 1, lid)
                        elif abs(line - x0) < 1e-6: best = ('x', -1, lid)
            if best:
                rise = self.z[best[2]]
                out.append((r['id'], r['rect'], best[0], best[1], max(1, round(rise / 0.15)), rise))
        return out

    # ------------------------------------------------------------------ collision
    def colliders(self):
        boxes = []
        B = self.L['barriers']
        for p in self.walls():
            kind = 'window' if p['kind'] == 'window_fill' else p['kind']
            boxes.append(dict(kind=kind, level=p['level'], box=piece_box(p)))
            if 'guard_collider_top' in B and (p['kind'] in ('parapet', 'rail', 'balustrade', 'grille', 'compound') or p['kind'] == 'mid_wall'):
                floor = self.z[p['level']] if p['level'] != 'site' else 0.0      # v1 bungalow only
                top = floor + B['guard_collider_top']
                if p['kind'] == 'mid_wall':
                    continue
                if p['z1'] < top - 1e-6:
                    q = dict(p, z0=p['z1'], z1=top, t=max(p['t'], 0.05))
                    boxes.append(dict(kind='guard', level=p['level'], box=piece_box(q)))
        for lid in self.floors:
            rects, (za, zb) = self.slab_rects(lid)
            for r in rects:
                boxes.append(dict(kind='plinth' if lid == self.first else 'slab', level=lid, box=(r[0], r[1], za, r[2], r[3], zb)))
        rects, (za, zb) = self.mumty_roof()
        for r in rects:
            boxes.append(dict(kind='slab', level=self.last, box=(r[0], r[1], za, r[2], r[3], zb)))
        px0, py0, px1, py1 = self.L['plot']
        if self.legacy:
            boxes.append(dict(kind='ground', level='site', box=(px0 - 3, py0 - 6, -0.3, px1 + 3, py1 + 1, 0.0)))
        else:                                             # the plot and every site space round it (street, lanes)
            rs = [r['rect'] for r in self.levels['site']['rooms']] + [[px0 - 3, py0 - 6, px1 + 3, py1 + 1]]
            boxes.append(dict(kind='ground', level='site', box=(min(r[0] for r in rs), min(r[1] for r in rs), -0.3,
                                                                max(r[2] for r in rs), max(r[3] for r in rs), 0.0)))
        for rid, (x0, y0, x1, y1), axis, sgn, n, rise in self.stepped():
            rr = rise / n
            for k in range(n):
                if axis == 'y':
                    d = (y1 - y0) / n
                    if sgn > 0:
                        a = y0 + k * d; boxes.append(dict(kind='steps', level='site', box=(x0, a, 0.0, x1, y1, (k + 1) * rr)))
                    else:
                        c = y1 - k * d; boxes.append(dict(kind='steps', level='site', box=(x0, y0, 0.0, x1, c, (k + 1) * rr)))
                else:
                    d = (x1 - x0) / n
                    if sgn > 0:
                        a = x0 + k * d; boxes.append(dict(kind='steps', level='site', box=(a, y0, 0.0, x1, y1, (k + 1) * rr)))
                    else:
                        c = x1 - k * d; boxes.append(dict(kind='steps', level='site', box=(x0, y0, 0.0, c, y1, (k + 1) * rr)))
        for cid, lid, (x0, y0, x1, y1), soffit, posts, *_ in self.canopies():
            boxes.append(dict(kind='canopy', level=lid, box=(x0, y0, soffit, x1, y1, soffit + 0.15)))
            for x, y in posts:
                boxes.append(dict(kind='column', level=lid, box=(x - 0.05, y - 0.05, self.z[lid], x + 0.05, y + 0.05, soffit)))
        for lid in ('site', self.first):
            for c in self.levels[lid].get('columns', []) or []:
                za = self.z[lid]
                zb = (self.h.get('porch_canopy_soffit', self.top[self.first]) if lid == 'site' else self.top[self.first])
                boxes.append(dict(kind='column', level=lid, box=(c[0] - 0.15, c[1] - 0.15, za, c[0] + 0.15, c[1] + 0.15, zb)))
        for lid in self.floors:                           # a shutter left down is a solid curtain
            for o in self.levels[lid]['openings']:
                if o['kind'] == 'shutter' and o.get('down'):
                    c, ln = (o['at'][0], o['at'][1]) if o['dir'] == 'x' else (o['at'][1], o['at'][0])
                    za, zb = self.z[lid], self.z[lid] + (o.get('head') or 2.7)
                    bx = (c - o['w'] / 2, ln - 0.04, za, c + o['w'] / 2, ln + 0.02, zb)
                    boxes.append(dict(kind='door', level=lid, box=bx if o['dir'] == 'x' else (bx[1], bx[0], za, bx[4], bx[3], zb)))
        for (lid, x, y) in self.canopy_posts():
            boxes.append(dict(kind='column', level=lid, box=(x - 0.05, y - 0.05, self.z[lid], x + 0.05, y + 0.05, self.z[lid] + 2.6)))
        for fl in self.flights():
            for side in ('A', 'B'):
                tr = [t for t in fl['treads'] if t[0] == side]
                if not tr:
                    continue
                x0, x1 = tr[0][1], tr[0][3]
                ylo, yhi = min(t[2] for t in tr), max(t[4] for t in tr)
                st = next(s for s in self.stairs if s.id == fl['stair'])
                if st.s < 0:
                    if side == 'A':
                        p0, p1 = (fl['foot_y'], fl['base']), (ylo, fl['landing'][5])
                    else:
                        p0, p1 = (ylo, fl['landing'][5]), (yhi, fl['top'][5])
                else:
                    if side == 'A':
                        p0, p1 = (fl['foot_y'], fl['base']), (yhi, fl['landing'][5])
                    else:
                        p0, p1 = (yhi, fl['landing'][5]), (ylo, fl['top'][5])
                boxes.append(dict(kind='ramp', level=fl['storey'][0], ramp=(x0, x1, p0, p1)))
            _, x0, y0, x1, y1, zt = fl['landing']
            boxes.append(dict(kind='landing', level=fl['storey'][0], box=(x0, y0, (fl['base'] if fl['solid'] else zt - self.h['slab']), x1, y1, zt)))
            _, x0, y0, x1, y1, zt = fl['top']
            boxes.append(dict(kind='landing', level=fl['storey'][1], box=(x0, y0, zt - self.h['slab'], x1, y1, zt)))
        for lf in self.leaves():
            a, b = sorted((lf['hinge'], lf['hinge'] + lf['sign'] * lf['width']))
            top = B['guard_collider_top'] if (lf['kind'] == 'gate' and 'guard_collider_top' in B) else lf['z0'] + lf['height']
            p = dict(axis=lf['axis'], line=lf['line'], u=a, v=b, t=0.05, z0=lf['z0'], z1=top)
            boxes.append(dict(kind=lf['kind'], level=lf['level'], box=piece_box(p)))
        for lid in self.order:
            for f in self.furniture(lid):
                if f['blocks'] and f['h'] >= 0.4:
                    r = f['rect']; za = f['z0'] if not self.legacy else self.z[lid]
                    if self.openable(f):
                        boxes += [dict(kind='furniture', level=lid, box=bx) for bx in self.carcass_boxes(f, za)]
                        continue
                    boxes.append(dict(kind='furniture', level=lid, box=(r[0], r[1], za, r[2], r[3], za + f['h'])))
        for t in self.levels['site'].get('trees', []) or []:
            x, y = t['at']; boxes.append(dict(kind='trunk', level='site', box=(x - 0.18, y - 0.18, 0.0, x + 0.18, y + 0.18, 2.5)))
        return boxes


# ---------------------------------------------------------------------- helpers
def area(r):
    return (r[2] - r[0]) * (r[3] - r[1])


def centre(r):
    return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def grow(r, d):
    return [r[0] - d, r[1] - d, r[2] + d, r[3] + d]


def piece_box(p):
    if p['axis'] == 'x':
        return (p['u'], p['line'] - p['t'] / 2, p['z0'], p['v'], p['line'] + p['t'] / 2, p['z1'])
    return (p['line'] - p['t'] / 2, p['u'], p['z0'], p['line'] + p['t'] / 2, p['v'], p['z1'])


def merge_rects(add, sub):
    """Union of `add` minus `sub`, as few axis-aligned rectangles as a row-then-column merge gives."""
    xs = sorted({round(c, 5) for r in add + sub for c in (r[0], r[2])})
    ys = sorted({round(c, 5) for r in add + sub for c in (r[1], r[3])})
    def inside(rs, x, y):
        return any(r[0] < x < r[2] and r[1] < y < r[3] for r in rs)
    filled = [[inside(add, (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2) and not inside(sub, (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2)
               for i in range(len(xs) - 1)] for j in range(len(ys) - 1)]
    rows = []
    for j, row in enumerate(filled):
        i = 0
        runs = []
        while i < len(row):
            if row[i]:
                k = i
                while k < len(row) and row[k]:
                    k += 1
                runs.append((xs[i], xs[k])); i = k
            else:
                i += 1
        rows.append(runs)
    out, open_ = [], {}
    for j, runs in enumerate(rows):
        nxt = {}
        for run in runs:
            if run in open_:
                nxt[run] = open_.pop(run)
            else:
                nxt[run] = ys[j]
        for run, y0 in open_.items():
            out.append([run[0], y0, run[1], ys[j]])
        open_ = nxt
    for run, y0 in open_.items():
        out.append([run[0], y0, run[1], ys[-1]])
    return out
