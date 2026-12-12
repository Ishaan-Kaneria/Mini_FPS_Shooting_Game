"""Single-texture test (approved 2026-12-09): one 2048 x 2048 shop texture instead of the palette, the shop atlas and the
set atlas. Opens a shop's <name>_optimised.blend (from shop_optimise.py), never changes it, and writes:

    MODEL/<name>_single_atlas.blend      the same shop, every palette/atlas face remapped to one material
    MODEL/ShopSingleAtlas.png            the 2048 texture
    REPORTS/single_atlas.json            objects, triangles, material slots, estimated draw calls (Blender estimates)
    RENDERS/SA_*.jpg                     the five shop views, to compare with OPT_*

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/shop_single_atlas.py -- BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse_kirana_a

Layout of the texture (UV space, origin bottom left):
    v 0.5-1.0           the shop atlas (ShopAtlas_v2, 2048 x 1024), same pixels
    u 0-0.5, v 0-0.5    the shop's set atlas (1024)
    u 0.5-1, v 0-0.5    the palette, upscaled 2x (64 px swatches: they survive four mip levels instead of three)
The kota floor keeps its own material: it tiles, and a tiling texture cannot sit in an atlas cell. So the merged static
object has 2 slots and every other object 1.
"""
import bpy, json, math, sys
import numpy as np
from pathlib import Path

argv = sys.argv[sys.argv.index('--') + 1:]
ROOT = Path(argv[0]).resolve()
RENDER = '--no-render' not in argv
SRC = next(p for p in (ROOT / 'MODEL').glob('*_optimised.blend'))
bpy.ops.wm.open_mainfile(filepath=str(SRC))
S = bpy.context.scene
N = 2048


