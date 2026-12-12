"""Exports the Kesar kirana shopping prototype (his brief 2026-12-09: one playable kirana with self-checkout, one
resident-owned TV for the household-theft test; Unity import approved for these test pieces only).

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/export_kirana_proto.py -- Assets/FPSKit_Generated/KiranaProto/Source

Opens the approved D Shop-House with the Patel family home and the kirana_a fit-out
(KesarBuildingSet_v1/HOMES/D_home_patel_kirana) and, beside it to the east, the approved closed shop
(FITOUTS/D_ShopHouse_closed_a). Never saves either .blend. Writes into the (git-ignored) output folder:
- KiranaProto.fbx (textures embedded):
  - both buildings as reviewed; door leaves posed open, the plan's collision boxes as COL_ meshes (shut-door boxes
    dropped: the posed leaves collide), the street context dropped so the kirana's west wall stands free (the
    exterior-wall test);
  - the kirana's "care" rack (wall_w2, on the west wall) rebuilt with the same parameters and seed, except one bay at
    chest height: four single LUMA neem soap bars and two VARA tea cartons as their own objects (PICK_soap_1..4,
    PICK_tea_1..2), the rest of that shelf stocked as before;
  - a self-checkout kiosk on the shop's east wall (KIOSK_body, KIOSK_screen; the card reader is the library's
    payment_tile) facing the customer aisle;
  - PICK_closed_soap: one soap bar on a crate just behind the closed neighbour's shutter, plus COL_closed_shutter;
  - PICK_tv: the Patel family's wall TV in the first-floor living room; PICK_tiffin: a steel tiffin on their dining
    table that belongs to the player (the "retrieving my own item" case);
  - VOL_* boxes (Unity reads their bounds and drops the renderers): VOL_shop_* the kirana's inside (shop, store, shop
    WC), VOL_access_<target>: where the player's feet must be to use a target (the customer side);
  - KP_Spawn: the street in front of the kirana, facing it.
- kirana_proto.json: the object names and what each is, for FPSKitKiranaProto.
"""
import json
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library as IL  # noqa: E402
import interior_library_set as S  # noqa: E402
import interior_library_shop as SH  # noqa: E402
from interior_library import Mesh  # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = Path(argv[0]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
REPO = Path(__file__).resolve().parents[2]
HOME = REPO / 'BuildingApproval/KesarBuildingSet_v1/HOMES/D_home_patel_kirana/MODEL/home_patel_kirana.blend'
CLOSED = REPO / 'BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse_closed_a/MODEL/ShopHouse_closed_a.blend'
# the inspection walkthrough (2026-12-09) passes the finishing-pass copies and asks for the sites cut to their plots;
# without these options the export is exactly the approved v3 one
if '--home' in argv:
    HOME = Path(argv[argv.index('--home') + 1]).resolve()
if '--closed' in argv:
    CLOSED = Path(argv[argv.index('--closed') + 1]).resolve()
CLIP = '--clip' in argv
NB_DX = 6.24                      # the closed shop's plot, east of the kirana (plots are 6.24 m wide)
GF = 0.45                         # ground-floor finished level

bpy.ops.wm.open_mainfile(filepath=str(HOME))
SC = bpy.context.scene
DROP = ('00_Module_Library', '14b_Routes', '14c_Anchors', '15_Review_Cameras', '16_Context')
keep = set()


def link(o, coll=None):
    (coll or SC.collection).objects.link(o)
    keep.add(o)
    return o


def mesh_obj(name, M, mw):
    me = M.build(name)
    o = bpy.data.objects.new(name, me)
    o.matrix_world = mw
    return link(o)


def box_mesh(name, b):
    """A plain box (marker volume or collider), world coordinates."""
    x0, y0, z0, x1, y1, z1 = b
    me = bpy.data.meshes.new(name)
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (3, 0, 4, 7), (1, 2, 6, 5)]
    me.from_pydata(v, [], f)
    return link(bpy.data.objects.new(name, me))


def empty(name, loc, rz=0.0):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    e.rotation_euler = (0, 0, rz)
    return link(e)


# ---------------------------------------------------------------------- the home + kirana, as reviewed
opened = 0
for o in bpy.data.objects:
    if o.name.startswith('HINGE_') and not o.get('normally_shut'):
        o.rotation_euler.z += math.radians(o['open_deg'])
        opened += 1
for c in bpy.data.collections:
    if c.name in DROP:
        continue
    for o in c.objects:
        if o.type == 'MESH' and o.name.startswith('COL_') and o.name.endswith('_door'):
            continue
        if o.type in ('MESH', 'EMPTY'):
            keep.add(o)

