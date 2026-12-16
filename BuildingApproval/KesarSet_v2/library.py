"""Building 1's approved objects as a library other designs draw from. Runs on PatelKirana_01_Review/Refine/Patel_Refined.blend, writes
Library/Objects.blend. One entry per type and size: 'K|<type>|<n>' at its own origin, its companions (cistern, geyser, drawers, books, cartons)
as children 'X|...' in their place. Doors are stored in their hinge's own frame: 'D|<width cm>|leaf' and 'D|<width cm>|casing'."""
import bpy, sys, collections
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); from common import *
s = bpy.context.scene; s.frame_set(1); bpy.context.view_layer.update()
SHELL = ('Exterior_Walls', 'Interior_Walls', 'Parapets', 'Staircases', 'Stair', 'Roof', 'Slab', 'Floor', 'Finish', 'Tiles', 'Ground', 'Compound', 'Entrance', 'Sunshade', 'Window', 'Canopy', 'Plinth')
TRADE = ('Loose', 'KIOSK', 'SIGN', 'Decal', 'sign_board', 'ROLL', 'Shutter', 'GARMENT', 'PEG', 'shop_counter', 'jar_barni', 'Gate')
pal = {}; im = bpy.data.images['Refine_Palette']; W = im.size[0]; px = list(im.pixels); g = bpy.data.images.load(str(P1 / 'Refine/Textures/Refine_PaletteGloss.png')); gx = list(g.pixels)
def swatch(u):
    i = (min(W - 1, int(u[1] * W)) * W + min(W - 1, int(u[0] * W))) * 4; return C(px[i:i + 3], gx[i], gx[i + 3])
STONE = {'Stone_Kota': (.76, .84, .84), 'Stone_Oxide': (1, .66, .55), 'Stone_Bath': (1, .92, .79), 'Stone_Clay': (.94, .73, .6), 'Stone_Sand': (.98, .91, .84)}
def convert(me):
    old = [m.name for m in me.materials]; idx = [p.material_index for p in me.polygons]; me.materials.clear(); uv = me.uv_layers.active.data
    for p, i in zip(me.polygons, idx):
        k = old[i]
        if k == 'Refine_Palette': n = swatch([sum(uv[l].uv[a] for l in p.loop_indices) / len(p.loop_indices) for a in (0, 1)])
        elif k in ('Refine_Glass', 'Patel_Glass'): n = 'Set_Glass'
        elif k == 'Refine_Mirror': n = C((.74, .80, .83), .9, .96)
        elif k.startswith('Patel_') and k != 'Patel_Structure': n = A(k)
        elif k == 'Patel_Structure': n = A('Patel_Objects')
        elif k in STONE: n = T('Kota', STONE[k], .36)
        elif k == 'Wood_Teak': n = T('Wood', (.78, .47, .25), .35)
        elif k == 'Cloth_Jute': n = T('Weave', (.80, .65, .43), .03)
        else: n = T('Paint', (.96, .93, .84))
        put(me, p, n)
L = [o for o in s.objects if o.type == 'MESH' and not o.users_collection[0].name.startswith(('00', '14', '16'))]
out = bpy.data.collections.new('LIBRARY'); s.collection.children.link(out); n = collections.Counter(); done = collections.defaultdict(list)
def fresh(o, M, name, parent=None):
    me = o.data.copy(); me.transform(M); me.name = name; convert(me); q = bpy.data.objects.new(name, me); out.objects.link(q); q.parent = parent
    for k in o.keys():
        if isinstance(o[k], (int, float, str)): q[k] = o[k]
    return q
WITH = {'wc_western': 'wc_cistern', 'shower_set_a': 'geyser', 'wash_sink_chokdi': 'sink_tap', 'sack_open': 'scoop', 'bookshelf_open': 'shelf_books'}
for o in sorted(L, key=lambda o: o.name):
    k = key(o.name)
    if o.parent or any(x in o.name for x in SHELL + TRADE) or o.name.startswith(('Door_', 'Casing', 'tseat', 'tlid')) or k in WITH.values() or 'Patel_Structure' in [m.name for m in o.data.materials]: continue
    lo, hi = box_of(o.data); d = tuple(round(x, 2) for x in hi - lo)
    if any(max(abs(a - b) for a, b in zip(d, e)) < .025 for e in done[k]): continue
    done[k].append(d); i = n[k]; n[k] += 1; inv = o.matrix_world.inverted(); q = fresh(o, Matrix(), f'K|{k}|{i}')
    tag = '_' + o.name.split('_')[-1]; st = o.name.split('_')[0]; extra = [x for x in L if k in WITH and x.name.startswith(st + '_' + WITH[k]) and x.name.endswith(tag)]
    if k == 'store_rack_steel': extra += [x for x in L if x.name.startswith('Loose_carton') and (inv @ x.matrix_world.translation).length < 2.2 and abs((inv @ x.matrix_world.translation).x) < .6 and abs((inv @ x.matrix_world.translation).y) < .3]
    for x in extra: fresh(x, inv @ x.matrix_world, f'X|{k}|{i}|{key(x.name)}|{len(q.children)}', q)
    for h in o.children:
        if not h.name.startswith(('HINGE_', 'TSEAT_', 'TLID_')): continue
        e = bpy.data.objects.new(f'X|{k}|{i}|{h.name.split("_")[0] + "_" + key(h.name.split("_", 1)[1])}|{h.name.split("_")[-1]}', None); out.objects.link(e); e.parent = q; e.matrix_local = inv @ h.matrix_world
        for a in h.keys():
            if isinstance(h[a], (int, float, str)): e[a] = h[a]
        for c in h.children_recursive:
            if c.type == 'MESH': fresh(c, h.matrix_world.inverted() @ c.matrix_world, f'L|{k}|{i}|{key(c.name)}|{c.name.split("_")[-1]}', e)
for nm, w in (('otla-hall_L', 100), ('corr_sf-bed1_R', 90), ('shop-store_L', 60)):
    h = s.objects['HINGE_' + nm]; inv = h.matrix_world.inverted()
    for src, t in (('Door_' + nm, 'leaf'), ('Casing | ' + nm, 'casing')): x = s.objects[src]; q = fresh(x, inv @ x.matrix_world, f'D|{w}|{t}'); print('LIB door', q.name, [tuple(round(v, 2) for v in b) for b in box_of(q.data)])
for o in list(s.objects):
    if out not in o.users_collection[:]: bpy.data.objects.remove(o, do_unlink=True)
for c in list(bpy.data.collections):
    if c != out: bpy.data.collections.remove(c)
bpy.ops.outliner.orphans_purge(do_recursive=True); bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'Library/Objects.blend'), compress=True)
for k in sorted(done): print('LIB', k, done[k], [x.name.split('|', 3)[-1] for x in out.objects if x.name.startswith(f'X|{k}|')][:8])