def tex_image(m):
    if not m or not m.use_nodes:
        return None
    t = next((n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None)
    return t.image if t else None


def px(im):
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


objs = [o for o in bpy.data.objects if o.type == 'MESH' and o.get('shop_lod') in (0, 1)]
mats = {m for o in objs for m in o.data.materials if m}
by_name = {}
for m in mats:
    im = tex_image(m)
    if m.name.startswith('LIB_palette'):
        by_name['palette'] = (m, im)
    elif m.name.startswith('LIB_set_atlas'):
        by_name['set'] = (m, im)
    elif im and 'ShopAtlas' in (im.filepath or im.name):
        by_name['shop'] = (m, im)
print('SOURCES', {k: (v[0].name, v[1].name if v[1] else None, tuple(v[1].size) if v[1] else None) for k, v in by_name.items()}, flush=True)

# ---------------------------------------------------------------------- 1. the texture
OUT = np.ones((N, N, 4), np.float32)
REG = {}                                                 # name -> (u0, v0, u1, v1)
if 'shop' in by_name:
    a = px(by_name['shop'][1]); h, w = a.shape[:2]
    if (w, h) == (2048, 1024):                           # ShopAtlas_v2
        OUT[1024:2048, 0:2048] = a; REG['shop'] = (0.0, 0.5, 1.0, 1.0)
    else:                                                # ShopAtlas_v1 (1024): the left half of v2, same pixels
        assert (w, h) == (1024, 1024), (w, h)
        OUT[1024:2048, 0:1024] = a; REG['shop'] = (0.0, 0.5, 0.5, 1.0)
if 'set' in by_name:
    a = px(by_name['set'][1]); h, w = a.shape[:2]
    OUT[0:1024, 0:1024] = a if (w, h) == (1024, 1024) else np.kron(a, np.ones((1024 // h, 1024 // w, 1)))[:1024, :1024]
    REG['set'] = (0.0, 0.0, 0.5, 0.5)
if 'palette' in by_name:
    a = px(by_name['palette'][1])                        # 512 -> 1024 nearest
    OUT[0:1024, 1024:2048] = a.repeat(2, axis=0).repeat(2, axis=1); REG['palette'] = (0.5, 0.0, 1.0, 0.5)
img = bpy.data.images.new('T_LIB_shop_single', N, N, alpha=False); img.pixels.foreach_set(OUT.ravel())
img.filepath_raw = str(ROOT / 'MODEL' / 'ShopSingleAtlas.png'); img.file_format = 'PNG'; img.save()
img = bpy.data.images.load(str(ROOT / 'MODEL' / 'ShopSingleAtlas.png')); img.name = 'T_LIB_shop_single_file'; img.pack()
ONE = bpy.data.materials.new('LIB_shop_single'); ONE.use_nodes = True
nt = ONE.node_tree; bsdf = nt.nodes['Principled BSDF']
tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = img; tx.interpolation = 'Linear'
nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color']); bsdf.inputs['Roughness'].default_value = 0.8; nt.nodes.active = tx

# ---------------------------------------------------------------------- 2. remap UVs, fold slots
src_of = {v[0].name: k for k, v in by_name.items()}
clamped = 0


def fold(o):
    global clamped
    me = o.data
    if not me.uv_layers:
        return
    uv = me.uv_layers.active.data
    slot_region = {i: REG.get(src_of.get(m.name)) if m else None for i, m in enumerate(me.materials)}
    for p in me.polygons:
        r = slot_region.get(p.material_index)
        if not r:
            continue
        for li in p.loop_indices:
            u, v = uv[li].uv
            if not (-1e-4 <= u <= 1 + 1e-4 and -1e-4 <= v <= 1 + 1e-4):
                clamped += 1
            u, v = min(1.0, max(0.0, u)), min(1.0, max(0.0, v))
            uv[li].uv = (r[0] + u * (r[2] - r[0]), r[1] + v * (r[3] - r[1]))
    # new slot list: ONE first, then whatever stays (the floor)
    keep = [m for m in me.materials if m and m.name not in src_of]
    old = list(me.materials)
    newi = {}
    for i, m in enumerate(old):
        newi[i] = 0 if (m and m.name in src_of) else 1 + keep.index(m) if m in keep else 0
    idx = [newi[p.material_index] for p in me.polygons]
    me.materials.clear()
    if any(i == 0 for i in idx) or not keep:
        me.materials.append(ONE)
    else:
        idx = [i - 1 for i in idx]
    for m in keep:
        me.materials.append(m)
    for p, i in zip(me.polygons, idx):
        p.material_index = i


me_done = set()
for o in objs:
    if o.data.name in me_done:
        continue
    me_done.add(o.data.name); fold(o)


def tri(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def stats(os_, label):
    slots = sum(max(1, len([m for m in o.data.materials if m])) for o in os_)
    return dict(stage=label, objects=len(os_), triangles=sum(tri(o.data) for o in os_), material_slots=slots,
                unique_materials=len({m.name for o in os_ for m in o.data.materials if m}), est_draw_calls=slots)


L0 = [o for o in objs if o.get('shop_lod') == 0]
L1 = [o for o in objs if o.get('shop_lod') == 1]
prev = json.loads((ROOT / 'REPORTS' / 'optimisation.json').read_text())
out = dict(shop=ROOT.name, note='Blender estimates: objects x material slots; not Unity measurements',
           four_material=dict(lod0=prev['after'], lod1=prev['lod1']),
           single_texture=dict(lod0=stats(L0, 'LOD0, one 2048 texture (+ kota floor)'), lod1=stats(L1, 'LOD1, one 2048 texture (+ kota floor)')),
           uv_corners_clamped=clamped,
           texture=dict(size='2048 x 2048', layout=REG, memory_estimate=dict(
               etc2_rgb_with_mips_mb=round(N * N * 0.5 * 4 / 3 / 2 ** 20, 2), astc_6x6_with_mips_mb=round(N * N * 8 / 36 * 4 / 3 / 2 ** 20, 2),
               replaces='palette 512 + shop atlas 2048x1024 + set atlas 1024 per shop')))
(ROOT / 'REPORTS' / 'single_atlas.json').write_text(json.dumps(out, indent=1))
print('SINGLE', json.dumps(dict(lod0=out['single_texture']['lod0']['est_draw_calls'], lod1=out['single_texture']['lod1']['est_draw_calls'],
                                prev=prev['after']['est_draw_calls'], clamped=clamped)), flush=True)

if RENDER:
    for c in bpy.data.collections['16_Context'].objects:
        c.hide_render = not c.name.startswith('CTX_Ground')
    for n in ('14_Collision_Preview', '14a_Colliders', '14b_Routes', '14c_Anchors', '15_Review_Cameras'):
        if n in bpy.data.collections:
            bpy.data.collections[n].hide_render = True
    for o in bpy.data.objects:
        l = o.get('shop_lod')
        if l is not None:
            o.hide_render = (l != 0)
        if o.name.startswith('HINGE_') and o.get('kind') == 'door' and not o.get('normally_shut'):
            o.rotation_euler.z = o.get('base_rot', o.rotation_euler.z) + math.radians(o['open_deg']) * 0.85
    for n in ('Shop_Customer_at_the_Shutter', 'Shop_Counter_Close', 'Shop_Keeper_to_the_Street', 'Shop_Racks_Down_the_Aisle', 'Shop_Front_from_the_Footway'):
        if n in bpy.data.objects:
            S.camera = bpy.data.objects[n]; S.render.resolution_x, S.render.resolution_y = 1400, 900
            S.render.filepath = str(ROOT / 'RENDERS' / f'SA_{n}.jpg'); bpy.ops.render.render(write_still=True)
            print('RENDERED', n, flush=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'MODEL' / f'{SRC.stem.replace("_optimised", "")}_single_atlas.blend'), compress=True)
