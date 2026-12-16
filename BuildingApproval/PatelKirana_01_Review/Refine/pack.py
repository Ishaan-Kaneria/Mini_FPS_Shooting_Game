"""Packs a finished building for the game (2026-12-16, his approval of Building 1's look). Reads Refine/Patel_Refined.blend, writes
Refine/Packed/Patel_Packed.blend; the version he approved is not changed. Nothing here knows this building by name except the lists at the top.
  1 faces nobody can see (flush against a wall, between stacked things) go;   2 flat neighbours of one material become one face;
  3 round and fussy things lose detail while the surface moves less than LIMIT and the picture on it stays put;
  4 what never moves is joined: seen from far (EXT) and the rest per storey;   5 two distance versions (LOD1, LOD2).
Doors, lids, drawers, goods and everything the game handles keep their own objects and names. Then export.py -- packed."""
import bpy, bmesh, math, collections, sys, re
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform, intersect_point_tri
from pathlib import Path
OUT = Path(bpy.data.filepath).parent / 'Packed'; s = bpy.context.scene; s.frame_set(1)
PORT = ('Loose_', 'jar_barni', 'dining_chair', 'scale_digital', 'cash_tray', 'scoop', 'water_bottle', 'tiffin', 'pressure_cooker', 'masala_dabba', 'steel_utensil', 'books_stack', 'ledger_books', 'school_bag', 'floor_cushion', 'planter_pot', 'crate_bottles')
OWN = ('KIOSK_', 'FF_tv_wall_04', 'SIGN_paybar')                                  # looked up by name in the game
GLASS = ('Patel_Glass', 'Refine_Glass')
LIMIT = .0045; FAR = 26.0
log = lambda *a: print('PACK', *a, flush=True)
def chain(o):
    while o: yield o; o = o.parent
L = [o for o in s.objects if o.type == 'MESH' and not o.users_collection[0].name.startswith(('00', '14', '16'))]
for o in s.objects:
    if o.type == 'MESH' and o not in L: o.hide_viewport = True
kind = {}
for o in L:
    up = list(chain(o))
    kind[o.name] = 'decal' if o.name.startswith('Decal_') else 'mover' if any(p.name.startswith(('HINGE_', 'TLID_', 'TSEAT_', 'ROLL_')) for p in up) else 'own' if any(p.name.startswith(OWN) for p in up) \
        else 'loose' if any(k in o.name for k in PORT) else 'static'
tris = lambda me: sum(len(p.vertices) - 2 for p in me.polygons)
total = lambda k: sum(tris(o.data) for o in L if kind[o.name] == k)
log('before', {k: total(k) for k in ('static', 'mover', 'own', 'loose', 'decal')})
for o in L:
    for m in list(o.modifiers): bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=m.name)
# ---------------------------------------------------------------- 1. static parts in world space, faces nobody can see dropped
st = [o for o in L if kind[o.name] == 'static']; V, F, gl = [], [], []
for o in s.objects:                                                             # a door's hinge keeps its place when its cabinet is joined to the rest
    if o.parent in st: q = o.matrix_world.copy(); o.animation_data_clear(); o.parent = None; o.matrix_parent_inverse = Matrix(); o.matrix_world = q
bpy.context.view_layer.update()
for o in st:
    if o.data.users > 1: o.data = o.data.copy()
    mw = o.matrix_world.copy(); flip = mw.determinant() < 0; o.data.transform(mw)
    if flip: o.data.flip_normals()
    o.parent = None; o.matrix_world = Matrix()
    k = len(V); V += [v.co.copy() for v in o.data.vertices]
    for p in o.data.polygons:
        if o.data.materials[p.material_index].name not in GLASS: F.append([k + i for i in p.vertices])
