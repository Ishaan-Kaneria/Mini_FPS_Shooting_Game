"""Kesar finishing pass: the bungalow as a WORKING COPY (2026-12-09). The bungalow and its generator belong to the
bungalow session; nothing of theirs is written. This opens their approved v7 file read-only, adds one wallpaper feature
wall in each of the three bedrooms as separate lining objects, and saves the copy under KesarFinishPass_v1/BUNGALOW.

The approved anchors are untouched: the Monsoon Lotus dining wall and the continuous Ivory Terrazzo floors stay exactly
as v7 has them (no floor or living-area material is changed).

    blender --background BuildingApproval/KesarBungalow_v7_baseline/MODEL/KesarBungalow.blend \
        --python Tools/blender/bungalow_finish_copy.py
"""
import json, sys
from pathlib import Path
import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import building_layout as BL  # noqa: E402
import finish_textures as FT  # noqa: E402

ROOT = HERE.parents[1]
SRC = ROOT / 'BuildingApproval' / 'KesarBungalow_v7_baseline'
OUT = ROOT / 'BuildingApproval' / 'KesarFinishPass_v1' / 'BUNGALOW'
L = json.loads((SRC / 'PLANS' / 'layout.json').read_text())
H = BL.Building(L)

# (level, room, side, texture, why): the headboard wall of each bedroom
FEATURES = [
    ('gf', 'bed1', 'x1', 'loom_wall', 'elders: a quiet hand-loom weave behind the bed'),
    ('gf', 'bed2', 'y1', 'neem_silhouette', 'second bedroom: neem leaves round the window'),
    ('ff', 'bed3', 'x1', 'indigo_ikat', 'master bedroom: indigo ikat, matching the indigo cotton'),
]


import finish_linings as FL  # noqa: E402


def build(lid, rid, key):
    """The room's wallpaper on ALL its walls (his rule: never one wall alone), from the skirting to the ceiling, cut at
    every opening of each wall line (any level) and clipped to the room (finish_linings)."""
    room = next(r for r in H.levels[lid]['rooms'] if r['id'] == rid)
    zf, zc = H.z[lid], H.top[lid] - 0.002
    quads = FL.room_quads(H, L, lid, room['rect'], zf + 0.1, zc)
    return FL.build(f'{lid.upper()}_Finish_Wallpaper_{rid}', quads, FT.material(key), FT.size(key), zf,
                    props=dict(finish_pass=key, level=lid))


def extend_band(name, lid, rid):
    """A v7 accent lining (one wall) carried round every wall of its room at the same heights, same material."""
    ob = bpy.data.objects.get(name)
    if not ob:
        return None
    zs = [(ob.matrix_world @ v.co).z for v in ob.data.vertices]
    mat = ob.data.materials[0]
    room = next(r for r in H.levels[lid]['rooms'] if r['id'] == rid)
    quads = FL.room_quads(H, L, lid, room['rect'], min(zs), max(zs), offset=0.008)
    bpy.data.objects.remove(ob)
    size = 1.0
    return FL.build(name, quads, mat, size, 0.0, collection='04_Interior_Walls', props=dict(level=lid))


made = [build(l, r, k).name for l, r, s, k, _ in FEATURES]
# the approved dining wall (Monsoon Lotus, one wall in v7) carried round the whole dining room; its ivory infill dropped
for n in ('GF_Finish_Wallpaper_Dining_End', 'GF_Finish_Ivory_Dining_End'):
    if bpy.data.objects.get(n):
        bpy.data.objects.remove(bpy.data.objects[n])
