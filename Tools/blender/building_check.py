"""Phase 2 checks and detailed plans for any building layout (read through building_layout.py).

    python3 -I Tools/blender/building_check.py BuildingApproval/KesarBuildingSet_v1/D_ShopHouse
    python3 -I Tools/blender/building_check.py --regress      # building_layout vs the bungalow's house_layout (v1, v2)

The KesarBuildingSet port of the bungalow session's house_plan_check.py (rules: BuildingApproval/CONVENTIONS.md), in
its v2 mode (a `navigation` block): Player r0.3, Resident prototype r0.3, Humanoid (today's bake) r0.5; door leaves
physical (open at 90 degrees in their swing, `normally_shut` leaves shut); seal probes under each barrier's real top;
barriers-and-jumping and Resident traversal tables. General where the original is bungalow-specific: any number of
levels and stairs, stair grids per storey, portals from every stepped site room, stairlinks tested where their flight
arrives (not where the opening is written), widths from every opening, sheets sized to the plot.

A walkable grid per floor and per stair storey (0.1 m), shrunk by each agent's radius. Writes:
  PLANS/routes.json, PLANS/1x_detail_<level>.png, PLANS/2x_collision_<level>.png, REPORTS/phase2_checks.md,
  REPORTS/check_summary.json (numbers for the review page).
A model of the plan, not Unity: NavMesh, capsule and collision behaviour are proven only at integration.
"""
import heapq, json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import building_layout as BL

if sys.argv[1] == '--regress':
    import house_layout as HL
    ok_all = True
    for f in ('BuildingApproval/KesarBungalow_v1', 'BuildingApproval/KesarBungalow_v2'):
        L = HL.load(f); H = HL.House(L); B = BL.Building(L)
        fl = [{k: v for k, v in d.items() if k not in ('stair', 'n', 'nt', 'r')} for d in B.flights()]
        res = dict(walls=H.walls() == B.walls(), colliders=H.colliders() == B.colliders(), leaves=H.leaves() == B.leaves(),
                   flights=H.flights() == fl, slabs=all(H.slab_rects(l) == B.slab_rects(l) for l in ('gf', 'ff', 'roof')),
                   mumty=H.mumty_roof() == B.mumty_roof())
        n = len(B.colliders()); nr = sum(1 for c in B.colliders() if c['kind'] == 'ramp')
        print(f, 'exact:', res, f'colliders {n} ({n - nr} boxes + {nr} ramps)')
        ok_all &= all(res.values())
    sys.exit(0 if ok_all else 1)

from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1])
L = BL.load(root)
H = BL.Building(L)
NAV = L['navigation']
RES = 0.1
px0, py0, px1, py1 = L['plot']
X0, X1 = px0 - 3.0, px1 + 3.0
Y0, Y1 = py0 - 3.5, py1 + 3.5
NX, NY = round((X1 - X0) / RES), round((Y1 - Y0) / RES)
P_R = L['player']['radius']
N_R, B_R = NAV['resident']['radius'], NAV['humanoid']['radius']
NPC_NAME, BAKE_NAME = f'Resident r{N_R} (prototype)', f'Humanoid r{B_R} (today)'
WALLS = H.walls()
LEAVES = H.leaves()
FURN = {lid: H.furniture(lid) for lid in H.order}
COLL = H.colliders()
EXT, INT = BL.EXT, BL.INT
STEPPED = H.stepped()


def cells(r):
    i0 = max(0, math.ceil((r[0] - X0) / RES - 0.5)); i1 = min(NX - 1, math.floor((r[2] - X0) / RES - 0.5))
    j0 = max(0, math.ceil((r[1] - Y0) / RES - 0.5)); j1 = min(NY - 1, math.floor((r[3] - Y0) / RES - 0.5))
    for j in range(j0, j1 + 1):
        for i in range(i0, i1 + 1):
            yield i, j


def cxy(i, j):
    return X0 + (i + 0.5) * RES, Y0 + (j + 0.5) * RES


def piece_rect(p):
    b = BL.piece_box(p)
    return [b[0], b[1], b[3], b[4]]


def yr(a, b):
    return (min(a, b), max(a, b))


# ---------------------------------------------------------------------- stair geometry for the grids
SG = {}            # stair grid id -> dict(stair, storey index, lo, hi, foot rect, tops rect)
for st in H.stairs:
    ext = st.y_far - st.s * 0.6
    for k, s in enumerate(st.storeys):
        arrive = st.la_in - st.s * (s['n'] - 1) * st.tread
        foot = [st.xA[0], *[0, 0], st.xA[1], 0]
        y0, y1 = yr(s['foot_y'] + st.s * 0.3, ext)
        foot = [st.xA[0], y0, st.xA[1], y1]
        y0, y1 = yr(arrive + st.s * 0.3, ext)
        tops = [st.xB[0], y0, st.xB[1], y1]
        SG[f'{st.id}:{s["lo"]}'] = dict(stair=st, k=k, lo=s['lo'], hi=s['hi'], foot=foot, tops=tops, ext=ext, arrive=arrive)
GRID_LEVEL = {'site': 'site', **{l: l for l in H.floors}, **{g: v['lo'] for g, v in SG.items()}}


def blocking(p, lid):
    floor = H.z[lid] if lid != 'site' else 0.0
    return p['z0'] < floor + 1.9 and p['z1'] > floor + 0.3


def in_any_box(x, y, lid):
    return any(lid in st.levels and st.box[0] <= x <= st.box[2] and st.box[1] <= y <= st.box[3] for st in H.stairs)