# ---------------------------------------------------------------------- the customer-side racks: front facings sellable
# Each rack is rebuilt with its approved parameters and seed (the same draws in the same order). Every front facing a
# customer sees becomes its own object, one unit, so it can be picked and removed; the depth of stock behind stays one
# grouped mesh per rack (his brief 2026-12-09, second round). Second layers stacked on small packs are left out of the
# split racks (a lifted bottom unit would leave one floating). The care rack keeps the soap bay of the first round.
import re  # noqa: E402
_ATL = (Path(__file__).resolve().parent / 'shop_atlas.py').read_text(encoding='utf-8')
PNAME = {m[0]: f'{m[1].title()} {m[2]}' for m in re.findall(r"\('(\w+)', '([^']*)', '([^']*)'", _ATL)}
PRICE_BY_CAT = {'staples': 65, 'oil': 180, 'tea': 60, 'care': 45, 'snack': 20, 'spice': 55, 'misc': 15, 'drinks': 30, 'bulk': 240}
PRICE = {'soap_luma': 40, 'soap_aroha': 45, 'paste_danta': 55, 'shampoo_kesh': 90, 'det_shubh': 70, 'det_nila': 65, 'oil_kesar': 210,
         'oil_sabar': 170, 'ghee_shuddh': 320, 'oil_hair': 75, 'rice_narmada': 90, 'atta_sabar': 70, 'sugar_tovan': 48, 'salt_ran': 25,
         'dal_toor': 135, 'poha': 45, 'besan': 60, 'jaggery': 55, 'tea_vara': 60, 'tea_himra': 85, 'milk_dhenu': 35, 'bisc_mohan': 10,
         'bisc_luma': 20, 'rusk_khari': 30, 'snack_chevdo': 25, 'snack_gathiya': 25, 'noodle_vroom': 15, 'papad': 40, 'match_dipak': 2,
         'agarbatti': 30, 'candle_jyot': 20, 'cell_ura': 25, 'cell_ura2': 40, 'watertab': 35, 'cola_basin': 30, 'lemon_nimbu': 25,
         'masala_tovan': 60, 'masala_haldi': 35, 'chilli_lal': 40, 'pickle': 80}
SOAP_W, SOAP_H, SOAP_D = 0.10, 0.07, 0.065
TEA_W, TEA_H, TEA_D = 0.10, 0.17, 0.07
BAY_K = 2                         # care rack: third shelf from the top, base 1.20 m, the storyboard's chest height
SOAP_X = [0.02 + i * 0.112 for i in range(4)]          # slot left edges, rack-local x
TEA_X = [0.48 + i * 0.112 for i in range(2)]
BAY_GAP = (0.0, 0.71)
FRONTS = []                       # (rack key, shelf, index, pid, cat, Mesh in rack-local coordinates)


def split_row(M, fronts, rng, x0, x1, y0, y1, z, hmax, cat, fill, tidy):
    """SH._stock_row for lod0, draw for draw, regrouped by column: each front facing is its own unit (a Mesh), and the
    depth of stock behind it is that column's own block, built about its back centre so it can shorten toward the back
    as units are taken. A column holds 1 + however many packs fit behind the front one (capped at 6), so what looks
    available on the shelf is exactly what the stock record holds. fronts gets (pid, cat, front, rear|None, rear_origin,
    capacity, run)."""
    shape, prods = SH.CATS[cat]
    w0, h0, d0 = SH.SHAPES[shape]
    x = x0 + 0.01
    run = 0
    while x < x1 - w0 * 0.9:
        pid = 'pack_' + rng.choice(prods)
        sc = rng.uniform(0.85, 1.15)
        w, h, dd = w0 * sc, min(hmax, h0 * rng.uniform(0.85, 1.15)), d0
        n = rng.choice([1, 2, 2, 3, 3, 4])
        span = min(n * w, x1 - x - 0.01)
        n = max(1, int(span / w + 1e-6)); span = n * w
        if span < w * 0.9:
            break
        if rng.random() > fill:
            x += span + 0.02; continue
        yj = (1 - tidy) * rng.uniform(0.0, 0.04)
        yf = y0 + 0.01 + yj
        run += 1
        round_pack = shape in ('bottle', 'tin')
        depth = 2 * w * 0.45 if round_pack else dd
        back_from = yf + depth + 0.006
        behind = max(0, min(5, int((y1 - back_from) / (depth + 0.004))))
        rh = h * (0.7 if round_pack else rng.uniform(0.8, 1.0))
        for j in range(n):
            a = x + w * j; b = a + w; cx = (a + b) / 2
            F = Mesh()
            if round_pack:
                r = w * 0.45; f0 = len(F.f)
                prof = [(r, 0.0), (r, h * 0.7), (r * 0.45, h * 0.85), (r * 0.4, h)] if shape == 'bottle' else [(r, 0.0), (r, h)]
                SH.lathe(F, S.tint('pack_white'), (cx, yf + r, z), prof, sides=8)
                SH.wrap_cell(F, f0, pid, 0.0, h * 0.7 if shape == 'bottle' else h)
            else:
                SH.label_box(F, pid, (a + 0.003, yf, z, b - 0.003, min(y1, yf + dd), z + h), skip=())   # closed: seen from below, no hollow
            R = []                             # the packs behind, one mesh each, front to back
            for k in range(behind):
                B = Mesh(); yb = back_from + k * (depth + 0.004)
                if round_pack:
                    r = w * 0.45; f0 = len(B.f)
                    prof = [(r, 0.0), (r, h * 0.7), (r * 0.45, h * 0.85), (r * 0.4, h)] if shape == 'bottle' else [(r, 0.0), (r, h)]
                    SH.lathe(B, S.tint('pack_white'), (cx, yb + r, z), prof, sides=8)
                    SH.wrap_cell(B, f0, pid, 0.0, h * 0.7 if shape == 'bottle' else h)
                else:
                    SH.label_box(B, pid, (a + 0.003, yb, z, b - 0.003, min(y1, yb + dd), z + h), skip=())
                R.append(B)
            fronts.append((pid, cat, F, R, None, 1 + behind, run))
        if shape == 'small' and rng.random() < 0.4 and hmax > 2 * h:
            pass                                                   # the stacked second layer: left out (no floating packs)
        x += span + rng.uniform(0.004, 0.02 + (1 - tidy) * 0.03)