tree = BVHTree.FromPolygons(V, F)
def samples(me, p):
    q = [me.vertices[i].co for i in p.vertices]; c = sum(q, Vector()) / len(q); yield c
    for v in q: yield c.lerp(v, .9)
    if p.area > .05:
        for a, b in zip(q, q[1:] + q[:1]): yield c.lerp((a + b) / 2, .6)
def dirs(n, deg=65, rings=3, k=7):
    t = n.orthogonal().normalized(); b = n.cross(t); yield n
    for r in range(1, rings + 1):
        a = math.radians(deg * r / rings)
        for j in range(k): f = 2 * math.pi * (j + r * .37) / k; yield n * math.cos(a) + (t * math.cos(f) + b * math.sin(f)) * math.sin(a)
eyes = [Vector((d * math.cos(a), 6 + d * math.sin(a), h)) for d, hs in ((FAR + 6, (1.5, 7, 14)), (60, (1.5, 12, 30))) for h in hs for a in (2 * math.pi * i / 20 for i in range(20))]
far = {}; gone = 0
for o in st:
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); lay = bm.faces.layers.int.new('far'); drop = []
    for p in me.polygons:
        if p.area < 1e-9: drop.append(bm.faces[p.index]); continue
        n = p.normal; out = tot = 0
        for q in samples(me, p):
            for d in dirs(n):
                h = tree.ray_cast(q + n * .0012, d, .03); tot += 1; out += h[0] is None
        if out <= tot * .08: drop.append(bm.faces[p.index]); continue
        see = False
        for q in samples(me, p):
            for e in eyes:
                d = e - q
                if d.dot(n) <= .02 * d.length: continue
                if tree.ray_cast(q + n * .002, d.normalized(), d.length)[0] is None: see = True; break
            if see: break
        bm.faces[p.index][lay] = int(see)
    gone += sum(len(f.verts) - 2 for f in drop); bmesh.ops.delete(bm, geom=drop, context='FACES'); bm.to_mesh(me); bm.free()
log('never seen', gone, 'static left', total('static'))
# ---------------------------------------------------------------- 2. flat neighbours become one face
def flat(me, delim=('MATERIAL', 'UV', 'SHARP'), weld=1e-4):
    bm = bmesh.new(); bm.from_mesh(me)
    if weld: bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(.6), use_dissolve_boundaries=False, verts=bm.verts, edges=bm.edges, delimit=set(delim) - {'SHARP'})
    # corners in the middle of a straight edge carry nothing
    vs = [v for v in bm.verts if len(v.link_edges) == 2 and (v.link_edges[0].other_vert(v).co - v.co).normalized().dot((v.co - v.link_edges[1].other_vert(v).co).normalized()) > .99999]
    bmesh.ops.dissolve_verts(bm, verts=vs); bm.to_mesh(me); bm.free()
# ---------------------------------------------------------------- 3. fussy things, within LIMIT
def tri_data(me):
    me.calc_loop_triangles(); uv = me.uv_layers.active.data if me.uv_layers.active else None
    P = [v.co.copy() for v in me.vertices]; T = [tuple(t.vertices) for t in me.loop_triangles]
    U = [[Vector((*uv[l].uv, 0)) for l in t.loops] for t in me.loop_triangles] if uv else None
    return P, T, U, [t.material_index for t in me.loop_triangles], [t.normal.copy() for t in me.loop_triangles]
