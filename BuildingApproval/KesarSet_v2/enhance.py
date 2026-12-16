"""Brings one building up to Building 1's standard, on a copy (2026-12-16). From the project root:
  flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 --python BuildingApproval/KesarSet_v2/enhance.py -- <id>
Opens the approved source, never saves it; writes Out/<id>/<id>.blend and <id>.json. Rules are per type of thing and per kind of surface;
what is this building's own comes from buildings.py and its plan."""
import bpy, bmesh, math, random, sys, json, collections
from mathutils.bvhtree import BVHTree
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); from common import *
sys.path.insert(0, str(ROOT / 'Tools/blender')); import building_layout as BL
import buildings
ID = sys.argv[sys.argv.index('--') + 1]; CFG = buildings.BY[ID]; OUT = HERE / 'Out' / ID; OUT.mkdir(parents=True, exist_ok=True)
try: import civic_items
except ImportError: pass
bpy.ops.wm.open_mainfile(filepath=str(CFG['src'])); s = bpy.context.scene; s.frame_set(1); rng = random.Random(ID)
LAY = json.loads((CFG['plan'] / 'PLANS/layout.json').read_text()); H = BL.Building(LAY); REP = collections.OrderedDict(id=ID, title=CFG['title'])
log = lambda *a: print('SET', *a, flush=True)
for c in bpy.data.collections:                                               # review furniture out, everything else in the view layer
    if c.name.startswith(NOT) or c.name.startswith('14'):
        for o in list(c.objects): bpy.data.objects.remove(o, do_unlink=True)
def open_layers(lc):
    for l in lc.children: l.exclude = False; l.hide_viewport = False; open_layers(l)
open_layers(bpy.context.view_layer.layer_collection)
for o in s.objects: o.hide_viewport = False; o.hide_set(False)
bpy.context.view_layer.update()
live = lambda: [o for o in s.objects if o.type == 'MESH' and len(o.data.polygons)]
tris = lambda: sum(len(p.vertices) - 2 for o in live() for p in o.data.polygons)
home = bpy.data.collections.new('Set'); s.collection.children.link(home)
REP['before'] = dict(triangles=tris(), objects=len(live()), materials=len({m.name for o in live() for m in o.data.materials if m})); log('before', REP['before'])
for o in live():
    if o.modifiers:
        dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg); o.modifiers.clear(); o.data = me

# ------------------------------------------------------------------ 0. the plot cut to itself, and the shop's goods as single things
import inspection_common as IC, shop_goods as SG, shop_shelves as SS
px0, py0, px1, py1 = LAY['plot']; site = LAY['levels'][0]; front = max([r['rect'][3] for r in site['rooms'] if r['kind'] == 'street' and r['rect'][3] <= .01] or [0.0])
IC.clip_objects([o for o in live() if o.users_collection[0].name == '01_Site'], px0 - .12, px1 + .12, front)
keep = set(s.objects); picks, shop = [], None
def link(o): home.objects.link(o); keep.add(o); return o
if SG.trade_of(ID) and 'closed' not in ID and 'gf' in H.z:
    sr = next((r for lv in LAY['levels'] if lv['id'] == 'gf' for r in lv['rooms'] if r['id'] == 'shop'), None)
    if sr:
        shop = dict(id=f'shop.kesar.{ID.lower()}', trade=SG.trade_of(ID), rect=sr['rect'], z0=H.z['gf'], z1=H.z['gf'] + 3.0)
        picks = SG.build(ID, shop['id'], link, keep, H.z['gf']); picks += SS.split(ID, shop['id'], shop['trade'], link, keep, H.z['gf'])
bpy.context.view_layer.update(); log('goods', len(picks), shop and shop['trade'])

# ------------------------------------------------------------------ 1. weak objects take Building 1's version
with bpy.data.libraries.load(str(HERE / 'Library/Objects.blend')) as (a, b): b.objects = list(a.objects)
LIBO = {o.name: o for o in b.objects if o}; KIND = collections.defaultdict(list)
for n, o in LIBO.items():
    if n.startswith('K|'): KIND[n.split('|')[1]].append(o)
ALIAS = {'wc': 'wc_western', 'shower': 'shower_set_a', 'basin': 'basin_mirror_a', 'sofa3': 'sofa_3seat', 'sofa': 'sofa_3seat', 'planter': 'planter_pot', 'wardrobe': 'almirah_steel', 'almirah': 'almirah_steel', 'shelves': 'store_rack_steel',
         'shelves_steel': 'store_rack_steel', 'ceiling_fan': 'PROP_ceiling_fan', 'tank': 'water_tank', 'bed': 'bed_double', 'fridge': 'fridge_single', 'mandir': 'pooja_mandir_wall', 'washing_machine': 'washing_machine_front', 'desk': 'study_desk', 'ac': 'ac_unit'}
OWN = {'meter_board', 'voice_box', 'Rail', 'clothes_line', 'tactile_strip', 'visi_cooler', 'PROP_wall_print', 'PROP_rate_board', 'PROP_photo_frame', 'PROP_sachet_strips', 'PROP_wall_clock', 'PROP_switch_board', 'kirana_rack'}
def avg(img): return None
def cloth(me):
    """Maroon cloth on Building 1's furniture takes this building's own cloth colour."""
    r, g, b_ = CFG['cloth']
    if r > 1.8 * g and r > 1.8 * b_: return
    im = bpy.data.images['Patel_Objects']; W, Hh = im.size
    if 'px' not in cloth.__dict__: cloth.px = list(im.pixels)
    uv = me.uv_layers.active.data
    for p in me.polygons:
        if not me.materials[p.material_index].name.startswith('A_Patel_Objects'): continue
        u = [sum(uv[i].uv[a] for i in p.loop_indices) / len(p.loop_indices) for a in (0, 1)]; i = (int(u[1] * Hh) % Hh * W + int(u[0] * W) % W) * 4; c = cloth.px[i:i + 3]
        if c[0] > 2.1 * c[1] and c[0] > 1.7 * c[2] and c[0] > .16 and c[1] < .2: put(me, p, T('Weave', [min(1, v / .88) for v in CFG['cloth']], .04)); metre_uv(me, p, Matrix(), .5)
    drop_unused(me)
def tank(me):
    """The black tank in this building's own tank colour; its plinth and fittings as they are."""
    if max(CFG['tank']) < .2: return
    im = bpy.data.images['Patel_Objects']; W, Hh = im.size; uv = me.uv_layers.active.data
    if 'px' not in cloth.__dict__: cloth.px = list(im.pixels)
    for p in me.polygons:
        if not me.materials[p.material_index].name.startswith('A_Patel_Objects'): continue
        u = [sum(uv[i].uv[a] for i in p.loop_indices) / len(p.loop_indices) for a in (0, 1)]; i = (int(u[1] * Hh) % Hh * W + int(u[0] * W) % W) * 4; c = cloth.px[i:i + 3]
        if max(c) < .34 and max(c) - min(c) < .06: put(me, p, T('Worn', [min(1, v / .9) for v in CFG['tank']], .4)); metre_uv(me, p, Matrix(), 1.1)
    drop_unused(me)
if 'Patel_Objects' not in bpy.data.images: im = bpy.data.images.load(str(P1 / 'Master/Atlases/Patel_Objects.png')); im.name = 'Patel_Objects'
shared = {}
def fit(src, S3, tag):
    """The library mesh at this size, one copy per size."""
    k = (src.name, tuple(round(x, 3) for x in S3))
    if k not in shared:
        me = src.data.copy(); me.transform(Matrix.Diagonal((*S3, 1))); cloth(me); (tank(me) if tag == 'water_tank' else None); me.name = 'P1_' + src.name.replace('|', '_'); shared[k] = me
    return shared[k]
gone = []
for o in [o for o in live() if key(o.name) == 'jhula']:
    if ID.startswith('D_') and o.name.startswith('FF_'): gone.append(o.name); [bpy.data.objects.remove(c, do_unlink=True) for c in list(o.children_recursive) + [o]]
REP['removed'] = gone
swapped = collections.Counter(); kept = collections.Counter(); P1MESH = set()
def copy_props(a, o):
    for k in a.keys():
        if isinstance(a[k], (int, float, str)): o[k] = a[k]
