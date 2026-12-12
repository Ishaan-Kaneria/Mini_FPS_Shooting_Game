"""Phase 2 checks and detailed plans for a house layout (layout.json read through house_layout.py).

    python3 Tools/blender/house_plan_check.py BuildingApproval/KesarBungalow_v1

A walkable grid per floor (0.1 m), shrunk by the agent's radius (player capsule, NPC NavMesh agent), joined through the
entrance steps, the back steps and each stair flight. Writes:
  PLANS/routes.json             routes and reachability (read by the Blender generator to draw the routes)
  PLANS/1x_detail_<level>.png   walls to thickness, windows, door swings, furniture, routes, anchors
  PLANS/2x_collision_<level>.png  collider footprints by kind, and any gap found
  REPORTS/phase2_checks.md      every check and its result
This is a model of the plan, not Unity: NavMesh, capsule and collision behaviour are proven only at integration.
"""
import heapq, json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import house_layout as HL
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1])
L = HL.load(root)
H = HL.House(L)
RES, X0, Y0, X1, Y1 = 0.1, -8.5, -3.5, 8.5, 24.5
NX, NY = round((X1 - X0) / RES), round((Y1 - Y0) / RES)
P_R, N_R = L['player']['radius'], L['npc_agent']['radius']
B_R = 0.5   # ProjectSettings/NavMeshAreas.asset agent type 0 (Humanoid): the radius the NavMesh bake erodes by
NAV = L.get('navigation')       # v2 on: the Resident prototype replaces the 0.4 component radius, and door leaves are physical
if NAV:
    N_R, B_R = NAV['resident']['radius'], NAV['humanoid']['radius']
NPC_NAME = f'Resident r{N_R} (prototype)' if NAV else f'NPC r{N_R}'
BAKE_NAME = f'Humanoid r{B_R} (today)' if NAV else f'Bake r{B_R}'
sb, mid, la = H.stair_box, L['stair']['mid_wall'], L['stair']['landing']
XE0, XE1, XW0, XW1 = mid[1], sb[2] - HL.EXT / 2, sb[0] + HL.INT / 2, mid[0]
FOOT = [XE0, H.foot_y - 0.3, XE1, sb[3] + 0.6]      # bottom of a storey's stair (east flight)
TOPS = [XW0, H.foot_y - 0.3, XW1, sb[3] + 0.6]      # top of a storey's stair (west flight)
WALLS = H.walls()
LEAVES = H.leaves()
FURN = {lid: H.furniture(lid) for lid in H.order}
COLL = H.colliders()


def cells(r):
    i0 = max(0, math.ceil((r[0] - X0) / RES - 0.5)); i1 = min(NX - 1, math.floor((r[2] - X0) / RES - 0.5))
    j0 = max(0, math.ceil((r[1] - Y0) / RES - 0.5)); j1 = min(NY - 1, math.floor((r[3] - Y0) / RES - 0.5))
    for j in range(j0, j1 + 1):
        for i in range(i0, i1 + 1):
            yield i, j


def cxy(i, j):
    return X0 + (i + 0.5) * RES, Y0 + (j + 0.5) * RES


def piece_rect(p):
    b = HL.piece_box(p)
    return [b[0], b[1], b[3], b[4]]


# ---------------------------------------------------------------------- grids
GRID_LEVEL = {'site': 'site', 'gf': 'gf', 'stairA': 'gf', 'ff': 'ff', 'stairB': 'ff', 'roof': 'roof'}


def blocking(p, lid):
    floor = H.z[lid] if lid != 'site' else 0.0
    return p['z0'] < floor + 1.9 and p['z1'] > floor + 0.3


