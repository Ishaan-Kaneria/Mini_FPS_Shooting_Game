"""Coplanar overlap audit (Inspection v5, his brief 2026-12-10: no z-fighting anywhere).

Run in Blender on a building blend:  blender -b <file.blend> --python Tools/blender/coplanar_audit.py -- <out.json>

Every visible mesh face (not COL_/ROUTE_/ANCHOR_/MOD_/CTX_ helpers, not shadow-only) is put in world space and
bucketed by its plane (normal to 0.02, offset to 2 mm). Two faces in one bucket facing the same way, from different
objects or with different materials, whose outlines overlap by more than 25 cm2 in the plane, flicker in Unity:
reported per object pair with the overlapping area and a sample point. Faces facing each other (a wall's two sides)
are not a fault. Writes JSON; prints a one-line summary.
"""
import bpy
import json
import sys
from collections import defaultdict
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv else None
SKIP = ('COL_', 'ROUTE_', 'ANCHOR_', 'MOD_', 'CTX_', 'SHUT_', 'OPEN_', 'LINESLOT_', 'PICKBOX_')
MIN_AREA = 0.0025


def faces(with_index=False):
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith(SKIP) or o.hide_render:
            continue
        if any(c.hide_render for c in o.users_collection):
            continue
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        M = o.matrix_world
        R = M.to_3x3()
        for p in me.polygons:
            if p.area < 1e-4:
                continue
            n = (R @ p.normal)
            if n.length < 1e-9:
                continue
            n.normalize()
            pts = [M @ me.vertices[v].co for v in p.vertices]
            mat = me.materials[p.material_index].name if p.material_index < len(me.materials) and me.materials[p.material_index] else ''
            yield (o.name, mat, n, pts, p.index) if with_index else (o.name, mat, n, pts)
        ev.to_mesh_clear()


def basis(n):
    a = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    u = n.cross(a).normalized()
    return u, n.cross(u).normalized()


def poly2d(pts, u, v):
    return [(p.dot(u), p.dot(v)) for p in pts]


def clip(subject, clipper):
    """Sutherland-Hodgman: subject polygon clipped by a convex clipper (both 2D lists, any winding)."""
    def area(P):
        return 0.5 * sum(P[i][0] * P[(i + 1) % len(P)][1] - P[(i + 1) % len(P)][0] * P[i][1] for i in range(len(P)))
    if area(clipper) < 0:
        clipper = clipper[::-1]
    out = subject
    for i in range(len(clipper)):
        A, B = clipper[i], clipper[(i + 1) % len(clipper)]
        inp, out = out, []
        if not inp:
            break

        def inside(P):
            return (B[0] - A[0]) * (P[1] - A[1]) - (B[1] - A[1]) * (P[0] - A[0]) >= -1e-9

        def cross(P, Q):
            dx1, dy1 = Q[0] - P[0], Q[1] - P[1]
            dx2, dy2 = B[0] - A[0], B[1] - A[1]
            den = dx1 * dy2 - dy1 * dx2
            if abs(den) < 1e-12:
                return Q
            t = ((A[0] - P[0]) * dy2 - (A[1] - P[1]) * dx2) / den
            return (P[0] + t * dx1, P[1] + t * dy1)
        for j in range(len(inp)):
            P, Q = inp[j], inp[(j + 1) % len(inp)]
            if inside(Q):
                if not inside(P):
                    out.append(cross(P, Q))
                out.append(Q)
            elif inside(P):
                out.append(cross(P, Q))
    return abs(area(out)) if len(out) >= 3 else 0.0


def main():
    buckets = defaultdict(list)
    for name, mat, n, pts in faces():
        d = n.dot(pts[0])
        key = (round(n.x / 0.02), round(n.y / 0.02), round(n.z / 0.02), round(d / 0.002))
        buckets[key].append((name, mat, n, pts))
    pairs = defaultdict(lambda: dict(area=0.0, n=0, at=None, mats=set()))
    for key, fs in buckets.items():
        if len(fs) < 2:
            continue
        # neighbouring offset buckets too (a plane on a 2 mm boundary)
        n0 = fs[0][2]
        u, v = basis(n0)
        P = [(f, poly2d(f[3], u, v)) for f in fs]
        for i in range(len(P)):
            (a, pa) = P[i]
            ba = (min(x for x, _ in pa), min(y for _, y in pa), max(x for x, _ in pa), max(y for _, y in pa))
            for j in range(i + 1, len(P)):
                (b, pb) = P[j]
                if a[0] == b[0] and a[1] == b[1]:
                    continue
                bb = (min(x for x, _ in pb), min(y for _, y in pb), max(x for x, _ in pb), max(y for _, y in pb))
                if ba[2] <= bb[0] or bb[2] <= ba[0] or ba[3] <= bb[1] or bb[3] <= ba[1]:
                    continue
                ar = clip(pa, pb) if len(pb) <= 8 else 0.0
                if ar < MIN_AREA:
                    continue
                k = tuple(sorted((a[0], b[0])))
                e = pairs[k]
                e['area'] += ar
                e['n'] += 1
                e['mats'].update((a[1], b[1]))
                if e['at'] is None:
                    c = sum(a[3], Vector()) / len(a[3])
                    e['at'] = [round(c.x, 2), round(c.y, 2), round(c.z, 2)]
    rows = sorted(({'a': k[0], 'b': k[1], 'area_m2': round(e['area'], 3), 'faces': e['n'], 'at': e['at'], 'mats': sorted(e['mats'])}
                   for k, e in pairs.items()), key=lambda r: -r['area_m2'])
    res = dict(blend=bpy.data.filepath, pairs=len(rows), area_m2=round(sum(r['area_m2'] for r in rows), 2), rows=rows)
    if OUT:
        with open(OUT, 'w') as fh:
            json.dump(res, fh, indent=1)
    print('COPLANAR_AUDIT', bpy.path.basename(bpy.data.filepath), res['pairs'], 'pairs', res['area_m2'], 'm2')