for o in sorted([o for o in live() if not o.parent], key=lambda o: o.name):
    k = key(o.name); k = k if k in KIND else ALIAS.get(k, k)
    if k in OWN or k not in KIND or o.name.startswith(('PICK_', 'KIOSK', 'SIGN', 'GARMENT')): continue
    lo, hi = box_of(o.data); d = hi - lo; best = None
    for q in KIND[k]:
        l2, h2 = box_of(q.data); e = h2 - l2; r = [d[i] / e[i] if e[i] > .03 else 1 for i in range(3)]; w = max(max(x, 1 / x) if x > 0 else 9 for x in r)
        if k in ('wc_western', 'shower_set_a', 'handcart', 'gas_stove_2b', 'sack_open', 'sack_stack', 'wash_sink_chokdi', 'water_tank', 'solar_rack', 'planter_pot', 'bins_pair', 'basin_mirror_a'): w = min(w, 1.05) if w < 2.6 else 9; r = [1, 1, 1]   # these differ only by what was fixed
        else: r = [1 if abs(x - 1) < .03 else x for x in r]
        if best is None or w < best[0]: best = (w, q, r, l2)
    w, q, r, l2 = best; kids = [c for c in o.children if c.name.startswith(('HINGE_', 'TSEAT_', 'TLID_'))]
    if w > 1.27: kept[k] += 1; continue
    MW = o.matrix_world.copy(); up = fit(q, r, k); o.data = up; P1MESH.add(o.name); swapped[k] += 1; st = o.name.split('_')[0]; num = o.name.split('_')[-1]
    sc = Matrix.Diagonal((*r, 1)); have = {key(c.name.split('_', 1)[1]).split('_')[-1]: c for c in kids}; have.update({'seat': c for c in kids if c.name.startswith('TSEAT')}); have.update({'lid': c for c in kids if c.name.startswith('TLID')})
    for x in q.children:
        tail = x.name.split('|')[3]; loc = x.matrix_local.copy(); loc.translation = Vector([loc.translation[i] * r[i] for i in range(3)])
        if x.type == 'MESH':                                                    # cistern, geyser, tap, books, cartons
            n = f'Loose_{tail[6:]}_{st}{num}_{x.name.split("|")[-1]}' if tail.startswith('Loose') else f'{st}_{tail}_{num}'
            c = bpy.data.objects.new(n, fit(x, (1, 1, 1), k)); home.objects.link(c); c.matrix_world = MW @ loc; P1MESH.add(c.name); copy_props(x, c); c['level'] = o.get('level', ''); continue
        t = 'seat' if tail.startswith('TSEAT') else 'lid' if tail.startswith('TLID') else tail.split('_')[-1]; leafs = [l for l in x.children if l.type == 'MESH']; h = have.get(t)
        if h is None and tail.startswith('HINGE_drawer'):                       # drawers Building 1 has and this one had not
            h = bpy.data.objects.new(f'HINGE_drawer_{o.name}_{x.name.split("|")[-1]}', None); home.objects.link(h); h.parent = o; h.matrix_parent_inverse = Matrix(); h.matrix_local = loc; copy_props(x, h); h['level'] = o.get('level', ''); h['normally_shut'] = True
            for l in leafs: c = bpy.data.objects.new('Door_' + h.name[6:], fit(l, (1, 1, 1), k)); home.objects.link(c); c.parent = h; c.matrix_parent_inverse = Matrix(); c.matrix_local = Matrix(); P1MESH.add(c.name)
            swapped['drawer'] += 1; continue
        if h is None or not leafs: continue
        c = next((c for c in h.children if c.type == 'MESH'), None)
        if c is None: continue
        bpy.context.view_layer.update(); inv = h.matrix_world.inverted(); a0, a1 = box_of(c.data, inv @ c.matrix_world); b0, b1 = box_of(leafs[0].data)
        rr = [(a1[i] - a0[i]) / (b1[i] - b0[i]) if b1[i] - b0[i] > .08 else 1 for i in range(3)]; rr = [1 if abs(v - 1) < .04 else v for v in rr]
        flip = abs((a0.x + a1.x) / 2 - (b0.x + b1.x) / 2) > .12 and (a0.x + a1.x) * (b0.x + b1.x) < 0
        me = fit(leafs[0], rr, k)
        if flip: me = me.copy(); me.transform(Matrix.Diagonal((-1, 1, 1, 1))); me.flip_normals()
        c.data = me; c.matrix_world = h.matrix_world.copy(); P1MESH.add(c.name)
log('swapped', dict(swapped)); log('kept own', dict(kept)); REP['replaced'] = dict(swapped)

# doors: a framed leaf in the hinge's own frame, the casing fixed to the wall
OUTSIDE = ('street', 'paving', 'garden', 'covered', 'terrace', 'court')
wood = lambda o: any(m and ('wood' in m.name.lower()) for m in o.data.materials)
names = {h.name for h in s.objects}; ndoor = 0; reset = []
def sides(h, M):
    """The rooms on the two sides of a leaf lying as M says."""
    c = next((c for c in h.children if c.type == 'MESH'), None); a, z = box_of(c.data, h.matrix_world.inverted() @ c.matrix_world); mid = M @ Vector(((a.x + z.x) / 2, 0, .5)); n = (M.to_3x3() @ Vector((0, 1, 0))).normalized(); lid = max((l for l in H.z if H.z[l] <= mid.z), key=lambda l: H.z[l])
    return {(H.space_at(lid, *(mid + n * g)[:2]) or {}).get('id') for g in (.4, -.4)}
for h in [h for h in s.objects if h.name.startswith('HINGE_') and h.get('open_deg') and not h.parent and not h.name.startswith(('HINGE_cab', 'HINGE_drawer')) and h.children]:
    ab = set(h.name[6:].rsplit('_', 1)[0].split('-')); shut_ = h.matrix_world @ Matrix.Rotation(-math.radians(h['open_deg']), 4, 'Z')
    if len(ab & sides(h, h.matrix_world)) < 2 and len(ab & sides(h, shut_)) == 2: h.matrix_world = shut_; reset.append(h.name[6:])      # the file was saved with this one standing open
bpy.context.view_layer.update(); log('shut first', len(reset), reset[:40])
for h in [h for h in s.objects if h.name.startswith('HINGE_') and not h.name.startswith(('HINGE_cab', 'HINGE_drawer')) and not h.parent]:
    c = next((c for c in h.children if c.type == 'MESH'), None)
    if c is None or not wood(c): continue
    bpy.context.view_layer.update(); inv = h.matrix_world.inverted(); a0, a1 = box_of(c.data, inv @ c.matrix_world); w = a1.x if abs(a1.x) > abs(a0.x) else -a0.x; mirror = -1 if abs(a0.x) > abs(a1.x) else 1
    base = h.name[:-2]; pair = h.name[-2:] in ('_L', '_R') and {base + '_L', base + '_R'} <= names; W = 60 if pair else 100 if w > .95 else 90; leaf = LIBO[f'D|{W}|leaf']; l1 = box_of(leaf.data)[1]
    sx = w / l1.x * mirror; sz = a1.z / l1.z; me = leaf.data.copy(); sy = 1 if (h.get('open_deg', 90) > 0) == (W != 90) else -1                # the handle and knuckles sit on the side it swings to
    sy *= mirror; me.transform(Matrix.Diagonal((sx, sy, sz, 1)))
    if sx * sy < 0: me.flip_normals()
    me.name = 'P1_leaf'; c.data = me; c.matrix_world = h.matrix_world.copy(); P1MESH.add(c.name)
    tint = CFG['door']; ext = False; M = h.matrix_world; mid = M @ Vector((w / 2 * mirror, 0, .5)); nrm = (M.to_3x3() @ Vector((0, 1, 0))).normalized(); lid = max((l for l in H.z if H.z[l] <= mid.z), key=lambda l: H.z[l])
    for sg in (-1, 1):
        q = mid + nrm * .35 * sg; r = H.space_at(lid, q.x, q.y); ext |= r is None or r['kind'] in OUTSIDE
    cs = LIBO[f'D|{W}|casing'].data.copy(); cy = box_of(cs)[1].y; cs.transform(Matrix.Diagonal((w / (.9 if W == 90 else 1.0 if W == 100 else .6) * mirror, (.14 if ext else .08) / cy, sz, 1)))
    if mirror < 0: cs.flip_normals()
    cs.name = 'P1_casing'; q = bpy.data.objects.new('Casing_' + h.name[6:], cs); home.objects.link(q); q.matrix_world = h.matrix_world.copy(); q['level'] = h.get('level', ''); P1MESH.add(q.name); ndoor += 1
log('doors', ndoor); REP['doors replaced'] = ndoor
for o in LIBO.values(): bpy.data.objects.remove(o)

# ------------------------------------------------------------------ 2. every other material by what it is
IMG = {}
def picture(m):
    for nd in (m.node_tree.nodes if m and m.use_nodes else []):
        if nd.type == 'TEX_IMAGE' and nd.image: return nd.image
def pixels(im):
    if im.name not in IMG: IMG[im.name] = (list(im.pixels), im.size[0], im.size[1])
    return IMG[im.name]
