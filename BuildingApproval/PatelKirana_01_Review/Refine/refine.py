"""Building 1 refinement (2026-12-15). Runs on a COPY of Walk/Patel_Play.blend and writes Refine/Patel_Refined.blend.
Nothing in Walk/ or Master/ is changed. Run from the project root:
  flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
     BuildingApproval/PatelKirana_01_Review/Walk/Patel_Play.blend --python BuildingApproval/PatelKirana_01_Review/Refine/refine.py
Then export.py on the result. Plan and reasons: PLAN.md."""
import bpy, bmesh, math, random, sys, collections
import numpy as np
from mathutils import Vector, Matrix
from pathlib import Path
ROOT = Path(bpy.data.filepath).parent.parent
OUT = ROOT / 'Refine'; TEX = OUT / 'Textures'
sys.path.insert(0, str(Path('Tools/blender').resolve()))
import cabinet_kit as CK
import interior_library_shop as LS
s = bpy.context.scene; s.frame_set(1)
rng = random.Random(7)
log = lambda *a: print('REFINE', *a, flush=True)
live = lambda: [o for o in s.objects if o.type == 'MESH' and not o.users_collection[0].name.startswith(('00', '14', '16'))]

# ------------------------------------------------------------------ materials
SW = {  # swatch: (srgb 0-255, metallic, smoothness)
 'ceramic': ((240, 239, 233), 0, .86), 'seat': ((232, 231, 226), 0, .62), 'water': ((160, 188, 192), 0, .95), 'chrome': ((205, 208, 212), .9, .86),
 'steel': ((168, 172, 174), .75, .62), 'steel_dark': ((78, 82, 86), .6, .5), 'rubber': ((26, 26, 28), 0, .25), 'hose': ((176, 178, 182), .7, .6),
 'enamel': ((232, 226, 212), 0, .7), 'lamp_red': ((220, 44, 34), 0, .6), 'red': ((176, 30, 28), 0, .45), 'green': ((36, 118, 70), 0, .45),
 'white': ((234, 232, 226), 0, .5), 'blue': ((44, 84, 158), 0, .45), 'teal': ((52, 176, 164), 0, .7), 'grey': ((134, 146, 146), .2, .4),
 'cotton': ((238, 232, 216), 0, .08), 'saffron': ((214, 124, 38), 0, .1), 'rice': ((236, 230, 212), 0, .1), 'dal': ((222, 168, 52), 0, .1),
 'wheat': ((196, 146, 84), 0, .1), 'cooler': ((184, 24, 26), .1, .7), 'liner': ((240, 243, 245), 0, .55), 'black': ((20, 20, 22), 0, .6),
 'cola': ((52, 20, 12), 0, .88), 'lemon': ((128, 178, 66), 0, .86), 'orange': ((232, 128, 34), 0, .86), 'label_w': ((246, 240, 226), 0, .4),
 'carton': ((176, 134, 88), 0, .12), 'tape': ((206, 176, 118), 0, .45), 'yellow': ((226, 182, 48), 0, .45), 'sweet': ((206, 134, 42), 0, .3),
 'bk_maroon': ((112, 30, 36), 0, .25), 'bk_indigo': ((38, 56, 104), 0, .25), 'bk_green': ((48, 88, 60), 0, .25), 'bk_beige': ((204, 188, 150), 0, .2),
 'bk_mustard': ((188, 138, 44), 0, .25), 'bk_teal': ((34, 100, 104), 0, .25), 'bk_plum': ((88, 48, 92), 0, .25), 'paper': ((238, 230, 208), 0, .1),
 'gas_black': ((38, 38, 40), .3, .4), 'brass': ((196, 154, 76), .9, .7), 'fridge': ((232, 233, 231), .1, .72), 'jar': ((214, 228, 230), 0, .9)}