def off(A, me2, plain, near=.005):
    """How far the old surface is from the new one (m), and the share of it whose picture slid."""
    P, T, U, MI, NN = A; P2, T2, U2, M2, N2 = tri_data(me2)
    if not T2: return 9, 1
    tr = BVHTree.FromPolygons(P2, T2); worst = 0; slid = n = 0; shade = collections.defaultdict(list)           # palette parts: the same colour must still be within 5 mm
    ck = lambda u: (round(u.x * 8 - .5), round(u.y * 8 - .5))
    for t, u, m in zip(T2, U2 or [], M2):
        if plain[m]: shade[ck(u[0])].append(t)
    shade = {k: BVHTree.FromPolygons(P2, v) for k, v in shade.items()}
    for t, u, m, nn in zip(T, U or [None] * len(T), MI, NN):
        a, b, c = (P[i] for i in t); ar = (b - a).cross(c - a).length / 2
        for w in ((.34, .33, .33), (.8, .1, .1), (.1, .8, .1), (.1, .1, .8)):
            q = a * w[0] + b * w[1] + c * w[2]; h = tr.find_nearest(q)
            if h[0] is None: return 9, 1
            worst = max(worst, h[3])
            if u and not plain[m]:
                k = h[2]; i = T2[k]; z = barycentric_transform(h[0], P2[i[0]], P2[i[1]], P2[i[2]], *U2[k]); y = u[0] * w[0] + u[1] * w[1] + u[2] * w[2]; n += ar; slid += ar * ((z - y).length > .006)
            elif u: k = shade.get(ck(u[0])); n += ar; slid += ar * (k is None or (k.find_nearest(q)[3] or 0) > near)
    tr0 = BVHTree.FromPolygons(P, T)
    for t in T2:
        h = tr0.find_nearest((P2[t[0]] + P2[t[1]] + P2[t[2]]) / 3); worst = max(worst, h[3])
    return worst, slid / n if n else 0