def mean(im):
    px, w, h = pixels(im); n = w * h; st = max(1, n // 900) | 1; c = [px[i * 4:i * 4 + 3] for i in range(0, n, st)]; return tuple(sum(x[i] for x in c) / len(c) for i in range(3))
WOOD = {'honey': (.80, .50, .27), 'teak': (.70, .40, .21), 'walnut': (.47, .29, .18), 'mango': (.88, .63, .37), 'painted': (1, .99, .95)}
PIC = {'dhurrie_blue': 'DhurrieBlue', 'dhurrie_red': 'DhurrieRed', 'print_jaipuri_red': 'PrintRed', 'print_jaipuri_indigo': 'PrintIndigo', 'print_plain': 'PrintPlain', 'quilt': 'Quilt', 'rope': 'Rope', 'lattice_light': 'LatticeCream', 'lattice_sand': 'LatticeSand', 'spines': 'Spines'}
FIN = {'graphite_mosaic': 'GraphiteMosaicFloor', 'celadon_cement': 'CeladonCementFloor', 'honey_parquet': 'HoneyParquetFloor', 'indigo_ikat': 'IndigoIkatWall', 'loom_wall': 'LoomWall', 'stepwell_wall': 'StepwellWall', 'neem_silhouette': 'NeemSilhouetteWall',
       'peacock_arc': 'PeacockArcWall', 'saffron_ribbon': 'SaffronRibbonWall', 'travertine': 'TravertineFloor', 'oxide_tex': 'OxideFloor', 'bath_jade': 'BathJade', 'bath_pearl': 'BathPearl', 'laundry_stripe': 'LaundryStripe', 'washroom_floor': 'WashroomFloor', 'monsoon_lotus': 'MonsoonLotus'}
def plan(m):
    """(how, what): flat = one colour; tile = picture + colour, uv 'own' kept, 'turn' rescaled, 'metre' new; pal = colour looked up per face."""
    n = m.name.split('.')[0] if m.name.split('.')[-1].isdigit() else m.name; im = picture(m); bs = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
    low = n.lower()
    if 'glass' in low and 'scanner' not in low: return 'flat', 'Set_Glass'
    if im is None:
        c = [srgb(v) for v in (bs.inputs['Base Color'].default_value if bs else m.diffuse_color)[:3]]; me_, ro = (bs.inputs['Metallic'].default_value, bs.inputs['Roughness'].default_value) if bs else (0, .6)
        if n == 'KIT_mirror': return 'flat', C((.74, .80, .83), .9, .96)
        if n == 'KIT_brick_plinth': return 'metre', T('Brick')
        if n in ('M_wood_light', 'M_wood', 'M_pergola'): return 'metre', T('Wood', WOOD['mango' if 'light' in n else 'walnut'], .3)
        if n == 'M_grass': return 'metre', T('Worn', (.47, .56, .30), .03)
        if n in ('M_steel', 'M_metal', 'M_shutter'): return 'metre', T('Worn', [min(1, v / .9 * 1.05) for v in c], .42)
        if n.startswith('KIT_cloth'): return 'metre', T('Weave', [min(1, v / .88) for v in c], .04)
        return 'flat', C(c, min(me_, .8), max(.05, min(.9, 1 - ro)))
    if n.startswith('FIN_'):
        t = n[4:]
        if t in FIN: return 'own', T(FIN[t], shine=.55 if 'bath' in t else .35 if 'floor' in FIN[t].lower() else .1)
        if t in CIVIC: return 'civic', CIVIC[t]
        if 'errazzo' in t: return 'own', T('IvoryTerrazzo', shine=.4)
        if t == 'kota_tex': return 'metre', T('Kota', (.86, .92, .90), .36)
        if t == 'stair_kota': return 'metre', T('Kota', (.76, .84, .84), .3)
        if t == 'porch_brick': return 'metre', T('Brick')
        if t == 'basalt_plinth': return 'metre', T('Stone', (.22, .22, .235), .22)
        if not t.startswith(('blue_c', 'jaipur', 'marigold', 'pista')): log('UNKNOWN FINISH', n)
        return 'metre', T('Wall', [min(1, v / .9) for v in CFG['wall']])             # the four facade finishes, wherever they are used
    if n == 'LIB_shop_atlas': return 'own', A('ShopAtlas', shine=.3)
    if n == 'LIB_palette': return 'pal', im
    t = n[4:]
    for k, v in PIC.items():
        if t.startswith(k): return 'own', T(v, shine=.05)
    c = mean(im)
    if t.startswith('wood_'): return 'turn', T('Wood', next(v for k, v in WOOD.items() if k in t), .35)
    if t.startswith('fabric'): return 'metre5', T('Weave', [min(1, v / .88) for v in c], .04)
    if t.startswith('stitch'): return 'own', T('Stitch', [min(1, v / .72) for v in c], .04)
    t = t[4:] if t.startswith('set_') else t; worn = t[-2:] in ('w2', 'w3', 'w4', 'w5', 'w6', 'w8')
    if t.startswith(('paint_', 'home_tile', 'home_', 'plaster', 'tile_')):
        if 'tile' in t: return 'metre', T('Tile', [min(1, v / .93) for v in c], .55)
        return 'metre', T('Paint', [min(1, v / .93) for v in c])
    if t.startswith('kota'): return 'metre', T('Kota', (.86, .92, .90), .36)
    if t.startswith('concrete'): return 'metre', T('Yard', [min(1, v / .88) for v in c])
    if t.startswith('sack'): return 'metre5', T('Weave', [min(1, v / .88) for v in c], .03)
    if t.startswith(('cloth', 'mattress')): return 'metre5', T('Weave', [min(1, v / .88) for v in c], .04)
    if t.startswith('granite'): return 'flat', C(c, 0, .8)
    metal = .6 if t.startswith(('steel', 'alu', 'brass', 'cast')) else .15 if 'almirah' in t else 0
    if worn and not metal == .6 or 'almirah' in t: return 'metre', T('Worn', [min(1, v / .90) for v in c], .35)
    return 'flat', C(c, metal, .55 if metal else .45)
PLAN = {}; CIVIC = json.loads((HERE / 'Library/CivicAtlas.json').read_text())
def remat(o):
    me = o.data; old = [m for m in me.materials]
    if not old: log('no material', o.name); me.materials.append(mat(C((.7, .7, .7)))); return
    if not me.uv_layers: me.uv_layers.new(name='UVMap')
    mw = o.matrix_world; uv = me.uv_layers.active.data; idx = [p.material_index for p in me.polygons]
    if o.name in P1MESH or all(m.name[:2] in ('C_', 'T_', 'A_') or m.name == 'Set_Glass' for m in old): return
    for p, i in zip(me.polygons, idx):
        m = old[min(i, len(old) - 1)]
        if m is None: put(me, p, C((.7, .7, .7))); continue
        if m.name not in PLAN: PLAN[m.name] = plan(m)
        how, what = PLAN[m.name]
        if how == 'pal':
            px, W, Hh = pixels(what); u = [sum(uv[l].uv[a] for l in p.loop_indices) / len(p.loop_indices) % 1 for a in (0, 1)]; j = (min(Hh - 1, int(u[1] * Hh)) * W + min(W - 1, int(u[0] * W))) * 4; put(me, p, C(px[j:j + 3], 0, .4)); continue
        if how == 'civic':
            put(me, p, A('CivicAtlas', shine=.35)); x, y, w, h = what
            for l in p.loop_indices: a, b = uv[l].uv; uv[l].uv = (x + w * max(.002, min(.998, a)), y + h * max(.002, min(.998, b)))
            continue
        put(me, p, what)
        if how == 'metre': metre_uv(me, p, mw if o.parent is None else Matrix(), PITCH[what.split('_')[1]])
        elif how == 'metre5': metre_uv(me, p, Matrix(), .5)
        elif how == 'turn':                                                         # grain along the old u; one picture = 1.2 m
            U = [uv[l].uv.copy() for l in p.loop_indices]; au = abs(sum(a.x * b.y - b.x * a.y for a, b in zip(U, U[1:] + U[:1]))) / 2; k = math.sqrt(p.area / au) / 1.2 if au > 1e-9 else 1
            for l, q in zip(p.loop_indices, U): uv[l].uv = (q.y * k, q.x * k)
    drop_unused(me)
SHELL = ('_Exterior_Walls', '_Interior_Walls', '_Parapets', '_Staircases', 'RF_Roof', '_Slab', 'Mumty_Roof', '_Plinth_and_Floor', '_Floor_Inlays', '_Finish_', '_Tiles_', '_TileFloor_', '_Stair_', 'Compound_Wall', 'Ground_Surfaces', 'Entrance_and_Back_Steps', 'Sunshade', 'Nosings')
is_shell = lambda o: any(k in o.name for k in SHELL) and o.parent is None and not o.name.startswith(('PICK', 'KIOSK', 'SIGN'))
ORIGIN = {}
for o in live():
    if is_shell(o):
        if o.data.users > 1: o.data = o.data.copy()
        me = o.data; mw = o.matrix_world.copy(); me.transform(mw)
        if mw.determinant() < 0: me.flip_normals()
        o.matrix_world = Matrix(); ORIGIN[o.name] = True
    elif o.data.users > 1 and o.name not in P1MESH and o.data.name in PLAN: pass
bpy.context.view_layer.update(); seen = set()
for o in live():
    if is_shell(o): continue
    if o.data in seen: continue
    seen.add(o.data); remat(o)
    me = o.data
    if o.name not in P1MESH: me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(40))

# ------------------------------------------------------------------ 3. the building itself: each face by the room it faces
ORDER = [lv['id'] for lv in LAY['levels']]; ZS = [(H.z[l], l) for l in ORDER]
def level_at(z): return max((q for q in ZS if q[0] <= z + .03), default=ZS[0])[1]
def space(p, lid=None): return H.space_at(lid or level_at(p.z), p.x, p.y)
def space_in(p):
    """For a face that must belong to some room: the one it faces, or the nearest beside an opening."""
    r = space(p)
    if not outdoor(r): return r
    for d in ((.15, 0), (-.15, 0), (0, .15), (0, -.15)):
        x = space(p + Vector((*d, 0)))
        if not outdoor(x): return x
    return r
outdoor = lambda r: r is None or r['kind'] in OUTSIDE
W01 = lambda c, l: tuple(min(1, v / l) for v in c)
WALL = T('Wall', W01(CFG['wall'], .90), .06); BAND = T('BandRust', shine=.14) if CFG['band'] == 'red' else T('Band', W01(CFG['band'], .84), .14)
ROOF = T(CFG['roof'], shine=.06); CREAM = T('Paint', W01(CFG['room'], .93)); CEIL = T('Paint', (1, 1, .97)); DADO = T('Paint', W01(CFG['dado'], .93)); LINE = T('Paint', tuple(v * .42 for v in CFG['dado'])); COPE = T('Yard', (.93, .88, .78))
SOFT = [T('Paint', c) for c in ((1, .97, .88), (.95, .98, .93), (.93, .97, 1), (1, .94, .90), (.98, .96, .83), (.95, .93, 1))]
FLOOR = [T('Kota', c, .36) for c in ((.98, .91, .84), (1, .92, .79), (.86, .92, .90), (1, .80, .68))]; rng.shuffle(FLOOR); rng.shuffle(SOFT)
roomof = {r['id']: r for lv in LAY['levels'] for r in lv['rooms']}; tone = {}
def room_tint(r): return tone.setdefault(r['id'].rstrip('0123456789').split('_')[0] + str(int(r['rect'][0])), SOFT[len(tone) % len(SOFT)] if not CFG.get('civic') else SOFT[len(tone) % 2])
STAIRS = H.stairs; FL = [(st, st.flights()) for st in STAIRS]
def stair_near(p, reach=.10):
    for st, fl in FL:
        b = st.box
        if b[0] - reach < p.x < b[2] + reach and b[1] - reach < p.y < b[3] + reach: return st, fl
    return None