KEYS = list(SW); N = 8; PX = 16
def swatches():
    def lin(v): return v / 255
    col = np.zeros((N * PX, N * PX, 4), np.float32); met = col.copy(); col[..., 3] = 1
    for i, k in enumerate(KEYS):
        c, m, g = SW[k]; x, y = i % N * PX, i // N * PX
        col[y:y + PX, x:x + PX, :3] = [lin(v) for v in c]
        met[y:y + PX, x:x + PX] = (m, m, m, g)
    for nm, a in (('Refine_Palette', col), ('Refine_PaletteGloss', met)):
        im = bpy.data.images.new(nm, N * PX, N * PX, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'
        im.pixels.foreach_set(a.ravel()); im.filepath_raw = str(TEX / (nm + '.png')); im.file_format = 'PNG'; im.save()
swatches()
def sw_uv(k):
    i = KEYS.index(k); return Vector(((i % N + .5) / N, (i // N + .5) / N))
def material(name, image=None, rgb=(1, 1, 1), alpha=1.0, rough=.6, cut=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*rgb, alpha)
    if image:
        x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(str(image), check_existing=True)
        mx = t.nodes.new('ShaderNodeMixRGB'); mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1; mx.inputs[2].default_value = (*rgb, 1)
        t.links.new(x.outputs[0], mx.inputs[1]); t.links.new(mx.outputs[0], b.inputs['Base Color'])
        if cut: t.links.new(x.outputs[1], b.inputs['Alpha'])
        t.nodes.active = x
    else: b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Alpha'].default_value = alpha
    return m
I = ROOT / 'Interiors/Textures'; P = ROOT / 'SurfacePack_01/Textures'
PAINT = {'Paint_Cream': (.96, .93, .84), 'Paint_Green': (.40, .62, .52), 'Paint_Line': (.16, .27, .23)}
TILE = {'Tile_Cream': (1, 1, .97), 'Tile_Green': (.40, .68, .55), 'Tile_Blue': (.46, .66, .74), 'Tile_Band': (.17, .30, .28)}
# a plain-tint preview of multiplied images is not shown by Workbench: bake the tint into small preview-free copies
def tinted(name, src, rgb):
    im = bpy.data.images.load(str(src)); w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)
    if 'Lime' in str(src) or 'Glaze' in str(src):                        # even base: hue from the tint, relief from the source
        g = a[..., :3].mean(-1, keepdims=True); g = g / g.mean() * .93
        a[..., :3] = np.clip(g * np.array(rgb), 0, 1) if name not in ('Tile_Cream',) else a[..., :3]
    o = bpy.data.images.new(name, w, h); o.pixels.foreach_set(a.ravel()); o.scale(1024, 1024)
    o.filepath_raw = str(TEX / (name + '.png')); o.file_format = 'PNG'; o.save(); bpy.data.images.remove(im); bpy.data.images.remove(o)
    return TEX / (name + '.png')
M = {}
for k, c in PAINT.items(): M[k] = material(k, tinted(k, I / 'Lime.png', c), rough=.85)
for k, c in TILE.items(): M[k] = material(k, tinted(k, I / 'Glaze.png', c), rough=.25)
M['Cloth_Jute'] = material('Cloth_Jute', tinted('Cloth_Jute', I / 'Lime.png', (.74, .60, .40)), rough=.95)
M['Wood_Teak'] = material('Wood_Teak', I / 'Teak.png', rough=.5)
M['Refine_Palette'] = material('Refine_Palette', TEX / 'Refine_Palette.png')
M['Refine_Glass'] = material('Refine_Glass', rgb=(.78, .88, .90), alpha=.22, rough=.05)
M['Refine_Mirror'] = material('Refine_Mirror', rgb=(.82, .87, .89), rough=.03)
M['Stone_Kota'] = bpy.data.materials['Stone_Kota']

def put(me, poly, mat, uv=None):
    """Give one polygon a material, and either a palette swatch or metre UVs."""
    m = M[mat]
    if m.name not in me.materials: me.materials.append(m)
    poly.material_index = me.materials.find(m.name)
    if uv is not None:
        for i in poly.loop_indices: me.uv_layers.active.data[i].uv = uv
def metre_uv(me, poly, mw, pitch, z0=0.0, x0=0.0, y0=0.0):
    n = (mw.to_3x3() @ poly.normal); ax = max(range(3), key=lambda i: abs(n[i]))
    for i in poly.loop_indices:
        q = mw @ me.vertices[me.loops[i].vertex_index].co
        uv = ((q.y - y0, q.z - z0) if ax == 0 else (q.x - x0, q.z - z0) if ax == 1 else (q.x - x0, q.y - y0))
        me.uv_layers.active.data[i].uv = (uv[0] / pitch, uv[1] / pitch)
def drop_unused(me):
    used = {p.material_index for p in me.polygons}
    for i in reversed(range(len(me.materials))):
        if i not in used: me.materials.pop(index=i)
def own(o):
    if o.data.users > 1: o.data = o.data.copy()
    return o.data

# ------------------------------------------------------------------ 1. swing out
j = s.objects['FF_jhula_01']
for c in list(j.children_recursive) + [j]: log('deleted', c.name); bpy.data.objects.remove(c, do_unlink=True)

# ------------------------------------------------------------------ 2. stairwell: one paint, one dado line
B = [.45, 3.75, 6.75]; T = [3.75, 6.75, 9.75]; MID = [2.1, 5.25, 8.25]; Y0 = [3.07, 3.34, 3.34]; H = 1.1; LN = .03
def lines(kind):
    """The dado's base line per storey as a polyline of (y, z)."""
    L = []
    for k in range(3):
        if kind == 'f1': L.append([(0, B[k]), (Y0[k] - .27, B[k]), (5.5, MID[k]), (9, MID[k])])
        if kind == 'f2': L.append([(0, T[k]), (Y0[k], T[k]), (5.77, MID[k]), (9, MID[k])])
        if kind == 'base': L.append([(0, B[k]), (9, B[k])])
        if kind == 'mid': L.append([(0, MID[k]), (9, MID[k])])
    if kind == 'f1': L.append([(0, T[2]), (3.31, T[2])])
    if kind == 'f2': L.append([(0, B[0]), (3.06, B[0])])
    if kind == 'base': L.append([(0, T[2]), (9, T[2])])
    return L
LOW = lambda kind: -.02 if kind == 'base' else -.2
def base_at(L, y):
    for (a, za), (b, zb) in zip(L, L[1:]):
        if a <= y <= b: return za + (zb - za) * (y - a) / (b - a)
def wall_kind(n, c):
    if n.x < -.9 and c.x > 2.8 or n.x > .9 and abs(c.x - 1.85) < .03: return 'f1' if c.y > 1.9 else 'base'
    if n.x > .9 and c.x < .74 or n.x < -.9 and abs(c.x - 1.75) < .03: return 'f2' if c.y > 1.9 else 'base'
    if n.y < -.9 and c.y > 6.4 or n.y > .9 and c.y > 5: return 'mid'
    return 'base'
painted = 0
# the roof door and the rear gate stood partly inside their own walls: move the opening, then the door with it
def move_verts(o, test, d):
    me = own(o); n = 0
    for v in me.vertices:
        q = o.matrix_world @ v.co
        if test(q): v.co = o.matrix_world.inverted() @ (q + Vector(d)); n += 1
    log('opening', o.name, n)
near = lambda a, b: abs(a - b) < .006
move_verts(s.objects['RF_Roof'], lambda q: q.x < .72 and near(q.y, 2.95), (0, .13, 0))
move_verts(s.objects['RF_Roof'], lambda q: q.x < .72 and near(q.y, 2.05) and q.z > 11.8, (0, .13, 0))
for o in s.objects:
    if 'mumty-roof_terrace' in o.name and not o.parent: o.matrix_world = Matrix.Translation((0, .13, 0)) @ o.matrix_world; log('moved', o.name)
w = s.objects['ST_Compound_Wall_and_Fence_Base']; gy = lambda q: 15.8 < q.y < 16.2
move_verts(w, lambda q: gy(q) and (near(q.x, 2.05) or near(q.x, 2.35)), (.21, 0, 0)); move_verts(w, lambda q: gy(q) and near(q.x, 2.2), (.06, 0, 0))
move_verts(w, lambda q: gy(q) and (near(q.x, 1.15) or near(q.x, .85)), (-.21, 0, 0)); move_verts(w, lambda q: gy(q) and near(q.x, 1.0), (-.06, 0, 0))
bpy.context.view_layer.update()
for o in live():
    if not any(k in o.name for k in ('_Interior_Walls', '_Exterior_Walls', '_Staircases', '_Finish_land', '_Slab', 'RF_Roof')): continue
    me = own(o); mw = o.matrix_world; assert abs(mw.to_scale().x - 1) < 1e-4
    bm = bmesh.new(); bm.from_mesh(me); bm.transform(mw); bm.faces.ensure_lookup_table()
    if '_Slab' in o.name:                                                   # the landing edges run the whole house: cut them at the stair's side walls
        for x in (.66, 2.88):
            fs = [f for f in bm.faces if abs(f.normal.y) > .9 and any(abs(f.calc_center_bounds().y - y) < .02 for y in (3.07, 3.34, 6.54))]
            bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), plane_co=(x, 0, 0), plane_no=(1, 0, 0), dist=1e-5)
        bm.faces.ensure_lookup_table()
    tag = bm.faces.layers.int.new('stair'); groups = collections.defaultdict(list)
    for f in bm.faces:
        c = f.calc_center_bounds(); n = f.normal
        lo = [min(v.co[i] for v in f.verts) for i in range(3)]; hi = [max(v.co[i] for v in f.verts) for i in range(3)]
        mname = me.materials[f.material_index].name
        if abs(n.z) > .5 or not (hi[0] > .6 and lo[0] < 2.95 and c.x > .55 and hi[1] > 1.85 and c.y < 6.55 and c.y > 1.66): continue
        if '_Slab' in o.name:
            if c.x < -.5 or not (hi[1] < 6.6 and lo[1] > 3.0): 
                if not (abs(c.y - 6.54) < .02 or abs(c.y - 3.07) < .02 or abs(c.y - 3.34) < .02): continue
        elif mname != 'Patel_Structure': continue
        if o.name == 'RF_Roof':                                             # outside faces of the mumty stay as they are
            if n.y < -.9 and c.y < 2 or n.y > .9 and c.y > 6.6 or n.x > .9 and c.x > 3 or n.x < -.9 and c.x < .6: continue
        elif c.y < 1.9 and abs(n.y) > .5: continue
        elif n.y > .9 and 6.5 < c.y: continue
        groups[wall_kind(n, c)].append(f)
        f[tag] = 1
    for gi, (kind, fs) in enumerate(groups.items()):
        for f in fs: f[tag] = 10 + gi
        planes = []
        for L in lines(kind):
            for (a, za), (b, zb) in zip(L, L[1:]):
                d = Vector((0, b - a, zb - za)); nn = Vector((0, -d.z, d.y)).normalized()
                for off in (H, H + LN, LOW(kind)): planes.append((Vector((0, a, za + off)), nn))
                planes += [(Vector((0, a, 0)), Vector((0, 1, 0))), (Vector((0, b, 0)), Vector((0, 1, 0)))]
        for co, no in planes:
            g = [f for f in bm.faces if f[tag] == 10 + gi]
            bmesh.ops.bisect_plane(bm, geom=g + list({e for f in g for e in f.edges}) + list({v for f in g for v in f.verts}), plane_co=co, plane_no=no, dist=1e-5)
        idx = {}
        for k in PAINT:
            if M[k].name not in me.materials: me.materials.append(M[k])
            idx[k] = me.materials.find(k)
        for f in bm.faces:
            if f[tag] != 10 + gi: continue
            c = f.calc_center_median(); r = 'Paint_Cream'
            if not ('_Slab' in o.name and abs(f.normal.y) > .5 and c.y < 4):
                for L in lines(kind):
                    z = base_at(L, c.y)
                    if z is None: continue
                    if z + LOW(kind) < c.z < z + H: r = 'Paint_Green'
                    elif z + H <= c.z < z + H + LN: r = 'Paint_Line'
            f.material_index = idx[r]; painted += 1
        g = [f for f in bm.faces if f[tag] == 10 + gi]
        bmesh.ops.dissolve_limit(bm, angle_limit=.01, verts=list({v for f in g for v in f.verts}), edges=list({e for f in g for e in f.edges if all(x[tag] == 10 + gi for x in e.link_faces)}), delimit={'MATERIAL'})
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        if f[tag] < 10: continue
        for l in f.loops:
            q = l.vert.co; l[uv].uv = ((q.y if abs(f.normal.x) > .5 else q.x) / 1.6, q.z / 1.6)
    bm.faces.layers.int.remove(tag); bm.transform(mw.inverted()); bm.to_mesh(me); bm.free()
log('stair pieces', painted)

# ------------------------------------------------------------------ 3. the three baths: 0.15 m tiles, one band height
for name, z0, col in (('GF_Tiles_wc_shop', .45, 'Tile_Green'), ('FF_Tiles_bath_ff', 3.75, 'Tile_Green'), ('SF_Tiles_bath_sf', 6.75, 'Tile_Blue')):
    o = s.objects[name]; me = own(o); mw = o.matrix_world; bm = bmesh.new(); bm.from_mesh(me)
    for z in (z0 + 1.2, z0 + 1.35):
        bmesh.ops.bisect_plane(bm, geom=list(bm.faces) + list(bm.edges) + list(bm.verts), plane_co=mw.inverted() @ Vector((0, 0, z)), plane_no=(0, 0, 1))
    bm.to_mesh(me); bm.free(); me.materials.clear()
    for p in me.polygons:
        z = (mw @ p.center).z - z0
        put(me, p, col if z < 1.2 else 'Tile_Band' if z < 1.35 else 'Tile_Cream'); metre_uv(me, p, mw, .9, z0, .66, 6.66)

# ------------------------------------------------------------------ 4. clean materials by each face's true (pre-atlas) material
src = str(ROOT / 'Interiors/PatelKirana_Interiors.blend')
want = [o.name for o in live()]
with bpy.data.libraries.load(src) as (a, b): have = set(a.objects); want = [n for n in want if n in have]; b.objects = list(want)
ORIG = {}
for n, o in zip(want, b.objects):
    if o and o.type == 'MESH': ORIG[n] = ([o.data.materials[p.material_index].name.split('.')[0] if o.data.materials else '' for p in o.data.polygons], o)
RULE = {'KIT_ceramic': 'ceramic', 'KIT_water': 'water', 'KIT_chrome': 'chrome', 'KIT_seat': 'seat', 'KIT_paint_white': 'white', 'KIT_mirror': '#Refine_Mirror',
 'KIT_plastic_green': 'green', 'KIT_plastic_red': 'red', 'KIT_rubber': 'rubber', 'KIT_hose': 'hose', 'KIT_enamel': 'enamel', 'KIT_lamp_red': 'lamp_red',
 'M_glass': '#Refine_Glass', 'LIB_set_ceramic_w2': 'cotton', 'LIB_set_cloth_saffron_w2': 'saffron', 'LIB_set_sack_jute_w4': '@Cloth_Jute', 'LIB_set_sack_jute_w1': '@Cloth_Jute',
 'LIB_set_sack_white_w1': '@Paint_Cream', 'LIB_set_rice_w0': 'rice', 'LIB_set_dal_yellow_w0': 'dal', 'LIB_set_wheat_w0': 'wheat'}
STEEL = {'LIB_set_steel_w0': 'steel', 'LIB_set_steel_w2': 'steel', 'LIB_set_steel_dark_w2': 'gas_black', 'LIB_set_steel_dark_w0': 'steel_dark', 'LIB_set_plastic_white_w0': 'white',
 'LIB_set_glass_clear_w0': 'jar', 'LIB_set_plastic_blue_w0': 'blue', 'LIB_set_screen_teal_w0': 'teal', 'LIB_set_almirah_grey_w3': 'grey', 'LIB_set_almirah_grey_w0': 'grey', 'LIB_set_black_rubber_w0': 'rubber'}
SMALL = ('sack_open', 'gas_stove', 'water_purifier', 'meter_board', 'mcb_box')
n_clean = 0
for o in live():
    if o.name not in ORIG: continue
    mats, ref = ORIG[o.name]; me = own(o)
    if len(mats) != len(me.polygons): continue
    for p, k in zip(me.polygons, mats):
        r = RULE.get(k) or (STEEL.get(k) if any(x in o.name for x in SMALL) else None)
        if not r: continue
        n_clean += 1
        if r[0] == '#': put(me, p, r[1:], (0, 0))
        elif r[0] == '@': put(me, p, r[1:]); metre_uv(me, p, o.matrix_world, .8)
        else: put(me, p, 'Refine_Palette', sw_uv(r))
    if any(k.startswith('KIT_') for k in mats):
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4); bm.to_mesh(me); bm.free()
        me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(48))
    drop_unused(me)