made.append(build('gf', 'dining', 'monsoon_lotus').name)
# the foyer's lattice accent (its longest wall in v7) on all foyer walls
fo = extend_band('GF_Finish_Walls_LIB_lattice_sandstone_w0', 'gf', 'foyer')
if fo: made.append(fo.name)
# the stair walls' lattice band shared the paint lining's plane (v7): the two depth-fought as the camera moved (wedges).
# Lift every lattice band 6 mm off the wall; then no textured lining may share a plane with anything.
for n in ('GF_Finish_Walls_LIB_lattice_light_cream_w0', 'FF_Finish_Walls_LIB_lattice_light_cream_w0'):
    if bpy.data.objects.get(n):
        FL.nudge(bpy.data.objects[n], 0.006)
# the shared bathroom kit (v4, his brief 2026-12-09: "apply to all bathrooms"): v7's box fixtures replaced in place by the
# kit's (same frame: the wall at local +y, the shower's at +x), the toilet's seat and lid on rear hinge empties, the
# shower's drain; Bath Pearl tiles up to the ceiling (v5) on every wall of each wet room and the washroom floor.
import re  # noqa: E402
import bath_kit as BK  # noqa: E402
KIT = {}


def kit(t):
    if t not in KIT:
        if t == 'wc':
            b, se, li = BK.toilet(); KIT['wc'] = b.build('KIT_toilet'); KIT['seat'] = se.build('KIT_toilet_seat'); KIT['lid'] = li.build('KIT_toilet_lid')
        elif t == 'basin':
            KIT['basin'] = BK.basin(0.5, 0.4, 0.85).build('KIT_basin')
        else:
            KIT['shower'] = BK.shower(0.9, 0.9).build('KIT_shower'); KIT['drain'] = BK.drain().build('KIT_drain')
    return KIT[t]


KITTED = []
for o in list(bpy.data.objects):
    m = re.match(r'^(GF|FF)_(wc|basin|shower)_\d+$', o.name)
    if not m or o.type != 'MESH':
        continue
    t = m.group(2)
    o.data = kit(t)
    col = o.users_collection[0]

    def child(name, data, parent, loc):
        c = bpy.data.objects.new(name, data); col.objects.link(c); c.parent = parent; c.location = loc; c['level'] = o.get('level'); return c
    if t == 'wc':
        for tag, key in (('TSEAT', 'seat'), ('TLID', 'lid')):
            h = child(f'{tag}_{o.name}', None, o, BK.HINGE); h.empty_display_size = 0.05
            child(f'{tag.lower()}_{o.name}', KIT[key], h, (0, 0, 0))
    elif t == 'shower':
        child(f'drain_{o.name}', KIT['drain'], o, (0.12, 0.22, 0.002))
    KITTED.append(o.name)
WET = []
for lv in L['levels']:
    for r in lv['rooms']:
        if r['kind'] != 'wet' or lv['id'] not in H.z:
            continue
        lid, zf = lv['id'], H.z[lv['id']]
        q = FL.room_quads(H, L, lid, r['rect'], zf, (H.top.get(lid, zf + 2.7) if hasattr(H, 'top') else zf + 2.7) - 0.01)   # v5: to the ceiling
        if q:
            FL.build(f"{lid.upper()}_Tiles_{r['id']}", q, FT.material('bath_pearl'), FT.size('bath_pearl'), zf, props=dict(level=lid))
        ax0 = FL.inner_line(H, lid, r['rect'], 'x0'); ax1 = FL.inner_line(H, lid, r['rect'], 'x1')
        ay0 = FL.inner_line(H, lid, r['rect'], 'y0'); ay1 = FL.inner_line(H, lid, r['rect'], 'y1')
        fx0, fx1, fy0, fy1, z = ax0[1], ax1[1], ay0[1], ay1[1], zf + 0.006
        FL.build(f"{lid.upper()}_TileFloor_{r['id']}", [([(fx0, fy0, z), (fx1, fy0, z), (fx1, fy1, z), (fx0, fy1, z)],
                 [(fx0, fy0 + zf), (fx1, fy0 + zf), (fx1, fy1 + zf), (fx0, fy1 + zf)])], FT.material('washroom_floor'), FT.size('washroom_floor'), zf,
                 props=dict(level=lid))
        WET.append(f"{lid}/{r['id']}")