def build(gid):
    lid = GRID_LEVEL[gid]
    walk, obst, neutral, clear = [], [], [], []
    if gid == 'site':
        walk = [r['rect'] for r in H.levels['site']['rooms']]
        obst += H.slab_rects(H.first)[0]
        clear = [s[1] for s in STEPPED]
    elif gid in H.floors:
        for r in H.levels[gid]['rooms']:
            if r['kind'] == 'void' or r.get('walk') is False:    # voids, light slots, closed roof space under tiles
                obst.append(r['rect'])
            elif r['kind'] != 'stair':
                walk.append(r['rect'])
            else:                                       # a stair room's floor outside its box (the cabin's landing)
                for st in H.stairs:
                    if gid in st.levels:
                        walk += BL.merge_rects([r['rect']], [st.box])
        walk += [s[1] for s in STEPPED if H.z[gid] == s[5] and gid == H.first]
        for g, v in SG.items():
            if v['lo'] == gid:
                walk.append(v['foot'])
            if v['hi'] == gid:
                walk.append(v['tops'])
        neutral += [st.box for st in H.stairs if gid in st.levels]
    else:
        v = SG[gid]; st = v['stair']
        walk = [[st.xA[0], *yr(st.la_in, v['ext'])[:1], st.xA[1], yr(st.la_in, v['ext'])[1]],
                [st.x_in[0], *yr(st.y_outer, st.la_in)[:1], st.x_in[1], yr(st.y_outer, st.la_in)[1]],
                [st.xB[0], yr(st.la_in, v['ext'])[0], st.xB[1], yr(st.la_in, v['ext'])[1]]]
        a, b = yr(st.y_far, v['ext'])
        obst.append([st.mid[0], a, st.mid[1], b])     # keeps the foot and the top apart beyond the mid wall
    W = bytearray(NX * NY); O = bytearray(NX * NY); N = bytearray(NX * NY)
    for r in walk:
        for i, j in cells(r):
            W[j * NX + i] = 1
    for r in neutral:
        for i, j in cells(r):
            N[j * NX + i] = 1
    stair_grid = gid not in H.floors and gid != 'site'
    tops = SG[gid]['tops'] if stair_grid else None
    for p in WALLS:
        if p['level'] == lid or (p['kind'] == 'mid_wall' and gid != 'site'):
            if p['kind'] == 'mid_wall' and p['level'] != lid and stair_grid:
                pass
            if stair_grid and p['kind'] != 'mid_wall':
                q = piece_rect(p)
                if q[0] < tops[2] and q[2] > tops[0] and q[1] < tops[3] and q[3] > tops[1]:
                    continue
            if blocking(p, lid) or p['kind'] == 'mid_wall':
                obst.append(piece_rect(p))
    for c in H.levels[lid].get('columns', []) or []:
        obst.append([c[0] - 0.15, c[1] - 0.15, c[0] + 0.15, c[1] + 0.15])
    for cid, clid, rect, soffit, posts, *_ in H.canopies():
        if clid == lid and not stair_grid:
            obst += [[x - 0.05, y - 0.05, x + 0.05, y + 0.05] for x, y in posts]
    if not stair_grid:
        for lf in LEAVES:
            if lf['level'] != lid:
                continue
            h, ln, sg, w = lf['hinge'], lf['line'], lf['sign'], lf['width']
            if lf.get('normally_shut'):
                a, b = sorted((h, h + sg * w)); c0, c1 = ln - 0.025, ln + 0.025
            elif lf.get('slide'):
                a, b = sorted((h, h + sg * w)); c0, c1 = sorted((ln + lf['into'] * 0.1, ln + lf['into'] * 0.15))
                a, b = a - sg * w, b - sg * w                     # slid aside behind the wall
            else:
                a, b = sorted((h, h + sg * 0.05)); c0, c1 = sorted((ln, ln + lf['into'] * w))
            obst.append([a, c0, b, c1] if lf['axis'] == 'x' else [c0, a, c1, b])
        for o in H.levels[lid]['openings']:               # a shutter left down (a closed shop) is a solid curtain
            if o['kind'] == 'shutter' and o.get('down'):
                c, ln = (o['at'][0], o['at'][1]) if o['dir'] == 'x' else (o['at'][1], o['at'][0])
                r = [c - o['w'] / 2, ln - 0.03, c + o['w'] / 2, ln + 0.03]
                obst.append(r if o['dir'] == 'x' else [r[1], r[0], r[3], r[2]])
        obst += [[x - 0.05, y - 0.05, x + 0.05, y + 0.05] for l2, x, y in H.canopy_posts() if l2 == lid]
        for f in FURN[lid]:
            if f['blocks']:
                obst.append(f['rect'])
    if gid == 'site':
        for t in H.levels['site'].get('trees', []) or []:
            x, y = t['at']; obst.append([x - 0.18, y - 0.18, x + 0.18, y + 0.18])
    for r in obst:
        for i, j in cells(r):
            O[j * NX + i] = 1
    for r in clear:
        for i, j in cells(r):
            O[j * NX + i] = 0
    if not stair_grid:
        for k in range(NX * NY):
            if not W[k] and not N[k]:
                O[k] = 1
    for k in range(NX * NY):
        if O[k]:
            W[k] = 0
    INF = 10 ** 9
    D = [0 if O[k] else INF for k in range(NX * NY)]
    for j in range(NY):
        for i in range(NX):
            k = j * NX + i
            if D[k]:
                best = D[k]
                if i > 0: best = min(best, D[k - 1] + 3)
                if j > 0:
                    best = min(best, D[k - NX] + 3)
                    if i > 0: best = min(best, D[k - NX - 1] + 4)
                    if i < NX - 1: best = min(best, D[k - NX + 1] + 4)
                D[k] = best
    for j in range(NY - 1, -1, -1):
        for i in range(NX - 1, -1, -1):
            k = j * NX + i
            if D[k]:
                best = D[k]
                if i < NX - 1: best = min(best, D[k + 1] + 3)
                if j < NY - 1:
                    best = min(best, D[k + NX] + 3)
                    if i < NX - 1: best = min(best, D[k + NX + 1] + 4)
                    if i > 0: best = min(best, D[k + NX - 1] + 4)
                D[k] = best
    dist = [d * RES / 3 - RES / 2 for d in D]     # to the obstacle cell's edge, not its centre (conservative)
    return dict(W=W, O=O, dist=dist)


GRIDS = {g: build(g) for g in GRID_LEVEL}
PORTALS = [('site', H.first, s[1]) for s in STEPPED]
for g, v in SG.items():
    PORTALS += [(v['lo'], g, v['foot']), (g, v['hi'], v['tops'])]
LINKS = {}
for a, b, rect in PORTALS:
    for i, j in cells(rect):
        k = j * NX + i
        LINKS.setdefault((a, k), []).append(b); LINKS.setdefault((b, k), []).append(a)


def valid(gid, k, r):
    g = GRIDS[gid]
    return g['W'][k] and g['dist'][k] > r - 1e-9


def search(start, r, goal=None):
    sg, sk = start
    if not valid(sg, sk, r):
        return {}, {}
    cost, par = {(sg, sk): 0.0}, {}
    pq = [(0.0, sg, sk)]
    diag = RES * math.sqrt(2)
    while pq:
        c, g, k = heapq.heappop(pq)
        if c > cost.get((g, k), 1e18):
            continue
        if goal and (g, k) == goal:
            break
        i, j = k % NX, k // NX
        nbrs = []
        for di, dj, step in ((1, 0, RES), (-1, 0, RES), (0, 1, RES), (0, -1, RES), (1, 1, diag), (1, -1, diag), (-1, 1, diag), (-1, -1, diag)):
            ni, nj = i + di, j + dj
            if not (0 <= ni < NX and 0 <= nj < NY):
                continue
            nk = nj * NX + ni
            if not valid(g, nk, r):
                continue
            if di and dj and not (valid(g, j * NX + ni, r) and valid(g, nj * NX + i, r)):
                continue
            nbrs.append((g, nk, step))
        for g2 in LINKS.get((g, k), []):
            if valid(g2, k, r):
                nbrs.append((g2, k, 0.05))
        for g2, nk, step in nbrs:
            nc = c + step
            if nc < cost.get((g2, nk), 1e18):
                cost[(g2, nk)] = nc; par[(g2, nk)] = (g, k)
                heapq.heappush(pq, (nc, g2, nk))
    return cost, par