log('cleaned faces', n_clean)

# ------------------------------------------------------------------ geometry helper
class G:
    """Boxes, tubes and turned shapes with palette or metre-UV materials."""
    def __init__(g): g.v, g.f, g.m, g.u, g.sm = [], [], [], [], []
    def face(g, idx, mat, sm=False): g.f.append(idx); g.m.append(mat); g.sm.append(sm)
    def box(g, m, x0, y0, z0, x1, y1, z1):
        i = len(g.v); g.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        for q in ([0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [2, 3, 7, 6], [3, 0, 4, 7], [1, 2, 6, 5]): g.face([i + a for a in q], m)
    def turn(g, prof, n, M4=Matrix()):
        """prof: [(r, z, material of the band above)]"""
        rings = []
        for r, z, m in prof:
            i = len(g.v); g.v += [tuple(M4 @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), z))) for k in range(n)]; rings.append(i)
        for a, b, (r, z, m) in zip(rings, rings[1:], prof):
            for k in range(n): g.face([a + k, a + (k + 1) % n, b + (k + 1) % n, b + k], m, True)
        g.face([rings[0] + k for k in reversed(range(n))], prof[0][2]); g.face([rings[-1] + k for k in range(n)], prof[-1][2])
    def tube(g, m, pts, r, n=8):
        for a, b in zip(pts, pts[1:]):
            a, b = Vector(a), Vector(b); d = b - a
            g.turn([(r, 0, m), (r, d.length, m)], n, Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    def mesh(g, name):
        me = bpy.data.meshes.new(name); me.from_pydata(g.v, [], g.f); me.uv_layers.new(name='UVMap')
        for p, m, sm in zip(me.polygons, g.m, g.sm):
            p.use_smooth = sm
            if m in SW: put(me, p, 'Refine_Palette', sw_uv(m))
            else: put(me, p, m); metre_uv(me, p, Matrix(), {'Wood_Teak': 1.2, 'Stone_Kota': 2.0}.get(m, 1.0))
        me.validate(); return me
def add(name, me, mw, coll, parent=None, props=None):
    o = bpy.data.objects.new(name, me); coll.objects.link(o)
    if parent: o.parent = parent
    o.matrix_world = mw
    for k, v in (props or {}).items(): o[k] = v
    return o
def from_lib(L, name, kmap):
    """A library Mesh with its materials turned into palette swatches."""
    me = bpy.data.meshes.new(name); me.from_pydata(L.v, [], L.f); me.uv_layers.new(name='UVMap')
    for p, i in zip(me.polygons, L.m):
        k = kmap[L.slots[i].name]
        if k in SW: put(me, p, 'Refine_Palette', sw_uv(k))
        else: put(me, p, k, (0, 0))
    return me

# ------------------------------------------------------------------ 5. the kitchen fridge hinges on its open side
bpy.context.view_layer.update()
fr = s.objects['FF_fridge_single_14']
for t in ('main', 'freezer'):
    h = s.objects[f'HINGE_cab_FF_fridge_single_14_{t}']; leaf = s.objects[f'Door_cab_FF_fridge_single_14_{t}']
    lw = leaf.matrix_world.copy(); me = own(leaf); hw = h.matrix_world.copy(); inv = fr.matrix_world.inverted()
    ph = inv @ hw.translation; cx = ph.x                                     # mirror the leaf across the fridge's own centre line
    A = inv @ lw
    for v in me.vertices: q = A @ v.co; q.x = -q.x; v.co = A.inverted() @ q
    me.flip_normals()
    h.matrix_world = fr.matrix_world @ Matrix.Translation((-2 * cx, 0, 0)) @ inv @ hw; h['open_deg'] = -h['open_deg']
    bpy.context.view_layer.update(); leaf.matrix_world = lw
    log('fridge', t, [round(x, 2) for x in h.matrix_world.translation], h['open_deg'])

# ------------------------------------------------------------------ 5b. the insides of the fridge and almirah doors: the cabinet's own inside, not black
def rect(me, p):
    us = [me.uv_layers.active.data[i].uv for i in p.loop_indices]; return min(u.x for u in us), min(u.y for u in us), max(u.x for u in us), max(u.y for u in us)
for body, like, doors in (('FF_fridge_single_14', (.034, .727), 'Door_cab_FF_fridge_single_14'), ('SF_almirah_steel_02', (.347, .485), 'Door_cab_SF_almirah_steel_02')):
    def mid(r): return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)
    me = s.objects[body].data
    to = next(r for r in (rect(me, p) for p in sorted(me.polygons, key=lambda p: -p.area)) if abs(mid(r)[0] - like[0]) < .01 and abs(mid(r)[1] - like[1]) < .01); n = 0
    for o in [o for o in live() if o.name.startswith(doors)]:
        if o.data.users > 1: o.data = o.data.copy()
        for p in o.data.polygons:
            r = rect(o.data, p)
            if p.area < .1 or abs(mid(r)[0] - .568) > .01 or abs(mid(r)[1] - .78) > .01: continue
            for i in p.loop_indices:
                u = o.data.uv_layers.active.data[i].uv; u.x = to[0] + (u.x - r[0]) / (r[2] - r[0]) * (to[2] - to[0]); u.y = to[1] + (u.y - r[1]) / (r[3] - r[1]) * (to[3] - to[1])
            n += 1
    log('DOOR INSIDES', body, n)