def thin(o, limit, floor=24):
    me = o.data; a = tris(me)
    if a <= floor: return a
    A = tri_data(me); plain = [m.name == 'Refine_Palette' for m in me.materials]; best = None; lo, hi = .08, 1.0
    for _ in range(6):
        r = (lo + hi) / 2; c = me.copy(); t = bpy.data.objects.new('t', c); s.collection.objects.link(t); m = t.modifiers.new('d', 'DECIMATE'); m.ratio = r; m.use_collapse_triangulate = False
        bpy.context.view_layer.update(); e = bpy.data.meshes.new_from_object(t.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(t); bpy.data.meshes.remove(c)
        w, sl = off(A, e, plain, limit * 1.7)
        if w <= limit and sl <= .06: best, hi = e, r
        else: lo = r
    if best and tris(best) < a * .95:
        best.name = me.name; flat_before = any(p.use_smooth for p in me.polygons)
        if flat_before: best.shade_smooth(); best.set_sharp_from_angle(angle=math.radians(48))
        o.data = best
    return tris(o.data)
def lathe(me, sides=8, slack=.0012):
    """Turned things (bottles): the same profile with fewer sides, and no rings where the profile runs straight in one colour."""
    if len(me.vertices) < 40: return None
    rows = collections.defaultdict(list)
    for v in me.vertices: rows[round(v.co.z, 4)].append(v.co)
    zs = sorted(rows); ns = {len(x) for x in rows.values()}
    if len(zs) < 4 or len(ns) != 1 or ns.pop() <= sides: return None
    R_ = []
    for z in zs:
        rr = [math.hypot(c.x, c.y) for c in rows[z]]
        if max(rr) - min(rr) > 2e-4: return None
        R_.append(sum(rr) / len(rr))
    uv = me.uv_layers.active.data; band = {}
    for p in me.polygons:
        if abs(p.normal.z) < .999: band[min(zs.index(round(me.vertices[i].co.z, 4)) for i in p.vertices)] = uv[p.loop_start].uv.copy()
    n0 = len(me.vertices) // len(zs); keep = [0]
    for i in range(1, len(zs) - 1):
        a = keep[-1]; straight = all(abs(R_[j] - (R_[a] + (R_[i + 1] - R_[a]) * (zs[j] - zs[a]) / (zs[i + 1] - zs[a]))) < slack for j in range(a + 1, i + 1))
        if not (straight and all((band[j] - band[a]).length < .01 for j in range(a, i + 1))): keep.append(i)
    keep.append(len(zs) - 1); grow = (1 + (1 / math.cos(math.pi / sides) - 1) * .5) * (math.cos(math.pi / n0) * .5 + .5)
    vs = [(R_[i] * grow * math.cos(2 * math.pi * k / sides), R_[i] * grow * math.sin(2 * math.pi * k / sides), zs[i]) for i in keep for k in range(sides)]; fs, us = [], []
    for a, i in enumerate(keep[:-1]):
        for k in range(sides): fs.append([a * sides + k, a * sides + (k + 1) % sides, (a + 1) * sides + (k + 1) % sides, (a + 1) * sides + k]); us.append(band[i])
    fs += [[k for k in reversed(range(sides))], [(len(keep) - 1) * sides + k for k in range(sides)]]; us += [band[0], band[max(band)]]
    new = bpy.data.meshes.new(me.name); new.from_pydata(vs, [], fs); u = new.uv_layers.new(name='UVMap').data
    for m in me.materials: new.materials.append(m)
    for p, q in zip(new.polygons, us):
        for i in p.loop_indices: u[i].uv = q
    new.shade_smooth(); new.set_sharp_from_angle(angle=math.radians(48)); return new
big = lambda o: max(max(v.co[i] for v in o.data.vertices) - min(v.co[i] for v in o.data.vertices) for i in range(3)) if o.data.vertices else 0
STRUCT = ('Walls', 'Slab', 'Parapet', 'Finish', 'Tiles', 'Roof', 'Stair', 'Plinth', 'Steps', 'Ground', 'Compound', 'Window')
a = total('static')
for o in st: flat(o.data)
log('flat static', a, '->', total('static'))
for o in st:
    if not any(k in o.name for k in STRUCT) and o.data.polygons: thin(o, LIMIT * (2 if big(o) > .5 and '_wc_' not in o.name else 1))
log('thinned static', total('static'))
# covers 2-3 mm thick on a shelf: their edge strips cost more than they show
for o in st:
    if 'shelf_books' not in o.name: continue
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if min(e.calc_length() for e in f.edges) < .0042], context='FACES'); bm.to_mesh(o.data); bm.free(); log('books', tris(o.data))
seen = {}; rest = {}; unit = {}                                                   # rest: how a turned thing is drawn while it stands on its shelf; in the hand it is the full one
for o in L:
    if kind[o.name] not in ('mover', 'loose'): continue
    if o.data in seen: o.data = seen[o.data]; unit[o.name] = rest.get(o.data); continue
    k0 = o.data; turned = lathe(k0)
    if turned:
        rest[turned] = lathe(k0, 6, .004); unit[o.name] = rest[turned]
    if turned: o.data = seen[k0] = seen[turned] = turned; log('turned', o.name, tris(k0), '->', tris(turned)); continue
    flat(k0)
    sc = max(abs(x) for x in o.matrix_world.to_scale()); thin(o, LIMIT / sc * .6, 12); seen[k0] = o.data; seen[o.data] = o.data
grp = collections.Counter(); cnt = collections.Counter()
for o in L:
    g = re.sub(r'(_?\d+)+$', '', re.sub(r'_[A-Z]?\d+_\d+$', '', o.name)); grp[kind[o.name] + ' ' + g] += tris(o.data); cnt[kind[o.name] + ' ' + g] += 1
for g, n in grp.most_common(60): log('  sum', n, g, cnt[g])
log('after', {k: total(k) for k in ('static', 'mover', 'own', 'loose', 'decal')})
for n, k in sorted(((tris(o.data), o.name) for o in L if kind[o.name] != 'decal'), reverse=True)[:28]: log('  big', n, k, kind[k])
# ---------------------------------------------------------------- 4. joined: EXT (seen from beyond FAR), then per storey
coll = bpy.data.collections.new('PACK'); s.collection.children.link(coll)
with open(OUT / 'Rest.tsv', 'w') as fh:
    names = {}
    for m in {m for m in unit.values() if m}: q = bpy.data.objects.new('REST_' + m.name, m); coll.objects.link(q); q.location = (0, 0, -3); names[m] = q.name; log('rest', q.name, tris(m))
    for k, m in unit.items():
        if m: print(k, names[m], sep='\t', file=fh)