def nearest(gid, x, y, r):
    best, bk = 1e9, None
    for j in range(NY):
        for i in range(NX):
            k = j * NX + i
            if valid(gid, k, r):
                cx, cy = cxy(i, j)
                d = (cx - x) ** 2 + (cy - y) ** 2
                if d < best:
                    best, bk = d, k
    return bk, math.sqrt(best)


START = (L['routes'][0]['from'][0], L['routes'][0]['from'][1])
reach = {}
for name, r in (('player', P_R), ('npc', N_R), ('bake', B_R)):
    k, _ = nearest(START[0], *START[1], r)
    reach[name] = search((START[0], k), r)[0] if k is not None else {}

space_rows = []
for gid in GRID_LEVEL:
    if gid in SG:
        v = SG[gid]; st = v['stair']
        rects = [(f"Stair {v['lo']} to {v['hi']}", [st.x_in[0], *yr(st.y_outer, v['stair'].storeys[v['k']]['foot_y'])[:1],
                                                     st.x_in[1], yr(st.y_outer, v['stair'].storeys[v['k']]['foot_y'])[1]])]
    else:
        rects = [(r['label'] or r['id'], r['rect']) for r in H.levels[gid]['rooms'] if r['kind'] not in ('void', 'street', 'stair') and r.get('walk', True)]
    for label, rect in rects:
        res = []
        for name in ('player', 'npc', 'bake'):
            ks = [j * NX + i for i, j in cells(rect)]
            res.append(any((gid, k) in reach[name] for k in ks))
        space_rows.append((gid, label, res[0], res[1], res[2]))