# ------------------------------------------------------------------ 6. cupboards and fittings clear of the doors
def shift(names, d):
    for n in names: o = s.objects[n]; o.matrix_world = Matrix.Translation(d) @ o.matrix_world
    bpy.context.view_layer.update()
shift(['SF_almirah_steel_02', 'SF_PROP_steel_trunk_01'], (0, .1, 0))
shift(['GF_shoe_cabinet_02'], (0, -.12, 0))
shift(['FF_shower_set_a_17', 'SF_shower_set_a_09'], (.17, 0, 0))
for n, d in (('HINGE_cab_GF_shoe_cabinet_02_L', -88.), ('HINGE_cab_GF_shoe_cabinet_02_R', 88.), ('HINGE_cab_SF_almirah_steel_02_L', -92.), ('HINGE_cab_SF_almirah_steel_02_R', 92.), ('HINGE_bed1-balcony_sf_L', None)):
    h = s.objects[n]; h['open_deg'] = d if d else math.copysign(84., h['open_deg'])

# ------------------------------------------------------------------ 7. the drinks cooler: open cabinet, glass door, real bottles
old = s.objects['GF_visi_cooler_15']; mw = old.matrix_world.copy(); col = old.users_collection[0]; props = {k: old[k] for k in ('level', 'expect_z') if k in old}
bpy.data.objects.remove(old, do_unlink=True)
L = LS.visi_cooler(.6, .6, 1.85, 'sign_red', 0, door=False, stock=False)
i0 = {i for f, m in zip(L.f, L.m) if 'teal' in L.slots[m].name for i in f}
for i in i0: x, y, z = L.v[i]; L.v[i] = (x, y + .0215, z - .05)            # the status strip sat in front of the door
def lk(n): return 'cooler' if 'sign_red' in n else 'liner' if 'sign_white' in n else 'steel_dark' if 'steel_dark' in n else 'teal' if 'teal' in n else 'black'
body = add('GF_visi_cooler_15', from_lib(L, 'GF_visi_cooler_15', {m.name: lk(m.name) for m in L.slots}), mw, col, None, props)
_, leaves = CK.pieces('visi_cooler', .6, .6, 1.85)
lm, hp, deg, tag = leaves[0]
h = bpy.data.objects.new('HINGE_cab_GF_visi_cooler_15_door', None); col.objects.link(h); h.parent = body; h.matrix_world = mw @ Matrix.Translation(hp)
for k, v in dict(open_deg=-100., normally_shut=True, kind='fridge', level='gf').items(): h[k] = v
bpy.context.view_layer.update()
ck = {'KIT_CAB_cooler': 'cooler', 'KIT_CAB_steel': 'steel_dark', 'KIT_CAB_glass': 'Refine_Glass', 'KIT_CAB_chrome': 'chrome', 'KIT_CAB_gasket': 'rubber'}
add('Door_cab_GF_visi_cooler_15_door', from_lib(lm, 'Door_cab_GF_visi_cooler_15_door', ck), h.matrix_world.copy(), col, h, {'level': 'gf'})
def bottle(kind):
    g = G(); lab = {'cola': 'red', 'lemon': 'yellow', 'orange': 'label_w'}[kind]; cap = {'cola': 'red', 'lemon': 'green', 'orange': 'blue'}[kind]
    g.turn([(.030, 0, kind), (.033, .012, kind), (.033, .075, lab), (.0335, .140, kind), (.033, .155, kind), (.026, .185, kind), (.0135, .215, kind), (.0135, .232, cap), (.0155, .234, cap), (.0155, .250, cap)], 12)
    for i, v in enumerate(g.v): g.v[i] = (v[0], v[1], v[2] - .125)
    return g.mesh('Bottle_' + kind)
BM = {k: bottle(k) for k in ('cola', 'lemon', 'orange')}
n = 0
for r in range(4):
    for c in range(5):
        k = ['cola', 'cola', 'lemon', 'orange', 'cola'][(c + r) % 5]
        for d in range(2):
            add(f'Loose_{k}_C{r}_{n:03}', BM[k], mw @ Matrix.Translation((-.21 + c * .105, -.17 + d * .13, .2 + r * .36 + .1255)), col, None, {'level': 'gf'}); n += 1
log('bottles', n)

# ------------------------------------------------------------------ 8. shop counter: a real glass display with goods behind it
old = s.objects['GF_shop_counter_a_11']; mw = old.matrix_world.copy(); col = old.users_collection[0]
g = G(); W, D, Ht = 1.0, .3, .95
g.box('Stone_Kota', -W, -D, Ht - .04, W, D, Ht)
for x in (-W, W - .04): g.box('Wood_Teak', x, -D + .03, 0, x + .04, D - .02, Ht - .04)
g.box('Wood_Teak', -W + .04, -D + .03, 0, W - .04, D - .02, .12)
g.box('Wood_Teak', -W + .04, -D + .06, .50, W - .04, D - .04, .52)
for k in range(4): x = -W + .02 + k * (2 * W - .04) / 3; g.box('Wood_Teak', x - .02, -D + .01, 0, x + .02, -D + .045, Ht - .04)
for z0, z1 in ((.0, .14), (.87, .91)): g.box('Wood_Teak', -W, -D + .012, z0, W, -D + .04, z1)
g.box('Refine_Glass', -W + .03, -D + .024, .14, W - .03, -D + .030, .87)
me = g.mesh('GF_shop_counter_a_11'); old.data = me
packs = {}
for o in sorted(live(), key=lambda o: o.name):
    if o.name.startswith('Loose_') and '_C' not in o.name:
        d = [max(v.co[i] for v in o.data.vertices) - min(v.co[i] for v in o.data.vertices) for i in range(3)]
        if max(d) < .3 and d[2] < .3: packs.setdefault(o.name.split('_1')[0], (o, d))
log('pack kinds', list(packs))
n = 0; kinds = list(packs.values())
for z in (.12, .52):
    x = -W + .12
    while x < W - .14 and kinds:
        o, d = kinds[n % len(kinds)]
        zmin = min(v.co.z for v in o.data.vertices); xm = (max(v.co.x for v in o.data.vertices) + min(v.co.x for v in o.data.vertices)) / 2
        lab = o.name.split('_1')[0][6:]
        # rack goods face the aisle: keep their own turn relative to the rack, then face the customer
        add(f'Loose_{lab}_K0_{n:03}', o.data.copy(), mw @ Matrix.Translation((x + d[0] / 2 - xm, -.12, z - zmin + .002)), col, None, {'level': 'gf'})
        x += d[0] + .06; n += 1
log('counter goods', n)