def new(name, faces, props=None):
    """faces: (points, uvs, material, smooth)"""
    me = bpy.data.meshes.new(name); vs, fs, idx = [], [], {}
    for pts, *_ in faces:
        f = []
        for p in pts:
            k = (round(p.x, 5), round(p.y, 5), round(p.z, 5))
            if k not in idx: idx[k] = len(vs); vs.append(p)
            f.append(idx[k])
        fs.append(f)
    me.from_pydata(vs, [], fs); uv = me.uv_layers.new(name='UVMap').data; mats = []
    for p, (pts, us, m, sm) in zip(me.polygons, faces):
        if m not in mats: mats.append(m); me.materials.append(bpy.data.materials[m])
        p.material_index = mats.index(m); p.use_smooth = sm
        for i, u in zip(p.loop_indices, us): uv[i].uv = u
    me.set_sharp_from_angle(angle=math.radians(48)); o = bpy.data.objects.new(name, me); coll.objects.link(o); kind[name] = 'pack'; return o
def faces_of(o, keep=lambda p, me: True):
    me = o.data; uv = me.uv_layers.active.data
    return [([me.vertices[i].co.copy() for i in p.vertices], [uv[i].uv.copy() for i in p.loop_indices], me.materials[p.material_index].name, p.use_smooth) for p in me.polygons if keep(p, me)]
zones = collections.defaultdict(list); big_out = []
for o in st:
    at = o.data.attributes.get('far'); lv = 'RF' if o.name.startswith('RF_') else None
    for p, f in zip(o.data.polygons, faces_of(o)):
        z = p.center.z; e = at and at.data[p.index].value
        if e or lv or o.name.startswith('ST_'):
            zones['EXT'].append(f); big_out.append((o.name, p.area, p.normal.copy(), p.center.copy(), f))
        else: zones['GF' if z < 3.65 else 'FF' if z < 6.65 else 'SF'].append(f)
packs = []
for k, fs in sorted(zones.items()):
    o = new('PACK_' + k, fs); a = tris(o.data); flat(o.data); packs.append(o); log('zone', k, a, '->', tris(o.data), [m.name for m in o.data.materials])
for o in st: bpy.data.objects.remove(o, do_unlink=True)
L = [o for o in s.objects if o.type == 'MESH' and kind.get(o.name) in ('mover', 'own', 'loose', 'decal')]
dec = {'EXT': [], 'INT': []}
for o in [o for o in L if kind[o.name] == 'decal']:
    o.data.transform(o.matrix_world); o.matrix_world = Matrix()
    for f in faces_of(o):
        c = sum(f[0], Vector()) / 4; n = (f[0][1] - f[0][0]).cross(f[0][2] - f[0][0]).normalized()
        dec['EXT' if any(tree.ray_cast(c + n * .01, (e - c).normalized(), (e - c).length)[0] is None and (e - c).dot(n) > 0 for e in eyes) else 'INT'].append(f)
    L.remove(o); bpy.data.objects.remove(o, do_unlink=True)
for k, fs in dec.items():
    if fs: new('Decal_' + k, fs)