def split_rack(obj_name, key, plan, variant, bay=False, width=1.8, depth=0.45, height=2.4, finish='sheesham_teak', shelves=6,
               fill=0.9, tidy=0.8, wear=0.2):
    rk = bpy.data.objects[obj_name]
    M = Mesh(); W, D = width / 2, depth / 2
    rng = random.Random(1000 + variant)
    wd = S.wood(finish, wear)
    for x in (-W, W - 0.025):
        S.box(M, wd, (x, -D, 0, x + 0.025, D, height), skip=('bottom',))
    S.box(M, wd, (-W, D - 0.012, 0, W, D, height), skip=('bottom', '+y'))
    zs = [0.06 + k * (height - 0.12) / shelves for k in range(shelves + 1)]
    for z in zs:
        S.box(M, wd, (-W + 0.025, -D, z - 0.022, W - 0.025, D - 0.012, z), skip=('bottom',) if z > 0.1 else ())
        if z > 0.1 and z < zs[-1] - 0.01:
            S.box(M, S.tint('black_rubber'), (-W + 0.025, -D - 0.004, z - 0.03, W - 0.025, -D, z), skip=('bottom', 'top', '+y'))
    bay_z = None
    for k, (a, b) in enumerate(reversed(list(zip(zs[:-1], zs[1:])))):
        cat = SH.PLANS[plan][k % len(SH.PLANS[plan])]
        f = fill * rng.uniform(0.9, 1.0)
        fr = []
        if bay and k == BAY_K:
            split_row(Mesh(), [], rng, -W + 0.03, W - 0.03, -D + 0.015, D - 0.015, a, b - a - 0.04, cat, f, tidy)   # same draws
            r2 = random.Random(77)
            split_row(M, fr, r2, -W + 0.03, BAY_GAP[0] - 0.01, -D + 0.015, D - 0.015, a, b - a - 0.04, cat, f, tidy)
            split_row(M, fr, r2, BAY_GAP[1] + 0.01, W - 0.03, -D + 0.015, D - 0.015, a, b - a - 0.04, cat, f, tidy)
            bay_z = a
        else:
            split_row(M, fr, rng, -W + 0.03, W - 0.03, -D + 0.015, D - 0.015, a, b - a - 0.04, cat, f, tidy)
        for i, (pid, c, F, R, ro, cap, run) in enumerate(fr):
            FRONTS.append((key, k + 1, i + 1, pid, c, F, R, ro, cap, run, rk.matrix_world.copy(), -D))
    old = rk.data
    rk.data = M.build(f'LIB_kirana_rack_{key}_proto')
    rk.name = obj_name + '_proto'
    if old.users == 0:
        bpy.data.meshes.remove(old)
    return rk.matrix_world.copy(), bay_z, -D


RACK_MW, BAY_Z, FRONT_Y = split_rack('GF_kirana_rack_17', 'care', 'care', 1, bay=True)
split_rack('GF_kirana_rack_16', 'staples', 'staples', 0)
split_rack('GF_kirana_rack_18', 'snacks', 'snacks', 2)

PICKS = []


def pack_obj(name, pid, w, h, d, local_x, kind, label, item, extra=None):
    """One sellable unit: its own mesh, origin at its bottom-front centre, standing on the bay shelf."""
    M = Mesh()
    SH.label_box(M, pid, (-w / 2 + 0.003, 0.0, 0.0, w / 2 - 0.003, d, h), skip=('bottom',))
    mw = RACK_MW @ Matrix.Translation((local_x + w / 2, FRONT_Y + 0.012, BAY_Z))
    o = mesh_obj(name, M, mw)
    PICKS.append(dict(object=name, kind=kind, label=label, item=item, **(extra or {})))
    return o


for key, shelf, i, pid, cat, F, R, ro, cap, run, mw, front_y in FRONTS:
    pk = pid[5:]
    name = f'PICK_{key}_s{shelf}_{i:02d}'
    mesh_obj(name, F, mw)
    for k, B in enumerate(R):
        mesh_obj(f'{name}_b{k + 1}', B, mw)
    PICKS.append(dict(object=name, kind='shelf_slot', label=PNAME.get(pk, pk), name=PNAME.get(pk, pk), item=pk, price=PRICE.get(pk, PRICE_BY_CAT[cat]),
                      access='VOL_access_kirana_racks', shop='kirana', rack=key, shelf=shelf, capacity=cap, run=run,
                      rear=','.join(f'{name}_b{k + 1}' for k in range(len(R)))))