# ------------------------------------------------------------------ 9. jars, taps, handcart, books, cartons
JC = {'pack_yellow': 'yellow', 'pack_orange': 'orange', 'pack_white': 'label_w', 'tin_red': 'bk_maroon'}; JL = {'jar_red': 'red', 'jar_yellow': 'yellow', 'jar_blue': 'blue', 'jar_green': 'green'}
for o in [o for o in live() if 'jar_barni' in o.name]:
    ks = set(ORIG[o.name][0]); fill = next(v for k, v in JC.items() if any(k in m for m in ks)); lid = next(v for k, v in JL.items() if any(k in m for m in ks))
    ht = max(v.co.z for v in o.data.vertices); r = max(v.co.x for v in o.data.vertices) * 1.0
    g = G(); g.turn([(r * .86, .004, fill), (r * .93, .02, fill), (r * .93, ht * .60, fill), (r * .80, ht * .64, fill)], 16)      # sweets
    g.turn([(r * .90, 0, 'Refine_Glass'), (r, .016, 'Refine_Glass'), (r, ht * .74, 'Refine_Glass'), (r * .80, ht * .83, 'Refine_Glass'), (r * .80, ht * .85, 'Refine_Glass')], 16)
    g.turn([(r * .84, ht * .83, lid), (r * .86, ht * .85, lid), (r * .86, ht * .97, lid), (r * .80, ht, lid)], 16)
    i = len(g.v); a = [-math.pi / 2 + (k - 2.5) * .24 for k in range(6)]
    g.v += [(r * 1.012 * math.cos(q), r * 1.012 * math.sin(q), z) for z in (ht * .24, ht * .54) for q in a]
    for k in range(5): g.face([i + k, i + k + 1, i + k + 7, i + k + 6], 'label_w', True)
    i = len(g.v); g.v += [(r * 1.02 * math.cos(q), r * 1.02 * math.sin(q), z) for z in (ht * .40, ht * .48) for q in a[1:5]]
    for k in range(3): g.face([i + k, i + k + 1, i + k + 5, i + k + 4], lid, True)
    o.data = g.mesh(o.name)
for nme in ('FF_wash_sink_chokdi_18', 'ST_wash_sink_chokdi_04'):
    o = s.objects[nme]; me = own(o); bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > .45], context='VERTS'); bm.to_mesh(me); bm.free()
    g = G(); g.tube('chrome', [(0, .25, .62), (0, .10, .62), (0, .10, .55)], .013); g.turn([(.028, 0, 'chrome'), (.028, .012, 'chrome')], 12, Matrix.Translation((0, .25, .62)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    g.tube('chrome', [(0, .17, .62), (0, .17, .665)], .009); g.box('chrome', -.035, .163, .665, .035, .177, .677)
    t = add(nme.replace('wash_sink', 'sink_tap'), g.mesh(nme + '_tap'), o.matrix_world.copy(), o.users_collection[0], None, {'level': o.get('level', 'ff')})
for o in [o for o in live() if 'sack_open' in o.name]:                          # a proper scoop instead of the spike
    me = own(o); mats = ORIG[o.name][0]; gone = [i for i, k in enumerate(mats) if k == 'LIB_set_steel_w0']; top = max(v.co.z for v in me.vertices) - .10
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context='FACES'); bm.to_mesh(me); bm.free()
    zt = max(v.co.z for v in me.vertices if abs(v.co.x) < .05 and abs(v.co.y) < .05); g = G(); R4 = Matrix.Translation((.06, 0, zt + .012)) @ Matrix.Rotation(.5, 4, 'Z') @ Matrix.Rotation(-.22, 4, 'Y')
    i = len(g.v); n = 7
    for x, rr in ((-.09, .036), (.05, .045)): g.v += [tuple(R4 @ Vector((x, rr * math.cos(math.pi + math.pi * k / (n - 1)), rr * math.sin(math.pi + math.pi * k / (n - 1)) + .03))) for k in range(n)]
    for k in range(n - 1): q = [i + k, i + k + 1, i + n + k + 1, i + n + k]; g.face(q, 'steel', True); g.face(q[::-1], 'steel', True)
    g.face([i + n + k for k in range(n)], 'steel'); g.face([i + n + k for k in reversed(range(n))], 'steel')
    g.tube('steel_dark', [tuple(R4 @ Vector((.05, 0, .02))), tuple(R4 @ Vector((.17, 0, .035)))], .011, 8)
    add(o.name.replace('sack_open', 'scoop'), g.mesh(o.name + '_scoop'), o.matrix_world.copy(), o.users_collection[0], None, {'level': 'gf'})
# toilets: one smooth loft instead of stacked loose rings; geysers: a round tank
def toilet():
    g = G(); n = 28; cy = -.08
    def ring(rx, ry, z, c): i = len(g.v); g.v.extend((rx * math.cos(2 * math.pi * k / n), c + ry * math.sin(2 * math.pi * k / n), z) for k in range(n)); return i
    R_ = [ring(*q) for q in ((.115, .20, 0, .0), (.112, .195, .03, .0), (.098, .17, .06, .01), (.096, .165, .14, .01), (.115, .18, .22, -.01), (.155, .215, .31, -.05), (.178, .243, .37, cy), (.180, .246, .398, cy),
          (.140, .200, .398, cy), (.132, .185, .34, cy), (.085, .115, .25, cy), (.060, .080, .235, cy))]
    for a, b in zip(R_, R_[1:]):
        for k in range(n): g.face([a + k, a + (k + 1) % n, b + (k + 1) % n, b + k], 'ceramic', True)
    w = ring(.088, .12, .262, cy); g.face([w + k for k in range(n)], 'water')
    g.box('ceramic', -.095, .05, 0, .095, .30, .385); return g
def cistern():
    g = G(); g.box('ceramic', -.19, .165, .40, .19, .32, .76); g.box('ceramic', -.20, .155, .765, .20, .325, .80); return g
def rounded(g, name, w):
    me = g.mesh(name); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.bevel(bm, geom=list(bm.edges), offset=w, segments=3, profile=.5, affect='EDGES', clamp_overlap=True)
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: l[uv].uv = sw_uv('ceramic')
    bm.to_mesh(me); bm.free(); return me
for o in [o for o in live() if '_wc_western_' in o.name and o.name[:2] in ('GF', 'FF', 'SF')]:
    g = toilet(); g.turn([(.022, 0, 'chrome'), (.022, .006, 'chrome')], 16, Matrix.Translation((0, .24, .80))); o.data = g.mesh(o.name)
    t = add(o.name.replace('wc_western', 'wc_cistern'), rounded(cistern(), o.name + '_c', .014), o.matrix_world.copy(), o.users_collection[0], None, {'level': o['level']})
for nme in ('FF_shower_set_a_17', 'SF_shower_set_a_09'):
    o = s.objects[nme]; me = own(o); mats = ORIG[nme][0]; ids = [i for i, k in enumerate(mats) if k == 'KIT_enamel']
    if len(mats) != len(me.polygons): log('geyser skipped', nme); continue
    pts = [me.vertices[i].co for p in ids for i in me.polygons[p].vertices]; lo = [min(q[i] for q in pts) for i in range(3)]; hi = [max(q[i] for q in pts) for i in range(3)]
    cx, cyy, rr = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, min(hi[0] - lo[0], hi[1] - lo[1]) / 2; log('geyser', [round(x, 2) for x in lo + hi])
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in ids], context='FACES'); bm.to_mesh(me); bm.free()
    g = G(); h_ = hi[2] - lo[2]
    g.turn([(rr * .55, 0, 'steel_dark'), (rr * .80, h_ * .03, 'enamel'), (rr * .96, h_ * .09, 'enamel'), (rr, h_ * .14, 'enamel'), (rr, h_ * .88, 'enamel'), (rr * .95, h_ * .95, 'enamel'), (rr * .7, h_, 'enamel')], 28, Matrix.Translation((cx, cyy, lo[2])))
    g.turn([(rr * 1.004, h_ * .16, 'steel'), (rr * 1.004, h_ * .18, 'steel')], 28, Matrix.Translation((cx, cyy, lo[2])))
    add(nme.replace('shower_set_a', 'geyser'), g.mesh(nme + '_g'), o.matrix_world.copy(), o.users_collection[0], None, {'level': o['level']})
