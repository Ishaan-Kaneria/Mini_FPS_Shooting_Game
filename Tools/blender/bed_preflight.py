"""Bed clearance preflight (Inspection v5f, his brief 2026-12-10): every double bed in a final building blend, measured
against the collider footprints Unity will use (COL_* meshes, one box per loose part), before any Unity build.

For each bed: building, level, room, bed id; the frame's footprint (mesh, posts included) and its own collider box;
the clear width beside each long side and beyond the foot (to the first collider in the band the player's body would
pass through, 0.4..1.35 m above the floor); and whether a 0.70 m player (radius 0.35) can walk from the room's door
to a standing spot beside one usable side and at the foot. Passes when one side and the foot are both >= 0.71 m and
both are reachable. Writes one JSON line per bed (BEDJSON ...) and a summary line.

  blender --background <blend> --python Tools/blender/bed_preflight.py -- <layout.json> <building key>
"""
import bpy, bmesh, json, math, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
L = json.load(open(argv[0])); KEY = argv[1]
NEED, R = 0.71, 0.35
LEVELS = {lv['id']: lv for lv in L['levels']}


from mathutils.bvhtree import BVHTree

COLV, COLP, COLN = [], [], []          # every collider face in world space, and its object name
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name.startswith('COL_') and o.data.polygons:
        base = len(COLV)
        COLV += [o.matrix_world @ v.co for v in o.data.vertices]
        for p in o.data.polygons:
            COLP.append([base + k for k in p.vertices]); COLN.append(o.name)


PIECES = []                            # (name, level, plan box) of every furniture piece and fixture
for o in bpy.data.objects:
    if o.type == 'MESH' and o.get('level') and not o.name.startswith(('COL_', 'MOD_', 'PICK_', 'GARMENT_')) and o.parent is None \
            and any(c.name in ('10_Furniture', '13_Utilities', '11_Fixtures') for c in o.users_collection):
        ws = [o.matrix_world @ Vector(c) for c in o.bound_box]
        PIECES.append((o.name, o['level'], (min(w.x for w in ws), min(w.y for w in ws), max(w.x for w in ws), max(w.y for w in ws))))


def room_of(lid, x, y):
    for r in LEVELS[lid]['rooms']:
        x0, y0, x1, y1 = r['rect']
        if x0 - 1e-3 <= x <= x1 + 1e-3 and y0 - 1e-3 <= y <= y1 + 1e-3:
            return r
    return None


