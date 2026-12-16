"""Packs one enhanced building for the game, as Building 1 was packed (its Refine/pack.py; the method is the same, what was typed in for that house
is read from each plan here). Run on Out/<id>/<id>.blend: -- <id>. Writes <id>_Packed.blend, <id>.fbx, <id>_rest.tsv and adds the numbers to <id>.json."""
import json
from pathlib import Path
import sys; sys.path.insert(0, str(Path(__file__).resolve().parent)); from common import *
import buildings; sys.path.insert(0, str(ROOT / 'Tools/blender')); import building_layout as BL
import bpy, bmesh, math, collections, sys, re
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform, intersect_point_tri
from pathlib import Path
ID = sys.argv[sys.argv.index('--') + 1]; CFG = buildings.BY[ID]; OUT = HERE / 'Out' / ID; LAY = json.loads((CFG['plan'] / 'PLANS/layout.json').read_text()); H = BL.Building(LAY); ORDER = [l['id'] for l in LAY['levels']]; ZS = [H.z[l] for l in ORDER]
s = bpy.context.scene; s.frame_set(1)
PORT = ('Loose_', 'jar_barni', 'dining_chair', 'scale_digital', 'cash_tray', 'scoop', 'water_bottle', 'tiffin', 'pressure_cooker', 'masala_dabba', 'steel_utensil', 'books_stack', 'ledger_books', 'school_bag', 'floor_cushion', 'planter_pot', 'PICK_', 'crate_bottles')
OWN = ('KIOSK_', 'SIGN_paybar')                                  # looked up by name in the game
GLASS = ('Set_Glass',)
LIMIT = .0045; FAR = 26.0
log = lambda *a: print('PACK', *a, flush=True)
def chain(o):
    while o: yield o; o = o.parent
L = [o for o in s.objects if o.type == 'MESH' and o.data.polygons]
for o in s.objects:
    if o.type == 'MESH' and o not in L: o.hide_viewport = True
kind = {}
for o in L:
    up = list(chain(o))
    kind[o.name] = 'decal' if o.name.startswith('Decal_') else 'mover' if any(p.name.startswith(('HINGE_', 'TLID_', 'TSEAT_', 'ROLL_')) for p in up) else 'own' if (any(p.name.startswith(OWN) for p in up) or '_tv_wall' in o.name and not CFG.get('civic')) \
        else 'loose' if any(k in o.name for k in PORT) else 'static'