o = s.objects['FF_gas_stove_2b_12']; g = G()
g.box('steel', -.35, -.20, .012, .35, .20, .075); g.box('gas_black', -.33, -.18, 0, .33, .18, .012); g.box('gas_black', -.34, -.145, .075, .34, .19, .079)
for x in (-.17, .17):
    T4 = Matrix.Translation((x, .02, .079)); g.turn([(.085, 0, 'steel'), (.080, .006, 'steel'), (.045, .004, 'steel')], 20, T4); g.turn([(.040, .004, 'gas_black'), (.040, .016, 'brass'), (.034, .020, 'brass')], 20, T4)
    for k in range(4): a = math.pi / 4 + k * math.pi / 2; g.tube('gas_black', [(x + .105 * math.cos(a), .02 + .105 * math.sin(a), .079), (x + .105 * math.cos(a), .02 + .105 * math.sin(a), .106), (x + .03 * math.cos(a), .02 + .03 * math.sin(a), .106)], .005, 6)
    g.turn([(.021, 0, 'gas_black'), (.018, .022, 'gas_black')], 16, Matrix.Translation((x, -.20, .042)) @ Matrix.Rotation(math.pi / 2, 4, 'X')); g.box('label_w', x - .002, -.2225, .042, x + .002, -.2215, .058)
o.data = g.mesh(o.name)
def handcart():
    g = G(); r = .34; ax = .36
    for k in range(6): y = -.40 + k * .134; g.box('Wood_Teak', -.68, y, .70, .56, y + .126, .725)
    for x in (-.62, -.06, .48): g.box('Wood_Teak', x, -.40, .65, x + .06, .40, .70)
    for y in (-.36, .30): g.box('Wood_Teak', -.66, y, .59, .84, y + .06, .65)
    g.box('Wood_Teak', .80, -.36, .60, .85, .36, .64)
    for y in (-.30, .27): g.box('Wood_Teak', -.60, y, 0, -.55, y + .05, .60)
    for sy in (-1, 1):
        y = sy * .455
        n = 28
        for a, b, m, w in ((r, r - .03, 'rubber', .045), (r - .03, r - .055, 'steel_dark', .035)):
            i = len(g.v)
            for k in range(n):
                t = 2 * math.pi * k / n
                for rr, dy in ((a, -w / 2), (a, w / 2), (b, w / 2), (b, -w / 2)): g.v.append((-.06 + rr * math.cos(t), y + dy, r + rr * math.sin(t)))
            for k in range(n):
                p, q = i + 4 * k, i + 4 * ((k + 1) % n)
                for e in range(4): g.face([p + e, p + (e + 1) % 4, q + (e + 1) % 4, q + e], m, e % 2 == 0)
        for k in range(10):
            t = 2 * math.pi * k / 10; g.tube('steel', [(-.06, y, r), (-.06 + (r - .05) * math.cos(t), y, r + (r - .05) * math.sin(t))], .006, 5)
        g.tube('steel_dark', [(-.06, y - .04, r), (-.06, y + .04, r)], .035, 12)
    g.tube('steel_dark', [(-.06, -.46, r), (-.06, .46, r)], .016, 8)
    for y in (-.33, .33): g.box('steel_dark', -.09, y - .015, r, -.03, y + .015, .60)
    return g.mesh('ST_handcart_02')
hm = handcart(); bm = bmesh.new(); bm.from_mesh(hm); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(hm); bm.free(); s.objects['ST_handcart_02'].data = hm
o = s.objects['SF_bookshelf_open_06']; mats = ORIG[o.name][0]; me = own(o); rows = collections.defaultdict(list)
for p, k in zip(me.polygons, mats):
    if 'spines' in k: rows[k] += [me.vertices[i].co.copy() for i in p.vertices]
gone = [p.index for p, k in zip(me.polygons, mats) if 'spines' in k or 'LIB_fabric' in k]
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context='FACES'); bm.to_mesh(me); bm.free()
g = G(); BK = [k for k in SW if k.startswith('bk_')]
for pts in rows.values():
    lo = [min(p[i] for p in pts) for i in range(3)]; hi = [max(p[i] for p in pts) for i in range(3)]; x = lo[0]
    while x < hi[0] - .015:
        w = rng.uniform(.018, .042); ht = (hi[2] - lo[2]) * rng.uniform(.78, 1.0); dp = rng.uniform(0, .02); c = rng.choice(BK)
        g.box(c, x, lo[1] + dp, lo[2], min(x + w - .0015, hi[0]), hi[1], lo[2] + ht)
        g.box('paper', x + .003, lo[1] + dp + .006, lo[2] + ht, min(x + w - .0045, hi[0]), hi[1] - .003, lo[2] + ht + .001)
        if rng.random() < .6: g.box('brass' if rng.random() < .5 else 'label_w', x + .002, lo[1] + dp - .0006, lo[2] + ht * .68, min(x + w - .0035, hi[0]), lo[1] + dp + .001, lo[2] + ht * .76)
        x += w
add('SF_shelf_books_06', g.mesh('SF_shelf_books_06'), o.matrix_world.copy(), o.users_collection[0], None, {'level': 'sf'})
n = 0
for nme in ('GF_store_rack_steel_08', 'GF_store_rack_steel_09', 'SF_store_rack_steel_12'):
    o = s.objects[nme]; zs = sorted({round(max(o.data.vertices[i].co.z for i in p.vertices), 3) for p in o.data.polygons if p.normal.z > .9 and p.area > .08 and .5 < o.data.vertices[p.vertices[0]].co.z < 1.9})
    log('rack shelves', nme, zs)
    for k, z in enumerate(zs):
        x = -.44
        for c in range(3):
            w, d, ht = rng.uniform(.22, .28), rng.uniform(.24, .30), rng.uniform(.18, .27)
            if rng.random() < .15: x += .3; continue
            g = G(); g.box('carton', -w / 2, -d / 2, -ht / 2, w / 2, d / 2, ht / 2); g.box('tape', -.025, -d / 2 - .0012, -ht / 2, .025, d / 2 + .0012, ht / 2 + .0012)
            g.box('label_w', -w / 2 + .02, -d / 2 - .0014, -ht * .3, -.035, -d / 2 + .001, ht * .05)
            add(f'Loose_carton_S{k}_{n:03}', g.mesh(f'Carton_{n}'), o.matrix_world @ Matrix.Translation((x + w / 2, 0, z + ht / 2 + .002)), o.users_collection[0], None, {'level': o.get('level', 'gf')}); n += 1; x += .30
log('cartons', n)

# ------------------------------------------------------------------ 9b. the self-checkout till on the east wall (the approved kirana's place and size)
kw = Matrix.Translation((.54, 4.35, .45)) @ Matrix.Rotation(math.radians(-90), 4, 'Z'); kc = s.objects['GF_shop_counter_a_11'].users_collection[0]
g = G(); g.box('steel_dark', -.17, -.26, 0, .17, 0, .05); g.box('steel', -.12, -.2, .05, .12, -.02, .92); g.box('steel_dark', -.26, -.3, .92, .26, -.02, .98)
g.box('steel_dark', -.24, -.12, 1.0, .24, -.02, 1.42); g.box('steel', -.05, -.09, .98, .05, -.03, 1.0); g.box('yellow', -.1, -.125, 1.38, .1, -.12, 1.40)
g.box('black', .12, -.25, .98, .21, -.15, 1.005); g.box('teal', .13, -.24, 1.005, .20, -.19, 1.007)
add('KIOSK_body', g.mesh('KIOSK_body'), kw, kc, None, {'level': 'gf'})
g = G(); g.box('black', -.21, -.128, 1.04, .21, -.121, 1.36); add('KIOSK_screen', g.mesh('KIOSK_screen'), kw, kc, None, {'level': 'gf'})

# ------------------------------------------------------------------ 9c. outside surfaces (his play-test, 2026-12-16): no leaks, no stretched pictures,
#                                                                    Codex's terracotta on the roofs, red oxide on the floor bands and balcony undersides
def pixels(path, n=1024):
    im = bpy.data.images.load(str(path)); im = im.copy() if im.size[0] == n == im.size[1] else im
    if tuple(im.size) != (n, n): im.scale(n, n)
    a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(n, n, 4)
def keep(name, a):
    a[..., 3] = 1; o = bpy.data.images.new(name, a.shape[1], a.shape[0]); o.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    o.filepath_raw = str(TEX / (name + '.png')); o.file_format = 'PNG'; o.save(); bpy.data.images.remove(o); return TEX / (name + '.png')
SP = ROOT / 'SurfacePack_01/Textures'; nr = np.random.default_rng(11)
def soft(cells, n=1024, tall=1.0):
    """Even, seamless cloudy noise, 0-1."""
    f = np.fft.fft2(nr.standard_normal((n, n))); kx, ky = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n); k = np.hypot(kx, ky * tall)
    g = np.real(np.fft.ifft2(f * np.exp(-(k / cells) ** 2))); g = (g - g.mean()) / g.std(); return np.clip(.5 + g * .22, 0, 1)[..., None]