for i, x in enumerate(SOAP_X):
    pack_obj(f'PICK_soap_{i + 1}', 'pack_soap_luma', SOAP_W, SOAP_H, SOAP_D, x, 'shelf_slot', 'soap', 'soap_luma',
             dict(access='VOL_access_kirana_racks', shop='kirana', price=40, rack='care', shelf=3, name=PNAME['soap_luma']))
for i, x in enumerate(TEA_X):
    pack_obj(f'PICK_tea_{i + 1}', 'pack_tea_vara', TEA_W, TEA_H, TEA_D, x, 'shelf_slot', 'Vara Chai tea', 'tea_vara',
             dict(access='VOL_access_kirana_racks', shop='kirana', price=60, rack='care', shelf=3, name=PNAME['tea_vara']))

# ---------------------------------------------------------------------- the self-checkout kiosk (east wall, faces the aisle)
KIOSK_MW = Matrix.Translation((0.54, 4.35, GF)) @ Matrix.Rotation(math.radians(-90), 4, 'Z')    # local -y faces world -x
K = Mesh()
dark, light = S.tint('steel_dark'), S.tint('steel')
S.box(K, dark, (-0.17, -0.26, 0.0, 0.17, 0.0, 0.05), skip=('bottom',))                   # plinth
S.box(K, light, (-0.12, -0.2, 0.05, 0.12, -0.02, 0.92), skip=('bottom',))                # column
S.box(K, dark, (-0.26, -0.3, 0.92, 0.26, -0.02, 0.98), skip=())                         # ledge (card reader, bagging)
S.box(K, dark, (-0.24, -0.12, 1.0, 0.24, -0.02, 1.42), skip=())                         # screen housing
S.box(K, S.tint('tin_yellow'), (-0.1, -0.125, 1.38, 0.1, -0.12, 1.40), skip=())              # the shop's amber status bar
mesh_obj('KIOSK_body', K, KIOSK_MW)
SCR = Mesh()
S.box(SCR, light, (-0.21, -0.128, 1.04, 0.21, -0.12, 1.36), skip=('+y',))
mesh_obj('KIOSK_screen', SCR, KIOSK_MW)
tile, _ = S.make('payment_tile', 'LIB_payment_tile_proto')
o = bpy.data.objects.new('KIOSK_card_reader', tile)
o.matrix_world = KIOSK_MW @ Matrix.Translation((0.17, -0.2, 0.98))
link(o)
PICKS.append(dict(object='KIOSK_screen', kind='checkout', label='Use self-checkout', access='VOL_access_checkout', shop='kirana'))

# ---------------------------------------------------------------------- the drinks fridge (replaces the visi-cooler block)
# The approved cooler is one sealed mesh. In its place, at the same spot and turn: an open cabinet with a white liner and
# wire shelves, a lit sign panel, and a door hung on two hinges (FRIDGE_door: an empty at the hinge line) carrying a
# glass pane of its own (FRIDGE_glass, kept separate for a later breakage phase), its frame, a black gasket and a
# handle. Behind the glass: BASIN cola bottles, NIMBU lemon bottles and cola cans, each its own unit. The plan's
# furniture collision box for the cooler is cut out (it would wall off the drinks); the cabinet and door collide instead.
cool = bpy.data.objects['GF_visi_cooler_15']
CMW = cool.matrix_world.copy()
keep.discard(cool)
cool.hide_set(True); cool.hide_render = True
lo, hi = [min(v[i] for v in [CMW @ Vector(c) for c in cool.bound_box]) for i in range(3)], [max(v[i] for v in [CMW @ Vector(c) for c in cool.bound_box]) for i in range(3)]
import bmesh  # noqa: E402
colf = bpy.data.objects['COL_gf_furniture']
bm = bmesh.new(); bm.from_mesh(colf.data)
gone = [v for v in bm.verts if all(lo[i] - 0.03 <= (colf.matrix_world @ v.co)[i] <= hi[i] + 0.03 for i in range(2))]
bmesh.ops.delete(bm, geom=gone, context='VERTS'); bm.to_mesh(colf.data); bm.free()
FW, FD, FH = 0.6, 0.6, 1.85
W2, D2 = FW / 2, FD / 2
body_c, liner, wire, rub, steel = S.tint('sign_red', 0.1), S.tint('enamel_white'), S.tint('steel'), S.tint('black_rubber'), S.tint('steel_dark')
B = Mesh()
S.box(B, body_c, (-W2, -D2 + 0.04, 0.0, -W2 + 0.03, D2, FH), skip=('bottom',))            # side walls, back, top, base
S.box(B, body_c, (W2 - 0.03, -D2 + 0.04, 0.0, W2, D2, FH), skip=('bottom',))
S.box(B, body_c, (-W2, D2 - 0.04, 0.0, W2, D2, FH), skip=('bottom',))
S.box(B, body_c, (-W2, -D2 + 0.04, FH - 0.32, W2, D2, FH), skip=())
S.box(B, body_c, (-W2, -D2 + 0.04, 0.0, W2, D2, 0.14), skip=('bottom',))
S.box(B, liner, (-W2 + 0.03, D2 - 0.045, 0.14, W2 - 0.03, D2 - 0.04, FH - 0.32), skip=('+y',))   # white liner
S.box(B, liner, (-W2 + 0.03, -D2 + 0.04, 0.14, -W2 + 0.035, D2 - 0.04, FH - 0.32), skip=('-x',))
S.box(B, liner, (W2 - 0.035, -D2 + 0.04, 0.14, W2 - 0.03, D2 - 0.04, FH - 0.32), skip=('+x',))
SHELF_Z = [0.15, 0.49, 0.83, 1.17]
for z in SHELF_Z[1:]:
    S.box(B, wire, (-W2 + 0.035, -D2 + 0.06, z - 0.012, W2 - 0.035, D2 - 0.045, z), skip=())