def lines_of(st, fl, side):
    """The dado's foot per storey as (y, z) points, y growing in the climbing direction."""
    out = []; s_ = st.s
    for k, f in enumerate(fl):
        B0, Tp, mid, fy, la, t = f['base'], f['top'][5], f['landing'][5], s_ * f['foot_y'], s_ * st.la_in, st.tread
        if side == 'A': out.append([(fy - 30, B0), (fy - t, B0), (la, mid), (la + 30, mid)])
        elif side == 'B': out.append([(fy - 30, Tp), (fy, Tp), (la + t, mid), (la + 30, mid)])
        elif side == 'L': out.append([(-1e3, mid), (1e3, mid)])
        else: out.append([(-1e3, B0), (1e3, B0)])
    if side in ('A', 'F'): out.append([(-1e3, fl[-1]['top'][5]), (1e3 if side == 'F' else s_ * fl[-1]['foot_y'] + .24, fl[-1]['top'][5])])
    if side in ('B', 'F') and side == 'B': out.append([(-1e3, fl[0]['base']), (s_ * fl[0]['foot_y'], fl[0]['base'])])
    return out
DH, DL = 1.1, .03
def at(L, y):
    for (a, za), (b, zb) in zip(L, L[1:]):
        if a <= y <= b: return za + (zb - za) * (y - a) / (b - a)
def stair_side(st, p, n):
    if abs(n.y) > .7: return 'L' if n.y * st.s < 0 and st.s * p.y > st.s * st.la_in - .1 else 'F'
    return 'A' if st.xA[0] - .15 < p.x < st.xA[1] + .15 else 'B' if st.xB[0] - .15 < p.x < st.xB[1] + .15 else 'F'
def bis(bm, faces, co, no):
    faces = [f for f in faces if f.is_valid]
    if faces: bmesh.ops.bisect_plane(bm, geom=faces + list({e for f in faces for e in f.edges}) + list({v for f in faces for v in f.verts}), plane_co=co, plane_no=no, dist=1e-5)
near_stair_rooms = set()
for st, fl in FL:
    for lv in LAY['levels']:
        for r in lv['rooms']:
            a, b = r['rect'], st.box
            if r['kind'] == 'circulation' and a[0] < b[2] + .01 and a[2] > b[0] - .01 and a[1] < b[3] + .01 and a[3] > b[1] - .01 and (a[2] - a[0]) * (a[3] - a[1]) < 9 and min(a[2], b[2]) - max(a[0], b[0]) > .5: near_stair_rooms.add(r['id'])
def near_room(c, ax, r):
    """Is this half of a reveal on the room's side of the wall's middle line?"""
    a = r['rect']; lo, hi = a[ax], a[ax + 2]; return lo - .001 < c[ax] < hi + .001
_v, _f = [], []
for o in live():
    if is_shell(o): k = len(_v); _v += [v.co.copy() for v in o.data.vertices]; _f += [[k + i for i in p.vertices] for p in o.data.polygons]
SHELLTREE = BVHTree.FromPolygons(_v, _f); INDOOR = {CREAM, DADO, LINE, *SOFT}
def outside_sky(c, n):
    """Most of what this face looks at is sky: no room, however the plan calls it."""
    t = Vector((0, 0, 1)).cross(n); k = 0
    for a in (-.8, -.35, 0, .35, .8):
        for b in (.12, .6): k += SHELLTREE.ray_cast(c + n * .01, (n + t * a + Vector((0, 0, b))).normalized(), 40)[0] is None
    return k >= 8
