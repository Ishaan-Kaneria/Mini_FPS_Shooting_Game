"""Shop material and draw-call optimisation, with distance versions (Blender, after building_model.py --interior-lib).

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/shop_optimise.py -- <fit-out folder> [--no-render]

Opens MODEL/<name>.blend and works on the shop zone (the shop room and the otla in front of it, its level). Writes
MODEL/<name>_optimised.blend, REPORTS/optimisation.json and RENDERS/OPT_*.jpg. The source .blend is not changed.

What it does, following the bungalow v7 conventions (IL.MERGE):
1. **Materials.** Every flat and near-flat colour (the bungalow's FLAT and PAINTS, and the set's tints that are
   92 % or more flat) folds into the shared palette material (IL.palette_material, one 512 atlas of swatches). Printed
   surfaces are already on the shop atlas (ShopAtlas_v1). Wood, fabric, grain and the remaining patterned tints go into
   one 1024 **set atlas** of 128 px tiles, each tile a downscaled copy of that material's tinted master; face UVs are
   remapped into the tile. A tile cannot repeat, so a face's UVs are compressed into it: grain on a long board stretches.
   The kota floor keeps its own tiling material, as the bungalow's terrazzo does.
   Target: at most 4 materials per shop: palette, shop atlas, set atlas, floor.
2. **Merging.** The static fixtures (PHYS cls 'static': racks, counters, the prep counter, the matka stand, grouped
   stock, the finish lining) are joined into one object. Every movable, heavy, mounted and flexible item stays its own
   object with its own pivot (physics: separable, stable ids in the object's lib_item).
3. **LOD1, mid distance** (about 8 to 25 m, beyond the 12 m physics radius): every item rebuilt at lod1, remapped,
   and joined with the lining into ONE object.
4. **LOD2, far / street card** (beyond about 25 m): the interior is hidden. A quad in the shutter opening shows a
   512 px render of the interior, taken from 6 m out on the opening's axis: 2 triangles, 1 material. All of a street's
   cards can later share one atlas.
Numbers are Blender estimates (objects x material slots = submissions before batching). They are not Unity
measurements: SRP batching, instancing, culling and the real shaders decide the measured cost.
"""
import ast, json, math, sys
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library as IL
import interior_library_set as SET
import interior_library_shop as P

argv = sys.argv[sys.argv.index('--') + 1:]
ROOT = Path(argv[0]).resolve()
RENDER = '--no-render' not in argv
L = json.loads((ROOT / 'PLANS' / 'layout.json').read_text())
FO = L['fitout']
LID = FO['finish']['level']
lvd = next(l for l in L['levels'] if l['id'] == LID)
RX0, RY0, RX1, RY1 = next(r for r in lvd['rooms'] if r['id'] == FO['finish']['room'])['rect']
SRC = next(p for p in (ROOT / 'MODEL').glob('*.blend') if not p.stem.endswith('_optimised'))
bpy.ops.wm.open_mainfile(filepath=str(SRC))
S = bpy.context.scene
ZF = L['level_z'][LID]
REN = ROOT / 'RENDERS'


def in_zone(o):
    if o.type != 'MESH' or o.get('level') != LID:
        return False
    if not (o.get('finish') or o.users_collection[0].name in ('10_Furniture',)):
        return False
    x, y = o.matrix_world.translation.x, o.matrix_world.translation.y
    return o.get('finish') or (RX0 - 0.3 <= x <= RX1 + 0.3 and RY0 - 1.0 <= y <= RY1 + 0.1)