S.box(B, rub, (-W2, -D2 + 0.02, 0.0, W2, -D2 + 0.04, 0.12), skip=('bottom',))               # kick plate
for hz in (0.3, FH - 0.5):                                                                  # hinges, on the cabinet side
    S.cyl(B, steel, -W2 + 0.012, -D2 + 0.012, hz, hz + 0.07, 0.011, sides=8)
mesh_obj('FRIDGE_body', B, CMW)
SG = Mesh()
S.box(SG, S.tint('sign_white'), (-W2 + 0.04, -D2 + 0.036, FH - 0.29, W2 - 0.04, -D2 + 0.04, FH - 0.04), skip=('+y',))
mesh_obj('FRIDGE_sign', SG, CMW)

hinge = empty('FRIDGE_door', tuple(CMW @ Vector((-W2 + 0.012, -D2 + 0.012, 0.0))))
hinge.rotation_euler = CMW.to_euler()
bpy.context.view_layer.update()


def door_part(name, M):
    o = mesh_obj(name, M, CMW)
    o.parent = hinge
    o.matrix_parent_inverse = hinge.matrix_world.inverted()
    return o


GZ0, GZ1 = 0.16, FH - 0.34
FR = Mesh()                                                     # aluminium frame round the glass
S.box(FR, steel, (-W2 + 0.01, -D2 - 0.002, GZ0 - 0.03, W2 - 0.01, -D2 + 0.03, GZ0), skip=())
S.box(FR, steel, (-W2 + 0.01, -D2 - 0.002, GZ1, W2 - 0.01, -D2 + 0.03, GZ1 + 0.03), skip=())
S.box(FR, steel, (-W2 + 0.01, -D2 - 0.002, GZ0, -W2 + 0.045, -D2 + 0.03, GZ1), skip=())
S.box(FR, steel, (W2 - 0.045, -D2 - 0.002, GZ0, W2 - 0.01, -D2 + 0.03, GZ1), skip=())
door_part('FRIDGE_frame', FR)
GK = Mesh()                                                     # black gasket behind the frame
for bx in ((-W2 + 0.006, -D2 + 0.03, GZ0 - 0.035, W2 - 0.006, -D2 + 0.04, GZ0 - 0.02),
           (-W2 + 0.006, -D2 + 0.03, GZ1 + 0.02, W2 - 0.006, -D2 + 0.04, GZ1 + 0.035),
           (-W2 + 0.006, -D2 + 0.03, GZ0 - 0.02, -W2 + 0.02, -D2 + 0.04, GZ1 + 0.02),
           (W2 - 0.02, -D2 + 0.03, GZ0 - 0.02, W2 - 0.006, -D2 + 0.04, GZ1 + 0.02)):
    S.box(GK, rub, bx, skip=())
door_part('FRIDGE_gasket', GK)
GL = Mesh()
S.box(GL, S.tint('glass_clear'), (-W2 + 0.045, -D2 + 0.01, GZ0, W2 - 0.045, -D2 + 0.016, GZ1), skip=())
door_part('FRIDGE_glass', GL)
HD = Mesh()
S.box(HD, steel, (W2 - 0.085, -D2 - 0.045, 0.75, W2 - 0.065, -D2 - 0.025, 1.25), skip=())
S.box(HD, steel, (W2 - 0.085, -D2 - 0.025, 0.75, W2 - 0.065, -D2 - 0.002, 0.78), skip=())
S.box(HD, steel, (W2 - 0.085, -D2 - 0.025, 1.22, W2 - 0.065, -D2 - 0.002, 1.25), skip=())
door_part('FRIDGE_handle', HD)