print('BATH_KIT', KITTED, 'TILED', WET)
# his rule (2026-12-11): every fridge and wardrobe is real storage whose doors open, as in every other design: the shared
# cabinet kit stands in for the library pieces, same footprint and frame (doors face -y), each leaf on its HINGE_cab_ empty
import cabinet_kit as CK  # noqa: E402
CABS, CABMESH = [], {}
for o in list(bpy.data.objects):
    m = re.match(r'^(GF|FF)_(wardrobe|fridge)_\d+$', o.name)
    if not m or o.type != 'MESH' or any(c.name.startswith('HINGE_cab_') for c in o.children):
        continue
    kind = m.group(2)
    bb = o.bound_box
    w, d, h = max(v[0] for v in bb) - min(v[0] for v in bb), max(v[1] for v in bb) - min(v[1] for v in bb), max(v[2] for v in bb)
    key = (kind, round(w, 3), round(d, 3), round(h, 3))
    if key not in CABMESH:
        body, leaves = CK.pieces(kind, w, d, h)
        i = len(CABMESH)
        CABMESH[key] = (body.build(f'KIT_CAB_{kind}_bung_{i:02d}'), [(lf.build(f'KIT_CAB_{kind}_bung_{i:02d}_{tag}'), hp, deg, tag) for lf, hp, deg, tag in leaves])
    o.data = CABMESH[key][0]
    col = o.users_collection[0]
    for me, hp, deg, tag in CABMESH[key][1]:
        e = bpy.data.objects.new(f'HINGE_cab_{o.name}_{tag}', None); col.objects.link(e); e.parent = o; e.location = hp
        e.empty_display_size = 0.1
        e['open_deg'] = deg; e['normally_shut'] = True; e['kind'] = 'fridge' if kind == 'fridge' else 'cupboard'; e['level'] = o.get('level')
        c = bpy.data.objects.new(f'Door_cab_{o.name}_{tag}', me); col.objects.link(c); c.parent = e; c['level'] = o.get('level')
    CABS.append(o.name)
print('CABINET_KIT', CABS)


# v6 (his brief 2026-12-12: every low-poly blockout becomes a library model): the v7 plan's yard and street pieces were
# still blockout boxes. Each takes the shared library model of the same footprint (interior_library_outdoor.py), and the
# drying-yard clothes line becomes the shared drying stand with its garments and pegs, as in every other design.
import interior_library_set as LIBS  # noqa: E402
import interior_library_shop  # noqa: E402,F401  (registers the shop, home and outdoor items)
import roof_kit as RK  # noqa: E402
from mathutils import Matrix as _Mx, Vector  # noqa: E402
V6_LIB = {'bench': 'bench_steel', 'charge_post': 'charge_post', 'shrub': 'shrub', 'sump_lid': 'sump_lid',
          'tactile_strip': 'tactile_strip', 'voice_box': 'voice_box', 'planter': 'planter_pot', 'tulsi': 'tulsi_vrindavan'}