def tri(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def stats(objs, label):
    slots = sum(max(1, len([m for m in o.data.materials if m])) for o in objs)
    mats = {m.name for o in objs for m in o.data.materials if m}
    return dict(stage=label, objects=len(objs), triangles=sum(tri(o.data) for o in objs), material_slots=slots,
                unique_materials=len(mats), est_draw_calls=slots)


ZONE = [o for o in bpy.data.objects if in_zone(o)]
BEFORE = stats(ZONE, 'as built (LOD0)')
print('BEFORE', json.dumps(BEFORE), flush=True)

# ---------------------------------------------------------------------- 1. materials: palette, shop atlas, set atlas, floor
PAL = IL.palette_material()
SHOP = P.atlas_mat()
KEEP = {'kota_floor'}                                    # tiling floor stays its own material


def tint_key(m):
    n = m.name
    return n[8:].rsplit('_w', 1)[0] if n.startswith('LIB_set_') else None


def classify(m):
    """-> ('pal', uv) | ('shop', None) | ('keep', None) | ('atlas', image)"""
    if m is None:
        return ('pal', IL.palette_colour_uv((0.8, 0.8, 0.8)))
    if m.get('lib_master') == 'shop_atlas':
        return ('shop', None)
    if m.get('lib_master') == 'palette':
        return ('palette_already', None)
    if m.get('lib_master') == 'set_atlas':
        return ('set_already', None)
    if m.get('lib_flat_key'):
        return ('pal', IL.palette_uv(m['lib_flat_key']))
    k = tint_key(m)
    if k in KEEP:
        return ('keep', None)
    if k and k in SET.TINTS and SET.TINTS[k][2] <= 0.12:
        return ('pal', IL.palette_colour_uv(list(m['lib_tint'])))
    img = None
    if m.use_nodes and m.node_tree.nodes.active and m.node_tree.nodes.active.type == 'TEX_IMAGE':
        img = m.node_tree.nodes.active.image
    if img is None:
        return ('pal', IL.palette_colour_uv(list(m.diffuse_color[:3])))
    return ('atlas', img)


ATN, ATC = 1024, 128
AT_PX = np.ones((ATN, ATN, 4), np.float32)
AT_CELLS = {}
INSET = 4 / ATC


def atlas_cell(img):
    if img.name in AT_CELLS:
        return AT_CELLS[img.name]
    i = len(AT_CELLS)
    if i >= (ATN // ATC) ** 2:
        raise SystemExit('set atlas full')
    cx, cy = (i % (ATN // ATC)) * ATC, (i // (ATN // ATC)) * ATC
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    step = max(1, w // ATC)
    t = px[::step, ::step][:ATC, :ATC]
    AT_PX[cy:cy + t.shape[0], cx:cx + t.shape[1]] = t
    AT_CELLS[img.name] = (cx / ATN, cy / ATN, ATC / ATN)
    return AT_CELLS[img.name]


REMAPPED = set()


def remap(me, setmat_holder):
    if me.name in REMAPPED:
        return
    REMAPPED.add(me.name)
    if not me.uv_layers:
        me.uv_layers.new()
    uvl = me.uv_layers.active.data
    old = list(me.materials)
    cls = [classify(m) for m in old] or [classify(None)]
    targets, new_index = [], []
    for (kind, arg), m in zip(cls, old or [None]):
        t = {'pal': PAL, 'palette_already': PAL, 'shop': SHOP, 'keep': m, 'atlas': setmat_holder, 'set_already': setmat_holder}[kind]
        if t not in targets:
            targets.append(t)
        new_index.append(targets.index(t))
    for p in me.polygons:
        si = p.material_index if p.material_index < len(cls) else 0
        kind, arg = cls[si]
        loops = list(p.loop_indices)
        if kind == 'pal':
            for li in loops:
                uvl[li].uv = arg
        elif kind == 'atlas':
            u0, v0, sz = atlas_cell(arg)
            us = [uvl[li].uv[0] for li in loops]; vs = [uvl[li].uv[1] for li in loops]
            fu, fv = math.floor(min(us)), math.floor(min(vs))
            su, sv = max(1.0, math.ceil(max(us) - fu)), max(1.0, math.ceil(max(vs) - fv))
            for li in loops:
                a = (uvl[li].uv[0] - fu) / su; b = (uvl[li].uv[1] - fv) / sv
                uvl[li].uv = (u0 + sz * (INSET + a * (1 - 2 * INSET)), v0 + sz * (INSET + b * (1 - 2 * INSET)))
    idx = [new_index[p.material_index if p.material_index < len(new_index) else 0] for p in me.polygons]
    me.materials.clear()
    for t in targets:
        me.materials.append(t)
    for p, k in zip(me.polygons, idx):
        p.material_index = k


SETMAT = bpy.data.materials.new('LIB_set_atlas'); SETMAT.use_nodes = True
SETMAT['lib_master'] = 'set_atlas'
for o in ZONE:
    remap(o.data, SETMAT)
tmp = bpy.data.images.new('T_LIB_set_atlas_build', ATN, ATN, alpha=False); tmp.pixels.foreach_set(AT_PX.ravel()); tmp.update()
tmp.filepath_raw = str(ROOT / 'MODEL' / 'SetAtlas.png'); tmp.file_format = 'PNG'; tmp.save()
bpy.data.images.remove(tmp)
im = bpy.data.images.load(str(ROOT / 'MODEL' / 'SetAtlas.png')); im.name = 'T_LIB_set_atlas'; im.pack()   # from file: the renderer sees it
nt = SETMAT.node_tree; bsdf = nt.nodes['Principled BSDF']
tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im; nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.75; nt.nodes.active = tx

AFTER_MAT = stats(ZONE, 'materials folded (LOD0, unmerged)')
print('AFTER_MAT', json.dumps(AFTER_MAT), flush=True)

# ---------------------------------------------------------------------- 2. merge the static fixtures
SEPARATE_SHARED = {'ceiling_fan', 'switch_board', 'wall_clock', 'photo_frame'}       # bungalow items: mounted


def is_static(o):
    if o.get('finish'):
        return True
    item = o.data.get('lib_item')
    if not item:
        return True                                              # blockout boxes without a library mesh
    if item in SEPARATE_SHARED:
        return False
    ph = P.PHYS.get(item)
    if ph is None:
        return item.startswith('stock_block') or item in ('shop_shelf_bay',)
    return ph['cls'] == 'static'


static = [o for o in ZONE if is_static(o)]
movers = [o for o in ZONE if not is_static(o)]
LOD0_RECORD = [(o.data.get('lib_item'), o.data.get('lib_params', '{}'), o.matrix_world.copy(), bool(o.get('finish')), o.data) for o in ZONE]
for o in static:
    o.data = o.data.copy()
with bpy.context.temp_override(active_object=static[0], selected_editable_objects=static, selected_objects=static):
    bpy.ops.object.join()
MERGED = static[0]
MERGED.name = f'{LID.upper()}_Shop_Static_Merged'; MERGED['shop_lod'] = 0; MERGED['static_merged'] = 1
for o in movers:
    o['shop_lod'] = 0; o['interactive'] = 1
LOD0 = [MERGED] + movers
AFTER = stats(LOD0, 'optimised LOD0 (palette + atlases, static merged)')
AFTER['interactive_objects'] = len(movers)
print('AFTER', json.dumps(AFTER), flush=True)

# ---------------------------------------------------------------------- 3. LOD1: one object
c1 = bpy.data.collections.new('10b_Shop_LOD1'); S.collection.children.link(c1)
parts = []
for item, prm, mw, fin, data in LOD0_RECORD:
    if fin:
        me = data.copy()
    elif item:
        p = ast.literal_eval(prm); p['lod'] = 'lod1'
        mk = SET.make if item in SET.ITEMS else IL.make
        me = mk(item, None, **p)[0]
    else:
        me = data.copy()
    o = bpy.data.objects.new(f'L1_{item or "fixture"}', me); c1.objects.link(o); o.matrix_world = mw
    remap(me, SETMAT)
    parts.append(o)
with bpy.context.temp_override(active_object=parts[0], selected_editable_objects=parts, selected_objects=parts):
    bpy.ops.object.join()
LOD1 = parts[0]; LOD1.name = f'{LID.upper()}_Shop_LOD1'; LOD1['level'] = LID; LOD1['shop_lod'] = 1
S1 = stats([LOD1], 'LOD1 (mid, one object)')
print('LOD1', json.dumps(S1), flush=True)

# ---------------------------------------------------------------------- 4. LOD2: the street card
sh = next(o for o in lvd['openings'] if o.get('kind') == 'shutter')
SX, SY, SW, SHD = sh['at'][0], sh['at'][1], sh['w'], sh.get('head', 2.7)
c2 = bpy.data.collections.new('10c_Shop_FarCard'); S.collection.children.link(c2)
cam_d = bpy.data.cameras.new('CardCam'); cam_d.sensor_fit = 'HORIZONTAL'; cam_d.angle = 2 * math.atan(SW / 2 / 6.0)
cam = bpy.data.objects.new('CardCam', cam_d); S.collection.objects.link(cam)
cam.location = (SX, SY - 6.0, ZF + SHD / 2); cam.rotation_euler = (math.radians(90), 0, 0)
card_png = ROOT / 'MODEL' / 'ShopFrontCard.png'
if RENDER:
    hidden = []
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.hide_render:
            y = o.matrix_world.translation.y
            if o.users_collection[0].name in ('16_Context', '10b_Shop_LOD1') or (o.get('level') in ('site', LID) and y < SY - 0.05 and o.users_collection[0].name != '03_Exterior_Walls'):
                o.hide_render = True; hidden.append(o)
    S.camera = cam; S.render.resolution_x = 512; S.render.resolution_y = int(round(512 * SHD / SW))
    S.render.image_settings.file_format = 'PNG'; S.render.filepath = str(card_png)
    bpy.ops.render.render(write_still=True)
    for o in hidden:
        o.hide_render = False
    S.render.image_settings.file_format = 'JPEG'
cimg = bpy.data.images.load(str(card_png)) if card_png.exists() else bpy.data.images.new('card', 8, 8)
cimg.pack()
cm = bpy.data.materials.new('LIB_shopfront_card'); cm.use_nodes = True
tx = cm.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = cimg
cm.node_tree.links.new(tx.outputs['Color'], cm.node_tree.nodes['Principled BSDF'].inputs['Base Color']); cm.node_tree.nodes.active = tx
me = bpy.data.meshes.new('ShopFrontCard')
y = SY + 0.06
me.from_pydata([(SX - SW / 2, y, ZF), (SX + SW / 2, y, ZF), (SX + SW / 2, y, ZF + SHD), (SX - SW / 2, y, ZF + SHD)], [], [(0, 1, 2, 3)])
me.uv_layers.new(); uv = me.uv_layers.active.data
for li, t in zip(range(4), [(0, 0), (1, 0), (1, 1), (0, 1)]):
    uv[li].uv = t
me.materials.append(cm)
CARD = bpy.data.objects.new(f'{LID.upper()}_Shop_FarCard', me); c2.objects.link(CARD); CARD['level'] = LID; CARD['shop_lod'] = 2
S2 = stats([CARD], 'LOD2 (far, street card)')

out = dict(shop=ROOT.name, owner=FO.get('owner'), note='Blender estimates: objects x material slots; not Unity measurements',
           before=BEFORE, materials_folded=AFTER_MAT, after=AFTER, lod1=S1, lod2=S2,
           set_atlas_tiles=len(AT_CELLS), set_atlas_sources=sorted(AT_CELLS),
           textures=dict(palette='512 (shared with the bungalow)', shop_atlas='1024 ShopAtlas_v1', set_atlas='1024 (per build; one shared atlas later)',
                         floor='kota grain master', card='512 x %d' % int(round(512 * SHD / SW))))
(ROOT / 'REPORTS').mkdir(exist_ok=True)
(ROOT / 'REPORTS' / 'optimisation.json').write_text(json.dumps(out, indent=1))

# ---------------------------------------------------------------------- 5. renders: optimised LOD0 views, and the three distances from the street
def show(lod):
    for o in bpy.data.objects:
        l = o.get('shop_lod')
        if l is not None:
            o.hide_render = (l != lod)


if RENDER:
    from mathutils import Vector

    def look(name, loc, aim, lens):
        cd = bpy.data.cameras.new(name); cd.lens = lens
        c = bpy.data.objects.new(name, cd); S.collection.objects.link(c); c.location = loc
        c.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        return c
    views = []
    for n in ('Shop_Customer_at_the_Shutter', 'Shop_Counter_Close', 'Shop_Keeper_to_the_Street', 'Shop_Racks_Down_the_Aisle', 'Shop_Front_from_the_Footway'):
        if n in bpy.data.objects:
            views.append((f'OPT_{n}', bpy.data.objects[n], 0, (1400, 900)))
    mid = look('OPT_Street_Mid_15m', (SX + 4.0, SY - 15.0, 1.6), (SX, SY + 3.0, ZF + 1.2), 35)
    far = look('OPT_Street_Far_35m', (SX + 8.0, SY - 35.0, 1.6), (SX, SY + 3.0, ZF + 1.2), 50)
    views += [('OPT_Street_Mid_15m_LOD0', mid, 0, (1000, 640)), ('OPT_Street_Mid_15m_LOD1', mid, 1, (1000, 640)),
              ('OPT_Street_Far_35m_LOD0', far, 0, (1000, 640)), ('OPT_Street_Far_35m_LOD2', far, 2, (1000, 640))]
    for c in bpy.data.collections['16_Context'].objects:
        c.hide_render = not c.name.startswith('CTX_Ground')
    for n in ('14_Collision_Preview', '14a_Colliders', '14b_Routes', '14c_Anchors', '15_Review_Cameras'):      # review view, as building_model
        if n in bpy.data.collections:
            bpy.data.collections[n].hide_render = True
    for o in bpy.data.objects:                                   # doors open as in the source renders
        if o.name.startswith('HINGE_') and o.get('kind') == 'door' and not o.get('normally_shut'):
            o.rotation_euler.z = o.get('base_rot', o.rotation_euler.z) + math.radians(o['open_deg']) * 0.85
    for name, cam, lod, res in views:
        show(lod)
        S.camera = cam; S.render.resolution_x, S.render.resolution_y = res
        S.render.filepath = str(REN / f'{name}.jpg')
        bpy.ops.render.render(write_still=True)
        print('RENDERED', name, flush=True)
    show(0)
show(0)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'MODEL' / f'{SRC.stem}_optimised.blend'), compress=True)
print('OPT', json.dumps(dict(before=BEFORE['est_draw_calls'], after=AFTER['est_draw_calls'], lod1=S1['est_draw_calls'], lod2=S2['est_draw_calls'])), flush=True)