# every fridge, almirah, wardrobe and shoe cabinet is real storage: its box, its open side and the places on its own shelves
stores = []; bpy.context.view_layer.update()
for o in L:
    k_ = key(o.name); doors_ = [c for c in o.children if c.name.startswith('HINGE_cab')]
    if not doors_ or not any(w in k_ for w in ('fridge', 'almirah', 'wardrobe', 'shoe_cabinet', 'cupboard')): continue
    M_ = o.matrix_world; lo, hi = box_of(o.data, M_); mid = (lo + hi) / 2; n_ = Vector()
    for h_ in doors_:
        for c in h_.children:
            if c.type == 'MESH': a, z = box_of(c.data, c.matrix_world); n_ += (a + z) / 2 - mid
    n_ = Vector((math.copysign(1, n_.x), 0, 0)) if abs(n_.x) > abs(n_.y) else Vector((0, math.copysign(1, n_.y), 0)); side_ = Vector((-n_.y, n_.x, 0)); W_, D_ = abs((hi - lo).dot(side_)), abs((hi - lo).dot(n_))
    o.data.calc_loop_triangles(); tr_ = BVHTree.FromPolygons([M_ @ v.co for v in o.data.vertices], [tuple(q.vertices) for q in o.data.loop_triangles]); cols = []
    for u in ((-.2, .2) if W_ < .7 else (-.3, -.1, .1, .3)):
        for dep in (.16, .0):
            q = mid + side_ * (u * W_) + n_ * (D_ * dep); q.z = hi.z + .2; got = []; ceil_ = None
            while True:
                h_ = tr_.ray_cast(q, Vector((0, 0, -1)), 4)
                if h_[0] is None: break
                if h_[1].z > .7 and ceil_ is not None and ceil_ - h_[0].z > .17: got.append(round(h_[0].z + .004, 3))
                ceil_ = h_[0].z; q = h_[0] - Vector((0, 0, .003))
            if got: cols.append([(round(q.x, 3), round(q.y, 3), z) for z in got]); break
    places = sorted({p_ for c in cols for p_ in c}, key=lambda p_: (-abs(p_[2] - lo.z - 1.1) // .2, p_))[:16]
    stores.append(dict(name=o.name, kind='fridge' if 'fridge' in k_ else 'cupboard', label='fridge' if 'fridge' in k_ else 'shoe cabinet' if 'shoe' in k_ else 'steel almirah' if 'steel' in k_ else 'wardrobe', lo=list(lo), hi=list(hi), facing=[n_.x, n_.y],
                       places=[dict(x=a, y=b, z=c) for a, b, c in places])); log('store', o.name, len(places))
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
px0, py0, px1, py1 = LAY['plot']; CX, CY = (px0 + px1) / 2, (py0 + py1) / 2; HALF = math.hypot(px1 - px0, py1 - py0) / 2; FAR += HALF - 9
eyes = [Vector((CX + d * math.cos(a), CY + d * math.sin(a), h)) for d, hs in ((FAR + 6, (1.5, 7, 14)), (60 + HALF, (1.5, 12, 30))) for h in hs for a in (2 * math.pi * i / 20 for i in range(20))]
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
        for si, q in enumerate(samples(me, p)):
            for e in eyes if si == 0 else eyes[si % 4::4]:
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
    for t, m in zip(T2, M2):
        if plain[m]: shade[m].append(t)
    shade = {k: BVHTree.FromPolygons(P2, v) for k, v in shade.items()}
    for t, u, m, nn in zip(T, U or [None] * len(T), MI, NN):
        a, b, c = (P[i] for i in t); ar = (b - a).cross(c - a).length / 2
        for w in ((.34, .33, .33), (.8, .1, .1), (.1, .8, .1), (.1, .1, .8)):
            q = a * w[0] + b * w[1] + c * w[2]; h = tr.find_nearest(q)
            if h[0] is None: return 9, 1
            worst = max(worst, h[3])
            if u and not plain[m]:
                k = h[2]; i = T2[k]; z = barycentric_transform(h[0], P2[i[0]], P2[i[1]], P2[i[2]], *U2[k]); y = u[0] * w[0] + u[1] * w[1] + u[2] * w[2]; n += ar; slid += ar * ((z - y).length > .006)
            elif u: k = shade.get(m); n += ar; slid += ar * (k is None or (k.find_nearest(q)[3] or 0) > near)
    tr0 = BVHTree.FromPolygons(P, T)
    for t in T2:
        h = tr0.find_nearest((P2[t[0]] + P2[t[1]] + P2[t[2]]) / 3); worst = max(worst, h[3])
    return worst, slid / n if n else 0
def thin(o, limit, floor=24):
    me = o.data; a = tris(me)
    if a <= floor: return a
    A = tri_data(me); plain = [m.name.startswith('C_') for m in me.materials]; best = None; lo, hi = .08, 1.0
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
    if turned: o.data = seen[k0] = seen[turned] = turned; continue
    flat(k0)
    sc = max(abs(x) for x in o.matrix_world.to_scale()); thin(o, LIMIT / sc * .6, 12); seen[k0] = o.data; seen[o.data] = o.data
grp = collections.Counter(); cnt = collections.Counter()
for o in L:
    g = re.sub(r'(_?\d+)+$', '', re.sub(r'_[A-Z]?\d+_\d+$', '', o.name)); grp[kind[o.name] + ' ' + g] += tris(o.data); cnt[kind[o.name] + ' ' + g] += 1
for g, n in grp.most_common(12): log('  sum', n, g, cnt[g])
log('after', {k: total(k) for k in ('static', 'mover', 'own', 'loose', 'decal')})
for n, k in sorted(((tris(o.data), o.name) for o in L if kind[o.name] != 'decal'), reverse=True)[:10]: log('  big', n, k, kind[k])
# ---------------------------------------------------------------- 4. joined: EXT (seen from beyond FAR), then per storey
coll = bpy.data.collections.new('PACK'); s.collection.children.link(coll)
with open(OUT / f'{ID}_rest.tsv', 'w') as fh:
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
        else: zones[ORDER[max([0] + [k for k, q in enumerate(ZS) if q <= z + .1])].upper()].append(f)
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
lv1, b2 = [], []; DARK = mat(C((.17, .20, .23), 0, .7)).name; WALLM = T('Wall', tuple(min(1, v / .9) for v in CFG['wall']), .06); mat(WALLM); ROOFM = T(CFG['roof'], shine=.06); mat(ROOFM)
def area_of(m): return .05 if m.startswith('T_') else .10
for nm, ar, n, c, f in big_out:                                                  # LOD1: the big outside faces; glass becomes a dark pane, so no empty rooms show
    m = f[2]
    if m in GLASS: lv1.append((f[0], [Vector((0, 0))] * len(f[0]), DARK, False))
    elif ar > (.10 if nm.startswith(('RF_', 'ST_', 'PK_')) or 'Wall' not in nm else .05): lv1.append((*f[:3], False))
for o in L:
    if o.name in s.objects and kind.get(o.name) == 'mover' and not any(p.name.startswith(('HINGE_cab', 'HINGE_drawer', 'TL', 'TS')) for p in chain(o)):
        me = o.data; mw = o.matrix_world; uv = me.uv_layers.active.data; fl = mw.determinant() < 0; shutter = any(p.name.startswith('ROLL') for p in chain(o))
        if shutter and not any(p.get('normally_shut') for p in chain(o)): continue
        for p in me.polygons:
            if p.area > .05: ids = list(p.vertices); us = [uv[i].uv.copy() for i in p.loop_indices]; lv1.append(([mw @ me.vertices[i].co for i in (ids[::-1] if fl else ids)], us[::-1] if fl else us, me.materials[p.material_index].name, False))
# LOD2: each storey's outline from its plan, closed (no openings), with the panes, doors, parapets, slabs and compound walls laid over it
def quad(pts, m):
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0]); ax = max(range(3), key=lambda i: abs(n[i])); e = [i for i in range(3) if i != ax]; k = PITCH.get(m.split('_')[1], 1.6); b2.append((pts, [Vector((p[e[0]] / k, p[e[1]] / k)) for p in pts], m, False))
OUTSIDE = ('street', 'paving', 'garden', 'covered', 'terrace', 'court', 'void'); IN = .12; plans = []
for i, lv in enumerate(LAY['levels']): plans.append([[r['rect'][0] - IN, r['rect'][1] - IN, r['rect'][2] + IN, r['rect'][3] + IN] for r in lv['rooms'] if r['kind'] not in OUTSIDE] if lv['id'] != 'site' else [])
inside = lambda i, x, y: 0 <= i < len(plans) and any(a[0] < x < a[2] and a[1] < y < a[3] for a in plans[i])
for i, rs in enumerate(plans):
    if not rs: continue
    xs = sorted({round(v, 3) for a in rs + (plans[i + 1] if i + 1 < len(plans) else []) for v in (a[0], a[2])}); ys = sorted({round(v, 3) for a in rs + (plans[i + 1] if i + 1 < len(plans) else []) for v in (a[1], a[3])})
    z0 = ZS[i] - (ZS[i] if i == 1 else .15); z1 = ZS[i + 1] - .15 if i + 1 < len(ZS) else ZS[i] + 2.45; mx = [(a + b) / 2 for a, b in zip(xs, xs[1:])]; my = [(a + b) / 2 for a, b in zip(ys, ys[1:])]; V3 = Vector
    def runs(n, test):
        k = 0
        while k < n:
            if test(k):
                j = k
                while j < n and test(j): j += 1
                yield k, j; k = j
            else: k += 1
    for j, y in enumerate(ys):
        for d in (-1, 1):                                                           # faces looking south, then north
            here = lambda k: inside(i, mx[k], y - d * .01) and not inside(i, mx[k], y + d * .01)
            for a, b in runs(len(mx), here): p = [V3((xs[a], y, z0)), V3((xs[b], y, z0)), V3((xs[b], y, z1)), V3((xs[a], y, z1))]; quad(p if d < 0 else p[::-1], WALLM)
    for j, x in enumerate(xs):
        for d in (-1, 1):
            here = lambda k: inside(i, x - d * .01, my[k]) and not inside(i, x + d * .01, my[k])
            for a, b in runs(len(my), here): p = [V3((x, ys[a], z0)), V3((x, ys[b], z0)), V3((x, ys[b], z1)), V3((x, ys[a], z1))]; quad(p if d > 0 else p[::-1], WALLM)
    for k, y in enumerate(my):
        for a, b in runs(len(mx), lambda q: inside(i, mx[q], y) and not inside(i + 1, mx[q], y)): quad([V3((xs[a], ys[k], z1 + .1)), V3((xs[b], ys[k], z1 + .1)), V3((xs[b], ys[k + 1], z1 + .1)), V3((xs[a], ys[k + 1], z1 + .1))], ROOFM)