GROUND = H.z[ORDER[1]] if len(ORDER) > 1 else .45; stats = collections.Counter()
for o in [o for o in live() if is_shell(o)]:
    me = o.data
    if not me.uv_layers: me.uv_layers.new(name='UVMap')
    while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
    nm = o.name; om = [m.name.split('.')[0] if m else '' for m in me.materials]; me.attributes.new('om', 'INT', 'FACE'); tag = me.attributes['om'].data
    for p in me.polygons: tag[p.index].value = p.material_index
    bm = bmesh.new(); bm.from_mesh(me); lay = bm.faces.layers.int['om']
    flat_ = [f for f in bm.faces if abs(f.normal.z) > .5] if any(k in nm for k in ('_Slab', 'Plinth_and_Floor', 'Mumty_Roof')) else []
    if flat_:                                                                       # floors and ceilings are cut along the rooms they cross
        xs, ys = set(), set()
        for lv in LAY['levels']:
            for r in lv['rooms']: a = r['rect']; xs |= {round(a[0], 3), round(a[2], 3)}; ys |= {round(a[1], 3), round(a[3], 3)}
        for k, vals in ((0, xs), (1, ys)):
            for v in sorted(vals):
                co = Vector((0, 0, 0)); co[k] = v; no = Vector((0, 0, 0)); no[k] = 1; bis(bm, [f for f in bm.faces if min(q.co[k] for q in f.verts) < v - .01 and max(q.co[k] for q in f.verts) > v + .01], co, no)
    if '_Tiles_' in nm:
        lid = {'GF': 'gf', 'FF': 'ff', 'SF': 'sf', 'TF': 'tf', 'RF': 'roof'}[nm[:2]]; z0 = H.z[lid]
        for z in (z0 + 1.2, z0 + 1.35): bis(bm, list(bm.faces), Vector((0, 0, z)), Vector((0, 0, 1)))
    rev = bm.faces.layers.int.new('rev')
    if '_Exterior_Walls' in nm or nm == 'RF_Roof' or '_Finish_' in nm:
        for f in list(bm.faces):
            if not f.is_valid: continue
            ex = [max(v.co[i] for v in f.verts) - min(v.co[i] for v in f.verts) for i in range(3)]; ax = next((i for i in (0, 1) if .15 < ex[i] < .27 and abs(f.normal[i]) < .1), None)
            if ax is None or max(ex[1 - ax], ex[2]) < .3 or om[f[lay]] == 'M_metal' and abs(f.normal.z) > .5 and max(v.co.z for v in f.verts) > H.top.get(level_at(f.calc_center_bounds().z), 99) - .05: continue
            mid = f.calc_center_bounds(); no = Vector((0, 0, 0)); no[ax] = 1; f[rev] = ax + 1; bis(bm, [f], mid, no)
    # stair paint: cut along the dado's lines
    if any(k in nm for k in ('_Walls', '_Staircases', 'RF_Roof', '_Slab', '_Finish_')):
        for f in list(bm.faces):
            if not f.is_valid or abs(f.normal.z) > .5 or om[f[lay]] not in ('M_plaster_int', 'M_slab_edge') and not ('_Finish_' in nm and 'paint' in om[f[lay]] + ('paint' if 'home_' in om[f[lay]] else '')): continue
        todo = collections.defaultdict(list); sid = bm.faces.layers.int.get('st') or bm.faces.layers.int.new('st')
        for f in bm.faces:
            if abs(f.normal.z) > .5 or om[f[lay]] not in ('M_plaster_int', 'M_slab_edge') and '_Finish_' not in nm: continue
            p = f.calc_center_bounds() + f.normal * .08; q = stair_near(p); r = space(p)
            if q is None and r and r['id'] in near_stair_rooms: q = next(((st, fl) for st, fl in FL if st.box[0] - 2.5 < p.x < st.box[2] + 2.5 and st.box[1] - 3 < p.y < st.box[3] + 3), None); side = 'F'
            elif q: side = stair_side(q[0], p, f.normal)
            if q is None or '_Finish_' in nm and r and r['kind'] not in ('stair', 'circulation', 'void'): continue
            if outdoor(r) and not (r is None and stair_near(p, -.05)): continue
            todo[(FL.index(q), side)].append(f)
        for gi, ((si, side), fs) in enumerate(todo.items()):
            for f in fs: f[sid] = gi + 1
            st, fl = FL[si]; LN = lines_of(st, fl, side)
            for L in LN:
                for (a, za), (b, zb) in zip(L, L[1:]):
                    A_, B_ = Vector((0, st.s * a, za)), Vector((0, st.s * b, zb)); d = B_ - A_; no = Vector((0, -d.z, d.y)).normalized()
                    for off in (DH, DH + DL, -.02 if side == 'F' else -.2): bis(bm, [f for f in bm.faces if f[sid] == gi + 1], A_ + Vector((0, 0, off)), no)
                    for q in (A_, B_):
                        if abs(q.y) < 900: bis(bm, [f for f in bm.faces if f[sid] == gi + 1], Vector((0, q.y, 0)), Vector((0, 1, 0)))
            for f in bm.faces:
                if f[sid] != gi + 1: continue
                c = f.calc_center_median(); v = 1
                for L in LN:
                    z = at(L, st.s * c.y)
                    if z is None: continue
                    if z - (.02 if side == 'F' else .2) < c.z < z + DH: v = 2
                    elif z + DH <= c.z < z + DH + DL: v = 3
                f[sid] = -v; stats['stair'] += 1
            # the pieces of each colour that lie flat together again
            for v in (-1, -2, -3):
                g = [f for f in bm.faces if f[sid] == v]
                if g: bmesh.ops.dissolve_limit(bm, angle_limit=.01, verts=list({q for f in g for q in f.verts}), edges=[e for e in {e for f in g for e in f.edges} if len(e.link_faces) == 2 and all(x[sid] == v for x in e.link_faces)], delimit=set())
            for f in bm.faces:
                if -10 < f[sid] < 0: f[sid] = -100 + f[sid]
    bm.normal_update(); bm.to_mesh(me); bm.free()
    rvv = [x.value for x in me.attributes['rev'].data]; stt = me.attributes.get('st'); stv = [x.value for x in stt.data] if stt else [0] * len(me.polygons); tg = [x.value for x in me.attributes['om'].data]
    old = list(me.materials); me.materials.clear(); fl_mats = list(om)
    for p in me.polygons:
        m0 = fl_mats[tg[p.index]]; n = p.normal; c = p.center; q = c + n * .08; r = space_in(q) if '_Interior_Walls' in nm or m0 == 'M_plaster_int' and abs(n.z) > .5 else space(q); w = None; uvmode = 'metre'
        if stv[p.index] < -100: w = {1: CREAM, 2: DADO, 3: LINE}[-100 - stv[p.index]]
        elif nm == 'Stair_Nosings' or 'Nosings' in nm: w = C((.40, .41, .40), 0, .35)
        elif 'Ground_Surfaces' in nm: w = T('Road') if 'street' in m0 else T('Worn', (.47, .56, .30), .03) if 'grass' in m0 else T('Yard', (.73, .67, .56), .05)
        elif 'Sunshade' in nm: w = BAND
        elif '_Tiles_' in nm:
            z = c.z - z0; w = None if z < 1.2 and 'FIN' in m0 else T('Tile', tuple(v * .32 + .03 for v in CFG['bath']), .62) if 1.2 < z < 1.35 else T('Tile', (1, 1, .97), .62)
            if z < 1.2 and ID.startswith('D_ShopHouse'): w = T('Tile', CFG['bath'], .62)
        elif rvv[p.index] and '_Finish_' not in nm:
            e = Vector((0, 0, 0)); e[rvv[p.index] - 1] = .16; a_, b_ = space(c + e), space(c - e); in_ = [x for x in (a_, b_) if not outdoor(x)]
            vs = [me.vertices[i].co[rvv[p.index] - 1] for i in p.vertices]; mine = None
            if in_:                                                                     # the side this half lies towards
                mine = a_ if not outdoor(a_) and outdoor(b_) else b_ if not outdoor(b_) and outdoor(a_) else in_[0]
            if mine and (outdoor(a_) == outdoor(b_) or near_room(c, rvv[p.index] - 1, mine)): w = CREAM if mine['kind'] in ('wet', 'stair', 'circulation') else room_tint(mine)
            else: w = WALL
        elif 'Compound_Wall' in nm: w = None if any(k in m0 for k in ('brick', 'basalt')) else COPE if 'stone' in m0 and n.z > .5 else T('Stone', (.22, .22, .235), .22) if 'stone' in m0 else WALL
        elif '_Finish_Ceil' in nm: w = CEIL
        elif '_Finish_Walls_Paint' in nm and r and not outdoor(r): w = CREAM if r['kind'] in ('wet', 'stair', 'circulation', 'void', 'loft') else room_tint(r)
        elif '_Finish_' in nm and n.z > .5: w = None
        elif m0 in ('M_plaster_int', 'M_plaster_ext') or m0.startswith(('FIN_blue_c', 'FIN_jaipur', 'FIN_marigold', 'FIN_pista')) or m0 == 'M_metal' and abs(n.z) < .5:
            if abs(n.z) > .5: w = WALL if outdoor(r) else CEIL
            elif m0 == 'M_plaster_int' and not outdoor(r): w = CREAM if r['kind'] in ('wet', 'stair', 'circulation', 'void', 'loft') else room_tint(r)
            elif m0 == 'M_plaster_int' and r is None and stair_near(q): w = CREAM
            else: w = WALL
        elif m0 == 'M_metal': w = CREAM if n.z > 0 else CEIL
        elif m0 in ('M_slab_edge',) and n.z < -.5: w = BAND if outdoor(H.space_at(level_at(c.z - .25), c.x, c.y)) else CEIL
        elif m0 == 'M_slab_edge' and abs(n.z) < .5: w = BAND if outdoor(r) and not stair_near(q, .02) else CREAM
        elif n.z > .5 and (m0 in ('M_slab_edge', 'M_terrace', 'FIN_roof_paver') or m0 == 'M_floor' and r and r['kind'] == 'terrace'): w = ROOF
        elif m0 in ('M_terrace', 'FIN_roof_paver'): w = BAND if abs(n.z) < .5 else ROOF
        elif m0 in ('M_floor', 'M_floor_wet', 'M_porch'): w = T('Kota', (.70, .80, .78), .4) if 'wet' in m0 else FLOOR[{'room': 0, 'service': 1, 'circulation': 2, 'stair': 2, 'covered': 3}.get(r['kind'] if r else '', 1)]
        elif m0 == 'M_stone': w = COPE if '_Parapets' in nm else T('Kota', (.76, .84, .84), .3) if 'Stair' in nm or 'Steps' in nm else T('Kota', (.62, .66, .64), .36)
        elif m0 == 'M_plinth': w = T('Stone', (.46, .40, .34), .2)
        elif m0 == 'M_paving': w = T('Yard', (.73, .67, .56), .05)
        if w is None:
            m = old[tg[p.index]]
            if m.name not in PLAN: PLAN[m.name] = plan(m)
            how, w = PLAN[m.name]; uvmode = how
            if how == 'pal': w, uvmode = C((.7, .7, .7)), 'flat'
            if how == 'flat' and '_Finish_' in nm and abs(n.z) < .5 and 'Skirt' not in nm: w, uvmode = (WALL if outdoor(r) else CREAM if r['kind'] in ('wet', 'stair', 'circulation', 'void', 'loft') else room_tint(r)), 'metre'
        if w in INDOOR and abs(n.z) < .5 and outside_sky(c, n): w = BAND if m0 == 'M_slab_edge' else WALL; uvmode = 'metre'; stats['sky'] += 1
        put(me, p, w); stats[w.split('_')[1]] += 1
        if uvmode.startswith('metre'): metre_uv(me, p, Matrix(), PITCH.get(w.split('_')[1], 1.0), ((level_at(c.z) and ORDER.index(level_at(c.z)) * .63), 0) if w == BAND else (0, 0))
    for k in ('st', 'om', 'rev'):
        a = me.attributes.get(k)
        if a: me.attributes.remove(a)
    drop_unused(me); me.shade_flat()
log('faces by surface', dict(stats))

# ------------------------------------------------------------------ 4. its own faults: every leaf opened against everything
def flats(o, M): o.data.calc_loop_triangles(); return BVHTree.FromPolygons([M @ v.co for v in o.data.vertices], [tuple(t.vertices) for t in o.data.loop_triangles], epsilon=0)
def under(o, h):
    while o:
        if o == h: return True
        o = o.parent
bpy.context.view_layer.update(); tree = {}; VIS = live()
BOX = {o.name: box_of(o.data, o.matrix_world) for o in VIS}; fixes, bad = [], []
def flats_hit(o, post):
    """True when a post would stand in this shell piece: something solid between the posts' feet, at knee height."""
    t_ = tree.setdefault(o.name, flats(o, o.matrix_world))
    return any(t_.ray_cast(post[i], (post[j] - post[i]).normalized(), (post[j] - post[i]).length)[0] is not None for i, j in ((0, 1), (2, 3), (0, 2), (1, 3)))
def sweep(h, steps=20):
    """Share of the full opening that is clear, and what stands in the way."""
    leaves = [o for o in VIS if under(o, h)]; Hm = h.matrix_world.copy(); Hi = Hm.inverted(); deg = h.get('open_deg') or 0; touch0 = set()
    for k in range(0, steps + 1):
        f = k / steps; M = (Hm @ Matrix.Translation((-h['slide_m'] * f, 0, 0)) if h.get('slide_m') else Hm @ Matrix.Rotation(math.radians(deg * f), 4, 'Z')) @ Hi; Hf = M @ Hm; Hfi = Hf.inverted(); cab = bool(h.get('slide_m')) or h.name.startswith(('HINGE_cab', 'HINGE_drawer'))
        for l in leaves:
            co = [l.matrix_world @ v.co for v in l.data.vertices]; c = sum(co, Vector()) / len(co); co = [M @ (c + (p - c) * .985) for p in co]
            if not cab: co = [Hf @ Vector((math.copysign(max(abs(q.x), .10), q.x), q.y, q.z)) for q in (Hfi @ p for p in co)]          # the back edge turns inside its own casing
            lo = [min(p[i] for p in co) for i in range(3)]; hi = [max(p[i] for p in co) for i in range(3)]; b = None
            for o in VIS:
                if o.name in touch0 or under(o, h): continue
                a, z = BOX[o.name]
                if any(hi[i] < a[i] or lo[i] > z[i] for i in range(3)): continue
                if b is None: l.data.calc_loop_triangles(); b = BVHTree.FromPolygons(co, [tuple(t.vertices) for t in l.data.loop_triangles], epsilon=0)
                if o.name not in tree: tree[o.name] = flats(o, o.matrix_world)
                if b.overlap(tree[o.name]):
                    if k == 0: touch0.add(o.name)
                    else: return (k - 1) / steps, o.name
    return 1.0, ''