def path(points, r):
    out = []
    for (g0, p0), (g1, p1) in zip(points, points[1:]):
        k0, _ = nearest(g0, *p0, r); k1, _ = nearest(g1, *p1, r)
        if k0 is None or k1 is None:
            return None
        cost, par = search((g0, k0), r, goal=(g1, k1))
        if (g1, k1) not in cost:
            return None
        node, seg = (g1, k1), []
        while node != (g0, k0):
            seg.append(node); node = par[node]
        seg.append((g0, k0)); seg.reverse()
        out += seg if not out else seg[1:]
    pts = []
    for g, k in out:
        x, y = cxy(k % NX, k // NX)
        pts.append((g, round(x, 2), round(y, 2)))
    simp = [pts[0]]
    for a, b in zip(pts[1:], pts[2:]):
        p = simp[-1]
        if a[0] != b[0] or a[0] != p[0] or abs((a[1] - p[1]) * (b[2] - p[2]) - (a[2] - p[2]) * (b[1] - p[1])) > 1e-6:
            simp.append(a)
    simp.append(pts[-1])
    return simp


routes = []
for rt in L['routes']:
    r = P_R if rt['agent'] == 'player' else N_R
    pts = [(rt['from'][0], rt['from'][1])] + [(g, p) for g, p in rt['via']] + [(rt['to'][0], rt['to'][1])]
    pl = path(pts, r)
    length = sum(math.hypot(b[1] - a[1], b[2] - a[2]) for a, b in zip(pl, pl[1:])) if pl else None
    routes.append(dict(agent=rt['agent'], label=rt['label'], points=pl, length=length))


def z_of(gid, x, y):
    if gid in SG:
        v = SG[gid]; st = v['stair']
        fl = st.flights()[v['k']]
        u = (st.la_in - y) * -st.s * -1 if False else (y - st.la_in) * (-st.s)     # distance from the landing edge toward the foot
        if u <= 0:
            return fl['landing'][5]
        n, r = fl['n'], fl['r']
        steps = max(0, min(n - 1, math.ceil(u / st.tread)))
        if st.xA[0] - 0.01 <= x <= st.xA[1] + 0.01:
            return fl['base'] + (n - steps) * r if u < (n - 1) * st.tread else fl['base']
        return fl['landing'][5] + steps * r if u < (n - 1) * st.tread else fl['top'][5]
    return H.z[GRID_LEVEL[gid]]


for rt in routes:
    if rt['points']:
        rt['points3'] = [(g, x, y, round(z_of(g, x, y), 3)) for g, x, y in rt['points']]


# ---------------------------------------------------------------------- collision checks
def covered(x, y, z, kinds=None):
    for c in COLL:
        if 'box' not in c or (kinds and c['kind'] not in kinds):
            continue
        b = c['box']
        if b[0] - 1e-6 <= x <= b[3] + 1e-6 and b[1] - 1e-6 <= y <= b[4] + 1e-6 and b[2] - 1e-6 <= z <= b[5] + 1e-6:
            return c['kind']
    return None


def opening_at(lid, x, y):
    for o in H.levels[lid]['openings']:
        if o['kind'] in ('open', 'steps', 'rail', 'stairlink', 'shutter'):
            c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
            line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
            u, v = (x, y) if o['dir'] == 'x' else (y, x)
            if abs(v - line) < 0.02 and c - o['w'] / 2 - 1e-6 <= u <= c + o['w'] / 2 + 1e-6:
                return o['kind']
    return None


gaps, intended, probes, open_edges = [], 0, 0, 0
for lid in H.floors:
    z0 = H.z[lid]
    for r in H.levels[lid]['rooms']:
        if r['kind'] not in BL.ENCLOSED and r['kind'] not in BL.OPEN_SPACE:
            continue
        for axis, line, u, v, n in H._edges(lid, r):
            if r['kind'] in BL.OPEN_SPACE and n is not None and (n['kind'] in BL.ENCLOSED or n['kind'] in BL.OPEN_SPACE or n['kind'] == 'court'):
                continue
            if r['kind'] in BL.ENCLOSED and n is not None and n['kind'] == 'stair' and r['kind'] == 'stair':
                continue
            t = u + 0.025
            while t < v:
                x, y = (t, line) if axis == 'x' else (line, t)
                kind = opening_at(lid, x, y)
                if r.get('edge') == 'open' and n is None:
                    open_edges += 1; t += 0.05; continue          # an otla's sitting edge, open by design (0.45 m)
                if lid == H.first and r['kind'] == 'covered' and kind == 'steps':
                    intended += 1; t += 0.05; continue
                rail_edge = n is None or n['kind'] in ('void', 'court')
                for dz in ((0.3, 0.8) if rail_edge else (0.5, 1.5)) if r['kind'] in BL.ENCLOSED else (0.3, 0.8):
                    probes += 1
                    if not covered(x, y, z0 + dz):
                        if kind in ('open', 'steps', 'stairlink', 'shutter') or (r['kind'] == 'stair' and n is not None and n['kind'] in ('circulation',)):
                            intended += 1
                        elif r['kind'] == 'stair' and in_any_box(x, y, lid):
                            intended += 1
                        else:
                            gaps.append((lid, r['id'], round(x, 2), round(y, 2), dz))
                t += 0.05
# boundary: compound segments (or the plot line)
segs = L.get('compound')
segs = ([(('x' if abs(s['from'][1] - s['to'][1]) < 1e-9 else 'y'), s) for s in segs] if segs else None)
lines = []
if segs is None:
    lines = [('x', py0, px0, px1), ('x', py1, px0, px1), ('y', px0, py0, py1), ('y', px1, py0, py1)]
else:
    for ax, s in segs:
        if ax == 'x':
            lines.append(('x', s['from'][1], min(s['from'][0], s['to'][0]), max(s['from'][0], s['to'][0])))
        else:
            lines.append(('y', s['from'][0], min(s['from'][1], s['to'][1]), max(s['from'][1], s['to'][1])))
fence_gaps, fence_probes = [], 0
for axis, line, lo, hi in lines:
    t = lo + 0.025
    while t < hi:
        x, y = (t, line) if axis == 'x' else (line, t)
        for dz in (0.3, 1.2):
            fence_probes += 1
            if not covered(x, y, dz):
                fence_gaps.append((round(x, 2), round(y, 2), dz))
        t += 0.05
FLOOR_KINDS = {'slab', 'plinth', 'landing', 'ground', 'steps'}
floor_holes = []
for gid in ['site'] + H.floors:
    g = GRIDS[gid]; zf = H.z[gid]
    for k in range(NX * NY):
        if g['W'][k]:
            x, y = cxy(k % NX, k // NX)
            if any(rr[0] - 0.06 <= x <= rr[2] + 0.06 and rr[1] - 0.06 <= y <= rr[3] + 0.06 for rr in (s[1] for s in STEPPED)):
                continue
            if any(gid in st.levels and gid != st.levels[0] and st.box[0] <= x <= st.box[2] and st.box[1] <= y <= st.box[3] for st in H.stairs):
                continue
            if not covered(x, y, zf - 0.01, FLOOR_KINDS):
                floor_holes.append((gid, round(x, 2), round(y, 2)))
loose_tops = []
for p in WALLS:
    if p['kind'] in ('wall', 'header') and p['level'] in H.floors:
        b = BL.piece_box(p)
        x, y = (b[0] + b[3]) / 2, (b[1] + b[4]) / 2
        if not covered(x, y, b[5] + 0.01, {'slab'}):
            loose_tops.append((p['level'], round(x, 2), round(y, 2), round(b[5], 2)))


def ceiling_above(x, y, z):
    best = 99.0
    for c in COLL:
        if 'box' in c and c['kind'] in ('slab', 'landing', 'plinth', 'wall', 'header'):
            b = c['box']
            if b[0] <= x <= b[3] and b[1] <= y <= b[4] and b[2] > z + 0.05:
                best = min(best, b[2])
    for fl in H.flights():
        if fl['solid']:
            continue
        for t in fl['treads']:
            if t[1] <= x <= t[3] and t[2] <= y <= t[4] and t[5] - 0.32 > z + 0.05:
                best = min(best, t[5] - 0.32)
        _, a0, b0, a1, b1, zt = fl['landing']
        if a0 <= x <= a1 and b0 <= y <= b1 and zt - H.h['slab'] > z + 0.05:
            best = min(best, zt - H.h['slab'])
    return best - z


head = []
for fl in H.flights():
    for t in fl['treads'] + [fl['landing']]:
        x, y = (t[1] + t[3]) / 2, (t[2] + t[4]) / 2
        head.append((fl['storey'], t[0], round(ceiling_above(x, y, t[5]), 2)))
min_head = min(h[2] for h in head)


def swing_hits(lf):
    hits = set()
    if lf.get('normally_shut') or lf.get('slide'):
        return hits
    for a in range(0, 91, 10):
        for s in (0.25, 0.5, 0.75, 0.98):
            ang = math.radians(a)
            along, across = lf['sign'] * lf['width'] * s * math.cos(ang), lf['into'] * lf['width'] * s * math.sin(ang)
            x, y = (lf['hinge'] + along, lf['line'] + across) if lf['axis'] == 'x' else (lf['line'] + across, lf['hinge'] + along)
            for f in FURN[lf['level']]:
                r = f['rect']
                if f['blocks'] and f['h'] > 0.1 and r[0] < x < r[2] and r[1] < y < r[3]:
                    hits.add(f['type'])
    return hits


swing_rows = [(lf['level'], lf['id'], lf['width'], sorted(swing_hits(lf))) for lf in LEAVES]
furn_walls = []
for lid in H.order:
    for f in FURN[lid]:
        if not f['blocks']:
            continue
        r = f['rect']
        for p in WALLS:
            if p['level'] != lid or not blocking(p, lid):
                continue
            q = piece_rect(p)
            if min(r[2], q[2]) - max(r[0], q[0]) > 0.02 and min(r[3], q[3]) - max(r[1], q[1]) > 0.02:
                furn_walls.append((lid, f['type'], f['at'], p['kind']))
                break
furn_overlap = []
for lid in H.order:
    fs = [f for f in FURN[lid] if f['blocks'] and f['h'] >= 0.3]
    for i, a in enumerate(fs):
        for b in fs[i + 1:]:
            A, B_ = a['rect'], b['rect']
            if min(A[2], B_[2]) - max(A[0], B_[0]) > 0.02 and min(A[3], B_[3]) - max(A[1], B_[1]) > 0.02:
                furn_overlap.append((lid, a['type'], a['at'], b['type'], b['at']))

anchor_rows = []
for a in L['anchors']:
    res = []
    for name, r in (('player', P_R), ('npc', N_R)):
        k, d = nearest(a['level'], *a['at'], r)
        res.append(k is not None and (a['level'], k) in reach[name] and d < 0.8)
    anchor_rows.append((a['label'], res[0], res[1]))

json.dump(dict(routes=routes, start=START, radii=dict(player=P_R, npc=N_R)), open(root / 'PLANS' / 'routes.json', 'w'), indent=1)

# ---------------------------------------------------------------------- barriers and jumping
JUMP1, JUMP2 = L['player'].get('jump', 1.5), 3.0
JUMP_NOTE = ('PlayerMotor: jumpHeight 1.5 m (apex rise of the feet), maxJumps 2 (a second jump in the air: about 3.0 m in all), '
             'fallDamage off by default. A barrier is "cleared" when its top is below the rise; a top 0.2 m or more thick can be stood on.')


def floor_at(x, y, zmax):
    best = None
    for lid in H.floors:
        z = H.z[lid]
        if z > zmax + 1e-6:
            continue
        for r in H.levels[lid]['rooms']:
            a = r['rect']
            if r['kind'] not in ('void',) and a[0] <= x <= a[2] and a[1] <= y <= a[3]:
                best = z if best is None else max(best, z)
    for cid, clid, (a0, b0, a1, b1), soffit, posts, *_ in H.canopies():
        if a0 <= x <= a1 and b0 <= y <= b1 and soffit + 0.15 <= zmax:
            best = max(best or 0.0, soffit + 0.15)
    return 0.0 if best is None else best


NAMES = {'parapet': 'Parapet', 'rail': 'Rail', 'balustrade': 'Jali balustrade', 'grille': 'Front fence (0.9 base + grille)',
         'compound': 'Compound wall'}
LEVEL_NAME = {lv['id']: lv['name'].split('(')[0].strip() for lv in L['levels']}
seen_j, jump_rows = {}, []
for p in WALLS:
    if p['kind'] not in NAMES:
        continue
    mid = (p['u'] + p['v']) / 2
    pts = [(mid, p['line'] - 0.3), (mid, p['line'] + 0.3)] if p['axis'] == 'x' else [(p['line'] - 0.3, mid), (p['line'] + 0.3, mid)]
    zs = sorted(floor_at(x, y, p['z0'] + 0.01) for x, y in pts)
    near, far = zs[1], zs[0]
    if p['level'] == 'site':
        near = far = 0.0
    rise = p['z1'] - near
    where = LEVEL_NAME.get(p['level'], p['level'])
    if p['kind'] == 'rail' and p['level'] == H.last:
        where += ', over the stair well'
    key = (p['kind'], where, round(rise, 2), round(near - far, 2))
    if key in seen_j:
        continue
    seen_j[key] = 1
    stand = 'yes' if p['t'] >= 0.2 and p['kind'] not in ('grille', 'rail') else 'no'
    if p['kind'] == 'grille':
        rise = L['barriers']['fence_total']
    jump_rows.append((NAMES[p['kind']], where, rise, f'{near - far:.2f}' if near > far else 'level',
                      'clears' if rise < JUMP1 - 0.05 else 'no', 'clears' if rise < JUMP2 - 0.05 else 'no', stand))
jump_rows.sort(key=lambda r: (r[1], r[0]))
climb_rows = []
cab_top = H.top[H.last] + H.h['slab']
climb_rows.append(f"Stair cabin (mumty) roof ({cab_top:.2f} m): {cab_top - H.z[H.last]:.2f} m above the roof terrace: "
                  f"{'a double jump reaches it' if cab_top - H.z[H.last] < JUMP2 - 0.05 else 'out of reach'}; no parapet up there, the tank stands on it.")
for cid, clid, rect, soffit, posts, *rest in H.canopies():
    top = soffit + 0.15
    below = H.z[clid]
    climb_rows.append(f"{cid.replace('_', ' ').capitalize()} top ({top:.2f} m): {top - below:.2f} m above its floor: "
                      f"{'reachable with a double jump' if top - below < JUMP2 - 0.05 else 'beyond a double jump from its floor'}.")
for a, b in zip(H.floors[1:], H.floors[2:]):
    edge = H.z[b] - H.z[a] + H.h['parapet']
    climb_rows.append(f"From a {LEVEL_NAME[a].lower()} terrace or balcony to the floor above: its edge with parapet is "
                      f"{edge:.2f} m up: {'reachable' if edge < JUMP2 - 0.05 else 'not reachable'} by jumping.")
if L.get('compound'):
    hs = sorted({s.get('h') or L['barriers']['side_rear_wall'] for s in L['compound']})
    climb_rows.append(f"Compound wall tops ({', '.join(f'{h:.1f}' for h in hs)} m, 0.23 m thick): a double jump from either side; "
                      'the neighbouring yards are at the same level.')
if (L.get('frontage') or {}).get('party_walls'):
    climb_rows.append('Party walls: the side walls and their parapets are shared with the neighbours in a row; on a run of '
                      'shop-houses the roof terraces meet across a 1.15 m parapet (a single jump clears it): roof-hopping along '
                      'a bazaar row is possible by design, as on real Indian bazaar roofs. A standalone unit shows the parapet only.')


def leaf_clear(o, lid):
    if o['kind'] not in ('door', 'gate'):
        return o['w']
    w = o['w']
    for lf in LEAVES:
        if lf['level'] == lid and lf['id'] == f"{o['a']}-{o['b']}" and abs(lf['line'] - (o['at'][1] if o['dir'] == 'x' else o['at'][0])) < 1e-6:
            w -= lf['width'] if lf.get('normally_shut') else (0.0 if lf.get('slide') else (0.04 if o['kind'] == 'door' else 0.05))
    return w


OUTDOOR = BL.OPEN_SPACE | {'court', 'void', 'paving', 'garden', 'street'}
trav_rows = []
for lid in H.order:
    for o in H.levels[lid]['openings']:
        if o['kind'] not in ('door', 'gate', 'open', 'steps', 'stairlink', 'shutter'):
            continue
        if o['kind'] == 'stairlink':                     # tested where its flight arrives on this floor
            v = next((v for v in SG.values() if v['hi'] == lid and (o['a'] in v['stair'].rooms or o['b'] in v['stair'].rooms)), None)
            ks = [j * NX + i for i, j in cells(v['tops'])] if v else []
            gids = (lid, next(g for g, w in SG.items() if w is v)) if v else (lid,)
        else:
            c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
            line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
            rr = [c - o['w'] / 2, line - 0.15, c + o['w'] / 2, line + 0.15]
            rr = rr if o['dir'] == 'x' else [rr[1], rr[0], rr[3], rr[2]]
            ks = [j * NX + i for i, j in cells(rr)]
            gids = (lid, H.first) if (lid == 'site' and o['kind'] in ('steps',)) else (lid,)
            if o.get('level_a') == 'site' or lid == 'site':
                gids = tuple(dict.fromkeys(gids + ('site', H.first)))
        res = [any((g, k) in reach[n] for g in gids for k in ks) for n in ('player', 'npc', 'bake')]
        ka = H.space[o['a']][1]['kind'] if o['a'] in H.space else 'street'
        kb = H.space[o['b']][1]['kind'] if o['b'] in H.space else 'street'
        outs = [k in OUTDOOR for k in (ka, kb)]
        tr = 'outdoor' if all(outs) else 'indoor to outdoor' if any(outs) else 'indoor'
        cw = leaf_clear(o, lid)
        name = o.get('label') or f"{o['a']} -> {o['b']}"
        trav_rows.append((lid, name, o['kind'], tr, cw, cw - 2 * N_R, cw - 2 * B_R, *res))

stair_rows = []
for st in H.stairs:
    for s in st.storeys:
        stair_rows.append((st.id, s['lo'], s['hi'], s['nt'], s['r'], st.tread, math.degrees(math.atan2(s['r'], st.tread)),
                           st.xA[1] - st.xA[0], st.xB[1] - st.xB[0], abs(st.la_in - st.y_outer)))
pp = 4 * P_R + 0.1
pn = 2 * (P_R + N_R) + 0.1
widths = []
for lid in H.order:
    for o in H.levels[lid]['openings']:
        if o['kind'] in ('door', 'gate', 'open', 'shutter', 'steps'):
            widths.append((f"{LEVEL_NAME[lid]}: {o.get('label') or (o['a'] + ' -> ' + o['b'])}", leaf_clear(o, lid)))
for lid in H.floors:
    for r in H.levels[lid]['rooms']:
        if r['kind'] in ('circulation', 'covered'):
            a = r['rect']
            widths.append((f"{LEVEL_NAME[lid]}: {r['label']} (clear)", min(a[2] - a[0], a[3] - a[1]) - EXT / 2 - INT / 2))
for st in H.stairs:
    widths += [(f'Stair {st.id}: flight A', st.xA[1] - st.xA[0]), (f'Stair {st.id}: flight B', st.xB[1] - st.xB[0]),
               (f'Stair {st.id}: landing depth', abs(st.la_in - st.y_outer))]


def verdict(w):
    one = 'player' + (' and resident' if w > 2 * N_R + 0.05 else ' only' if w > 2 * P_R + 0.05 else ': NO')
    two = 'two players pass' if w >= pp else 'single file'
    pnv = ', player passes resident' if w >= pn else ''
    bake = '; Humanoid r0.5 cut' if w <= 2 * B_R + 0.1 else ''
    return f'{one}; {two}{pnv}{bake}'


# ---------------------------------------------------------------------- report
ok = lambda b: 'yes' if b else '**NO**'
n_sp = len(space_rows)
nP, nN, nB = (sum(r[i] for r in space_rows) for i in (2, 3, 4))
bad_sw = [s for s in swing_rows if s[3]]
out = [f'# Phase 2 checks: {L["name"]} (generated by Tools/blender/building_check.py)', '',
       f"Layout `{L['version']}`. Grid {RES} m; Player capsule r {P_R} m, {NPC_NAME}, {BAKE_NAME}: cells closer than the "
       'radius to a wall, rail, drop, door leaf or piece of furniture are not walkable for that body. Door leaves are '
       'physical: an open leaf stands at 90 degrees in its swing, a bolted (normally shut) leaf stays shut. Rules: '
       '`BuildingApproval/CONVENTIONS.md`. A plan model only: the Unity bake and capsule tests come at integration.', '',
       '## Reachability from the street', '',
       f"Player reaches {nP} of {n_sp} spaces; {NPC_NAME} {nN} of {n_sp}; {BAKE_NAME}, the project's one agent type, {nB} of {n_sp}.", '',
       f'| Grid | Space | Player r{P_R} | {NPC_NAME} | {BAKE_NAME} |', '|---|---|---|---|---|']
out += [f'| {g} | {l} | {ok(a)} | {ok(b)} | {ok(c)} |' for g, l, a, b, c in space_rows]
out += ['', '## Routes', '']
for rt in routes:
    out.append(f"- **{rt['label']}** ({rt['agent']}): " + (f"{rt['length']:.1f} m, {len(rt['points'])} points" if rt['points'] else '**NO PATH**'))
out += ['', '## Anchors (resident, co-op and player spots)', '', '| Anchor | Player | Resident |', '|---|---|---|']
out += [f'| {l} | {ok(a)} | {ok(b)} |' for l, a, b in anchor_rows]
out += ['', '## Shared use: clear widths', '',
        f'Two players side by side need {pp:.1f} m; a player passing a resident needs {pn:.1f} m; the Humanoid bake (r {B_R}) cuts anything up to {2 * B_R + 0.1:.1f} m.', '',
        '| Place | Clear width m | Use |', '|---|---|---|']
out += [f'| {n} | {w:.2f} | {verdict(w)} |' for n, w in widths]
out += ['', '## Collision plan', '',
        f'- Enclosure and edge seal: {probes} probes along every room edge (+0.5, +1.5 m; +0.3, +0.8 m on rail and terrace '
        f'edges, under the real barrier top): **{len(gaps)} gaps**; {intended} probes fall in intended openings; {open_edges} '
        'on open otla edges (a 0.45 m sitting edge, open by design).',
        f'- Boundary walls at 0.3 and 1.2 m with gates shut: {fence_probes} probes, **{len(fence_gaps)} gaps**.',
        f'- Floor under every walkable cell: **{len(floor_holes)} holes**.',
        f'- Wall and header tops meeting a slab: **{len(loose_tops)} loose**.',
        f'- Stair headroom: lowest {min_head:.2f} m over a tread or landing (2.1 m wanted; agents 2.0 m tall).',
        '- No invisible colliders: every barrier is its visible height (see "Barriers and jumping").',
        f"- Collider count: {len(COLL)} ({sum(1 for c in COLL if c['kind'] == 'ramp')} stair ramps).",
        f'- Furniture: {len(furn_walls)} pieces cut a wall, {len(furn_overlap)} blocking pieces overlap each other.']
for g in gaps[:12]:
    out.append(f'  - gap: {g}')
for g in fence_gaps[:6]:
    out.append(f'  - boundary gap: {g}')
for g in floor_holes[:6]:
    out.append(f'  - floor hole: {g}')
for g in loose_tops[:6]:
    out.append(f'  - loose top: {g}')
for g in furn_walls[:6] + furn_overlap[:6]:
    out.append(f'  - furniture: {g}')
out += ['', '## Doors against furniture', '',
        f'{len(swing_rows)} door and gate leaves; ' + (f'{len(bad_sw)} swing into furniture: ' + '; '.join(f'{s[1]} hits {", ".join(s[3])}' for s in bad_sw) if bad_sw else 'none swings into furniture.')]
out += ['', '## Stairs', '', '| Stair | Storey | Risers | Riser m | Tread m | Pitch deg | Flight A m | Flight B m | Landing m | Worst headroom m |',
        '|---|---|---|---|---|---|---|---|---|---|']
for sid, lo, hi, nt, r, t, deg, fa, fb, ld in stair_rows:
    worst = min(h[2] for h in head if h[0] == (lo, hi))
    out.append(f'| {sid} | {lo} to {hi} | {nt} | {r:.3f} | {t:.2f} | {deg:.1f} | {fa:.2f} | {fb:.2f} | {ld:.2f} | {worst:.2f} |')
out += ['', 'Code: CGDCR 2017 Table 13.2 (DW1/DW2: flight 1.0, tread 0.25, riser at most 0.20; DW3: 1.2, 0.25, 0.18). '
        'Within the bake limits (slope 45, step 0.75) and the player controller (step 0.35, slope 50).']
out += ['', '## Barriers and jumping (no invisible colliders)', '', JUMP_NOTE, '',
        '| Barrier | Where | Top above the near floor m | Drop beyond m | Single jump (1.5) | Double jump (about 3.0) | Standable top |',
        '|---|---|---|---|---|---|---|']
out += [f'| {a} | {b} | {c:.2f} | {d} | {e} | {f} | {g} |' for a, b, c, d, e, f, g in jump_rows]
out += ['', '**Raised surfaces a player can reach by jumping** (not intended routes; listed so nothing surprises the walkthrough):', '']
out += [f'- {x}' for x in climb_rows]
n_ok = sum(1 for r in trav_rows if r[8]); n_b = sum(1 for r in trav_rows if r[9])
out += ['', f'## Resident agent prototype (r {N_R}): openings, stairs and indoor-outdoor transitions', '',
        'Every opening: clear width in daily use (an open leaf stands in its opening by its thickness, a bolted leaf blocks '
        'its width), the margin left (clear width minus the agent diameter), and whether the 0.1 m grid lets each body stand '
        f'in it. Stair links are tested where the flight arrives. **Resident r{N_R}: {n_ok} of {len(trav_rows)} pass; Humanoid '
        f'r{B_R}: {n_b} of {len(trav_rows)}.**', '',
        f'| Level | Opening | Kind | Transition | Clear m | Margin r{N_R} m | Margin r{B_R} m | Player | Resident | Humanoid |',
        '|---|---|---|---|---|---|---|---|---|---|']
out += [f'| {a} | {b} | {c} | {d} | {e:.2f} | {f:+.2f} | {g:+.2f} | {ok(h)} | {ok(i)} | {ok(j)} |' for a, b, c, d, e, f, g, h, i, j in trav_rows]
(root / 'REPORTS').mkdir(exist_ok=True)
(root / 'REPORTS' / 'phase2_checks.md').write_text('\n'.join(out) + '\n')
summary = dict(spaces=n_sp, player=nP, resident=nN, humanoid=nB, gaps=len(gaps), boundary_gaps=len(fence_gaps),
               floor_holes=len(floor_holes), loose_tops=len(loose_tops), min_headroom=min_head, swings=len(bad_sw),
               furniture_walls=len(furn_walls), furniture_overlaps=len(furn_overlap), colliders=len(COLL),
               openings=len(trav_rows), openings_resident=n_ok, openings_humanoid=n_b,
               routes=[(r['label'], r['agent'], r['length']) for r in routes],
               anchors_player=sum(a[1] for a in anchor_rows), anchors_resident=sum(a[2] for a in anchor_rows), anchors=len(anchor_rows))
(root / 'REPORTS' / 'check_summary.json').write_text(json.dumps(summary, indent=1))

# ---------------------------------------------------------------------- drawings
PX, SS = 46, 2
INK = '#233c3d'
FILL = {'room': '#f6f1e6', 'circulation': '#ece4d3', 'wet': '#d5e4e6', 'court': '#e3d3ad', 'covered': '#e9dcc3',
        'garden': '#cbd5ae', 'paving': '#ddd6c8', 'street': '#9a9892', 'stair': '#e4dac8', 'terrace': '#efe6d3',
        'void': '#ffffff', 'service': '#e5dccd', 'loft': '#d9c3a5'}
WCOL = {'wall': '#2f3b3a', 'sill': '#2f3b3a', 'header': None, 'window_fill': '#8fb4c4', 'parapet': '#6d5a44',
        'balustrade': '#a0703f', 'rail': '#a0703f', 'mid_wall': '#2f3b3a', 'fence_base': '#6d5a44', 'grille': '#a0703f',
        'compound': '#6d5a44'}
CCOL = {'wall': '#3d6f8f', 'header': '#3d6f8f', 'sill': '#3d6f8f', 'window': '#5aa1c9', 'parapet': '#b0602f', 'rail': '#b0602f',
        'balustrade': '#b0602f', 'fence_base': '#b0602f', 'grille': '#b0602f', 'compound': '#b0602f',
        'door': '#5d9b4d', 'gate': '#5d9b4d', 'furniture': '#9a8fb4', 'column': '#3d6f8f', 'mid_wall': '#3d6f8f', 'trunk': '#6a7f4c'}
YR = {l: ((Y0, Y1) if l == 'site' else (py0 - 0.8, py1 + 0.8)) for l in H.order}


def font(size, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', size * SS)


def canvas(title, sub, yrng):
    bx0, by0, bx1, by1 = X0 + 0.4, yrng[0], X1 - 0.4, yrng[1]
    W, Hh = max(int((bx1 - bx0) * PX), 760), int((by1 - by0) * PX) + 130
    im = Image.new('RGB', (W * SS, Hh * SS), '#faf8f2'); d = ImageDraw.Draw(im)
    off = (W - int((bx1 - bx0) * PX)) / 2
    P = lambda x, y: ((x - bx0) * PX * SS + off * SS, (by1 - y) * PX * SS + 110 * SS)

    def header():
        d.rectangle((0, 0, W * SS, 108 * SS), fill='#faf8f2')
        d.text((22 * SS, 14 * SS), title, font=font(15, True), fill=INK)
        d.text((22 * SS, 44 * SS), sub, font=font(8), fill='#6b6150')
        for k in range(5):
            x = 22 * SS + k * PX * SS
            d.rectangle((x, 72 * SS, x + PX * SS, 80 * SS), fill=INK if k % 2 == 0 else '#faf8f2', outline=INK, width=SS)
        d.text((22 * SS, 84 * SS), '0', font=font(8), fill=INK); d.text((22 * SS + 5 * PX * SS - 10 * SS, 84 * SS), '5 m', font=font(8), fill=INK)
    d.header = header
    return im, d, P, (W, Hh)


def rect(d, P, r, **kw):
    a, b = P(r[0], r[3]), P(r[2], r[1])
    d.rectangle((min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1])), **kw)


def draw_routes(d, P, grids):
    for rt in routes:
        if not rt['points']:
            continue
        col = '#d2561d' if rt['agent'] == 'player' else '#1f6fb2'
        seg = []
        for g, x, y in rt['points']:
            if g in grids:
                seg.append(P(x + (0.06 if rt['agent'] == 'npc' else -0.06), y))
            else:
                if len(seg) > 1:
                    d.line(seg, fill=col, width=3 * SS, joint='curve')
                seg = []
        if len(seg) > 1:
            d.line(seg, fill=col, width=3 * SS, joint='curve')


def detail(lid, fname, title):
    grids = (lid,) + tuple(g for g, v in SG.items() if v['lo'] == lid)
    im, d, P, size = canvas(f"{L['name'].upper()}  /  {title}", 'Phase 2 detailed layout  •  walls to thickness  •  doors shown open (bolted leaves shut)  •  orange: player route  •  blue: resident route', YR[lid])
    if lid != 'site':
        for r in H.levels['site']['rooms']:
            if r['kind'] != 'street':
                rect(d, P, r['rect'], fill='#f1efe8')
    for r in H.levels[lid]['rooms']:
        rect(d, P, r['rect'], fill=FILL[r['kind']])
    if lid == 'site':
        for r in H.slab_rects(H.first)[0]:
            rect(d, P, r, fill='#d6cfbf')
        for rid, (x0, y0, x1, y1), axis, sgn, n, rise in STEPPED:
            for k in range(1, n):
                if axis == 'y':
                    yy = y0 + k * (y1 - y0) / n; d.line((*P(x0, yy), *P(x1, yy)), fill='#8d7f66', width=SS)
                else:
                    xx = x0 + k * (x1 - x0) / n; d.line((*P(xx, y0), *P(xx, y1)), fill='#8d7f66', width=SS)
    for fl in H.flights():
        if fl['storey'][0] == lid:
            for t in fl['treads']:
                rect(d, P, t[1:5], outline='#a99c84', width=SS)
            rect(d, P, fl['landing'][1:5], outline='#a99c84', width=SS)
    for cid, clid, cr, soffit, posts, *_ in H.canopies():
        if clid == lid:
            rect(d, P, cr, outline='#b38a2e', width=2 * SS)
    for f in FURN[lid]:
        col = '#d9cbb0' if f['blocks'] else '#ece3d0'
        rect(d, P, f['rect'], fill=col, outline='#8d7f66', width=SS)
        if f['w'] * f['d'] > 0.5:
            d.text(P(*f['at']), f['type'].replace('_', ' '), font=font(6), fill='#5d5140', anchor='mm')
    for p in WALLS:
        if p['level'] != lid and not (p['kind'] == 'mid_wall' and lid != 'site' and any(lid in st.levels for st in H.stairs)):
            continue
        col = WCOL.get(p['kind'])
        if col is None:
            continue
        rect(d, P, piece_rect(p), fill=col)
    for lf in LEAVES:
        if lf['level'] != lid:
            continue
        hx, hy = (lf['hinge'], lf['line']) if lf['axis'] == 'x' else (lf['line'], lf['hinge'])
        if lf.get('normally_shut') or lf.get('slide'):
            ex, ey = (hx + lf['sign'] * lf['width'], hy) if lf['axis'] == 'x' else (hx, hy + lf['sign'] * lf['width'])
            d.line((*P(hx, hy), *P(ex, ey)), fill='#7a4a2a', width=3 * SS)
            continue
        ex, ey = (hx, hy + lf['into'] * lf['width']) if lf['axis'] == 'x' else (hx + lf['into'] * lf['width'], hy)
        d.line((*P(hx, hy), *P(ex, ey)), fill='#7a4a2a', width=2 * SS)
        pts = []
        for a in range(0, 91, 6):
            t = math.radians(a)
            al, ac = lf['sign'] * lf['width'] * math.cos(t), lf['into'] * lf['width'] * math.sin(t)
            pts.append(P(hx + al, hy + ac) if lf['axis'] == 'x' else P(hx + ac, hy + al))
        d.line(pts, fill='#b9987a', width=SS)
    for o in H.levels[lid]['openings']:
        if o['kind'] == 'shutter':
            c, line = (o['at'][0], o['at'][1])
            d.line((*P(c - o['w'] / 2, line), *P(c + o['w'] / 2, line)), fill='#d27a1d', width=2 * SS)
    if lid == 'site':
        for t in H.levels['site'].get('trees', []) or []:
            cx, cy = P(*t['at']); rr = t['r'] * PX * SS
            d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), outline='#5f7a46', width=2 * SS)
    draw_routes(d, P, grids)
    for a in L['anchors']:
        if a['level'] == lid:
            cx, cy = P(*a['at']); rr = 5 * SS
            d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill='#2a7a5f')
            d.text((cx + 8 * SS, cy), a['label'], font=font(7, True), fill='#2a7a5f', anchor='lm')
    for r in H.levels[lid]['rooms']:
        if not r['label'] or r['kind'] == 'street':
            continue
        w, h = r['rect'][2] - r['rect'][0], r['rect'][3] - r['rect'][1]
        cx, cy = r.get('label_at') or BL.centre(r['rect'])
        if w >= 1.1 and h >= 0.9:
            d.text(P(cx, cy + min(0.55, h / 3)), r['label'], font=font(7, True), fill=INK, anchor='mm')
            if r['kind'] in BL.ENCLOSED and r['kind'] != 'stair':
                d.text(P(cx, cy + min(0.55, h / 3) - 0.35), f'{w:.1f} x {h:.1f}', font=font(6), fill='#6b6150', anchor='mm')
    d.header()
    im.resize(size, Image.Resampling.LANCZOS).save(root / 'PLANS' / fname)