def build(gid):
    lid = GRID_LEVEL[gid]
    walk, obst, neutral = [], [], []
    if gid == 'site':
        walk = [r['rect'] for r in H.levels['site']['rooms']]
        plinth, _ = H.slab_rects('gf')
        obst += plinth
        clear = [H.space['steps'][1]['rect'], H.space['back_steps'][1]['rect']]
    elif gid in ('gf', 'ff', 'roof'):
        for r in H.levels[gid]['rooms']:
            if r['kind'] == 'void':
                obst.append(r['rect'])
            elif r['kind'] != 'stair':
                walk.append(r['rect'])
        if gid == 'gf':
            walk += [H.space['steps'][1]['rect'], H.space['back_steps'][1]['rect'], FOOT]
        elif gid == 'ff':
            walk += [FOOT, TOPS]
        else:
            walk += [[sb[0], sb[3], sb[2], sb[3] + 1.0], TOPS]
        neutral.append(sb)
        clear = []
    else:                                   # a storey's stair: flights, landing, and a little of each floor beyond
        walk = [[XE0, la[1], XE1, sb[3] + 0.6], [XW0, la[0] + HL.EXT / 2, XE1, la[1]], [XW0, la[1], XW1, sb[3] + 0.6]]
        obst.append([mid[0], sb[3], mid[1], sb[3] + 0.6])     # keeps the foot and the top apart beyond the mid wall
        clear = []
    W = bytearray(NX * NY); O = bytearray(NX * NY); N = bytearray(NX * NY)
    for r in walk:
        for i, j in cells(r):
            W[j * NX + i] = 1
    for r in neutral:
        for i, j in cells(r):
            N[j * NX + i] = 1
    for p in WALLS:
        lv = p['level']
        if lv == lid or (p['kind'] == 'mid_wall' and gid != 'site'):
            if gid.startswith('stair') and p['kind'] != 'mid_wall':
                q = piece_rect(p)
                if q[0] < TOPS[2] and q[2] > TOPS[0] and q[1] < TOPS[3] and q[3] > TOPS[1]:
                    continue        # the top of the upper flight runs over this storey's wall (its floor's walls are on the next grid)
            if blocking(p, lid) or p['kind'] == 'mid_wall':
                obst.append(piece_rect(p))
    for c in H.levels[lid].get('columns', []):
        obst.append([c[0] - 0.15, c[1] - 0.15, c[0] + 0.15, c[1] + 0.15])
    if NAV and gid in ('site', 'gf', 'ff', 'roof'):   # door and gate leaves: open ones stand at 90 degrees, bolted ones stay shut
        for lf in LEAVES:
            if lf['level'] != lid:
                continue
            h, ln, sg, w = lf['hinge'], lf['line'], lf['sign'], lf['width']
            if lf.get('normally_shut'):
                a, b = sorted((h, h + sg * w)); c0, c1 = ln - 0.025, ln + 0.025
            else:
                a, b = sorted((h, h + sg * 0.05)); c0, c1 = sorted((ln, ln + lf['into'] * w))
            obst.append([a, c0, b, c1] if lf['axis'] == 'x' else [c0, a, c1, b])
    if lid == 'roof':
        obst += [[x - 0.05, y - 0.05, x + 0.05, y + 0.05] for x, y in H.canopy_posts()]
    if gid in ('site', 'gf', 'ff', 'roof'):
        for f in FURN[lid]:
            if f['blocks']:
                obst.append(f['rect'])
    if gid == 'site':
        for t in H.levels['site'].get('trees', []):
            x, y = t['at']; obst.append([x - 0.18, y - 0.18, x + 0.18, y + 0.18])
    for r in obst:
        for i, j in cells(r):
            O[j * NX + i] = 1
    for r in clear:
        for i, j in cells(r):
            O[j * NX + i] = 0
    if gid in ('site', 'gf', 'ff', 'roof'):          # off the floor (and not a stair): a drop or a wall
        for k in range(NX * NY):
            if not W[k] and not N[k]:
                O[k] = 1
    for k in range(NX * NY):
        if O[k]:
            W[k] = 0
    # chamfer distance (3-4) to the nearest obstacle, in metres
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
PORTALS = [('site', 'gf', H.space['steps'][1]['rect']), ('site', 'gf', H.space['back_steps'][1]['rect']),
           ('gf', 'stairA', FOOT), ('stairA', 'ff', TOPS), ('ff', 'stairB', FOOT), ('stairB', 'roof', TOPS)]


def valid(gid, k, r):
    g = GRIDS[gid]
    return g['W'][k] and g['dist'][k] > r - 1e-9


def search(start, r, goal=None):
    """Dijkstra over every grid; returns (costs, parents) or the path to goal."""
    links = {}
    for a, b, rect in PORTALS:
        for i, j in cells(rect):
            k = j * NX + i
            links.setdefault((a, k), []).append(b); links.setdefault((b, k), []).append(a)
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
        for g2 in links.get((g, k), []):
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


START = ('site', [-1.75, -1.6])
reach = {}
for name, r in (('player', P_R), ('npc', N_R), ('bake', B_R)):
    k, _ = nearest(START[0], *START[1], r)
    cost, _ = search((START[0], k), r)
    reach[name] = cost

# per space: reachable?
space_rows = []
for gid in ('site', 'gf', 'ff', 'roof', 'stairA', 'stairB'):
    if gid.startswith('stair'):
        rects = [('Stair ' + ('ground to first' if gid == 'stairA' else 'first to roof'), [XW0, la[0] + 0.115, XE1, H.foot_y])]
    else:
        rects = [(r['label'] or r['id'], r['rect']) for r in H.levels[gid]['rooms'] if r['kind'] not in ('void', 'street', 'stair')]
    for label, rect in rects:
        res = []
        for name in ('player', 'npc', 'bake'):
            ks = [j * NX + i for i, j in cells(rect)]
            res.append(any((gid, k) in reach[name] for k in ks))
        space_rows.append((gid, label, res[0], res[1], res[2]))


# routes
def path(points, r):
    out = []
    for (g0, p0), (g1, p1) in zip(points, points[1:]):
        k0, _ = nearest(g0, *p0, r); k1, _ = nearest(g1, *p1, r)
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
    simp = [pts[0]]                       # drop collinear points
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
    """Walking surface height on a grid at a point (stairs: tread or landing height)."""
    if gid in ('stairA', 'stairB'):
        fl = H.flights()[0 if gid == 'stairA' else 1]
        if y <= la[1]:
            return fl['landing'][5]
        if x >= mid[1]:
            t = (fl['foot_y'] - y) / H.tread
            return fl['base'] + max(0, min(9, math.ceil(t))) * H.r if y < fl['foot_y'] else fl['base']
        t = (y - la[1]) / H.tread
        return fl['landing'][5] + max(0, min(9, math.ceil(t))) * H.r if y < fl['foot_y'] else fl['top'][5]
    return H.z[GRID_LEVEL[gid]]


for rt in routes:
    if rt['points']:
        rt['points3'] = [(g, x, y, round(z_of(g, x, y), 3)) for g, x, y in rt['points']]

