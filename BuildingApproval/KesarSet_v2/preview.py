"""Pictures of one finished building (Workbench, no graphics card needed): -- <id> <out folder> [size]. The tint is baked into small copies of each picture."""
import bpy, sys, json, math, numpy as np
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); from common import *
import buildings; sys.path.insert(0, str(ROOT / 'Tools/blender'))
a = sys.argv[sys.argv.index('--') + 1:]; ID, OUT = a[0], Path(a[1]); SUF = a[2] if len(a) > 2 else ''; OUT.mkdir(parents=True, exist_ok=True); s = bpy.context.scene
SRC = {}
def src(path, n=256):
    k = str(path)
    if k not in SRC: im = bpy.data.images.load(k); w, h = im.size; im.scale(n if 'atlas' not in k.lower() and 'Patel_' not in k else 1024, n if 'atlas' not in k.lower() and 'Patel_' not in k else 1024 if w == h else 512); b = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(b); SRC[k] = (b.reshape(im.size[1], im.size[0], 4), im)
    return SRC[k][0]
for m in bpy.data.materials:
    p = m.name.split('_')
    if p[0] == 'T': i = SLICES.index(p[1]); f = HERE / f'Surfaces/{i:02d}_{p[1]}.png'
    elif p[0] == 'A': f = HERE / 'Library/ShopAtlas_v2.png' if p[1] == 'ShopAtlas' else HERE / 'Library/CivicAtlas.png' if p[1] == 'CivicAtlas' else P1 / f'Master/Atlases/{p[1]}_{p[2]}.png'
    elif p[0] == 'Decal': f = P1 / f'SurfacePack_01/Textures/{DECALS[p[1]]}.png'
    else: continue
    b = src(f).copy()
    if p[0] != 'Decal': h = p[-2]; b[..., :3] *= np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)
    im = bpy.data.images.new('pv_' + m.name, b.shape[1], b.shape[0], alpha=p[0] == 'Decal'); im.pixels.foreach_set(b.ravel()); t = m.node_tree; n = t.nodes.new('ShaderNodeTexImage'); n.image = im; t.links.new(n.outputs[0], t.nodes['Principled BSDF'].inputs['Base Color']); t.nodes.active = n
s.render.engine = 'BLENDER_WORKBENCH'; d = s.display.shading; d.light = 'STUDIO'; d.color_type = 'TEXTURE'; d.show_cavity = False; d.show_backface_culling = False; s.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('w'); w.color = (.55, .72, .92); s.world = w; d.background_type = 'WORLD'; s.render.image_settings.file_format = 'PNG'
for o in s.objects: o.hide_render = o.type != 'MESH' or o.name.startswith(('LOD', 'REST_'))
cam = bpy.data.objects.new('cv', bpy.data.cameras.new('cv')); s.collection.objects.link(cam); s.camera = cam; cam.data.clip_start = .03; cam.data.clip_end = 400
def shot(n, p, t, lens=20, w=760, h=500):
    s.render.resolution_x, s.render.resolution_y = w, h; cam.data.lens = lens; cam.location = p; cam.rotation_euler = (Vector(t) - Vector(p)).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = str(OUT / f'{ID}{SUF}_{n}.png'); bpy.ops.render.render(write_still=True)
L = json.loads((buildings.BY[ID]['plan'] / 'PLANS/layout.json').read_text()); x0, y0, x1, y1 = L['plot']; top = L['levels'][-1].get('z') or 7; cx = (x0 + x1) / 2; W = max(x1 - x0, top + 2); f = min(y0, 0)
D = max(W, (y1 - y0) * .55)
shot('front', (cx - D * .55, f - D * .85, top * .62 + 1.5), (cx, y0 + 4, top * .5), 22, 760, 515); shot('rear', (cx + D * .7, y1 + D * .75, top * .9 + 4), (cx, y1 - 5, top * .45), 22, 760, 515)
def room(n, r, z, c=(0, 0), flip=False):
    a = r['rect']; e = .38; p = (a[0] + e, a[1] + e) if not flip else (a[2] - e, a[3] - e); q = (a[2], a[3]) if not flip else (a[0], a[1]); shot(n, (*p, z + 1.62), (p[0] + (q[0] - p[0]) * .6, p[1] + (q[1] - p[1]) * .6, z + 1.0), 15)
want = [('shop', 'shop'), ('living', 'living'), ('bed', 'bed1'), ('bath', 'bath'), ('kitchen', 'kitchen')]; done = set()
for lv in L['levels']:
    for r in lv['rooms']:
        for n, k in want:
            if n not in done and (k in r['id']) and r['kind'] in ('room', 'wet'): room(n, r, lv['z'] or 0, flip=n == 'bed'); done.add(n)
import building_layout as BL
H = BL.Building(L); st = H.stairs[0]; f0 = st.flights()[0]; xm = (st.xA[0] + st.xA[1]) / 2; shot('stair', (xm, f0['foot_y'] - st.s * .9, f0['base'] + 1.6), (xm, st.la_in, f0['landing'][5] + 1.0), 17)
xb = (st.xB[0] + st.xB[1]) / 2; shot('stair2', (xb, st.la_in + st.s * .6, f0['landing'][5] + 1.6), (xb, st.la_in - st.s * 2.5, f0['landing'][5] + 1.9), 17)
print('PREVIEW', ID)