def normal(ps): return (ps[1] - ps[0]).cross(ps[2] - ps[0]).normalized()
for nm, ar, n, c, f in big_out:
    if f[2] in GLASS and ar > .22 and abs(n.z) < .3: b2.append(([p + n * .16 for p in f[0]], [Vector((0, 0))] * len(f[0]), DARK, False))
    elif ar > .3 and any(k in nm for k in ('_Parapets', '_Slab', 'Compound', 'Mumty', 'Plinth', 'Ground', 'Steps', 'water_tank', 'Sunshade', 'RF_Roof')) and (c.z > .02 or n.z > .5): b2.append((*f[:3], False))
for ps, us, m, _ in lv1[:]:
    if m.startswith(('T_Wood', 'T_Worn')) and len(ps) >= 3:
        n = normal(ps); ar = sum(((ps[k] - ps[0]).cross(ps[k + 1] - ps[0])).length / 2 for k in range(1, len(ps) - 1))
        if ar > .22 and abs(n.z) < .3: b2.append(([p + n * .17 for p in ps], us, m, False))
def lod(name, fs, weld):
    o = new(name, fs); flat(o.data, weld=weld); return o
o1 = lod('LOD1_house', lv1, .002); o2 = lod('LOD2_house', b2, .004); log('LOD1', tris(o1.data), 'LOD2', tris(o2.data), [m.name for m in o2.data.materials])
# ---------------------------------------------------------------- done
for o in s.objects:
    if o.type == 'MESH' and kind.get(o.name):
        used = {p.material_index for p in o.data.polygons}
        if o.data.users == 1 or True:
            for i in reversed(range(len(o.data.materials))):
                if i not in used: o.data.materials.pop(index=i)