# ---------------------------------------------------------------------- the resolver (building_model.py, v5)
OBJ_RANK = (('tactile', 9), ('TileFloor', 8), ('_Tiles_', 8), ('Finish', 7), ('Lining', 7), ('Exterior_Walls', 6),
            ('Plinth_and_Floor', 6), ('Shutter', 6), ('Door_', 6), ('Gate_', 6), ('Roof', 5), ('Slab', 4), ('Stair', 4),
            ('Interior_Walls', 3), ('Parapets', 2), ('Compound', 2), ('Floor_Inlays', 1), ('Steps', 1), ('Sunshade', 1))
MAT_RANK = (('yellow', 9), ('tile', 8), ('print', 8), ('mirror', 8), ('glass', 8), ('brick', 7), ('basalt', 7), ('kota', 6),
            ('washroom', 6), ('FIN_', 5), ('LIB_', 4), ('M_floor', 3), ('M_plaster_int', 1))


def rank(name, mat):
    o = next((r for k, r in OBJ_RANK if k in name), 0)
    m = next((r for k, r in MAT_RANK if k.lower() in mat.lower()), 2)
    return o * 10 + m


def resolve(depth=0.003, report=None, rounds=6):
    """Settles rounds of pairs until none is left (a face pushed back can meet the next finish layer down: it loses
    again and goes further). Returns {object: (how, faces)} summed over the rounds."""
    total = {}
    for _ in range(rounds):
        bpy.context.view_layer.update()                       # moved objects: fresh world matrices
        got = resolve_once(depth)
        if not got:
            break
        for k, (how, n) in got.items():
            total[k] = (how, total.get(k, (how, 0))[1] + n)
    if report is not None:
        report.update(total)
    return total


def resolve_once(depth=0.003, report=None):
    """Finds the same pairs as the audit and settles each: the face of lower rank (object kind, then material) moves
    `depth` metres back along its own normal (split from its neighbours first, so nothing else bends). A shared mesh
    (a library piece used many times) is never edited: that object moves instead. Returns per-object face counts."""
    import bmesh
    buckets = defaultdict(list)
    for name, mat, n, pts, idx in faces(True):
        d = n.dot(pts[0])
        buckets[(round(n.x / 0.02), round(n.y / 0.02), round(n.z / 0.02), round(d / 0.002))].append((name, mat, n, pts, idx))
    losers = defaultdict(dict)                     # object -> {face index: world normal}
    for key, fs in buckets.items():
        if len(fs) < 2:
            continue
        u, v = basis(fs[0][2])
        P = [(f, poly2d(f[3], u, v)) for f in fs]
        for i in range(len(P)):
            a, pa = P[i]
            for j in range(i + 1, len(P)):
                b, pb = P[j]
                if a[0] == b[0] and a[1] == b[1]:
                    continue
                if (clip(pa, pb) if len(pb) <= 8 else 0.0) < MIN_AREA:
                    continue
                if a[0] == b[0] and bpy.data.objects[a[0]].data.users > 1:
                    continue                                  # inside one shared library mesh: fixed in its generator
                ra, rb = rank(a[0], a[1]), rank(b[0], b[1])
                lo = b if (ra > rb or (ra == rb and a[0] <= b[0])) else a
                losers[lo[0]][lo[4]] = lo[2]
    done = {}
    for name, fmap in losers.items():
        o = bpy.data.objects[name]
        me = o.data
        if me.users > 1 or o.modifiers:
            n = sum(fmap.values(), Vector()).normalized()
            o.location -= n * depth
            done[name] = ('moved', len(fmap))
            continue
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        sel = [bm.faces[i] for i in fmap if i < len(bm.faces)]
        res = bmesh.ops.split(bm, geom=sel)
        nf = [g for g in res['geom'] if isinstance(g, bmesh.types.BMFace)]
        for f in nf:
            nl = f.normal.copy()
            for vtx in f.verts:
                vtx.co -= nl * (depth / max(1e-6, (o.matrix_world.to_3x3() @ nl).length))
        bm.to_mesh(me); bm.free(); me.update()
        done[name] = ('faces', len(nf))
    if report is not None:
        report.update(done)
    return done


if __name__ == '__main__':
    main()