results = []
for o in bpy.data.objects:
    if o.type != 'MESH' or 'bed_double' not in o.name or o.name.startswith(('COL_', 'MOD_')) or not o.get('level'):
        continue
    lid = o['level']; z0 = LEVELS[lid].get('z', 0.0)
    mw = o.matrix_world
    ws = [mw @ Vector(c) for c in o.bound_box]
    fx0, fy0 = min(w.x for w in ws), min(w.y for w in ws); fx1, fy1 = max(w.x for w in ws), max(w.y for w in ws)
    cx, cy = (fx0 + fx1) / 2, (fy0 + fy1) / 2
    yaw = round(math.degrees(mw.to_euler().z)) % 360
    foot = {0: (0, -1), 90: (1, 0), 180: (0, 1), 270: (-1, 0)}.get(yaw)
    room = room_of(lid, cx, cy)
    # the bed's own collider: furniture faces lying wholly within the frame (+8 cm) on this storey
    def own_face(k):
        if not COLN[k].endswith('_furniture'):
            return False
        c = [COLV[q] for q in COLP[k]]
        return all(fx0 - 0.08 <= v.x <= fx1 + 0.08 and fy0 - 0.08 <= v.y <= fy1 + 0.08 and z0 - 0.05 <= v.z <= z0 + 1.6 for v in c)
    keep = [k for k in range(len(COLP)) if not own_face(k)]
    ownv = [COLV[q] for k in range(len(COLP)) if k not in set(keep) for q in COLP[k]]
    own_box = [round(min(v.x for v in ownv), 3), round(min(v.y for v in ownv), 3), round(max(v.x for v in ownv), 3), round(max(v.y for v in ownv), 3)] if ownv else None
    tree = BVHTree.FromPolygons(COLV, [COLP[k] for k in keep], all_triangles=False)
    names = [COLN[k] for k in keep]
    HEIGHTS = (0.45, 0.9, 1.3)

    def clear(origin_pts, d):
        """Least free distance along d from points on a frame face, at three body heights, and what it hits: the
        collider object, and for a furniture or fixture box the piece standing there (its own object name)."""
        best, who, at = 9.0, None, None
        for (x, y) in origin_pts:
            for h in HEIGHTS:
                hit = tree.ray_cast(Vector((x, y, z0 + h)), Vector((d[0], d[1], 0.0)), 9.0)
                if hit[0] is not None and hit[3] < best:
                    best, who, at = hit[3], names[hit[2]], hit[0]
        if who and at is not None and not who.endswith(('_wall', '_window', '_door', '_barrier', '_stair')):
            piece = min((q for q in PIECES if q[1] == lid and q[2][0] - 0.03 <= at.x <= q[2][2] + 0.03 and q[2][1] - 0.03 <= at.y <= q[2][3] + 0.03),
                        key=lambda q: (q[2][2] - q[2][0]) * (q[2][3] - q[2][1]), default=None)
            if piece:
                who = f'{who}:{piece[0]}'
        return round(best, 3), who
    if foot is None:
        results.append(dict(building=KEY, bed=o.name, level=lid, error=f'yaw {yaw}')); continue
    n = 11
    # where a person stands: beside the bed from 0.15 m above the foot to 0.55 m short of the head (nightstands live
    # there), across the foot 0.15 m in from each corner; rays start 1 cm outside the frame
    def span(a0, a1):
        return [a0 + (a1 - a0) * k / (n - 1) for k in range(n)]
    E = 0.01
    if foot[0] == 0:
        hs = fy1 - 0.55 if foot[1] < 0 else fy0 + 0.55
        fs = fy0 + 0.15 if foot[1] < 0 else fy1 - 0.15
        along = span(min(hs, fs), max(hs, fs)); across = span(fx0 + 0.15, fx1 - 0.15)
        left = clear([(fx0 - E, a) for a in along], (-1, 0)); right = clear([(fx1 + E, a) for a in along], (1, 0))
        fy = fy0 - E if foot[1] < 0 else fy1 + E
        cols = [fx0 + 0.025 + 0.05 * i for i in range(int((fx1 - fx0) / 0.05))]
        ftd = [clear([(a, fy)], (0, foot[1])) for a in cols]
    else:
        hs = fx1 - 0.55 if foot[0] < 0 else fx0 + 0.55
        fs = fx0 + 0.15 if foot[0] < 0 else fx1 - 0.15
        along = span(min(hs, fs), max(hs, fs)); across = span(fy0 + 0.15, fy1 - 0.15)
        left = clear([(a, fy0 - E) for a in along], (0, -1)); right = clear([(a, fy1 + E) for a in along], (0, 1))
        fx = fx0 - E if foot[0] < 0 else fx1 + E
        cols = [fy0 + 0.025 + 0.05 * i for i in range(int((fy1 - fy0) / 0.05))]
        ftd = [clear([(fx, a)], (foot[0], 0)) for a in cols]
    # the foot: the best 0.70 m wide stretch (a player stands there), and the full width (reported)
    win = 14
    best_i = max(range(max(1, len(ftd) - win + 1)), key=lambda i: min(v[0] for v in ftd[i:i + win]))
    ft = min(ftd[best_i:best_i + win], key=lambda v: v[0])
    foot_full = min(ftd, key=lambda v: v[0])
    left, right, ft = (round(left[0] + E, 3), left[1]), (round(right[0] + E, 3), right[1]), (round(ft[0] + E, 3), ft[1])

    # reachability: a 5 cm grid over the room (+0.6 m), a cell free when nothing solid (nor the frame) is within the
    # player's 0.35 m radius at three body heights; flood from inside the room's doors
    rx0, ry0, rx1, ry1 = room['rect'] if room else (fx0 - 1, fy0 - 1, fx1 + 1, fy1 + 1)
    g = 0.0125; gx0, gy0 = rx0 - 0.6, ry0 - 0.6
    nx, ny = int((rx1 - rx0 + 1.2) / g) + 1, int((ry1 - ry0 + 1.2) / g) + 1
    cache = {}

    def free(i, j):
        if (i, j) in cache:
            return cache[(i, j)]
        x, y = gx0 + i * g, gy0 + j * g
        ok = not (fx0 - R < x < fx1 + R and fy0 - R < y < fy1 + R and
                  math.hypot(max(fx0 - x, 0, x - fx1), max(fy0 - y, 0, y - fy1)) < R)
        ok = ok and all(tree.find_nearest(Vector((x, y, z0 + h)), R)[0] is None for h in HEIGHTS)
        cache[(i, j)] = ok
        return ok
    doors = [op for op in LEVELS[lid]['openings'] if op['kind'] in ('door', 'open', 'stairlink') and room and
             (abs(op['at'][0] - rx0) < 0.05 or abs(op['at'][0] - rx1) < 0.05 or abs(op['at'][1] - ry0) < 0.05 or abs(op['at'][1] - ry1) < 0.05)
             and rx0 - 0.05 <= op['at'][0] <= rx1 + 0.05 and ry0 - 0.05 <= op['at'][1] <= ry1 + 0.05]
    starts = []
    for op in doors:
        x, y = op['at']
        ix = 0.45 if abs(x - rx0) < 0.05 else -0.45 if abs(x - rx1) < 0.05 else 0.0
        iy = 0.45 if abs(y - ry0) < 0.05 else -0.45 if abs(y - ry1) < 0.05 else 0.0
        starts.append((int(round((x + ix - gx0) / g)), int(round((y + iy - gy0) / g))))
    seen = set(s_ for s_ in starts if 0 <= s_[0] < nx and 0 <= s_[1] < ny and free(*s_))
    stack = list(seen)
    while stack:
        i, j = stack.pop()
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            q = (i + di, j + dj)
            if q not in seen and 0 <= q[0] < nx and 0 <= q[1] < ny and free(*q):
                seen.add(q); stack.append(q)

    def reach(kind):
        for (i, j) in seen:
            x, y = gx0 + i * g, gy0 + j * g
            if foot[0] == 0:
                inl, inw = min(hs, fs) <= y <= max(hs, fs), fx0 + 0.15 < x < fx1 - 0.15
                if kind == 'left' and inl and fx0 - R - 0.1 < x < fx0: return True
                if kind == 'right' and inl and fx1 < x < fx1 + R + 0.1: return True
                if kind == 'foot' and inw and (fy0 - R - 0.1 < y < fy0 if foot[1] < 0 else fy1 < y < fy1 + R + 0.1): return True
            else:
                inl, inw = min(hs, fs) <= x <= max(hs, fs), fy0 + 0.15 < y < fy1 - 0.15
                if kind == 'left' and inl and fy0 - R - 0.1 < y < fy0: return True
                if kind == 'right' and inl and fy1 < y < fy1 + R + 0.1: return True
                if kind == 'foot' and inw and (fx0 - R - 0.1 < x < fx0 if foot[0] < 0 else fx1 < x < fx1 + R + 0.1): return True
        return False
    rl, rr, rf = reach('left'), reach('right'), reach('foot')
    side_ok = (left[0] >= NEED and rl) or (right[0] >= NEED and rr)
    ok = side_ok and ft[0] >= NEED and rf
    rw_ = round((rx1 - rx0) if foot[0] == 0 else (ry1 - ry0), 3) if room else None
    results.append(dict(building=KEY, level=lid, room=room['id'] if room else None, room_axis_width=rw_, bed=o.name,
                        frame=[round(v, 3) for v in (fx0, fy0, fx1, fy1)], foot_dir=foot, own_collider=own_box,
                        left=left[0], left_by=left[1], left_reach=rl, right=right[0], right_by=right[1], right_reach=rr,
                        foot=ft[0], foot_by=ft[1], foot_full=round(foot_full[0] + E, 3), foot_full_by=foot_full[1], foot_reach=rf, doors=len(starts), ok=ok))
for r in results:
    print('BEDJSON ' + json.dumps(r))
print(f'BEDSUMMARY {KEY} {sum(1 for r in results if r.get("ok"))}/{len(results)}')