bpy.ops.outliner.orphans_purge(do_recursive=True); bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f'{ID}_Packed.blend'), compress=True, relative_remap=True)
near = [o for o in s.objects if o.type == 'MESH' and kind.get(o.name) and not o.name.startswith('LOD')]
log('DONE near', sum(tris(o.data) for o in near), {k: sum(tris(o.data) for o in near if kind[o.name] == k) for k in ('pack', 'mover', 'own', 'loose')}, 'LOD1', tris(o1.data), 'LOD2', tris(o2.data))

# ---------------------------------------------------------------- the model for Unity: movers at their shut pose, the open one as a marker
meshes = [o for o in s.objects if o.type == 'MESH' and kind.get(o.name)]; parents = {p for o in meshes for p in chain(o)} - set(meshes); movers = {}
CELL = {f"{o['a']}-{o['b']}" for lv in LAY['levels'] for o in lv.get('openings', []) or [] if o.get('kind') == 'door' and (o.get('locked') or (o.get('restricted') and str(o.get('label', '')).startswith('Lock-up')))}
for o in list(parents) + meshes:                                                # doors stand alone, so nothing turns them on the way through the file
    if o.name.startswith(('HINGE_', 'TSEAT_', 'TLID_', 'ROLL_')) and o.parent: q = o.matrix_world.copy(); o.parent = None; o.matrix_world = q
