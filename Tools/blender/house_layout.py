"""Shared, pure-Python reading of a house layout file (BuildingApproval/<Asset>_vN/PLANS/layout.json).

Used by house_plan_check.py (system Python: plans, routes, checks) and by the Blender generator (Blender's Python), so
both read the same walls, openings, slabs, stairs, door leaves, collision boxes and furniture. No bpy, no PIL here.

Conventions: metres; x across the plot, y away from the street (street toward -y), z up; rect = [x0, y0, x1, y1].
Walls are derived, not drawn: every edge of an enclosed space ("room", "wet", "circulation", "service", "stair") is a
wall unless an opening lies on it; 0.23 m where the other side is outside, a court, a void, a terrace or a verandah,
0.115 m between two enclosed spaces. Terraces and balconies get parapets on their open edges, a verandah a balustrade.
"""
import json, math
from pathlib import Path

ENCLOSED = {'room', 'wet', 'circulation', 'service', 'stair'}
OPEN_SPACE = {'covered', 'terrace'}
EXT, INT = 0.23, 0.115

# type: (size x, size y, height, blocks movement). rot 0 = back toward +y; rot 90 turns it counter-clockwise.
FURNITURE = {
    'bed_double': (1.6, 2.0, 0.55, True), 'nightstand': (0.45, 0.4, 0.5, True), 'wardrobe': (1.6, 0.6, 2.1, True),
    'tv_unit': (1.5, 0.4, 0.45, True), 'sofa3': (2.0, 0.85, 0.8, True), 'armchair': (0.8, 0.8, 0.8, True), 'coffee_table': (1.0, 0.55, 0.4, True),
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
}


def load(folder):
    return json.loads((Path(folder) / 'PLANS' / 'layout.json').read_text())