# the drinks, each its own unit, labels from the shop atlas (fictional brands)
DRINKS = [('cola_basin', 'bottle', 'Basin Fizz cola 500 ml', 30), ('lemon_nimbu', 'bottle', 'Nimbu lemon soda 500 ml', 25), ('cola_basin', 'can', 'Basin Fizz cola can', 20)]
rowdef = [(SHELF_Z[0], 0), (SHELF_Z[1], 1), (SHELF_Z[2], 0), (SHELF_Z[3], 2)]
for row, (zb, kind_i) in enumerate(rowdef):
    pk, shape, dname, price = DRINKS[kind_i]
    n = 5 if shape == 'bottle' else 6
    pitch = (FW - 0.1) / n
    for j in range(n):
        cx = -W2 + 0.05 + pitch * (j + 0.5)
        M = Mesh(); f0 = len(M.f)
        if shape == 'bottle':
            r, h = 0.034, 0.27
            prof = [(r * 0.85, 0.0), (r, 0.02), (r, h * 0.55), (r * 0.55, h * 0.78), (r * 0.36, h * 0.92), (r * 0.36, h)]
            SH.lathe(M, S.tint('pack_white'), (cx, -D2 + 0.11, zb), prof, sides=10)
            SH.wrap_cell(M, f0, 'pack_' + pk, 0.02, h * 0.55)
            S.cyl(M, S.tint('sign_red' if 'cola' in pk else 'jar_green'), cx, -D2 + 0.11, zb + h, zb + h + 0.014, r * 0.4, sides=8)
        else:
            r, h = 0.033, 0.125
            SH.lathe(M, S.tint('pack_white'), (cx, -D2 + 0.1, zb), [(r * 0.9, 0.0), (r, 0.01), (r, h - 0.012), (r * 0.85, h)], sides=10)
            SH.wrap_cell(M, f0, 'pack_' + pk, 0.01, h - 0.012)
            S.cyl(M, steel, cx, -D2 + 0.1, zb + h, zb + h + 0.002, r * 0.85, sides=10)
        name = f'PICK_fridge_r{row + 1}_{j + 1:02d}'
        mesh_obj(name, M, CMW)
        item = pk + ('_can' if shape == 'can' else '_500')
        PICKS.append(dict(object=name, kind='shelf_slot', label=dname, name=dname, item=item, price=price, access='VOL_access_fridge',
                          shop='kirana', rack='fridge', shelf=row + 1, capacity=1, run=1, rear=''))
PICKS.append(dict(object='FRIDGE_glass', kind='door', label='fridge door', access='VOL_access_fridge', shop='kirana'))

# ---------------------------------------------------------------------- home storage (his brief 2026-12-11, --home-storage)
# The kitchen's single fridge becomes a usable one: the same place and turn, a carcass with a white liner and two wire
# shelves, an opaque door on a hinge (HFRIDGE_door: an empty at the hinge line; HFRIDGE_leaf the solid slab,
# HFRIDGE_panel its front skin, the pick), and six slot anchors (HFRIDGE_slot_k) where stored items stand. The plan's
# furniture box for the fridge is cut out; the carcass and the closed door collide instead.
HOME_STORAGE = '--home-storage' in argv
if HOME_STORAGE:
    hf = bpy.data.objects['FF_fridge_single_14']
    HMW = hf.matrix_world.copy()
    keep.discard(hf)
    hf.hide_set(True); hf.hide_render = True
    hlo = [min(v[i] for v in [HMW @ Vector(c) for c in hf.bound_box]) for i in range(3)]
    hhi = [max(v[i] for v in [HMW @ Vector(c) for c in hf.bound_box]) for i in range(3)]
    colff = bpy.data.objects['COL_ff_furniture']
    bm = bmesh.new(); bm.from_mesh(colff.data)
    # the plan's box is 0.70 x 0.70 x 1.80 about the same centre (the model is 0.60 x 0.65 x 1.50): cut it whole, on this floor only
    gone = [v for v in bm.verts if all(hlo[i] - 0.1 <= (colff.matrix_world @ v.co)[i] <= hhi[i] + 0.1 for i in range(2))
            and hlo[2] - 0.2 <= (colff.matrix_world @ v.co)[2] <= hlo[2] + 2.2]
    print('HOME FRIDGE plan box verts cut', len(gone))
    bmesh.ops.delete(bm, geom=gone, context='VERTS'); bm.to_mesh(colff.data); bm.free()
    HW, HD_, HH = 0.6, 0.65, 1.5
    hw, hd = HW / 2, HD_ / 2
    enamel, hliner, hwire = S.tint('enamel_white'), S.tint('enamel_white', 0.05), S.tint('steel')
    HB = Mesh()
    S.box(HB, enamel, (-hw, -hd + 0.05, 0.0, -hw + 0.03, hd, HH), skip=('bottom',))
    S.box(HB, enamel, (hw - 0.03, -hd + 0.05, 0.0, hw, hd, HH), skip=('bottom',))
    S.box(HB, enamel, (-hw, hd - 0.04, 0.0, hw, hd, HH), skip=('bottom',))
    S.box(HB, enamel, (-hw, -hd + 0.05, HH - 0.04, hw, hd, HH), skip=())
    S.box(HB, enamel, (-hw, -hd + 0.05, 0.0, hw, hd, 0.12), skip=('bottom',))
    S.box(HB, hliner, (-hw + 0.03, hd - 0.045, 0.12, hw - 0.03, hd - 0.04, HH - 0.04), skip=('+y',))
    HSHELF = [0.12, 0.62, 1.04]
    for z in HSHELF[1:]:
        S.box(HB, hwire, (-hw + 0.03, -hd + 0.07, z - 0.012, hw - 0.03, hd - 0.045, z), skip=())
    mesh_obj('HFRIDGE_body', HB, HMW)
    hh = empty('HFRIDGE_door', tuple(HMW @ Vector((-hw + 0.012, -hd + 0.012, 0.0))))
    hh.rotation_euler = HMW.to_euler()
    bpy.context.view_layer.update()

    def hdoor_part(name, M):
        o = mesh_obj(name, M, HMW)
        o.parent = hh
        o.matrix_parent_inverse = hh.matrix_world.inverted()
        return o
    LF = Mesh()
    S.box(LF, enamel, (-hw + 0.005, -hd, 0.01, hw - 0.005, -hd + 0.045, HH - 0.01), skip=())
    S.box(LF, S.tint('steel_dark'), (hw - 0.07, -hd - 0.035, 0.85, hw - 0.05, -hd, 1.3), skip=())
    hdoor_part('HFRIDGE_leaf', LF)
    PN = Mesh()
    S.box(PN, enamel, (-hw + 0.02, -hd - 0.004, 0.03, hw - 0.02, -hd, HH - 0.03), skip=('+y',))
    hdoor_part('HFRIDGE_panel', PN)
    IN = Mesh()                                                 # the cavity (aim box; its renderer is switched off in Unity)
    S.box(IN, hliner, (-hw + 0.04, -hd + 0.06, 0.13, hw - 0.04, hd - 0.05, HH - 0.05), skip=())
    mesh_obj('HFRIDGE_inside', IN, HMW)
    slots = []
    for zi, z in enumerate(HSHELF[:2]):
        for xi in range(3):
            nm = f'HFRIDGE_slot_{zi * 3 + xi}'
            e = empty(nm, tuple(HMW @ Vector((-hw + 0.1 + xi * 0.2, -hd + 0.16, z + 0.002))))
            slots.append(nm)
    PICKS.append(dict(object='HFRIDGE_panel', kind='door', label='kitchen fridge door', access='VOL_access_home_fridge', shop='',
                      hinge='HFRIDGE_door', door_id='home.kesar.d01.patel/kitchen_fridge/door'))
    PICKS.append(dict(object='HFRIDGE_inside', kind='storage', label='kitchen fridge', access='VOL_access_home_fridge',
                      place='home.kesar.d01.patel/kitchen_fridge', home='home.kesar.d01.patel', storage_kind='fridge',
                      door_id='home.kesar.d01.patel/kitchen_fridge/door', slots=slots, accepts=['drink', 'dairy', 'food']))