# a clothes line never stands in a walkway: it moves sideways, whole, until the plan's walks pass it by
_rp = CFG['plan'] / 'PLANS/routes.json'; WALKS = [[Vector(q[1:4]) for q in r_['points3']] for r_ in (json.loads(_rp.read_text()).get('routes', []) if _rp.is_file() else []) if r_.get('points3')]
STEPS = [a.lerp(b, k / max(1, int((b - a).length / .1))) for w_ in WALKS for a, b in zip(w_, w_[1:]) for k in range(max(1, int((b - a).length / .1)) + 1)]
def walk_gap(lo, hi): return min((math.hypot(max(lo[0] - q.x, 0, q.x - hi[0]), max(lo[1] - q.y, 0, q.y - hi[1])) for q in STEPS if abs(q.z - lo[2]) < .4), default=9)
for o in [o for o in VIS if key(o.name) == 'clothes_line']:
    lo, hi = BOX[o.name]
    if walk_gap(lo, hi) >= .36: continue
    group = [q for q in s.objects if o.name in q.name]; roots = [q for q in group if q.parent not in group]; parts = [q for q in group if q.name in BOX]; best = None
    for d in sorted([Vector((a * .1, b * .1, 0)) for a in range(-14, 15) for b in range(-14, 15)], key=lambda v: v.length):
        a, z = lo + d, hi + d
        if walk_gap(a, z) < .36 or a.x < px0 + .12 or z.x > px1 - .12: continue
        if any(q not in parts and not is_shell(q) and all(a[i] < BOX[q.name][1][i] and z[i] > BOX[q.name][0][i] for i in range(3)) for q in VIS): continue
        post = [Vector((x_, y_, lo.z + .4)) + d for x_ in (lo.x, hi.x) for y_ in (lo.y, hi.y)]
        if any(flats_hit(q, post) for q in VIS if is_shell(q) and all(a[i] < BOX[q.name][1][i] and z[i] > BOX[q.name][0][i] for i in range(3))): continue
        best = d; break
    if best is None: log('LINE IN WALKWAY', o.name); continue
    for q in roots: q.matrix_world = Matrix.Translation(best) @ q.matrix_world
    bpy.context.view_layer.update()
    for q in parts: BOX[q.name] = box_of(q.data, q.matrix_world); tree.pop(q.name, None)
    fixes.append(f'{o.name} moved {best.length:.1f} m out of the walkway')
# the shower set is fixed to a wall by its own +x side (Tools/blender/bath_kit.py); the sources leave many of them, geyser and all, in mid-room
def to_wall(o):
    lv, rm = next(((lv, r_) for lv in LAY['levels'] for r_ in lv['rooms'] if r_['kind'] == 'wet' and abs(H.z[lv['id']] - o.matrix_world.translation.z) < .4 and r_['rect'][0] < o.matrix_world.translation.x < r_['rect'][2] and r_['rect'][1] < o.matrix_world.translation.y < r_['rect'][3]), (None, None))
    if rm is None: return log('shower in no bathroom', o.name)
    x0, y0, x1, y1 = rm['rect']; z0 = H.z[lv['id']]; st, num = o.name.split('_')[0], o.name.split('_')[-1]; M0 = o.matrix_world.copy(); home_p = M0.translation.copy()
    group = [o] + [q for q in VIS if q.name == f'{st}_geyser_{num}']; parts = group + [c for c in o.children_recursive if c.type == 'MESH' and c.name in BOX]; rel = [M0.inverted() @ q.matrix_world for q in group]; shells = [q for q in VIS if is_shell(q) and BOX[q.name][0].x < x1 + .3 and BOX[q.name][1].x > x0 - .3 and BOX[q.name][0].y < y1 + .3 and BOX[q.name][1].y > y0 - .3]
    others = [q for q in VIS if q not in parts and not is_shell(q) and not q.name.startswith(('Door_', 'Decal')) and BOX[q.name][0].z < z0 + 2.1 and BOX[q.name][1].z > z0 + .02]
    doors_ = [h for h in s.objects if h.name.startswith('HINGE_') and rm['id'] in h.name[6:-2].split('-') and h.get('open_deg')]; leaves_ = {l for h in doors_ for l in VIS if under(l, h)}
    def wall(p_, d_):
        hs = [k for q in shells for k in [tree.setdefault(q.name, flats(q, q.matrix_world)).ray_cast(p_, d_, 4)] if k[0] is not None]; return min((k[3] for k in hs), default=None)
    def place(M):
        for q, m in zip(group, rel): q.matrix_world = M @ m
        bpy.context.view_layer.update()
        for q in parts: BOX[q.name] = box_of(q.data, q.matrix_world); tree.pop(q.name, None)
    side = M0.to_3x3() @ Vector((1, 0, 0)); behind = [wall(M0 @ Vector((.2, y_, h_)), side) for y_ in (-.2, .18) for h_ in (.6, 1.2, 1.75)]
    if all(b is not None and b < .30 for b in behind): return
    cands = []
    for ang in range(4):
        R = Matrix.Rotation(ang * math.pi / 2, 4, 'Z'); d_, along = R.to_3x3() @ Vector((1, 0, 0)), R.to_3x3() @ Vector((0, 1, 0)); n_ = int(max(x1 - x0, y1 - y0) / .06)
        for k in range(-n_, n_ + 1):
            c_ = Vector(((x0 + x1) / 2, (y0 + y1) / 2, z0)) + along * (k * .06)
            if not (x0 + .1 < c_.x < x1 - .1 and y0 + .1 < c_.y < y1 - .1): continue
            g_ = [wall(c_ + along * y_ + Vector((0, 0, h_)), d_) for y_ in (-.28, 0, .21) for h_ in (.35, .9, 1.4, 1.95)]
            if any(q is None for q in g_) or max(g_) - min(g_) > .03: continue
            M = Matrix.Translation(c_ + d_ * (min(g_) - .452)) @ R; pts = [M @ Vector(v) for v in ((-.18, -.31, 0), (.45, -.31, 0), (-.18, .24, 0), (.45, .24, 0))]; a = [min(q[i] for q in pts) for i in (0, 1)]; z = [max(q[i] for q in pts) for i in (0, 1)]
            if a[0] < x0 + .05 or a[1] < y0 + .05 or z[0] > x1 - .05 or z[1] > y1 - .05: continue
            if any(all(BOX[q.name][0][i] < z[i] + .03 and BOX[q.name][1][i] > a[i] - .03 for i in (0, 1)) for q in others): continue
            corner = min(a[0] - x0, x1 - z[0]) + min(a[1] - y0, y1 - z[1]); gap = walk_gap((a[0], a[1], z0), (z[0], z[1], z0)); cands.append(((M.translation - home_p).length + corner * .8 + (2 if gap < .28 else 0), k, ang, M))
    best = None
    for c_ in sorted(cands, key=lambda c_: c_[:3])[:40]:
        place(c_[3]); free = min((sweep(h)[0] * abs(h['open_deg']) for h in doors_), default=90)
        if best is None or free > best[0] + 1: best = (free, c_[3])
        if free >= 84: break
    if best is None: place(M0); return log('NO WALL FOR SHOWER', o.name, rm['id'], len(cands))
    place(best[1]); fixes.append(f'{o.name} fixed to the wall, {(best[1].translation - home_p).length:.1f} m, its door opens {best[0]:.0f}')