# ---------------------------------------------------------------- 5. distance versions
PAL = 'Refine_Palette'; lv1 = []
KEYS = re.findall(r"'(\w+)': \(\(", open(OUT.parent / 'refine.py').read().split('SW = {')[1].split('KEYS =')[0]); sw = lambda k: Vector(((KEYS.index(k) % 8 + .5) / 8, (KEYS.index(k) // 8 + .5) / 8))
for nm, ar, n, c, f in big_out:                                                  # LOD1: the big outside faces; glass becomes a dark pane, so no empty rooms show
    m = f[2]
    if m in GLASS: lv1.append((f[0], [sw('steel_dark')] * len(f[0]), PAL, False))
    elif ar > (.10 if nm.startswith(('RF_', 'ST_')) or c.z < 3.6 and 1.7 < c.y < 11 else .05): lv1.append((*f[:3], False))
for o in L:
    if o.name in s.objects and kind.get(o.name) == 'mover' and not any(p.name.startswith(('HINGE_cab', 'HINGE_drawer', 'ROLL', 'TL', 'TS')) for p in chain(o)):
        me = o.data; mw = o.matrix_world; uv = me.uv_layers.active.data; fl = mw.determinant() < 0
        for p in me.polygons:
            if p.area > .05: ids = list(p.vertices); us = [uv[i].uv.copy() for i in p.loop_indices]; lv1.append(([mw @ me.vertices[i].co for i in (ids[::-1] if fl else ids)], us[::-1] if fl else us, me.materials[p.material_index].name, False))
# LOD2: plain blocks from the storeys' own sizes, in the outside paints
b2 = []
PITCH = {'Paint_Rose': 1.6, 'Band_Red': 2.0, 'Roof_Terracotta': 2.4, 'Stone_Black': .9, 'Yard_Concrete': 2.2, 'Road_Asphalt': 2.0, 'Wood_Teak': 1.2}
def quad(pts, mat):
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0]); ax = max(range(3), key=lambda i: abs(n[i])); e = [i for i in range(3) if i != ax]; k = PITCH.get(mat)
    b2.append((pts, [Vector((p[e[0]] / k, p[e[1]] / k)) if k else sw(mat) for p in pts], mat if k else PAL, False))
def box(x0, y0, z0, x1, y1, z1, mat, top=None, skip=''):
    v = lambda a, b, c: Vector((a, b, c))
    for side, pts in (('w', (v(x0, y1, z0), v(x0, y0, z0), v(x0, y0, z1), v(x0, y1, z1))), ('e', (v(x1, y0, z0), v(x1, y1, z0), v(x1, y1, z1), v(x1, y0, z1))), ('s', (v(x0, y0, z0), v(x1, y0, z0), v(x1, y0, z1), v(x0, y0, z1))),
                      ('n', (v(x1, y1, z0), v(x0, y1, z0), v(x0, y1, z1), v(x1, y1, z1))), ('t', (v(x0, y0, z1), v(x1, y0, z1), v(x1, y1, z1), v(x0, y1, z1))), ('b', (v(x0, y1, z0), v(x1, y1, z0), v(x1, y0, z0), v(x0, y0, z0)))):
        if side not in skip: quad(list(pts), (top or mat) if side == 't' else mat)
X, YF, Y0, Y1, YB = 3.12, .69, 1.68, 11.11, 12.91
box(-X, YF, 0, X, Y1, .45, 'Stone_Black', skip='b'); box(-X, Y0, .45, X, Y1, 9.75, 'Paint_Rose', skip='tb')
for z, yb in ((3.6, YB), (6.6, Y1), (9.6, Y1)):
    box(-X - .01, YF, z, X + .01, yb + .01, z + .15, 'Band_Red', top='Roof_Terracotta' if z > 9 else 'Band_Red'); t = 1.15
    box(-X, YF, z + .15, X, YF + .2, z + t + .15, 'Paint_Rose', skip='b'); box(-X, YF + .2, z + .15, -X + .2, Y0, z + t + .15, 'Paint_Rose', skip='bns'); box(X - .2, YF + .2, z + .15, X, Y0, z + t + .15, 'Paint_Rose', skip='bns')
box(-X, YB - .2, 3.75, X, YB, 4.9, 'Paint_Rose', skip='b'); box(-X, Y1, 3.75, -X + .2, YB - .2, 4.9, 'Paint_Rose', skip='bns'); box(X - .2, Y1, 3.75, X, YB - .2, 4.9, 'Paint_Rose', skip='bns')
box(-X, Y0, 9.75, -X + .2, Y1, 10.9, 'Paint_Rose', skip='bs'); box(X - .2, Y0, 9.75, X, Y1, 10.9, 'Paint_Rose', skip='bs'); box(-X + .2, Y1 - .2, 9.75, X - .2, Y1, 10.9, 'Paint_Rose', skip='bew')
box(.49, 1.88, 9.75, X, 6.72, 12.15, 'Paint_Rose', skip='tb'); box(.49, 1.88, 12.15, X, 6.72, 12.3, 'Band_Red', top='Roof_Terracotta', skip='b')
tank = len(b2)
for k in range(8): a, b = 2 * math.pi * k / 8, 2 * math.pi * (k + 1) / 8; c = lambda f, z: Vector((1.8 + .6 * math.cos(f), 5 + .6 * math.sin(f), z)); quad([c(a, 12.3), c(b, 12.3), c(b, 13.6), c(a, 13.6)], 'black'); quad([c(a, 13.6), c(b, 13.6), Vector((1.8, 5, 13.7)), Vector((1.8, 5, 13.7))][:3], 'black')
lv1 += b2[tank:]; o1 = new('LOD1_house', lv1); flat(o1.data, weld=.002); log('LOD1', tris(o1.data), [m.name for m in o1.data.materials])
for a, b, cc, d in ((-3.12, 11.1, -2.88, 16.11), (2.88, 11.1, 3.12, 16.11), (-2.88, 15.89, .8, 16.11), (2.4, 15.89, 2.88, 16.11)): box(a, b, 0, cc, d, 1.8, 'Paint_Rose', skip='b')
quad([Vector(p) for p in ((-3, 11, .01), (3, 11, .01), (3, 16, .01), (-3, 16, .01))], 'Yard_Concrete')
def card(x0, x1, z0, z1, y, mat): quad([Vector(p) for p in (((x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)) if y < 5 else ((x1, y, z0), (x0, y, z0), (x0, y, z1), (x1, y, z1)))], mat)
card(-2.7, .3, .5, 3.2, Y0 - .02, 'steel_dark'); card(1.3, 2.3, .45, 2.55, Y0 - .02, 'Wood_Teak'); card(-2.6, .3, 3.05, 3.55, YF - .02, 'cooler'); card(-.75, .75, .45, 2.55, Y1 + .02, 'Wood_Teak')
for z in (3.75, 6.75):
    for x0, x1, z0, z1 in ((-2.5, -1.3, 0, 2.1), (-.7, .2, 1.0, 2.1), (1.3, 2.3, 1.0, 2.1)): card(x0, x1, z + z0, z + z1, Y0 - .02, 'Wood_Teak' if z0 == 0 else 'steel_dark')
    for x0, x1 in ((-2.45, -.95), (.15, 1.05)): card(x0, x1, z + 1.05, z + 2.1, Y1 + .02, 'steel_dark')
o2 = new('LOD2_house', b2); log('LOD2', tris(o2.data), [m.name for m in o2.data.materials])
# ---------------------------------------------------------------- done
for o in s.objects:
    if o.type == 'MESH' and kind.get(o.name):
        used = {p.material_index for p in o.data.polygons}
        if o.data.users == 1 or True:
            for i in reversed(range(len(o.data.materials))):
                if i not in used: o.data.materials.pop(index=i)
bpy.ops.outliner.orphans_purge(do_recursive=True); bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'Patel_Packed.blend'), compress=True, relative_remap=True)
near = [o for o in s.objects if o.type == 'MESH' and kind.get(o.name) and not o.name.startswith('LOD')]
log('DONE near', sum(tris(o.data) for o in near), {k: sum(tris(o.data) for o in near if kind[o.name] == k) for k in ('pack', 'mover', 'own', 'loose')}, 'LOD1', tris(o1.data), 'LOD2', tris(o2.data))