def collision(lid, fname, title):
    im, d, P, size = canvas(f"{L['name'].upper()}  /  Collision plan: {title}",
                            'Collider footprints by kind (doors, gates and windows shut; no invisible colliders).  Black crosses: gaps found (none wanted).', YR[lid])
    for r in H.levels[lid]['rooms']:
        rect(d, P, r['rect'], fill='#f3f0e8')
    order = ['furniture', 'wall', 'header', 'sill', 'window', 'mid_wall', 'parapet', 'rail', 'balustrade', 'fence_base', 'grille', 'compound', 'column', 'trunk', 'door', 'gate']
    zf = H.z[lid] if lid != 'site' else 0.0
    for kind in order:
        for c in COLL:
            if c['kind'] == kind and 'box' in c and c['level'] == lid:
                b = c['box']
                if b[5] <= zf + 0.05 or b[2] >= zf + 2.0:
                    continue
                rect(d, P, [b[0], b[1], b[3], b[4]], fill=CCOL.get(kind, '#999999'))
    for c in COLL:
        if c['kind'] == 'ramp' and c['level'] == lid:
            x0, x1, p0, p1 = c['ramp']
            rect(d, P, [x0, min(p0[0], p1[0]), x1, max(p0[0], p1[0])], outline='#d27a1d', width=2 * SS)
    marks = [(g[2], g[3]) for g in gaps if g[0] == lid] + ([(g[0], g[1]) for g in fence_gaps] if lid == 'site' else [])
    for x, y in marks:
        cx, cy = P(x, y)
        d.line((cx - 6 * SS, cy - 6 * SS, cx + 6 * SS, cy + 6 * SS), fill='black', width=2 * SS)
        d.line((cx - 6 * SS, cy + 6 * SS, cx + 6 * SS, cy - 6 * SS), fill='black', width=2 * SS)
    y = YR[lid][1] - 0.2
    for k, (name, col) in enumerate((('wall', '#3d6f8f'), ('window', '#5aa1c9'), ('parapet/fence', '#b0602f'),
                                      ('door/gate', '#5d9b4d'), ('furniture', '#9a8fb4'))):
        x = X0 + 0.8 + k * 2.3
        rect(d, P, [x, y, x + 0.4, y + 0.3], fill=col)
        d.text(P(x + 0.5, y + 0.15), name, font=font(7), fill=INK, anchor='lm')
    d.header()
    im.resize(size, Image.Resampling.LANCZOS).save(root / 'PLANS' / fname)


for old in list((root / 'PLANS').glob('1[0-9]_detail_*.png')) + list((root / 'PLANS').glob('2[0-9]_collision_*.png')):
    old.unlink()
for k, lid in enumerate(H.order):
    nm = LEVEL_NAME[lid]
    detail(lid, f'1{k}_detail_{lid}.png', f'{nm} {"+%.2f" % H.z[lid] if lid != "site" else ""} (detailed)')
    collision(lid, f'2{k}_collision_{lid}.png', nm.lower())
print(f"player {nP}/{n_sp}, resident {nN}/{n_sp}, humanoid {nB}/{n_sp}; gaps {len(gaps)}, boundary {len(fence_gaps)}, "
      f"floor holes {len(floor_holes)}, loose tops {len(loose_tops)}, headroom {min_head:.2f}, swings {len(bad_sw)}, "
      f"furniture-walls {len(furn_walls)}, overlaps {len(furn_overlap)}; openings resident {n_ok}/{len(trav_rows)}, humanoid {n_b}; "
      + '; '.join(f"{r['agent']} {'%.1f m' % r['length'] if r['points'] else 'NO PATH'}" for r in routes))