# ---------------------------------------------------------------------- collision checks
def covered(x, y, z, kinds=None, lv=None):
    for c in COLL:
        if 'box' not in c or (kinds and c['kind'] not in kinds):
            continue
        b = c['box']
        if b[0] - 1e-6 <= x <= b[3] + 1e-6 and b[1] - 1e-6 <= y <= b[4] + 1e-6 and b[2] - 1e-6 <= z <= b[5] + 1e-6:
            return c['kind']
    return None


def opening_at(lid, x, y):
    for o in H.levels[lid]['openings']:
        if o['kind'] in ('open', 'steps', 'rail', 'stairlink'):
            c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
            line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
            u, v = (x, y) if o['dir'] == 'x' else (y, x)
            if abs(v - line) < 0.02 and c - o['w'] / 2 - 1e-6 <= u <= c + o['w'] / 2 + 1e-6:
                return o['kind']
    return None


gaps, intended, probes = [], 0, 0
for lid in ('gf', 'ff', 'roof'):
    z0 = H.z[lid]
    for r in H.levels[lid]['rooms']:
        if r['kind'] not in HL.ENCLOSED and r['kind'] not in HL.OPEN_SPACE:
            continue
        for axis, line, u, v, n in H._edges(lid, r):
            if r['kind'] in HL.OPEN_SPACE and n is not None and (n['kind'] in HL.ENCLOSED or n['kind'] in HL.OPEN_SPACE or n['kind'] == 'court'):
                continue                         # a terrace joining a room or another terrace
            if r['kind'] in HL.ENCLOSED and n is not None and n['kind'] == 'stair' and r['kind'] == 'stair':
                continue
            t = u + 0.025
            while t < v:
                x, y = (t, line) if axis == 'x' else (line, t)
                kind = opening_at(lid, x, y)
                if lid == 'gf' and r['kind'] == 'covered' and kind == 'steps':
                    intended += 1; t += 0.05; continue
                rail_edge = NAV and (n is None or n['kind'] in ('void', 'court'))     # v2: an edge closed by a 1.15 m rail, probed under its top
                for dz in ((0.3, 0.8) if rail_edge else (0.5, 1.5)) if r['kind'] in HL.ENCLOSED else ((0.3, 0.8) if NAV else (0.5, 1.5, 1.9)):
                    probes += 1
                    if not covered(x, y, z0 + dz):
                        if kind in ('open', 'steps', 'stairlink') or (r['kind'] == 'stair' and n is not None and n['kind'] == 'circulation'):
                            intended += 1
                        else:
                            gaps.append((lid, r['id'], round(x, 2), round(y, 2), dz))
                t += 0.05
# plot boundary
px0, py0, px1, py1 = L['plot']
fence_gaps, fence_probes = [], 0
for axis, line, lo, hi in (('x', py0, px0, px1), ('x', py1, px0, px1), ('y', px0, py0, py1), ('y', px1, py0, py1)):
    t = lo + 0.025
    while t < hi:
        x, y = (t, line) if axis == 'x' else (line, t)
        for dz in ((0.3, 1.2) if NAV else (0.3, 1.2, 1.9)):
            fence_probes += 1
            if not covered(x, y, dz):
                fence_gaps.append((round(x, 2), round(y, 2), dz))
        t += 0.05