class House:
    def __init__(self, L):
        self.L = L
        self.h = L['heights']
        self.levels = {lv['id']: lv for lv in L['levels']}
        self.order = [lv['id'] for lv in L['levels']]
        self.space = {}
        for lv in L['levels']:
            for r in lv['rooms']:
                self.space[r['id']] = (lv['id'], r)
        p, f, s = self.h['plinth'], self.h['floor_to_floor'], self.h['slab']
        self.z = {'site': 0.0, 'gf': p, 'ff': p + f, 'roof': p + 2 * f}
        self.top = {'gf': p + f - s, 'ff': p + 2 * f - s, 'roof': p + 2 * f + self.h['mumty_clear']}
        st = L['stair']
        self.stair_box = st['box']
        self.r = f / st['risers_per_storey']
        self.tread = st['tread']
        self.foot_y = st['landing'][1] + (st['risers_per_storey'] // 2 - 1) * self.tread   # first riser of a storey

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
        for lid in ('gf', 'ff', 'roof'):
            rs = self.levels[lid]['rooms']
            for i, a in enumerate(rs):
                for b in rs[i + 1:]:
                    A, B = a['rect'], b['rect']
                    if min(A[2], B[2]) - max(A[0], B[0]) > 1e-6 and min(A[3], B[3]) - max(A[1], B[1]) > 1e-6:
                        bad.append((lid, a['id'], b['id']))
        return bad

    # ------------------------------------------------------------------ walls
    def _edges(self, lid, r):
        """Edge pieces of a room, each with its neighbour space (or None) beyond it."""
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
        for w in self.levels[lid].get('windows', []):
            if w['dir'] == axis and abs((w['at'][1] if axis == 'x' else w['at'][0]) - line) < 1e-6:
                c = w['at'][0] if axis == 'x' else w['at'][1]
                g.append((c - w['w'] / 2, c + w['w'] / 2, w))
        return g

    def walls(self):
        """Wall, sill, header, parapet, balustrade and rail pieces: dicts with level, axis, line, u, v, t, z0, z1, kind.
        `solid` pieces are what the collision uses (window gaps filled: windows are closed)."""
        pieces, seen = [], set()
        for lid in ('gf', 'ff', 'roof'):
            z0 = self.z[lid]
            for r in self.levels[lid]['rooms']:
                if r['kind'] not in ENCLOSED and r['kind'] not in OPEN_SPACE:
                    continue
                if lid == 'roof' and r['kind'] == 'terrace' or r['kind'] in OPEN_SPACE:
                    top_kind = 'balustrade' if (lid == 'gf' and r['kind'] == 'covered') else 'parapet'
                else:
                    top_kind = None
                for axis, line, u, v, n in self._edges(lid, r):
                    key = (lid, axis, round(line, 4), round(u, 4), round(v, 4))
                    if top_kind is None:                       # an enclosed room's edge
                        if n is not None and n['kind'] in ENCLOSED:
                            if key in seen:
                                continue
                            t = INT
                        else:
                            t = EXT
                        seen.add(key)
                        kind, za, zb = 'wall', z0, self.top[lid]
                    else:                                      # a terrace / balcony / verandah edge
                        if n is not None and (n['kind'] in ENCLOSED or n['kind'] in OPEN_SPACE or n['kind'] == 'court'):
                            continue
                        if key in seen:
                            continue
                        seen.add(key)
                        t = EXT if n is None else INT
                        kind = top_kind
                        za, zb = z0, z0 + (self.L['barriers']['verandah_balustrade'] if kind == 'balustrade' else self.h['parapet'])
                    pieces += self._cut(lid, axis, line, u, v, t, kind, za, zb)
            # rails on rail openings (court void edges)
            for o in self.levels[lid]['openings']:
                if o['kind'] == 'rail':
                    c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
                    line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
                    pieces.append(dict(level=lid, axis=o['dir'], line=line, u=c - o['w'] / 2, v=c + o['w'] / 2, t=0.06,
                                       z0=z0, z1=z0 + self.L['barriers']['rail'], kind='rail', solid=True))
        # stair: mid wall from the ground floor to a rail's height above the roof; rail at the roof landing's well edge
        sb = self.stair_box
        mx = self.L['stair']['mid_wall']
        la = self.L['stair']['landing']
        for lv, za, zb in (('gf', self.z['gf'], self.z['ff']), ('ff', self.z['ff'], self.z['roof']),
                           ('roof', self.z['roof'], self.z['roof'] + self.h['parapet'])):     # one piece per storey
            pieces.append(dict(level=lv, axis='y', line=(mx[0] + mx[1]) / 2, u=la[1], v=sb[3], t=mx[1] - mx[0],
                               z0=za, z1=zb, kind='mid_wall', solid=True))
        pieces.append(dict(level='roof', axis='x', line=self.foot_y, u=mx[1], v=sb[2] - EXT / 2, t=0.06,
                           z0=self.z['roof'], z1=self.z['roof'] + self.L['barriers']['rail'], kind='rail', solid=True))
        # compound wall on the plot line
        px0, py0, px1, py1 = self.L['plot']
        b = self.L['barriers']
        for axis, line, lo, hi in (('x', py0, px0, px1), ('x', py1, px0, px1), ('y', px0, py0, py1), ('y', px1, py0, py1)):
            front = axis == 'x' and line == py0
            gaps = sorted(self._gaps('site', axis, line, {'gate'}))
            u = lo
            for a, c, o in gaps + [(hi, hi, None)]:
                if a - u > 1e-6:
                    if front:
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=EXT, z0=0.0, z1=b['fence_solid'], kind='fence_base', solid=True))
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=0.05, z0=b['fence_solid'], z1=b['fence_total'], kind='grille', solid=True))
                    else:
                        pieces.append(dict(level='site', axis=axis, line=line, u=u, v=a, t=EXT, z0=0.0, z1=b['side_rear_wall'], kind='compound', solid=True))
                u = c
        self._extend_joins(pieces)
        return pieces

    def _cut(self, lid, axis, line, u, v, t, kind, za, zb):
        """Cut a piece at openings and windows: doors keep a header over `head`; open gaps keep one if `head` is set."""
        out = []
        gaps = [(a, c, o) for a, c, o in self._gaps(lid, axis, line, {'door', 'open', 'rail', 'steps', 'gate'}) if c > u + 1e-6 and a < v - 1e-6]
        wins = [(a, c, w) for a, c, w in self._windows(lid, axis, line) if c > u + 1e-6 and a < v - 1e-6] if kind == 'wall' else []
        cuts = sorted([(a, c, 'gap', o) for a, c, o in gaps] + [(a, c, 'win', w) for a, c, w in wins])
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

        grow = []
        for i, p in enumerate(pieces):
            if p.get('jamb') or p['kind'] in ('window_fill',):
                grow.append((0.0, 0.0)); continue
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
            grow.append(tuple(g))
        for p, (a, b) in zip(pieces, grow):
            p['u'] -= a; p['v'] += b

    # ------------------------------------------------------------------ slabs (cell union, merged to rectangles)
    def slab_rects(self, lid):
        """Rectangles making the floor slab of a level (the plinth for 'gf'), and its z range."""
        add, sub = [], []
        sb = self.stair_box
        if lid == 'gf':
            for r in self.levels['gf']['rooms']:
                add.append(grow(r['rect'], EXT / 2))
            z = (0.0, self.z['gf'])
        else:
            for r in self.levels[lid]['rooms']:
                if r['kind'] == 'void':
                    sub.append(grow(r['rect'], -EXT / 2)); continue
                add.append(grow(r['rect'], EXT / 2))
            sub.append([sb[0] + INT / 2, sb[1] + EXT / 2, sb[2] - EXT / 2, self.foot_y])   # stair well, to the first riser
            z = (self.z[lid] - self.h['slab'], self.z[lid])
        return merge_rects(add, sub), z

    def mumty_roof(self):
        sb = self.stair_box
        r = self.space['mumty'][1]['rect']
        return [grow(r, EXT / 2)], (self.top['roof'], self.top['roof'] + self.h['slab'])

    # ------------------------------------------------------------------ stairs
    def flights(self):
        """Per storey: flights as tread boxes (x0, y0, x1, y1, z top) and landing boxes, plus the solid/waist flag."""
        sb, mid, la = self.stair_box, self.L['stair']['mid_wall'], self.L['stair']['landing']
        n = self.L['stair']['risers_per_storey'] // 2
        xe0, xe1 = mid[1], sb[2] - EXT / 2          # east flight
        xw0, xw1 = sb[0] + INT / 2, mid[0]          # west flight
        y_foot = la[1] + (n - 1) * self.tread       # first riser of the east flight
        out = []
        for k, (lo, hi) in enumerate((('gf', 'ff'), ('ff', 'roof'))):
            zb = self.z[lo]
            treads = []
            for i in range(1, n):                    # east flight, climbing toward -y
                treads.append(('A', xe0, y_foot - i * self.tread, xe1, y_foot - (i - 1) * self.tread, zb + i * self.r))
            land = ('L', xw0, sb[1] + EXT / 2, xe1, la[1], zb + n * self.r)
            for j in range(1, n):                    # west flight, climbing toward +y
                treads.append(('B', xw0, la[1] + (j - 1) * self.tread, xw1, la[1] + j * self.tread, zb + n * self.r + j * self.r))
            top = ('T', xw0, la[1] + (n - 1) * self.tread, xw1, sb[3], zb + 2 * n * self.r)
            out.append(dict(storey=(lo, hi), base=zb, treads=treads, landing=land, top=top, solid=(k == 0), foot_y=y_foot))
        return out

    # ------------------------------------------------------------------ doors and gates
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
                height = (o.get('head') or 2.1) - 0.02 if o['kind'] == 'door' else self.L['barriers']['fence_total'] - 0.05
                ends = [lo, hi] if n == 2 else ([lo] if o.get('hinge', 'min') == 'min' else [hi])
                # optional unequal pair: leaf_widths [from the min end, from the max end]; normally_shut leaves stay
                # bolted in everyday use (the routes treat them as shut)
                widths = o.get('leaf_widths') or [o['w'] / n] * len(ends)
                shut = o.get('normally_shut') or [False] * len(ends)
                for e, wd, ns in zip(ends, widths, shut):
                    sign = 1 if e == lo else -1                     # the leaf runs from its hinge toward +sign
                    out.append(dict(level=lid, id=f"{o['a']}-{o['b']}", kind=o['kind'], axis=o['dir'], line=line,
                                    hinge=e, sign=sign, width=wd, into=into, z0=zl + (0.02 if o['kind'] == 'door' else 0.05),
                                    height=height, a=o['a'], b=o['b'], normally_shut=ns))
        return out

    # ------------------------------------------------------------------ furniture
    def furniture(self, lid):
        out = []
        for f in self.levels[lid].get('furniture', []):
            sx, sy, h, blocks = FURNITURE[f['type']]
            rot = f.get('rot', 0) % 360
            w, d = (sx, sy) if rot in (0, 180) else (sy, sx)
            x, y = f['at']
            out.append(dict(f, rect=[x - w / 2, y - d / 2, x + w / 2, y + d / 2], h=h, blocks=blocks, w=w, d=d, rot=rot))
        return out

    def canopy_posts(self):
        posts = []
        for f in self.furniture('roof'):
            if f['type'] == 'solar_canopy':
                x0, y0, x1, y1 = f['rect']
                for x in (x0 + 0.1, (x0 + x1) / 2, x1 - 0.1):
                    for y in (y0 + 0.1, y1 - 0.1):
                        posts.append((x, y))
        return posts

    # ------------------------------------------------------------------ collision
    def colliders(self):
        """Axis-aligned boxes (and stair ramps) for the collision preview: walls with windows closed, slabs, plinth,
        steps, landings, ramps, fence, gates and doors shut, columns, big furniture, guard caps to the guard height."""
        boxes = []
        B = self.L['barriers']
        for p in self.walls():
            if p['kind'] == 'window_fill':
                kind = 'window'
            else:
                kind = p['kind']
            boxes.append(dict(kind=kind, level=p['level'], box=piece_box(p)))
            if 'guard_collider_top' in B and (p['kind'] in ('parapet', 'rail', 'balustrade', 'grille', 'compound') or p['kind'] == 'mid_wall'):
                floor = self.z[p['level']] if p['level'] != 'site' else 0.0      # v1 only: v2 on has no invisible caps
                top = floor + B['guard_collider_top']
                if p['kind'] == 'mid_wall':
                    continue
                if p['z1'] < top - 1e-6:
                    q = dict(p, z0=p['z1'], z1=top, t=max(p['t'], 0.05))
                    boxes.append(dict(kind='guard', level=p['level'], box=piece_box(q)))
        for lid in ('gf', 'ff', 'roof'):
            rects, (za, zb) = self.slab_rects(lid)
            for r in rects:
                boxes.append(dict(kind='plinth' if lid == 'gf' else 'slab', level=lid, box=(r[0], r[1], za, r[2], r[3], zb)))
        rects, (za, zb) = self.mumty_roof()
        for r in rects:
            boxes.append(dict(kind='slab', level='roof', box=(r[0], r[1], za, r[2], r[3], zb)))
        # site ground plate, steps, back steps, porch canopy and columns
        px0, py0, px1, py1 = self.L['plot']
        boxes.append(dict(kind='ground', level='site', box=(px0 - 3, py0 - 6, -0.3, px1 + 3, py1 + 1, 0.0)))
        for name, (x0, x1), (ylo, yhi), sgn in (('steps', (-2.75, -0.75), (5.1, 6.0), 1), ('back_steps', (-3.25, -1.95), (20.0, 20.9), -1)):
            for k in range(3):
                d = (yhi - ylo) / 3
                if sgn > 0:
                    y0 = ylo + k * d; boxes.append(dict(kind='steps', level='site', box=(x0, y0, 0.0, x1, yhi, (k + 1) * 0.15)))
                else:
                    y1 = yhi - k * d; boxes.append(dict(kind='steps', level='site', box=(x0, ylo, 0.0, x1, y1, (k + 1) * 0.15)))
        boxes.append(dict(kind='canopy', level='site', box=(1.5, 0.8, self.h['porch_canopy_soffit'], 5.5, 6.0, self.h['porch_canopy_soffit'] + 0.15)))
        for lid in ('site', 'gf'):
            for c in self.levels[lid].get('columns', []):
                za = self.z[lid]; zb = self.h['porch_canopy_soffit'] if lid == 'site' else self.top['gf']
                boxes.append(dict(kind='column', level=lid, box=(c[0] - 0.15, c[1] - 0.15, za, c[0] + 0.15, c[1] + 0.15, zb)))
        for (x, y) in self.canopy_posts():
            boxes.append(dict(kind='column', level='roof', box=(x - 0.05, y - 0.05, self.z['roof'], x + 0.05, y + 0.05, self.z['roof'] + 2.6)))
        # stairs: a ramp per flight (smooth for the capsule and the agent), solid landings and top strips
        for fl in self.flights():
            for side in ('A', 'B'):
                tr = [t for t in fl['treads'] if t[0] == side]
                x0, x1 = tr[0][1], tr[0][3]
                ylo, yhi = min(t[2] for t in tr), max(t[4] for t in tr)
                if side == 'A':
                    p0, p1 = (fl['foot_y'], fl['base']), (ylo, fl['landing'][5])
                else:
                    p0, p1 = (ylo, fl['landing'][5]), (yhi, fl['top'][5])
                boxes.append(dict(kind='ramp', level=fl['storey'][0], ramp=(x0, x1, p0, p1)))
            _, x0, y0, x1, y1, zt = fl['landing']
            boxes.append(dict(kind='landing', level=fl['storey'][0], box=(x0, y0, (fl['base'] if fl['solid'] else zt - self.h['slab']), x1, y1, zt)))
            _, x0, y0, x1, y1, zt = fl['top']
            boxes.append(dict(kind='landing', level=fl['storey'][1], box=(x0, y0, zt - self.h['slab'], x1, y1, zt)))
        # doors and gates shut
        for lf in self.leaves():
            a, b = sorted((lf['hinge'], lf['hinge'] + lf['sign'] * lf['width']))
            top = B['guard_collider_top'] if (lf['kind'] == 'gate' and 'guard_collider_top' in B) else lf['z0'] + lf['height']
            p = dict(axis=lf['axis'], line=lf['line'], u=a, v=b, t=0.05, z0=lf['z0'], z1=top)
            boxes.append(dict(kind=lf['kind'], level=lf['level'], box=piece_box(p)))
        # big furniture
        for lid in self.order:
            for f in self.furniture(lid):
                if f['blocks'] and f['h'] >= 0.4:
                    r = f['rect']; za = self.z[lid]
                    boxes.append(dict(kind='furniture', level=lid, box=(r[0], r[1], za, r[2], r[3], za + f['h'])))
        # trees: trunk boxes
        for t in self.levels['site'].get('trees', []):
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