for o in [o for o in VIS if key(o.name) == 'shower_set_a']: to_wall(o)
WET = {r_['id'] for lv in LAY['levels'] for r_ in lv['rooms'] if r_['kind'] == 'wet'}
for h in sorted([h for h in s.objects if h.name.startswith('HINGE_') and (h.get('open_deg') or h.get('slide_m'))], key=lambda h: h.name):
    f, what = sweep(h)
    if f >= 1: continue
    key_ = 'slide_m' if h.get('slide_m') else 'open_deg'; full = abs(h[key_]); least = .12 if key_ == 'slide_m' else 62
    room_door = not h.name.startswith(('HINGE_cab', 'HINGE_drawer')); leaves = [o for o in VIS if under(o, h)]
    if room_door and key_ == 'open_deg' and full * f < 80 and h.name[-2:] in ('_L', '_R') and h.name[:-2] + ('_R' if h.name.endswith('_L') else '_L') not in names and WET & set(h.name[6:-2].split('-')):       # a bathroom door keeps out of the passage: first the other jamb, same side
        M0, d0 = h.matrix_world.copy(), h[key_]; a, z = box_of(leaves[0].data, M0.inverted() @ leaves[0].matrix_world); w_ = z.x if abs(z.x) > abs(a.x) else a.x
        h.matrix_world = M0 @ Matrix.Translation((w_, 0, 0)) @ Matrix.Rotation(math.pi, 4, 'Z'); h[key_] = -d0; bpy.context.view_layer.update(); g, w2 = sweep(h)
        if g * full > max(full * f + 4, least): f, what = g, w2; fixes.append(f'{h.name[6:]} hung on the other side of its frame')
        else: h.matrix_world, h[key_] = M0, d0; bpy.context.view_layer.update()
        for l in leaves: BOX[l.name] = box_of(l.data, l.matrix_world); tree.pop(l.name, None)
        log('wet door', h.name, round(full * f), 'other jamb', round(full * g), w2)
    showered = room_door and key_ == 'open_deg' and 'shower' in what and WET & set(h.name[6:-2].split('-'))      # the shower slides along its wall before the door turns round
    if room_door and key_ == 'open_deg' and not showered and full * f < (least if WET & set(h.name[6:-2].split('-')) else 80):                         # the other way round, when that side is free
        h[key_] = -h[key_]; g, w2 = sweep(h)
        if g * full > max(full * f + 8, least):
            f, what = g, w2; fixes.append(f'{h.name[6:]} now opens the other way')
            for l in leaves: l.data = l.data.copy(); l.data.transform(Matrix.Diagonal((1, -1, 1, 1))); l.data.flip_normals()
        else: h[key_] = -h[key_]
    if room_door and key_ == 'open_deg' and full * f < least and h.name[-2:] in ('_L', '_R') and h.name[:-2] + ('_R' if h.name.endswith('_L') else '_L') not in names:       # hung on the other jamb
        M0, d0 = h.matrix_world.copy(), h[key_]; c = leaves[0]; a, z = box_of(c.data, M0.inverted() @ c.matrix_world); w_ = z.x if abs(z.x) > abs(a.x) else a.x; best = (f, None)
        for dg_ in (-d0, d0):
            h.matrix_world = M0 @ Matrix.Translation((w_, 0, 0)) @ Matrix.Rotation(math.pi, 4, 'Z'); h[key_] = dg_; bpy.context.view_layer.update(); g, w2 = sweep(h)
            if g > best[0]: best = (g, dg_, w2)
        if best[1] is None: h.matrix_world, h[key_] = M0, d0
        else: h[key_] = best[1]; f, what = best[0], best[2]; fixes.append(f'{h.name[6:]} hung on the other side of its frame')
        bpy.context.view_layer.update()
        for l in leaves: BOX[l.name] = box_of(l.data, l.matrix_world); tree.pop(l.name, None)
    if room_door and key_ == 'slide_m' and f < 1:                                  # a sliding gate runs beside the fence, not through it
        home_m = h.matrix_world.copy()
        for d in (.1, -.1, .18, -.18, .26, -.26):
            h.matrix_world = home_m @ Matrix.Translation((0, d, 0)); bpy.context.view_layer.update(); g, w2 = sweep(h)
            if g > f: f, what, best_m = g, w2, h.matrix_world.copy()
            if f >= 1: break
        h.matrix_world = best_m if f > 0 else home_m; bpy.context.view_layer.update(); fixes.append(f'{h.name[6:]} runs beside the fence')
        for l in leaves: BOX[l.name] = box_of(l.data, l.matrix_world); tree.pop(l.name, None)
    if f >= 1: continue
    if full * f < least and (not room_door or 'planter' in what or showered):       # the cupboard stands too close: move it (or the thing in front) a little
        body = h.parent if not room_door else None; done = False; blocker = s.objects[what]
        for who in ([body] if body else []) + ([blocker] if not is_shell(blocker) and not blocker.parent and not blocker.name.startswith(('Casing', 'PICK', 'KIOSK')) else []):
            ax = who.matrix_world.to_3x3(); side = (ax @ Vector((1, 0, 0))).normalized(); ahead = (ax @ Vector((0, 1, 0))).normalized(); home_m = who.matrix_world.copy(); rest = touching = None
            def hits(m):
                who.matrix_world = m; bpy.context.view_layer.update(); n = 0
                for part in [who] + [c for c in who.children_recursive if c.type == 'MESH']:
                    lo, hi = box_of(part.data, part.matrix_world); b = None
                    for o in VIS:
                        if under(o, who): continue
                        a, z = BOX[o.name]
                        if any(hi[i] - .01 < a[i] or lo[i] + .01 > z[i] for i in range(3)): continue
                        if b is None: b = flats(part, part.matrix_world @ Matrix.Diagonal((.985, .985, .985, 1)))
                        if o.name not in tree: tree[o.name] = flats(o, o.matrix_world)
                        n += bool(b.overlap(tree[o.name]))
                return n
            base = hits(home_m)
            for d in (.06, -.06, .12, -.12, .18, -.18, .25, -.25, .35, -.35) + ((.45, -.45, .55, -.55, .65, -.65, .8, -.8) if showered else ()):
                for dirv in ((side, ahead) if who is blocker and not showered else (side,)):
                    if hits(Matrix.Translation(dirv * d) @ home_m) > base: continue
                    for part in [who] + [c for c in who.children_recursive if c.type == 'MESH']: BOX[part.name] = box_of(part.data, part.matrix_world); tree.pop(part.name, None)
                    g, _ = sweep(h)
                    if g * full >= least: done = True; fixes.append(f'{who.name} moved {abs(d):.2f} m clear of {h.name[6:]}'); f = g; break
                if done: break
            if done: break
            who.matrix_world = home_m; bpy.context.view_layer.update()
            for part in [who] + [c for c in who.children_recursive if c.type == 'MESH']: BOX[part.name] = box_of(part.data, part.matrix_world); tree.pop(part.name, None)
    if showered and full * f < least:                                               # no room for the shower either: the door turns round after all
        h[key_] = -h[key_]; g, w2 = sweep(h)
        if g > f:
            f, what = g, w2; fixes.append(f'{h.name[6:]} now opens the other way')
            for l in leaves: l.data = l.data.copy(); l.data.transform(Matrix.Diagonal((1, -1, 1, 1))); l.data.flip_normals()
        else: h[key_] = -h[key_]
    if f < 1:
        if full * f < least: bad.append(f'{h.name[6:]}: {full * f:.0f} of {full:.0f} ({what})' if key_ == 'open_deg' else f'{h.name[6:]}: {full * f:.2f} m ({what})')
        if full * f >= least * .5: h[key_] = math.copysign(full * f, h[key_]); fixes.append(f'{h.name[6:]} stops at {full * f:.0f} before {what}' if key_ == 'open_deg' else f'{h.name[6:]} slides {full * f:.2f} m')
log('fixed', len(fixes), fixes[:60]); log('STILL BLOCKED', bad); REP['doors fixed'] = fixes; REP['doors blocked'] = bad
# what floats: nothing within 25 mm of it
float_ = []; UP = Vector((0, 0, 1))
bpy.context.view_layer.update(); ALL = {}
for o in VIS:
    if o.parent or is_shell(o) or o.name.startswith(('GARMENT', 'PEG', 'Decal', 'PICK', 'Loose', 'SIGN')): continue
    lo, hi = box_of(o.data, o.matrix_world); near = 9
    for q in VIS:
        if q is o or under(q, o): continue
        a, z = BOX[q.name]
        if any(hi[i] + .03 < a[i] or lo[i] - .03 > z[i] for i in range(3)): continue
        if q.name not in tree: tree[q.name] = flats(q, q.matrix_world)
        vs = o.data.vertices; st_ = max(1, len(vs) // 400)
        for vi in range(0, len(vs), st_):
            h_ = tree[q.name].find_nearest(o.matrix_world @ vs[vi].co, .03)
            if h_[0] is not None: near = min(near, h_[3])
            if near < .012: break
        if near < .012: break
    if near > .025: float_.append((o.name, [round(x, 2) for x in lo], [round(x, 2) for x in hi]))
still = []
for nm, lo, hi in float_:
    o = s.objects[nm]; parts = [o] + [c for c in o.children_recursive if c.type == 'MESH']; best = None; lo, hi = box_of(o.data, o.matrix_world); c = (lo + hi) / 2
    for d in ((0, 0, 1), (0, 0, -1), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)):      # to the nearest wall, ceiling or floor beside it
        d = Vector(d); ax = max(range(3), key=lambda i: abs(d[i])); sg = d[ax]; gaps = []
        for v in o.data.vertices:
            q = o.matrix_world @ v.co
            if (hi[ax] - q[ax] if sg > 0 else q[ax] - lo[ax]) > .03: continue
            for x in VIS:
                if under(x, o): continue
                a, z = BOX[x.name]
                if any((q[i] < a[i] - .001 or q[i] > z[i] + .001) for i in range(3) if i != ax) or (a[ax] > q[ax] + .6 if sg > 0 else z[ax] < q[ax] - .6): continue
                if x.name not in tree: tree[x.name] = flats(x, x.matrix_world)
                k = tree[x.name].ray_cast(q, d, .6)
                if k[0] is not None: gaps.append(k[3])
            if len(gaps) > 40: break
        if gaps and (best is None or min(gaps) < best[0] - .002): best = (min(gaps), d)
    if key(nm) == 'jhula':                                                          # a swing's ropes reach the ceiling
        g = None
        for v in (o.matrix_world @ Vector((x, y, box_of(o.data)[1].z)) for x in (box_of(o.data)[0].x + .05, box_of(o.data)[1].x - .05) for y in (0,)):
            for x in VIS:
                if x is o or not is_shell(x): continue
                if x.name not in tree: tree[x.name] = flats(x, x.matrix_world)
                k = tree[x.name].ray_cast(v, UP, 2.5)
                if k[0] is not None: g = min(g or 9, k[3])
        if g: 
            me = o.data = o.data.copy(); zt = box_of(me)[1].z
            for v in me.vertices:
                if v.co.z > zt - .12: v.co.z += g
            fixes.append(f'{nm} ropes lengthened {g:.2f} m to the ceiling'); continue
    if best and best[0] < .45: o.matrix_world = Matrix.Translation(best[1] * (best[0] - .001)) @ o.matrix_world; fixes.append(f'{nm} moved {best[0]:.2f} m onto its wall, floor or ceiling')
    elif 'Header' in nm or 'sign' in nm.lower():                                    # a sign in mid-air hangs on two rods from the ceiling
        ax = 0 if hi.x - lo.x > hi.y - lo.y else 1; vs, fs = [], []
        for e in (.12, .88):
            q = Vector((c.x, c.y, hi.z - .01)); q[ax] = lo[ax] + (hi[ax] - lo[ax]) * e; up = min((k[3] for x in VIS if is_shell(x) for k in [tree.setdefault(x.name, flats(x, x.matrix_world)).ray_cast(q, UP, 4)] if k[0] is not None), default=None)
            if up is None: continue
            k = len(vs); vs += [(q.x + a * .006, q.y + b * .006, q.z + zz) for zz in (0, up) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; fs += [[k + i, k + (i + 1) % 4, k + 4 + (i + 1) % 4, k + 4 + i] for i in range(4)]
        if vs:
            me = bpy.data.meshes.new('Rods'); me.from_pydata(vs, [], fs); me.uv_layers.new(name='UVMap'); me.materials.append(mat(C((.25, .26, .28), .5, .4))); ro = bpy.data.objects.new(nm + '_rods', me); home.objects.link(ro); VIS.append(ro); BOX[ro.name] = box_of(me); fixes.append(f'{nm} hangs on two rods')
        else: still.append(nm)
    else: still.append(nm)
log('snapped', [f for f in fixes if 'onto' in f or 'ropes' in f]); float_ = [(n,) for n in still]
log('FLOATING', float_); REP['floating'] = [f[0] for f in float_]

# ------------------------------------------------------------------ 5. rust, cracks and damp where they would form
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); E_, W_, N_, S_, UP_, DN_ = (Vector(v) for v in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)))
quads = collections.defaultdict(list); placed = collections.Counter(); taken = []
def lay_(kind, p, d, w, h, on=None, deep=0):
    """One decal along a ray; refused over an edge, over anything proud, or on the wrong surface. Feelers every 1/5 of it."""
    ok, loc, nrm, fi, hit, _ = s.ray_cast(dg, p, d)
    if not ok: return False
    nrm = nrm.normalized(); m = hit.data.materials[hit.data.polygons[fi].material_index].name if fi < len(hit.data.polygons) else ''
    if on and not any(m.startswith('T_' + k) for k in on): return False
    if max(abs(x) for x in nrm) < .999: return False
    flat = abs(nrm.z) > .9; side = Vector((1, 0, 0)) if flat else UP_.cross(nrm).normalized(); up = nrm.cross(side).normalized(); pl = loc.dot(nrm)
    if any((loc - c).length < (w + w2) * .5 and abs(nrm.dot(n2)) > .9 for c, n2, w2 in taken): return False
    for a in (-.49, -.25, 0, .25, .49):
        for b in (-.49, -.25, 0, .25, .49):
            k, l2, *_ = s.ray_cast(dg, loc + side * a * w + up * b * h + nrm * .25, -nrm)
            if not k or abs(l2.dot(nrm) - pl) > .002: return False
    c = loc + nrm * .004; quads[kind].append([c - side * w / 2 - up * h / 2, c + side * w / 2 - up * h / 2, c + side * w / 2 + up * h / 2, c - side * w / 2 + up * h / 2]); taken.append((loc, nrm, w)); placed[kind] += 1; return True