def stamp(a, deck, x, y, size, strength=1.0):
    """Lays one of Codex's cut-outs on a seamless picture; whatever crosses an edge comes back on the other side."""
    d = pixels(SP / (deck + '.png'), 1024); st = 1024 // size if size < 1024 else 1; d = d[::st, ::st]; h, w = d.shape[:2]; n = a.shape[0]
    yy = (np.arange(h) + y) % n; xx = (np.arange(w) + x) % n; al = d[..., 3:] * strength
    q = a[np.ix_(yy, xx)]; q[..., :3] = q[..., :3] * (1 - al) + d[..., :3] * al; a[np.ix_(yy, xx)] = q
lime = pixels(I / 'Lime.png'); lg = lime[..., :3].mean(-1, keepdims=True); lg = lg / lg.mean()
terra = pixels(SP / '07_Roof_Terracotta.png'); keep('Roof_Terracotta', terra.copy())
def plain(rgb, relief=1.0, cloud=.0, cells=5):
    a = np.ones((1024, 1024, 4), np.float32); a[..., :3] = np.array(rgb) * (1 + (lg - 1) * relief) * (1 + (soft(cells) - .5) * cloud); return a
red = terra.copy(); g = red[..., :3].mean(-1, keepdims=True); red[..., :3] = np.array((.60, .155, .115)) * (g / g.mean()) ** 1.3 * (1 + (soft(6) - .5) * .35)
for deck, x, y, size, k in (('06_Crack_Crazing', 0, 520, 512, 1), ('04_Crack_Hairline', 480, 40, 512, 1), ('05_Crack_Stepped', 560, 540, 512, .8), ('04_Crack_Hairline', 60, 0, 512, 1),
        ('03_Rust_Freckles', 0, 0, 512, 1), ('03_Rust_Freckles', 512, 512, 512, 1), ('02_Rust_Flaking', 380, 700, 256, .9), ('02_Rust_Flaking', 840, 250, 256, .9), ('02_Rust_Flaking', 130, 330, 128, .9)): stamp(red, deck, x, y, size, k)
keep('Band_Red', red)
rose = plain((.80, .475, .455), 1.5, .12); streak = np.clip(soft(34, tall=9) * 1.5 - .55, 0, 1) * np.clip(soft(4) * 1.5 - .2, 0, 1)          # rain streaks like the house walls
rose[..., :3] *= 1 - .24 * streak; rose[..., :3] *= 1 + (nr.random((1024, 1024, 1)) - .5) * .05; keep('Paint_Rose', rose)
blk = plain((.135, .135, .14), 2.2, .5, 24); yy, xx = np.mgrid[0:1024, 0:1024]; blk[..., :3] += (nr.random((1024, 1024, 1)) > .992) * .16        # split-face stone, 0.15 m courses, 0.45 m blocks on a 0.9 m tile
row = yy * 6 // 1024; py = (yy * 6 / 1024) % 1; px = (xx * 2 / 1024 + (row % 2) * .5) % 1; block = row * 2 + ((xx * 2 / 1024 + (row % 2) * .5) % 2).astype(int)
blk[..., :3] *= (.8 + .4 * nr.random(12)[block])[..., None]; joint = (py < .035) | (px < .012); blk[joint, :3] = (.27, .265, .25); keep('Stone_Black', blk)
keep('Yard_Concrete', plain((.64, .59, .49), 1.8, .16)); road = plain((.31, .305, .30), 1.6, .2); road[..., :3] += (nr.random((1024, 1024, 1)) - .5) * .09; keep('Road_Asphalt', road)
PITCH = {'Roof_Terracotta': 2.4, 'Band_Red': 2.0, 'Paint_Rose': 1.6, 'Stone_Black': .9, 'Yard_Concrete': 2.2, 'Road_Asphalt': 2.0, 'Paint_Cream': 1.6}
for k in PITCH:
    if k not in M: M[k] = material(k, TEX / (k + '.png'), rough=.85)
def paint(o, p, mat, off=0.0): put(o.data, p, mat); metre_uv(o.data, p, o.matrix_world, PITCH[mat], off, off * 1.7, 0)
def span(o, p):
    q = [o.matrix_world @ o.data.vertices[i].co for i in p.vertices]; return [min(v[i] for v in q) for i in range(3)], [max(v[i] for v in q) for i in range(3)]
# the rear wall ended on the very plane of the gate pillar's face, so the pink flickered through: end it inside the pillar
w = s.objects['ST_Compound_Wall_and_Fence_Base']
move_verts(w, lambda q: near(q.x, .94) and 15.86 < q.y < 16.14, (-.15, 0, 0)); move_verts(w, lambda q: near(q.x, 2.26) and 15.86 < q.y < 16.14, (.15, 0, 0))
for p in w.data.polygons:
    lo, hi = span(w, p); pier = lo[1] < 15.86 and hi[1] > 15.82 and lo[0] > .6 and hi[0] < 2.6 and (hi[2] > 1.85) ; paint(w, p, 'Stone_Black' if pier else 'Paint_Rose')
o = s.objects['ST_Ground_Surfaces']; own(o)
for p in o.data.polygons: paint(o, p, 'Road_Asphalt' if (o.matrix_world @ p.center).z < -.01 else 'Yard_Concrete')
for nm in ('GF_Plinth_and_Floor', 'ST_Entrance_and_Back_Steps'):
    o = s.objects[nm]; me = own(o)
    for p in me.polygons:
        if abs(p.normal.z) < .5 and me.materials[p.material_index].name == 'Patel_Objects': paint(o, p, 'Stone_Black')
o = s.objects['FF_Finish_kitchen']; me = own(o)                                # two halves of one wall were two shades
for p in me.polygons:
    if me.materials[p.material_index].name == 'Patel_Structure': paint(o, p, 'Paint_Cream')
X0, X1, Y0_, Y1_ = -3.12, 3.12, 1.68, 11.11                                    # the outer wall planes
n_red = n_roof = 0
for k, nm in enumerate(('FF_Slab', 'SF_Slab', 'RF_Slab', 'RF_Mumty_Roof')):
    o = s.objects[nm]; me = own(o); mw = o.matrix_world; inv = mw.inverted(); bm = bmesh.new(); bm.from_mesh(me)
    if 'Slab' in nm:
        for y in (Y0_, Y1_):                                                    # only the part of the ceiling that hangs outside is painted
            fs = [f for f in bm.faces if f.normal.z < -.5]
            bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), plane_co=inv @ Vector((0, y, 0)), plane_no=(0, 1, 0), dist=1e-5)
    bm.to_mesh(me); bm.free()
    for p in me.polygons:
        c = mw @ p.center; n = p.normal; lo, hi = span(o, p); mat = me.materials[p.material_index].name
        if mat == 'Stone_Clay': paint(o, p, 'Roof_Terracotta'); n_roof += 1
        elif mat != 'Patel_Objects': continue
        elif nm == 'RF_Mumty_Roof' or (n.z < -.5 and (hi[1] < Y0_ + .01 or lo[1] > Y1_ - .01)) or (abs(n.x) > .5 and abs(c.x) > 3.1) or (n.y < -.5 and c.y < .75) or (n.y > .5 and c.y > 11.0):
            paint(o, p, 'Band_Red', .63 * k); n_red += 1
log('red faces', n_red, 'roof faces', n_roof)
# conduits that ended in the air: the yard meter is fed from the ground, the hall meter from the ceiling
for nm, f in (('ST_meter_board_03', lambda q, top: 1.0 if top else 0.0), ('GF_meter_board_03', lambda q, top: 3.6 if top else None)):
    o = s.objects[nm]; me = own(o); zs = max((o.matrix_world @ v.co).z for v in me.vertices); top = {v.index for v in me.vertices if (o.matrix_world @ v.co).z > zs - .01}
    foot = {i for p in me.polygons if set(p.vertices) & top for i in p.vertices} - top
    for i in top | foot:
        q = o.matrix_world @ me.vertices[i].co; z = f(q, i in top)
        if z is not None: me.vertices[i].co = o.matrix_world.inverted() @ Vector((q.x, q.y, z))
    log('conduit', nm, len(top), len(foot))
for o in live(): drop_unused(o.data)