# ---------------------------------------------------------------------- the household: the Patel family's TV, the player's tiffin
for src, name, kind, label, item, owner in (
        ('FF_tv_wall_04', 'PICK_tv', 'household', 'TV', 'tv_wall_43', 'resident.kesar.d01.patel_family'),
        ('FF_PROP_tiffin_steel_06', 'PICK_tiffin', 'household', 'your tiffin', 'tiffin_steel', 'player')):
    ob = bpy.data.objects[src]
    ob.name = name
    PICKS.append(dict(object=name, kind=kind, label=label, item=item, owner=owner, access='VOL_access_patel_living',
                      place='home.kesar.d01.patel'))

# ---------------------------------------------------------------------- the closed neighbour (east), shutter down
before = set(bpy.data.objects)
with bpy.data.libraries.load(str(CLOSED), link=False) as (src, dst):
    dst.collections = [c for c in src.collections if c not in DROP]
nb_coll = bpy.data.collections.new('NB_Closed_Shop')
SC.collection.children.link(nb_coll)
nb_objs = [o for o in bpy.data.objects if o not in before]
for o in nb_objs:
    if o.parent is None:
        o.location.x += NB_DX
for o in nb_objs:
    for c in list(o.users_collection):
        c.objects.unlink(o)
    nb_coll.objects.link(o)
    o.name = 'NB_' + o.name
    if o.type == 'MESH' and o.name.startswith('NB_COL_') and o.name.endswith('_door'):
        continue
    if o.type in ('MESH', 'EMPTY') and not o.name.startswith(('NB_ANCHOR', 'NB_CAM')):
        keep.add(o)
for c in [c for c in bpy.data.collections if c.users == 0]:
    bpy.data.collections.remove(c)
shutters = [o.name for o in nb_objs if 'hutter' in o.name]
box_mesh('COL_closed_shutter', (-2.75 + NB_DX, 1.6, GF, 0.35 + NB_DX, 1.85, 3.5))
CR = Mesh()
S.box(CR, S.wood('sheesham_teak', 0.4), (-0.25, -0.18, 0.0, 0.25, 0.18, 0.5), skip=('bottom',))
mesh_obj('NB_crate_behind_shutter', CR, Matrix.Translation((-1.2 + NB_DX, 2.35, GF)))
M = Mesh()
SH.label_box(M, 'pack_soap_luma', (-SOAP_W / 2, -SOAP_D / 2, 0.0, SOAP_W / 2, SOAP_D / 2, SOAP_H), skip=('bottom',))
mesh_obj('PICK_closed_soap', M, Matrix.Translation((-1.2 + NB_DX, 2.3, GF + 0.5)))
PICKS.append(dict(object='PICK_closed_soap', kind='shelf_slot', label='soap', item='soap_luma', name=PNAME['soap_luma'], price=40, access='VOL_access_closed_shop',
                  shop='closed_neighbour'))