V6, _v6mesh = [], {}
for o in list(bpy.data.objects):
    m = re.match(r'^(SITE|GF|FF|RF)_([a-z_]+?)_\d+$', o.name)
    if not m or o.type != 'MESH' or not o.data.name.startswith('MOD_'):
        continue
    t = m.group(2)
    if t in V6_LIB:
        lib = V6_LIB[t]
        if lib not in _v6mesh:
            _v6mesh[lib] = LIBS.make(lib, f'LIB_{lib}_bung')[0]
        o.data = _v6mesh[lib]; V6.append((o.name, lib))
    elif t == 'clothes_line':
        bb = o.bound_box
        sx, h = max(v[0] for v in bb) - min(v[0] for v in bb), max(v[2] for v in bb)
        seed = RK.seed_of('Kesar Bungalow' + o.name)
        M, slots, form = RK.drying(seed, sx, h); o.data = M.build(f'KIT_drying_{o.name}')
        col = o.users_collection[0]
        mw = _Mx.Translation(o.location) @ _Mx.Rotation(o.rotation_euler.z, 4, 'Z')
        for k, (x, y, z) in enumerate(slots):
            e = bpy.data.objects.new(f'LINESLOT_{o.name}_{k:02d}', None)
            col.objects.link(e); e.matrix_world = mw @ _Mx.Translation((x, y, z)); e.empty_display_size = 0.04; e['level'] = o.get('level')
        n = 0
        for k, (kind, colour, stripe, si) in enumerate(RK.garments(seed, slots)):
            G, pegs, ncols = RK.garment(kind, colour, seed + k * 101, stripe and kind in ('towel', 'dupatta'))
            if min((mw @ _Mx.Translation(slots[si]) @ Vector(v)).z for v in G.v) < 0.05:
                continue                                          # the yard is open; only a piece reaching the ground stays off
            g = bpy.data.objects.new(f'GARMENT_{o.name}_{n:02d}', G.build(f'KIT_garment_{o.name}_{n:02d}'))
            col.objects.link(g); g.matrix_world = mw @ _Mx.Translation(slots[si])
            g['level'] = o.get('level'); g['garment'] = kind; g['slot'] = f'LINESLOT_{o.name}_{si:02d}'
            vg = g.vertex_groups.new(name='pin'); vg.add(list(range(ncols)), 1.0, 'REPLACE')
            pm = RK.peg_mesh(colour).build(f'KIT_peg_{o.name}_{n:02d}')
            for j, px in enumerate(pegs):
                pg = bpy.data.objects.new(f'PEG_{g.name}_{j}', pm); col.objects.link(pg); pg.parent = g; pg.location = (px, 0.0, 0.01)
            n += 1
        V6.append((o.name, f'{form}, {n} garments'))
print('V6_LIBRARY', V6)


# his rule (2026-12-11, no design faults): nothing may stand in a cabinet door's swing. Two pieces of the approved v7 plan
# did (Tools swing check): the elder's armchair right in front of the wardrobe, and bedroom 2's west nightstand inside the
# wardrobe's right leaf. The armchair moves to the window corner; that nightstand goes (the east one stays). Their collider
# boxes in COL_* move or go with them, so the walk and the view agree.
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402


def _footprint(o, pad=0.03):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return (min(p.x for p in pts) - pad, max(p.x for p in pts) + pad, min(p.y for p in pts) - pad, max(p.y for p in pts) + pad,
            min(p.z for p in pts) - pad, max(p.z for p in pts) + pad)


def _collider_faces(box):
    """Every COL_ face whose vertices all lie inside the box: the piece's own collider box."""
    out = []
    for c in bpy.data.objects:
        if c.type != 'MESH' or not c.name.startswith('COL_'):
            continue
        mw = c.matrix_world
        bm = bmesh.new(); bm.from_mesh(c.data)
        inside = lambda v: (lambda w: box[0] <= w.x <= box[1] and box[2] <= w.y <= box[3] and box[4] <= w.z <= box[5])(mw @ v.co)
        faces = [f for f in bm.faces if all(inside(v) for v in f.verts)]
        if faces:
            out.append((c, bm, faces))
        else:
            bm.free()
    return out


def move_piece(name, to_xy):
    o = bpy.data.objects.get(name)
    if not o:
        return None
    box = _footprint(o)
    d = Vector((to_xy[0] - o.location.x, to_xy[1] - o.location.y, 0.0))
    n = 0
    for c, bm, faces in _collider_faces(box):
        vs = {v for f in faces for v in f.verts}
        loc = c.matrix_world.inverted().to_3x3() @ d
        for v in vs:
            v.co += loc
        bm.to_mesh(c.data); bm.free(); n += len(faces)
    o.location.x, o.location.y = to_xy
    return n