# floors under every walkable cell
FLOOR_KINDS = {'slab', 'plinth', 'landing', 'ground', 'steps'}
floor_holes = []
for gid in ('site', 'gf', 'ff', 'roof'):
    g = GRIDS[gid]; zf = H.z[GRID_LEVEL[gid]]
    for k in range(NX * NY):
        if g['W'][k]:
            x, y = cxy(k % NX, k // NX)
            if any(rr[0] - 0.06 <= x <= rr[2] + 0.06 and rr[1] - 0.06 <= y <= rr[3] + 0.06 for rr in (H.space['steps'][1]['rect'], H.space['back_steps'][1]['rect'])):
                continue                                  # entrance and back steps: step boxes, checked as steps
            if gid != 'gf' and sb[0] <= x <= sb[2] and sb[1] <= y < sb[3]:
                continue                                  # in the stair well: the flight (ramp and treads) is the floor
            if not covered(x, y, zf - 0.01, FLOOR_KINDS):
                floor_holes.append((gid, round(x, 2), round(y, 2)))
# wall tops meet a slab
loose_tops = []
for p in WALLS:
    if p['kind'] in ('wall', 'header') and p['level'] in ('gf', 'ff', 'roof'):
        b = HL.piece_box(p)
        x, y = (b[0] + b[3]) / 2, (b[1] + b[4]) / 2
        if not covered(x, y, b[5] + 0.01, {'slab'}):
            loose_tops.append((p['level'], round(x, 2), round(y, 2), round(b[5], 2)))


# stair headroom: the lowest thing above each tread centre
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
            if t[1] <= x <= t[3] and t[2] <= y <= t[4] and t[5] - 0.32 > z + 0.05:   # waist slab soffit under a tread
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


# door swings against furniture and walls
def swing_hits(lf):
    hits = set()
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


swing_rows = [(lf['level'], lf['id'], lf['width'], sorted(swing_hits(lf))) for lf in H.leaves()]
# furniture through walls
furn_walls = []
for lid in ('gf', 'ff', 'roof', 'site'):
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

# anchors
anchor_rows = []
GRID_OF = {'site': 'site', 'gf': 'gf', 'ff': 'ff', 'roof': 'roof'}
for a in L['anchors']:
    res = []
    for name, r in (('player', P_R), ('npc', N_R)):
        k, d = nearest(GRID_OF[a['level']], *a['at'], r)
        res.append(k is not None and (GRID_OF[a['level']], k) in reach[name] and d < 0.8)
    anchor_rows.append((a['label'], res[0], res[1]))

json.dump(dict(routes=routes, start=START, radii=dict(player=P_R, npc=N_R)), open(root / 'PLANS' / 'routes.json', 'w'), indent=1)

# ---------------------------------------------------------------------- barriers and jumping (v2 on)
JUMP1, JUMP2 = 1.5, 3.0      # PlayerMotor.jumpHeight apex rise; maxJumps = 2 (a second jump near the apex)
JUMP_NOTE = ('PlayerMotor: jumpHeight 1.5 m (apex rise of the feet), maxJumps 2 (a second jump in the air: about 3.0 m in all), '
             'fallDamage off by default. A barrier is "cleared" when its top is below the rise; a top 0.2 m or more thick can be stood on.')


def floor_at(x, y, zmax):
    """The highest surface at or below zmax at a point: room floors of each level, the ground, the porch canopy."""
    best = None
    for lid in ('gf', 'ff', 'roof'):
        z = H.z[lid]
        if z > zmax + 1e-6:
            continue
        for r in H.levels[lid]['rooms']:
            a = r['rect']
            if r['kind'] not in ('void',) and a[0] <= x <= a[2] and a[1] <= y <= a[3]:
                best = z if best is None else max(best, z)
    if 1.5 <= x <= 5.5 and 0.8 <= y <= 6.0 and H.h['porch_canopy_soffit'] + 0.2 <= zmax:
        best = max(best or 0.0, H.h['porch_canopy_soffit'] + 0.2)
    return 0.0 if best is None else best


NAMES = {'parapet': 'Parapet', 'rail': 'Rail', 'balustrade': 'Jali balustrade', 'grille': 'Front fence (0.9 base + grille)',
         'compound': 'Side and rear wall'}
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
    top = p['z1']
    rise = top - near
    where = {'site': 'plot line', 'gf': 'verandah', 'ff': 'first floor', 'roof': 'roof'}[p['level']]
    if p['kind'] == 'rail' and p['level'] == 'ff':
        where = 'first floor, round the court void'
    if p['kind'] == 'rail' and p['level'] == 'roof':
        where = 'roof landing, over the stair well'
    drop = top - p['z1'] + (near - far)
    key = (p['kind'], where, round(rise, 2), round(near - far, 2))
    if key in seen_j:
        continue
    seen_j[key] = 1
    stand = 'yes' if p['t'] >= 0.2 and p['kind'] not in ('grille', 'rail') else 'no'
    if p['kind'] == 'grille':
        rise = H.L['barriers']['fence_total']
    jump_rows.append((NAMES[p['kind']], where, rise, f'{near - far:.2f}' if near > far else 'level',
                      'clears' if rise < JUMP1 - 0.05 else 'no', 'clears' if rise < JUMP2 - 0.05 else 'no', stand))
jump_rows.sort(key=lambda r: (r[1], r[0]))
cy0 = H.h['porch_canopy_soffit'] + 0.2
climb_rows = [
    f'Gate piers (1.65 m, 0.3 m square): from the street with a double jump; from a pier the porch canopy ({cy0:.2f} m) is a second double jump.',
    f'Porch canopy top ({cy0:.2f} m): {"a double jump from the ground reaches it" if cy0 < JUMP2 - 0.05 else "just out of a double jump from the ground; reachable from a gate pier or the compound wall top"}.',
    f"Side and rear wall tops (1.8 m): a double jump from either side; the neighbour's plot is the same height.",
    f"Stair cabin (mumty) roof and tank ({H.top['roof'] + H.h['slab']:.2f} m): {H.top['roof'] + H.h['slab'] - H.z['roof']:.2f} m above the roof terrace, a double jump; no parapet, a 9 m drop on the east side.",
    f"Roof from the first-floor terraces: the roof slab edge is {H.z['roof'] - H.z['ff']:.2f} m above the terraces, at the very limit of a double jump, and its parapet makes it {H.z['roof'] + H.h['parapet'] - H.z['ff']:.2f} m: not reachable.",
    'First-floor balcony from the verandah or the porch canopy: the balcony parapet top is 4.60 m, 1.55 m above the canopy top: a double jump from the canopy, a few metres away (not adjacent): checked by hand, not reachable without a run-up across a gap.',
]


# ---------------------------------------------------------------------- Resident traversal (v2 on)
def leaf_clear(o, lid):
    """Clear width of an opening in daily use: open leaves stand in the opening by their thickness, bolted ones block their width."""
    if o['kind'] not in ('door', 'gate'):
        return o['w']
    w = o['w']
    for lf in LEAVES:
        if lf['level'] == lid and lf['id'] == f"{o['a']}-{o['b']}" and abs(lf['line'] - (o['at'][1] if o['dir'] == 'x' else o['at'][0])) < 1e-6:
            w -= lf['width'] if lf.get('normally_shut') else (0.04 if o['kind'] == 'door' else 0.05)
    return w


OUTDOOR = HL.OPEN_SPACE | {'court', 'void'}
trav_rows = []
if NAV:
    for lid in ('site', 'gf', 'ff', 'roof'):
        for o in H.levels[lid]['openings']:
            if o['kind'] not in ('door', 'gate', 'open', 'steps', 'stairlink'):
                continue
            c = o['at'][0] if o['dir'] == 'x' else o['at'][1]
            line = o['at'][1] if o['dir'] == 'x' else o['at'][0]
            rr = [c - o['w'] / 2, line - 0.15, c + o['w'] / 2, line + 0.15]
            rr = rr if o['dir'] == 'x' else [rr[1], rr[0], rr[3], rr[2]]
            ks = [j * NX + i for i, j in cells(rr)]
            gids = (lid, 'stairA', 'stairB') if o['kind'] == 'stairlink' else (lid,)   # a stair link belongs to the stair grids too
            res = [any((g, k) in reach[n] for g in gids for k in ks) for n in ('player', 'npc', 'bake')]
            ka = H.space[o['a']][1]['kind'] if o['a'] in H.space else 'street'
            kb = H.space[o['b']][1]['kind'] if o['b'] in H.space else 'street'
            outs = [(lid == 'site' or k in OUTDOOR or k == 'street') for k in (ka, kb)]
            tr = 'outdoor' if all(outs) else 'indoor to outdoor' if any(outs) else 'indoor'
            cw = leaf_clear(o, lid)
            name = o.get('label') or f"{o['a']} -> {o['b']}"
            trav_rows.append((lid, name, o['kind'], tr, cw, cw - 2 * N_R, cw - 2 * B_R, *res))
RISER = H.r
STAIR_DEG = math.degrees(math.atan2(H.r, H.tread))


# ---------------------------------------------------------------------- shared-use widths
def clear(w):
    return round(w, 3)


widths = [
    ('Wicket gate', 1.0), ('Vehicle gate (both leaves)', 3.6), ('Entrance steps', 2.0), ('Verandah depth', 2.0 - 0.115),
    *((('Main door, daily leaf (0.9, the 0.3 bolted)', leaf_clear(next(o for o in H.levels['gf']['openings'] if o['a'] == 'verandah' and o['b'] == 'foyer'), 'gf')),
       ('Main door, both leaves open (moving furniture)', 1.2 - 0.08)) if NAV else
      (('Main door, both leaves', 1.2), ('Main door, one leaf', 0.6))), ('Foyer', 2.0 - 0.115), ('Hall (north-south)', 2.0 - 0.115),
    ('Gallery', 1.5 - 0.0575 - 0.0575), ('Room doors', 1.0), ('Wet-room doors', 0.9), ('Stair flight, east', XE1 - XE0),
    ('Stair flight, west', XW1 - XW0), ('Stair landing depth', la[1] - (la[0] + 0.115)),
    ('Stair foot passage (each floor)', H.space['stair_foot'][1]['rect'][3] - sb[3] - HL.INT / 2), ('Service passage', 2.0 - 0.115),
    ('Kitchen back door', next(o['w'] for o in H.levels['gf']['openings'] if o['a'] == 'kitchen' and o['b'] == 'back_steps')),
    ('Store door', next(o['w'] for o in H.levels['gf']['openings'] if o['a'] == 'kitchen' and o['b'] == 'store'))]
pp = 4 * P_R + 0.1          # two capsules side by side, 0.1 m apart
pn = 2 * (P_R + N_R) + 0.1  # a capsule beside an agent


def verdict(w):
    one = 'player' + (' and NPC' if w > 2 * N_R + 0.05 else ' only' if w > 2 * P_R + 0.05 else ': NO')
    two = 'two players pass' if w >= pp else 'single file'
    pnv = ', player passes NPC' if w >= pn else ''
    return f'{one}; {two}{pnv}'


# ---------------------------------------------------------------------- report
ok = lambda b: 'yes' if b else '**NO**'
out = ['# Phase 2 checks (generated by Tools/blender/house_plan_check.py)', '',
       f"Layout `{L['version']}`. Grid {RES} m; player capsule radius {P_R} m, NPC agent radius {N_R} m (cells closer than the "
       'radius to a wall, rail, drop or piece of furniture are not walkable for that agent). Doors are taken as open for '
       'routes and as shut for collision. A plan model: the Unity NavMesh bake and capsule tests come at integration.', '']
n_sp = len(space_rows)
out += ['## Reachability from the street (in front of the wicket gate)', '',
        (f"Player (r {P_R}) reaches {sum(r[2] for r in space_rows)} of {n_sp} spaces; {NPC_NAME} reaches "
         f"{sum(r[3] for r in space_rows)} of {n_sp}; {BAKE_NAME}, the project's one agent type, "
         f"{sum(r[4] for r in space_rows)} of {n_sp}. The bake radius, not the component radius, decides where the NavMesh exists."
         ' Door leaves are physical here: an open leaf stands at 90 degrees in its swing, a bolted leaf stays shut.' if NAV else
         f"Player (r {P_R}) reaches {sum(r[2] for r in space_rows)} of {n_sp} spaces; NPC agent (r {N_R}, NavMeshAgent.radius) reaches "
         f"{sum(r[3] for r in space_rows)} of {n_sp}; with today's NavMesh bake radius ({B_R}, the project's one agent type) "
         f"{sum(r[4] for r in space_rows)} of {n_sp}. The bake radius, not the component radius, decides where the NavMesh exists."), '',
        (f'| Grid | Space | Player r{P_R} | {NPC_NAME} | {BAKE_NAME} |' if NAV else '| Grid | Space | Player r0.3 | NPC r0.4 | Bake r0.5 |'),
        '|---|---|---|---|---|']
out += [f'| {g} | {l} | {ok(a)} | {ok(b)} | {ok(c)} |' for g, l, a, b, c in space_rows]
out += ['', '## Routes', '']
for rt in routes:
    out.append(f"- **{rt['label']}** ({rt['agent']}): " + (f"{rt['length']:.1f} m, {len(rt['points'])} points" if rt['points'] else '**NO PATH**'))
out += ['', '## Anchors (resident, co-op and player spots)', '', '| Anchor | Player | NPC |', '|---|---|---|']
out += [f'| {l} | {ok(a)} | {ok(b)} |' for l, a, b in anchor_rows]
out += ['', '## Shared use: clear widths', '',
        f'Two players side by side need {pp:.1f} m; a player passing an NPC needs {pn:.1f} m.', '',
        '| Place | Clear width m | Use |', '|---|---|---|']
out += [f'| {n} | {w:.2f} | {verdict(w)} |' for n, w in widths]
out += ['', '## Collision plan', '',
        (f'- Enclosure and edge seal: {probes} probes along every room edge (+0.5, +1.5 m) and every terrace, balcony and verandah '
         f'edge (+0.3, +0.8 m, under the real barrier top): **{len(gaps)} gaps**; {intended} probes fall in intended open passages.' if NAV else
         f'- Enclosure and edge seal: {probes} probes along every room, terrace, balcony and verandah edge (at +0.5 and +1.5 m, '
         f'edges also at +1.9 m against a jump): **{len(gaps)} gaps**; {intended} probes fall in intended open passages.'),
        f"- Plot boundary at {'0.3 and 1.2' if NAV else '0.3, 1.2 and 1.9'} m with gates shut: {fence_probes} probes, **{len(fence_gaps)} gaps**.",
        f'- Floor under every walkable cell: **{len(floor_holes)} holes**.',
        f'- Wall and header tops meeting a slab: **{len(loose_tops)} loose**.',
        f'- Stair headroom: lowest {min_head:.2f} m over a tread or landing (2.1 m wanted; NPC agent 2.0 m tall).',
        (f"- Guard colliders: every parapet, rail, balustrade, grille and compound wall has an invisible cap to "
         f"{L['barriers']['guard_collider_top']} m above its floor (the player jumps 1.5 m: PlayerMotor.jumpHeight)."
         if 'guard_collider_top' in L['barriers'] else
         '- No invisible colliders: every barrier is its visible height. What a jump can do at each one: see "Barriers and jumping".'),
        f'- Collider count: {len(COLL)} (boxes and 4 stair ramps).']
for g in gaps[:12]:
    out.append(f'  - gap: {g}')
for g in fence_gaps[:6]:
    out.append(f'  - fence gap: {g}')
for g in floor_holes[:6]:
    out.append(f'  - floor hole: {g}')
for g in loose_tops[:6]:
    out.append(f'  - loose top: {g}')
out += ['', '## Doors against furniture', '']
bad_sw = [s for s in swing_rows if s[3]]
out.append(f'{len(swing_rows)} door and gate leaves; ' + (f'{len(bad_sw)} swing into furniture: ' + '; '.join(f'{s[1]} hits {", ".join(s[3])}' for s in bad_sw) if bad_sw else 'none swings into furniture.'))
out += ['', '## Furniture against walls', '', (f'{len(furn_walls)} pieces cut a wall: ' + '; '.join(str(f) for f in furn_walls)) if furn_walls else 'No piece of furniture cuts a wall.']
out += ['', '## Stair headroom by tread', '', '| Storey | Flight | Headroom m |', '|---|---|---|']
seen = set()
for st, fl, hd in head:
    key = (st, fl)
    if key in seen:
        continue
    seen.add(key)
    worst = min(h[2] for h in head if (h[0], h[1]) == key)
    out.append(f'| {st[0]} to {st[1]} | {fl} | {worst:.2f} |')
if NAV:
    out += ['', '## Barriers and jumping (no invisible colliders)', '', JUMP_NOTE, '',
            '| Barrier | Where | Top above the near floor m | Drop beyond m | Single jump (1.5) | Double jump (about 3.0) | Standable top |',
            '|---|---|---|---|---|---|---|']
    out += [f'| {a} | {b} | {c:.2f} | {d} | {e} | {f} | {g} |' for a, b, c, d, e, f, g in jump_rows]
    out += ['', '**Raised surfaces a player can reach by jumping** (not an intended route; listed so nothing surprises the walkthrough):', '']
    out += [f'- {x}' for x in climb_rows]
    n_ok = sum(1 for r in trav_rows if r[8]); n_b = sum(1 for r in trav_rows if r[9])
    out += ['', '## Resident agent prototype (r 0.3): openings, stairs and indoor-outdoor transitions', '',
            f'Every opening and transition on a route: clear width in daily use (an open leaf stands in its opening by its '
            f'thickness, a bolted leaf blocks its width), the margin left on each side for the agent (clear width minus the '
            f'agent diameter, shared between both sides), and whether the 0.1 m grid lets the agent stand in the opening. '
            f'**Resident r{N_R}: {n_ok} of {len(trav_rows)} pass; Humanoid r{B_R}: {n_b} of {len(trav_rows)}.** '
            'A plan model only: the real proof is the Unity bake and walking agents in the isolated walkthrough (see '
            'BuildingApproval/WALKTHROUGH_PROPOSAL.md).', '',
            f'| Level | Opening | Kind | Transition | Clear m | Margin r{N_R} m | Margin r{B_R} m | Player | Resident | Humanoid |',
            '|---|---|---|---|---|---|---|---|---|---|']
    out += [f'| {a} | {b} | {c} | {d} | {e:.2f} | {f:+.2f} | {g:+.2f} | {ok(h)} | {ok(i)} | {ok(j)} |'
            for a, b, c, d, e, f, g, h, i, j in trav_rows]
    out += ['', f'Stairs: riser {RISER:.3f} m, tread {H.tread:.2f} m, pitch {STAIR_DEG:.1f} degrees; flights '
            f'{XE1 - XE0:.2f} and {XW1 - XW0:.2f} m clear; landing {la[1] - (la[0] + 0.115):.2f} m deep. Within the existing bake '
            'limits (slope 45 degrees, step 0.75 m) and the player controller (step 0.35, slope 50). Entrance and back steps '
            'are 0.15 m risers. The proposed Resident type keeps slope 45 and uses step height 0.35 (the player step), so a '
            'resident goes where a player can walk and does not step onto beds or benches; settings in '
            'BuildingApproval/WALKTHROUGH_PROPOSAL.md.']
(root / 'REPORTS' / 'phase2_checks.md').write_text('\n'.join(out) + '\n')

# ---------------------------------------------------------------------- drawings
PX, SS = 46, 2
INK = '#233c3d'
FILL = HL and {'room': '#f6f1e6', 'circulation': '#ece4d3', 'wet': '#d5e4e6', 'court': '#e3d3ad', 'covered': '#e9dcc3',
                'garden': '#cbd5ae', 'paving': '#ddd6c8', 'street': '#9a9892', 'stair': '#e4dac8', 'terrace': '#efe6d3',
                'void': '#ffffff', 'service': '#e5dccd'}
WCOL = {'wall': '#2f3b3a', 'sill': '#2f3b3a', 'header': None, 'window_fill': '#8fb4c4', 'parapet': '#6d5a44',
        'balustrade': '#a0703f', 'rail': '#a0703f', 'mid_wall': '#2f3b3a', 'fence_base': '#6d5a44', 'grille': '#a0703f',
        'compound': '#6d5a44'}
CCOL = {'wall': '#3d6f8f', 'header': '#3d6f8f', 'sill': '#3d6f8f', 'window': '#5aa1c9', 'parapet': '#b0602f', 'rail': '#b0602f',
        'balustrade': '#b0602f', 'guard': '#e04848', 'fence_base': '#b0602f', 'grille': '#b0602f', 'compound': '#b0602f',
        'door': '#5d9b4d', 'gate': '#5d9b4d', 'furniture': '#9a8fb4', 'column': '#3d6f8f', 'mid_wall': '#3d6f8f', 'trunk': '#6a7f4c'}


YR = {'site': (Y0, Y1), 'gf': (4.3, 22.0), 'ff': (4.3, 22.0), 'roof': (4.3, 22.0)}


def font(size, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', size * SS)


def canvas(title, sub, yr=(Y0, Y1)):
    bx0, by0, bx1, by1 = X0 + 0.4, yr[0], X1 - 0.4, yr[1]
    W, Hh = int((bx1 - bx0) * PX), int((by1 - by0) * PX) + 130
    im = Image.new('RGB', (W * SS, Hh * SS), '#faf8f2'); d = ImageDraw.Draw(im)
    P = lambda x, y: ((x - bx0) * PX * SS, (by1 - y) * PX * SS + 110 * SS)

    def header():                                       # painted last, over anything drawn past the sheet's top
        d.rectangle((0, 0, W * SS, 108 * SS), fill='#faf8f2')
        d.text((22 * SS, 14 * SS), title, font=font(19, True), fill=INK)
        d.text((22 * SS, 44 * SS), sub, font=font(9), fill='#6b6150')
        for k in range(5):                              # scale bar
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


def detail(lid, grids, fname, title):
    im, d, P, size = canvas(f"{L['name'].upper()}  /  {title}", 'Phase 2 detailed layout  •  walls to thickness  •  doors shown open  •  orange: player route  •  blue: NPC resident route',
                            YR[lid])
    if lid != 'site':
        for r in H.levels['site']['rooms']:
            if r['kind'] != 'street':
                rect(d, P, r['rect'], fill='#f1efe8')
    for r in H.levels[lid]['rooms']:
        rect(d, P, r['rect'], fill=FILL[r['kind']])
    if lid == 'site':                                   # the house on its plinth
        for r in H.slab_rects('gf')[0]:
            rect(d, P, r, fill='#d6cfbf')
        d.text(P(0, 13), 'House (plinth +0.45: see the floor sheets)', font=font(10, True), fill='#6b6150', anchor='mm')
    if lid in ('gf', 'ff', 'roof'):
        for fl in H.flights():
            if fl['storey'][0] == lid:
                for t in fl['treads']:
                    rect(d, P, t[1:5], outline='#a99c84', width=SS)
                rect(d, P, fl['landing'][1:5], outline='#a99c84', width=SS)
    for f in FURN[lid]:
        col = '#d9cbb0' if f['blocks'] else '#ece3d0'
        if f['type'] == 'solar_canopy':
            rect(d, P, f['rect'], outline='#b38a2e', width=2 * SS); continue
        rect(d, P, f['rect'], fill=col, outline='#8d7f66', width=SS)
        if f['w'] * f['d'] > 0.6:
            d.text(P(*f['at']), f['type'].replace('_', ' '), font=font(6), fill='#5d5140', anchor='mm')
    for p in WALLS:
        if p['level'] != lid and not (p['kind'] == 'mid_wall' and lid in ('gf', 'ff', 'roof')):
            continue
        col = WCOL.get(p['kind'])
        if col is None:
            continue
        rect(d, P, piece_rect(p), fill=col)
    for c in H.levels[lid].get('columns', []):
        rect(d, P, [c[0] - 0.15, c[1] - 0.15, c[0] + 0.15, c[1] + 0.15], fill='#2f3b3a')
    for lf in H.leaves():
        if lf['level'] != lid:
            continue
        hx, hy = (lf['hinge'], lf['line']) if lf['axis'] == 'x' else (lf['line'], lf['hinge'])
        if lf.get('normally_shut'):          # bolted leaf: drawn shut, in the wall line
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
    if lid == 'site':
        for t in H.levels['site'].get('trees', []):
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
        w, h = HL.area([0, 0, r['rect'][2] - r['rect'][0], 1]), r['rect'][3] - r['rect'][1]
        cx, cy = r.get('label_at') or HL.centre(r['rect'])
        if w >= 1.4 and h >= 1.0:
            d.text(P(cx, cy + 0.55), r['label'], font=font(8, True), fill=INK, anchor='mm')
    d.header()
    im.resize(size, Image.Resampling.LANCZOS).save(root / 'PLANS' / fname)


def collision(lid, fname, title):
    im, d, P, size = canvas(f"{L['name'].upper()}  /  Collision plan: {title}",
                            ('Collider footprints by kind (doors and gates shut, windows shut; no invisible caps).  Black crosses: gaps found (none wanted).' if NAV else
                             'Collider footprints by kind (doors and gates shut, windows shut).  Red outline: guard cap to 2.0 m.  Black crosses: gaps found (none wanted).'),
                            YR[lid])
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
        if c['kind'] == 'guard' and c['level'] == lid:
            b = c['box']; rect(d, P, [b[0], b[1], b[3], b[4]], outline='#e04848', width=2 * SS)
    for g in [x for x in gaps if x[0] == lid] + ([('site',) + x for x in fence_gaps] if lid == 'site' else []):
        cx, cy = P(g[2] if lid != 'site' else g[1], g[3] if lid != 'site' else g[2])
        d.line((cx - 6 * SS, cy - 6 * SS, cx + 6 * SS, cy + 6 * SS), fill='black', width=2 * SS)
        d.line((cx - 6 * SS, cy + 6 * SS, cx + 6 * SS, cy - 6 * SS), fill='black', width=2 * SS)
    d.header()
    y = YR[lid][1] - 0.2
    for k, (name, col) in enumerate((('wall/sill/header', '#3d6f8f'), ('window (shut)', '#5aa1c9'), ('parapet/rail/fence', '#b0602f'),
                                      ('door/gate (shut)', '#5d9b4d'), ('furniture', '#9a8fb4'))):
        x = X0 + 2.0 + k * 2.9
        rect(d, P, [x, y, x + 0.4, y + 0.3], fill=col)
        d.text(P(x + 0.5, y + 0.15), name, font=font(7), fill=INK, anchor='lm')
    d.header()
    im.resize(size, Image.Resampling.LANCZOS).save(root / 'PLANS' / fname)


detail('site', ('site',), '10_detail_site.png', 'Site, ground level (detailed)')
detail('gf', ('gf', 'stairA'), '11_detail_ground_floor.png', 'Ground floor +0.45 (detailed)')
detail('ff', ('ff', 'stairB'), '12_detail_first_floor.png', 'First floor +3.45 (detailed)')
detail('roof', ('roof',), '13_detail_roof.png', 'Roof +6.45 (detailed)')
for lid, n in (('site', '20'), ('gf', '21'), ('ff', '22'), ('roof', '23')):
    collision(lid, f'{n}_collision_{lid}.png', {'site': 'site', 'gf': 'ground floor', 'ff': 'first floor', 'roof': 'roof'}[lid])
print(f"player {sum(r[2] for r in space_rows)}/{n_sp}, npc {sum(r[3] for r in space_rows)}/{n_sp}, bake0.5 {sum(r[4] for r in space_rows)}/{n_sp}; gaps {len(gaps)}, fence {len(fence_gaps)}, "
      f"floor holes {len(floor_holes)}, loose tops {len(loose_tops)}, headroom {min_head:.2f}, swings {len(bad_sw)}, furniture-walls {len(furn_walls)}; "
      + '; '.join(f"{r['agent']} {'%.1f m' % r['length'] if r['points'] else 'NO PATH'}" for r in routes))