# ---------------------------------------------------------------------- volumes and the spawn
VOL = {
    'VOL_shop_main': (-2.88, 1.86, GF, 0.54, 8.54, 3.6),            # the kirana itself
    'VOL_shop_store': (-2.88, 8.66, GF, 2.88, 10.89, 3.6),          # its store (back door to the lane)
    'VOL_shop_wc': (0.66, 6.6, GF, 2.88, 8.54, 3.6),                # its WC (door from the shop)
    # feet anywhere on the customer floor behind the counter's end: the three racks' fronts (keeper's counter and gaddi
    # corner excluded; reach decides which rack)
    'VOL_access_kirana_racks': (-2.43, 4.65, GF - 0.1, 0.08, 8.54, GF + 0.6),
    'VOL_access_fridge': (-1.3, 1.9, GF - 0.1, -0.15, 3.0, GF + 0.6),       # the entrance aisle in front of the fridge
    'VOL_access_checkout': (-0.84, 3.85, GF - 0.1, 0.24, 4.95, GF + 0.6),
    'VOL_access_patel_living': (-2.88, 1.91, 3.65, 0.54, 8.54, 4.35),
    **({'VOL_access_home_fridge': (0.75, 8.62, 3.65, 2.1, 9.95, 4.35)} if HOME_STORAGE else {}),
    'VOL_access_closed_shop': (-2.88 + NB_DX, 1.86, GF - 0.1, 0.54 + NB_DX, 8.54, GF + 0.6),
}
for n, b in VOL.items():
    box_mesh(n, b)
empty('KP_Spawn', (-1.0, -3.0, 0.0))

# ---------------------------------------------------------------------- the inspection walkthrough's street: sites cut to plots
if CLIP:
    import inspection_common as IC  # noqa: E402
    own = [o for o in keep if o.type == 'MESH' and not o.name.startswith('NB_')
           and (any(c.name == '01_Site' for c in o.users_collection) or o.name.startswith('COL_site'))]
    nb = [o for o in keep if o.type == 'MESH' and (o.name.startswith(('NB_COL_site', 'NB_ST_')) or o.get('ins_site'))]
    print('CLIP', IC.clip_objects(own, -3.12, 3.12, -2.0), IC.clip_objects(nb, -3.12 + NB_DX, 3.12 + NB_DX, -2.0))

# ---------------------------------------------------------------------- export
for lc in bpy.context.view_layer.layer_collection.children:
    if lc.name not in DROP:
        lc.exclude = False
        lc.hide_viewport = False
vl = {o.name for o in bpy.context.view_layer.objects}
for o in bpy.context.view_layer.objects:
    o.select_set(False)
missing = []
for o in keep:
    if o.name in vl:
        o.hide_set(False)
        o.hide_viewport = False
        o.select_set(True)
    else:
        missing.append(o.name)
# the library makes its tinted textures in memory (never saved): write each one used to a PNG so the FBX carries pixels
TEX = OUT / 'Textures'
TEX.mkdir(exist_ok=True)
saved = 0
used = {m for o in keep if o.type == 'MESH' for m in o.data.materials if m}
for m in used:
    if not m.use_nodes:
        continue
    for n in m.node_tree.nodes:
        im = getattr(n, 'image', None)
        if n.type != 'TEX_IMAGE' or im is None or im.get('kp_saved'):
            continue
        safe = re.sub(r'[^A-Za-z0-9_.-]', '_', im.name)
        path = TEX / (safe if safe.lower().endswith('.png') else safe + '.png')
        if im.size[0] == 0:
            continue
        im.filepath_raw = str(path); im.file_format = 'PNG'
        im.save()
        im['kp_saved'] = 1
        saved += 1
print('TEXTURES saved', saved)
fbx = OUT / 'KiranaProto.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx), use_selection=True, object_types={'MESH', 'EMPTY'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                         path_mode='COPY', embed_textures=True, use_custom_props=False)
for p in PICKS:                      # the customer-facing direction of each target (its object's local -y), Blender world
    o = bpy.data.objects.get(p['object'])
    if o is not None:
        f = o.matrix_world.to_3x3() @ Vector((0.0, -1.0, 0.0))
        f.z = 0.0
        if f.length > 1e-6:
            f.normalize()
            p['face'] = [round(f.x, 4), round(f.y, 4), 0.0]
meta = dict(fbx=fbx.name, objects=len(keep), not_in_view_layer=missing[:20], leaves_open=opened, closed_shutters=shutters,
            picks=PICKS, volumes=sorted(VOL), bay_base_z=BAY_Z + GF,
            note='Blender x east, y north, z up; Unity reads the FBX as a rotation, never a mirror. Volumes are boxes: use bounds.')
(OUT / 'kirana_proto.json').write_text(json.dumps(meta, indent=1))
print('EXPORTED', json.dumps({k: v for k, v in meta.items() if k != 'picks'}))