faces = []                                                                         # outside wall faces
for o in live():
    if not is_shell(o): continue
    for p in o.data.polygons:
        if abs(p.normal.z) < .1 and o.data.materials[p.material_index].name == WALL and p.area > .6:
            vs = [o.data.vertices[i].co for i in p.vertices]; faces.append((p.center.copy(), p.normal.copy(), [min(v[i] for v in vs) for i in range(3)], [max(v[i] for v in vs) for i in range(3)], p.area))
area = sum(f[4] for f in faces); bands = [H.z[l] for l in ORDER[2:]]; tops = [z - H.h.get('slab', .15) for z in bands]
def pick(): 
    x = rng.uniform(0, area)
    for f in faces:
        x -= f[4]
        if x <= 0: return f
    return faces[-1]
def spray(kind, count, size, tall, where, on=('Wall',), tries=14):
    n = 0
    for _ in range(int(count * tries)):
        if n >= count: break
        f = pick(); ax = 1 if abs(f[1].x) > .5 else 0; w = size * rng.uniform(.8, 1.2); h = w * tall
        if f[3][ax] - f[2][ax] < w: continue
        u = rng.uniform(f[2][ax] + w / 2, f[3][ax] - w / 2); z = where(f, h)
        if z is None: continue
        p = f[1] * .30 + Vector((f[0].x, u, z) if ax else (u, f[0].y, z)); n += lay_(kind, p, -f[1], w, h, on)
    return n
def below_band(f, h): z = [t for t in tops if f[2][2] < t - h / 2 and f[3][2] > t - h - .05]; return rng.choice(z) - h / 2 - .01 if z else None
def on_band(f, h): z = [t for t in tops if f[2][2] - .4 < t < f[3][2] + .4]; return rng.choice(z) + .075 if z else None
anywhere = lambda f, h: rng.uniform(f[2][2] + h / 2, f[3][2] - h / 2) if f[3][2] - f[2][2] > h else None
foot = lambda f, h: f[2][2] + h / 2 + .005 if f[2][2] < GROUND + .1 else None
if CFG.get('civic'): area *= .55                                                    # a kept public building weathers less
spray('RustRunoff', area / 42, .68, 1, below_band); spray('CrackStepped', area / 85, 1.0, 1, anywhere); spray('CrackHairline', area / 75, .85, 1, anywhere); spray('CrackCrazing', area / 160, .75, 1, anywhere)
spray('DampRising', area / 60, 1.15, .5, foot); spray('DampLeak', area / 170, .85, 1, below_band); spray('RustFreckles', area / 150, .7, 1, foot)
spray('RustFlaking', area / 32, .19, .62, on_band, ('Band', 'BandRust')); spray('CrackHairline', area / 190, .14, 1, on_band, ('Band', 'BandRust'))
for lv in LAY['levels']:
    for r in lv['rooms']:
        x0, y0, x1, y1 = r['rect']; a = (x1 - x0) * (y1 - y0); z = H.z[lv['id']]; spot = lambda m=.5: (rng.uniform(x0 + min(m, (x1 - x0) / 2.1), x1 - min(m, (x1 - x0) / 2.1)), rng.uniform(y0 + min(m, (y1 - y0) / 2.1), y1 - min(m, (y1 - y0) / 2.1)))
        if r['kind'] == 'terrace':
            for _ in range(int(a / 14 + rng.random())):
                for t in range(6):
                    if lay_(rng.choice(('CrackHairline', 'CrackCrazing', 'CrackStepped', 'RustFreckles')), Vector((*spot(.7), z + .6)), DN_, rng.uniform(.9, 1.3), rng.uniform(.9, 1.3), ('Terracotta', 'Limewash')): break
        if r['kind'] == 'covered':
            for _ in range(int(a / 5 + rng.random())):
                for t in range(6):
                    if lay_(rng.choice(('CrackStepped', 'DampLeak', 'RustFreckles', 'CrackHairline', 'RustFreckles')), Vector((*spot(.45), z + 1.6)), UP_, *[rng.uniform(.65, .95)] * 2, ('Band', 'BandRust')): break
        if r['kind'] in ('stair', 'service', 'circulation', 'wet') and not CFG.get('civic') or r['kind'] == 'stair':
            for _ in range(2 if r['kind'] == 'stair' else 1):
                for t in range(8):
                    d = rng.choice((E_, W_, N_, S_)); kind = rng.choice(('CrackHairline', 'CrackCrazing', 'DampLeak' if r['kind'] == 'wet' else 'CrackHairline'))
                    if lay_(kind, Vector((*spot(.6), z + rng.uniform(1.75, 2.3))), d, .7, .7, ('Paint',)): break
        if r['kind'] in ('room', 'service') and rng.random() < .30:                 # a little life indoors, never on a patterned wall
            for t in range(8):
                if lay_(rng.choice(('CrackHairline', 'CrackCrazing')), Vector((*spot(.7), z + rng.uniform(1.8, 2.35))), rng.choice((E_, W_, N_, S_)), .65, .65, ('Paint',)): break
for o in [o for o in live() if key(o.name) in ('water_tank', 'tank', 'ac_unit', 'ac', 'awg_unit')]:       # a run of rust below a tank's foot or a cooling unit
    lo, hi = box_of(o.data, o.matrix_world); c = (lo + hi) / 2
    for d in (N_, S_, E_, W_):
        if lay_('RustRunoff', Vector((c.x, c.y, lo.z - .45)) - d * 1.2, d, .6, .6, ('Wall',)): break
for kind, qs in quads.items():
    me = bpy.data.meshes.new('Decal_' + kind); me.from_pydata([v for q in qs for v in q], [], [[4 * i + k for k in range(4)] for i in range(len(qs))]); me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        put(me, p, 'Decal_' + kind)
        for i, uv in zip(p.loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))): me.uv_layers.active.data[i].uv = uv
    o = bpy.data.objects.new('Decal_' + kind, me); home.objects.link(o)
log('weathering', dict(placed)); REP['weathering'] = dict(placed)

# ------------------------------------------------------------------ done
bpy.context.view_layer.update(); left = sorted({m.name for o in live() for m in o.data.materials if m and not (m.name[:2] in ('C_', 'T_', 'A_') or m.name == 'Set_Glass' or m.name.startswith('Decal_'))}); log('UNKNOWN MATERIALS', left)
bpy.ops.outliner.orphans_purge(do_recursive=True)
REP['after'] = dict(triangles=tris(), objects=len(live()), materials=len({m.name for o in live() for m in o.data.materials})); log('after', REP['after'])
(OUT / f'{ID}.json').write_text(json.dumps(dict(report=REP, picks=picks, shop=shop, front=front, plot=LAY['plot']), indent=1))
bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f'{ID}.blend'), compress=True)
log('DONE', ID)