# ------------------------------------------------------------------ 10. SurfacePack_01: rust, cracks and damp where they would really form
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
vis = set(o.name for o in live())
for o in s.objects:
    if o.type == 'MESH' and o.name not in vis: o.hide_viewport = True
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
DEC = {'RustRunoff': '01_Rust_Runoff', 'RustFlaking': '02_Rust_Flaking', 'RustFreckles': '03_Rust_Freckles', 'CrackHairline': '04_Crack_Hairline', 'CrackStepped': '05_Crack_Stepped',
       'CrackCrazing': '06_Crack_Crazing', 'DampLeak': '09_Moisture_Leak', 'DampRising': '10_Moisture_RisingDamp'}
Z = lambda x, y, z: Vector((x, y, z)); E_, W_, N_, S_ = Z(1, 0, 0), Z(-1, 0, 0), Z(0, 1, 0), Z(0, -1, 0); UP_, DN_ = Z(0, 0, 1), Z(0, 0, -1)
SPOT = [  # kind, ray start, ray direction, width, height
 ('RustRunoff', Z(-1.9, -1, 4.35), N_, .8, .8), ('RustRunoff', Z(1.6, -1, 10.35), N_, .9, .9), ('RustRunoff', Z(-.4, 13, 5.5), S_, .7, .7), ('RustRunoff', Z(-1.5, 4.8, 11.5), E_, 1.0, 1.0),
 ('RustRunoff', Z(-2.0, -1, 7.3), N_, .7, .7),
 ('RustFlaking', Z(1.5, 12.40, 1.06), E_, .15, .10), ('RustFlaking', Z(1.8, 6.0, 10.4), N_, .5, .33), ('RustFlaking', Z(2.1, -1, 10.1), N_, .4, .27),
 ('RustFreckles', Z(-5, 14.5, 1.0), E_, .9, .9), ('RustFreckles', Z(2.45, 10.2, 4.5), S_, .5, .5), ('RustFreckles', Z(0.2, 7.4, 10.5), E_, .7, .7), ('RustFreckles', Z(1.5, 12.78, 1.71), E_, .16, .16), ('RustRunoff', Z(1.5, 12.68, .78), E_, .42, .42),
 ('CrackHairline', Z(2.4, 4.5, 3.95), E_, .8, .8), ('CrackHairline', Z(1.2, 4.2, 6.1), W_, .8, .8), ('CrackHairline', Z(-1.0, 4.5, 5.9), W_, .8, .8),
 ('CrackStepped', Z(-.4, 13, 3.1), S_, .85, .85), ('CrackStepped', Z(-5, 6.2, 2.4), E_, 1.3, 1.3), ('CrackCrazing', Z(2.2, 2.45, 2.6), E_, .7, .7), ('CrackCrazing', Z(0, 4.2, 8.7), E_, .7, .7),
 ('DampLeak', Z(1.2, 5.8, 11.55), N_, 1.0, 1.0), ('DampLeak', Z(-1.8, 8.0, 9.05), W_, .9, .9), ('DampRising', Z(-2.3, 12.4, .72), S_, .9, .45), ('DampRising', Z(-5, 4.0, .76), E_, 1.5, .75), ('DampRising', Z(1.6, 9.5, .72), E_, 1.0, .5),
 # the red floor bands: rust running down from them, cracks across them, and the balcony undersides
 *[('RustRunoff', Z(5 * sx, y, zb - .24), Z(-sx, 0, 0), .62, .62) for sx, y, zb in ((-1, 2.9, 3.66), (-1, 8.1, 3.66), (-1, 4.7, 6.66), (-1, 9.8, 6.66), (-1, 3.4, 9.66), (1, 2.5, 3.66), (1, 7.0, 3.66), (1, 5.2, 6.66), (1, 8.8, 9.66))],
 *[('CrackHairline', Z(5 * sx, y, zb), Z(-sx, 0, 0), .75, .75) for sx, y, zb in ((-1, 5.5, 3.66), (-1, 7.4, 6.66), (1, 4.4, 3.66), (1, 7.5, 6.66))],
 *[('RustFlaking', Z(x, -1, zb), N_, .21, .13) for x, zb in ((-2.6, 3.665), (-.9, 3.67), (1.9, 3.665), (-1.7, 6.67), (2.4, 6.665), (.4, 9.67))],
 ('CrackStepped', Z(-.2, -1, 4.05), N_, .9, .9), ('CrackHairline', Z(1.1, -1, 7.0), N_, .8, .8), ('CrackStepped', Z(-.6, 14, 4.0), S_, .8, .8), ('RustFlaking', Z(1.2, 14, 3.67), S_, .21, .13), ('RustFlaking', Z(-2.1, 14, 3.665), S_, .21, .13),
 ('CrackStepped', Z(-.7, 1.2, 3.0), UP_, .8, .8), ('DampLeak', Z(2.2, 1.2, 3.0), UP_, .85, .85), ('RustFreckles', Z(.7, 1.2, 3.0), UP_, .9, .9), ('CrackCrazing', Z(-1.4, 1.2, 6.2), UP_, .9, .9), ('RustFreckles', Z(1.6, 1.2, 6.2), UP_, .9, .9),
 ('CrackHairline', Z(.6, 1.2, 9.2), UP_, .9, .9), ('CrackStepped', Z(1.6, 12.0, 3.0), UP_, 1.2, 1.2), ('DampLeak', Z(-1.6, 12.0, 3.0), UP_, 1.1, 1.1), ('RustFreckles', Z(.1, 12.0, 3.0), UP_, 1.2, 1.2),
 ('CrackHairline', Z(-1.6, 7.6, 11), DN_, 1.4, 1.4), ('CrackCrazing', Z(-.9, 2.6, 11), DN_, 1.3, 1.3), ('CrackStepped', Z(-1.3, 10.3, 10.5), DN_, .9, .9)]
sets = collections.defaultdict(list)
for kind, p, d, w, ht in SPOT:
    ok, loc, nrm, _, hit, _ = s.ray_cast(dg, p, d)
    if not ok: log('DECAL MISS', kind, tuple(p)); continue
    flat = abs(nrm.z) > .9; side = Vector((1, 0, 0)) if flat else Vector((0, 0, 1)).cross(nrm).normalized(); up = nrm.cross(side).normalized(); pl = loc.dot(nrm); off = []
    for a in (-.45, -.2, 0, .2, .45):                                       # 5 x 5 feelers: a decal may not lie across a part that stands proud, or hang over an edge
        for b in (-.45, -.2, 0, .2, .45):
            k, l2, *_ = s.ray_cast(dg, p + side * a * w + up * b * ht, d); off.append(not k or abs(l2.dot(nrm) - pl) > .012 or (l2.dot(nrm) - pl) > .0035 and w < .4)
    bad = sum(off); log('DECAL', kind, hit.name, [round(x, 2) for x in loc], 'off', bad)
    if (abs(nrm.z) > .3 and not flat) or bad > 3: log('DECAL SKIPPED', kind, tuple(p)); continue
    c = loc + nrm * .004
    sets[kind].append([c - side * w / 2 - up * ht / 2, c + side * w / 2 - up * ht / 2, c + side * w / 2 + up * ht / 2, c - side * w / 2 + up * ht / 2])
base = s.objects['GF_Interior_Walls'].users_collection[0]
for kind, qs in sets.items():
    M['Decal_' + kind] = material('Decal_' + kind, P / (DEC[kind] + '.png'), rough=.9, cut=True)
    me = bpy.data.meshes.new('Decal_' + kind); me.from_pydata([v for q in qs for v in q], [], [[4 * i + k for k in range(4)] for i in range(len(qs))]); me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        put(me, p, 'Decal_' + kind)
        for i, uv in zip(p.loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))): me.uv_layers.active.data[i].uv = uv
    add('Decal_' + kind, me, Matrix(), base)
for o in s.objects:
    if o.type == 'MESH' and o.name not in vis and not o.name.startswith('Decal_'): o.hide_viewport = False
for _, o in ORIG.values():
    if o.name in bpy.data.objects and o.users == 0 or not o.users_collection: bpy.data.objects.remove(o, do_unlink=True)
for o in live(): drop_unused(o.data)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'Patel_Refined.blend'), compress=True, relative_remap=True)
log('DONE', len(live()), 'meshes', sum(len(p.vertices) - 2 for o in live() for p in o.data.polygons), 'triangles')