bpy.context.view_layer.update()
def marker(n, M): e = bpy.data.objects.new(n, None); s.collection.objects.link(e); e.matrix_world = M; return e
marks = [marker('Map' + k, Matrix.Translation(v)) for k, v in (('Origin', (0, 0, 0)), ('East', (1, 0, 0)), ('North', (0, 1, 0)))]
for o in sorted(parents, key=lambda o: o.name):
    n = o.name
    if not n.startswith(('HINGE_', 'TSEAT_', 'TLID_', 'ROLL_')): continue
    o.rotation_mode = 'QUATERNION' if o.rotation_mode == 'AXIS_ANGLE' else o.rotation_mode; M = o.matrix_world.copy(); k = 'hinge'; shut = bool(o.get('normally_shut'))
    if n.startswith('ROLL_'): t_, q_, c_ = M.decompose(); o.matrix_world = Matrix.LocRotScale(t_, q_, (c_.x, c_.y, 1)); M = Matrix.LocRotScale(t_, q_, (c_.x, c_.y, float(o.get('roll_scale', .04)))); k = 'roll'
    elif n.startswith('T'): M = M @ Matrix.Rotation(math.radians(-100 if n.startswith('TLID') else -95), 4, 'X'); k = 'seat'; shut = True
    elif o.get('slide_m'): M = M @ Matrix.Translation((-o['slide_m'], 0, 0)); k = 'slide'
    else: M = M @ Matrix.Rotation(math.radians(o.get('open_deg') or 0), 4, 'Z')
    cell = n[6:].rsplit('_', 1)[0] in CELL; marks.append(marker('Pose_' + n, M)); movers[n] = dict(kind=k, shut=shut or cell, locked=bool(o.get('locked')) or cell)
for o in meshes:
    if o.name.startswith('LOD') or o.name.startswith('REST_'): continue
bpy.context.view_layer.update(); bpy.ops.object.select_all(action='DESELECT')
for lc in bpy.context.view_layer.layer_collection.children: lc.exclude = False; lc.hide_viewport = False
pick = meshes + list(parents) + marks
for o in pick: o.hide_select = False; o.hide_viewport = False; o.hide_set(False); o.select_set(True)
bpy.context.view_layer.objects.active = pick[0]
assert len(bpy.context.selected_objects) == len(set(pick)), 'not all selected'
bpy.ops.export_scene.fbx(filepath=str(OUT / f'{ID}.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'}, use_custom_props=False, add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE', axis_forward='-Z', axis_up='Y', use_triangles=False, use_mesh_modifiers=False)
J = json.loads((OUT / f'{ID}.json').read_text()); rp = CFG['plan'] / 'PLANS/routes.json'
J.update(stores=stores, movers=[dict(name=k, **v) for k, v in movers.items()], slots=[dict(name=o.name, mats=[m.name for m in o.data.materials]) for o in meshes], levels=[dict(id=l, z=H.z[l]) for l in ORDER],
         rooms=[dict(level=lv['id'], id=r['id'], kind=r['kind'], rect=r['rect'], z=H.z[lv['id']]) for lv in LAY['levels'] for r in lv['rooms']],
         routes=[dict(label=r.get('label', ''), points=[dict(x=p[1], y=p[2], z=p[3]) for p in r['points3']]) for r in (json.loads(rp.read_text()).get('routes', []) if rp.is_file() else []) if r.get('points3') and (r.get('agent') == 'player' or CFG.get('civic'))])
J['report']['packed'] = dict(near=sum(tris(o.data) for o in near), joined=sum(tris(o.data) for o in near if kind[o.name] == 'pack'), LOD1=tris(o1.data), LOD2=tris(o2.data)); (OUT / f'{ID}.json').write_text(json.dumps(J))
log('EXPORTED', ID, len(meshes), 'objects', len(movers), 'movers', len(J['routes']), 'routes')