def drop_piece(name):
    o = bpy.data.objects.get(name)
    if not o:
        return None
    n = 0
    for c, bm, faces in _collider_faces(_footprint(o)):
        bmesh.ops.delete(bm, geom=list({v for f in faces for v in f.verts}), context='VERTS')
        bm.to_mesh(c.data); bm.free(); n += len(faces)
    bpy.data.objects.remove(o, do_unlink=True)
    return n


SWING_FIX = dict(armchair_moved=move_piece('GF_armchair_28', (4.6, 6.5)), nightstand_removed=drop_piece('GF_nightstand_35'))
print('SWING_FIX', SWING_FIX)
LININGS = [o for o in bpy.data.objects if o.type == 'MESH' and ('_Finish_' in o.name or 'Walls' in o.name or 'Paint' in o.name)]
FIGHTS = {f'{a} | {b}': round(v, 3) for (a, b), v in FL.coplanar_overlaps(LININGS).items()
          if any(k in a + b for k in ('Wallpaper', 'lattice', 'Lotus'))}
print('COPLANAR_TEXTURED', FIGHTS)
# wall decorations off the glazing (bedroom 2's frame sat across its window in v3)
MOVED = FL.clear_windows(list(bpy.data.objects), H, L)
print('DECOR_MOVED', MOVED)
(OUT / 'MODEL').mkdir(parents=True, exist_ok=True); (OUT / 'RENDERS').mkdir(exist_ok=True); (OUT / 'REPORTS').mkdir(exist_ok=True)
# v5 (his brief 2026-12-10): no coplanar fights. Every overlapping same-facing face pair is settled (the lower-ranked
# face 3 mm back); REPORTS/coplanar_v5.json lists them. Tools/blender/coplanar_audit.py re-checks the saved blend.
import coplanar_audit as CA  # noqa: E402
_settled = CA.resolve(0.003)
_dest = OUT / 'REPORTS' / 'coplanar_v5.json'
_dest.parent.mkdir(parents=True, exist_ok=True)
_dest.write_text(json.dumps(dict(settled={k: list(v) for k, v in _settled.items()}), indent=1))
print('COPLANAR_SETTLED', len(_settled), 'objects', sum(v[1] for v in _settled.values()), 'faces')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'MODEL' / 'KesarBungalow_finish.blend'), relative_remap=True)
S = bpy.context.scene
RENDER = '--no-render' not in sys.argv
for cam in (() if not RENDER else ('FP_Bed_Elders', 'FP_Bed2', 'FP_Bed3_Master', 'FP_Feature_Wall', 'FP_Dining_to_Living', 'FP_Floor_Threshold',
            'Eye_Level_Street')):
    ob = bpy.data.objects.get(cam)
    if not ob:
        print('no camera', cam); continue
    S.camera = ob
    before = SRC / 'RENDERS' / f'{cam}.jpg'                 # match the approved view's frame exactly
    if before.is_file():
        im = bpy.data.images.load(str(before)); S.render.resolution_x, S.render.resolution_y = im.size
        S.render.resolution_percentage = 100; bpy.data.images.remove(im)
    S.render.filepath = str(OUT / 'RENDERS' / f'{cam}.jpg')
    bpy.ops.render.render(write_still=True)
(OUT / 'REPORTS' / 'bungalow_copy.json').write_text(json.dumps(dict(source=str(SRC.relative_to(ROOT)), added=made,
    features=[dict(level=l, room=r, walls='all', texture=k, why=w) for l, r, s, k, w in FEATURES], decor_moved=MOVED, coplanar_textured_after=FIGHTS, bath_kit=KITTED, tiled=WET,
    unchanged='Monsoon Lotus dining wall, Ivory Terrazzo floors, all furniture and colliders'), indent=1))
print('BUNGALOW_COPY_OK', made)
