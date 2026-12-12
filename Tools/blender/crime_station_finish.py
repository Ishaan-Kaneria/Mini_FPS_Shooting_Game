"""Finish pass for the Kesar Crime-Data Station (Ishaan, 2026-12-10): a Kesar civic identity with colour where it helps
people find their way. Opens MODEL/v1.blend, renders the BEFORE views, applies the finish, renders the AFTER views from
the same cameras, and saves the finished model back (the pre-finish file is kept as MODEL/v1_prefinish.blend).

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/crime_station_finish.py -- BuildingApproval/KesarCrimeDataStation_v1

What it adds (all graphics from Tools/blender/crime_station_textures.py, English only):
- the station name on the balcony fascia over the portico, and a two-faced sign pylon on the bazaar side of the forecourt;
- the two terminals told apart: FINES (saffron, coins) and RECORDS (teal, document) header labels, their own screens and
  floor pads, readable from reception;
- the listening wall's sample display: the district sound map with location markers, and the event panel ("a place to
  look, never a name");
- room finishes from the shared library: terrazzo in the public front, a darker honed floor and cool walls with an indigo
  dado in the secure zone, warm walls and a saffron band in the public hall, off-white ceilings. The yellow tactile route
  is left as it is, the brightest line on the floor.
"""
import math, shutil, sys
from pathlib import Path
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
argv = sys.argv[sys.argv.index('--') + 1:]
ROOT = Path(argv[0]).resolve()
FIN = ROOT / 'FINISH'
BLEND = ROOT / 'MODEL' / 'v1.blend'
PRE = ROOT / 'MODEL' / 'v1_prefinish.blend'
if not PRE.exists():
    shutil.copy2(BLEND, PRE)
bpy.ops.wm.open_mainfile(filepath=str(PRE))                    # always start from the pre-finish model: re-runnable
import interior_library as IL  # noqa: E402
import building_layout as BL  # noqa: E402
import civic_items  # noqa: E402,F401
L = BL.load(ROOT); H = BL.Building(L)
S = bpy.context.scene
REN = ROOT / 'RENDERS' / 'FINISH'; REN.mkdir(parents=True, exist_ok=True)
GF, FF = H.z['gf'], H.z['ff']; E = 1.48

for img in bpy.data.images:                                    # packed library textures load before Workbench samples them
    if img.packed_file is not None:
        img.reload()
for c in bpy.data.collections:
    if c.name.startswith(('14', '15')):
        c.hide_render = True
for o in bpy.data.objects:                                     # doors open, as in a walk-through
    if o.name.startswith('HINGE_') and 'open_deg' in o.keys() and not o.get('normally_shut'):
        o.rotation_euler.z += math.radians(o['open_deg'])

CAMS = [
    ('Entrance_from_Bazaar_Footway', (-17.0, -1.0, E), (-3.0, 5.5, 3.2), 20),
    ('Entrance_Mid_Forecourt', (-4.5, 2.6, E), (0.0, 6.8, 4.5), 18),
    ('Entrance_at_the_Steps', (0.8, 5.2, E), (0.0, 6.8, 4.9), 16),
    ('Kiosks_from_Reception', (-0.6, 12.6, GF + E), (4.6, 10.1, GF + 1.15), 20),
    ('At_the_Terminals', (3.6, 11.4, GF + E), (4.7, 10.1, GF + 1.25), 18),
    ('Listening_Wall_from_Operator_Chair', (0.0, 10.2, FF + 1.2), (0.0, 15.6, FF + 1.6), 18),
    ('Public_Hall_from_Doors', (0.0, 9.2, GF + E), (0.0, 14.0, GF + 1.0), 16),
    ('Secure_Corridor', (1.0, 16.8, GF + E), (-10.5, 16.8, GF + 1.0), 16),
]


def render(tag):
    for name, loc, aim, lens in CAMS:
        cam = bpy.data.objects.get(f'CAM_{name}')
        if not cam:
            cam = bpy.data.objects.new(f'CAM_{name}', bpy.data.cameras.new(name)); S.collection.objects.link(cam)
            cam.location = loc; cam.data.lens = lens
            cam.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        S.camera = cam
        S.render.resolution_x, S.render.resolution_y = 1400, 900
        S.render.image_settings.file_format = 'JPEG'
        S.render.filepath = str(REN / f'{tag}_{name}.jpg')
        bpy.ops.render.render(write_still=True)
        print('RENDERED', tag, name, flush=True)


render('BEFORE')

# ---------------------------------------------------------------------- helpers
COL = bpy.data.collections.get('10_Furniture') or S.collection
FINCOL = bpy.data.collections.new('16_Finish'); S.collection.children.link(FINCOL)


def tex_mat(name, png, rough=0.8):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(png)); t.image.pack()
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = 0.0; nt.nodes.active = t
    m.diffuse_color = (0.6, 0.6, 0.6, 1)
    return m


def quads_obj(name, quads, mat, coll=FINCOL, two_sided=False):
    me = bpy.data.meshes.new(name); vs, fs, uvs = [], [], []
    for pts, uv in quads:
        fs.append(list(range(len(vs), len(vs) + 4))); vs += [tuple(p) for p in pts]; uvs += uv
        if two_sided:
            fs.append(list(range(len(vs) - 1, len(vs) - 5, -1)))
            uvs += [(1 - u, v) for u, v in uv[::-1]]
            vs += [tuple(p) for p in pts[::-1]]
            fs[-1] = list(range(len(vs) - 4, len(vs)))
    me.from_pydata(vs, [], fs); me.materials.append(mat)
    lay = me.uv_layers.new(name='UVMap'); lay.data.foreach_set('uv', [c for u in uvs for c in u]); me.update()
    o = bpy.data.objects.new(name, me); coll.objects.link(o)
    return o


def facing_quad(centre, right, up, w, h):
    """A quad centred on centre, spanning w along right and h along up (front = right x up)."""
    c, r, u = Vector(centre), Vector(right).normalized(), Vector(up).normalized()
    pts = [c - r * w / 2 - u * h / 2, c + r * w / 2 - u * h / 2, c + r * w / 2 + u * h / 2, c - r * w / 2 + u * h / 2]
    return pts, [(0, 0), (1, 0), (1, 1), (0, 1)]


UV_SQ = [(0, 0), (1, 0), (1, 1), (0, 1)]

# ---------------------------------------------------------------------- 1. entrance signs
fascia = tex_mat('FIN_Sign_Fascia', FIN / 'Sign_Fascia.png', 0.6)
bal = H.space['balcony'][1]['rect']                            # the balcony over the portico; its parapet is the fascia
fy = bal[1] - 0.14
quads_obj('Sign_Fascia', [facing_quad(((bal[0] + bal[2]) / 2, fy, FF + 0.58), (1, 0, 0), (0, 0, 1), 9.6, 0.96)], fascia)
pylon = tex_mat('FIN_Sign_Pylon', FIN / 'Sign_Pylon.png', 0.6)
po = next(o for o in bpy.data.objects if o.type == 'MESH' and 'sign_pylon' in o.name and o.data.name.startswith('LIB_'))
M = po.matrix_world
for side in (-1, 1):                                            # both faces of the blade, lettering reads from each side
    yf = side * 0.122
    pts = [M @ Vector((-0.45 * -side, yf, 1.0)), M @ Vector((0.45 * -side, yf, 1.0)),
           M @ Vector((0.45 * -side, yf, 3.4)), M @ Vector((-0.45 * -side, yf, 3.4))]
    quads_obj(f'Sign_Pylon_Face_{"front" if side < 0 else "back"}', [(pts, UV_SQ)], pylon)

# ---------------------------------------------------------------------- 2. the two terminals told apart
kiosks = sorted([o for o in bpy.data.objects if o.type == 'MESH' and 'fines_kiosk' in o.name and o.data.name.startswith('LIB_')],
                key=lambda o: o.location.y)
for o, name, pad_png in zip(kiosks, ('Fines', 'Records'), ('Pad_Fines.png', 'Pad_Records.png')):
    M = o.matrix_world
    def W(x, y, z): return M @ Vector((x, y, z))
    head = tex_mat(f'FIN_Terminal_{name}_Header', FIN / f'Terminal_{name}_Header.png', 0.5)
    quads_obj(f'Terminal_{name}_Header', [([W(-0.3, -0.18, 1.62), W(0.3, -0.18, 1.62), W(0.3, -0.18, 1.82), W(-0.3, -0.18, 1.82)], UV_SQ)], head)
    scr = tex_mat(f'FIN_Terminal_{name}_Screen', FIN / f'Terminal_{name}_Screen.png', 0.3)
    quads_obj(f'Terminal_{name}_Screen', [([W(-0.24, -0.249, 1.198), W(0.24, -0.249, 1.198), W(0.24, -0.134, 1.538), W(-0.24, -0.134, 1.538)], UV_SQ)], scr)
    pad = tex_mat(f'FIN_Terminal_{name}_Pad', FIN / pad_png, 0.7)
    quads_obj(f'Terminal_{name}_FloorPad', [([W(-0.4, -1.1, 0.012), W(0.4, -1.1, 0.012), W(0.4, -0.3, 0.012), W(-0.4, -0.3, 0.012)], UV_SQ)], pad)
    print('TERMINAL', name, tuple(round(v, 2) for v in o.location))

# ---------------------------------------------------------------------- 3. the listening wall's sample display
walls = sorted([o for o in bpy.data.objects if o.type == 'MESH' and 'listening_wall' in o.name and o.data.name.startswith('LIB_')],
               key=lambda o: o.location.x)
for o, png in zip(walls, ('ListeningWall_Map.png', 'ListeningWall_Event.png')):
    M = o.matrix_world
    def W(x, y, z): return M @ Vector((x, y, z))
    m = tex_mat(f'FIN_{Path(png).stem}', FIN / png, 0.4)
    quads_obj(f'Listening_{Path(png).stem}', [([W(-1.6, -0.156, 1.0), W(1.6, -0.156, 1.0), W(1.6, -0.156, 2.1), W(-1.6, -0.156, 2.1)], UV_SQ)], m)

# ---------------------------------------------------------------------- 4. room finishes (shared finish library)
PUBLIC = {'public_hall', 'womens_desk', 'complaints', 'sho_room', 'statement'}
SECURE = {'corridor', 'custody_entry', 'lockup_m', 'lockup_w', 'interrogation', 'evidence', 'armoury', 'vehicle_bay', 'plant'}
PAINT = {'public_hall': 'warm_ivory', 'womens_desk': 'cream', 'complaints': 'cream', 'sho_room': 'cream', 'statement': 'cream',
         'corridor': 'stone', 'custody_entry': 'stone', 'lockup_m': 'stone', 'lockup_w': 'stone', 'interrogation': 'petrol_pale',
         'evidence': 'stone', 'armoury': 'stone', 'vehicle_bay': 'stone', 'plant': 'stone', 'wc_public': 'light_aqua', 'wc_ff': 'light_aqua',
         'control': 'petrol_pale', 'vault': 'stone', 'records': 'cream', 'court_link': 'cream', 'corridor_ff': 'light_cream',
         'barracks': 'warm_white', 'women_staff': 'warm_white', 'gym': 'warm_white', 'mess': 'warm_white', 'investigation': 'warm_white'}
DADO = {'corridor': 'police_indigo', 'custody_entry': 'police_indigo', 'wc_public': 'stone', 'wc_ff': 'stone'}
BAND = {'public_hall': 'kesar_saffron'}                       # a saffron way-finding band in the public hall
PAL = IL.palette_material()
src = bpy.data.images.load(str(ROOT.parents[0] / 'KesarFinishes_v1' / 'IvoryTerrazzo_BaseColor.png'))


def terrazzo(name, tint, rough):
    img = src.copy(); img.name = name
    px_ = np.array(img.pixels[:], np.float32).reshape(-1, 4); px_[:, :3] *= np.array(tint, np.float32)
    img.pixels.foreach_set(px_.ravel()); img.pack()
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.extension = 'MIRROR'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough; nt.nodes.active = t
    m.diffuse_color = (*tint, 1)
    return m


T_PUB = terrazzo('FIN_Terrazzo_Public', (1.0, 1.0, 1.0), 0.55)
T_SEC = terrazzo('FIN_Terrazzo_Secure_Honed', (0.62, 0.64, 0.68), 0.8)
TILE = 2.0
counts = {}
for lid in ('gf', 'ff'):
    zf = H.z[lid] + 0.006
    pub, sec, ceil = [], [], []
    for r in H.levels[lid]['rooms']:
        if r['kind'] not in ('room', 'circulation', 'wet', 'service'):
            continue
        x0, y0, x1, y1 = r['rect']
        pts = [(x0, y0, zf), (x1, y0, zf), (x1, y1, zf), (x0, y1, zf)]
        (sec if (r['id'] in SECURE or r['kind'] == 'wet') else pub).append((pts, [(p[0] / TILE, p[1] / TILE) for p in pts]))
        zc = H.top[lid] - 0.003
        ceil.append(([(x0, y0, zc), (x0, y1, zc), (x1, y1, zc), (x1, y0, zc)], [IL.palette_uv('ceiling_offwhite')] * 4))
    if pub: quads_obj(f'{lid.upper()}_Finish_Floor_Public', pub, T_PUB)
    if sec: quads_obj(f'{lid.upper()}_Finish_Floor_Secure', sec, T_SEC)
    quads_obj(f'{lid.upper()}_Finish_Ceilings', ceil, PAL)
    walls_q = []
    zb, zt = H.z[lid], H.top[lid]
    for pc in H.walls():
        if pc['level'] != lid or pc['kind'] not in ('wall', 'sill', 'header', 'mid_wall'):
            continue
        for sgn in (-1, 1):
            off = pc['t'] / 2 + 0.002
            lo, hi = max(pc['z0'], zb), min(pc['z1'], zt)
            if hi - lo < 0.01:
                continue
            for r in H.levels[lid]['rooms']:
                if r['id'] not in PAINT:
                    continue
                a = r['rect']
                if pc['axis'] == 'x':
                    yy = pc['line'] + sgn * off
                    if not (a[1] - 1e-6 <= yy + sgn * 0.01 <= a[3] + 1e-6):
                        continue
                    u0, u1 = max(pc['u'], a[0]), min(pc['v'], a[2])
                    P = lambda u, z, yy=yy: (u, yy, z)
                else:
                    xx = pc['line'] + sgn * off
                    if not (a[0] - 1e-6 <= xx + sgn * 0.01 <= a[2] + 1e-6):
                        continue
                    u0, u1 = max(pc['u'], a[1]), min(pc['v'], a[3])
                    P = lambda u, z, xx=xx: (xx, u, z)
                if u1 - u0 < 0.01:
                    continue
                fwd = (sgn > 0) == (pc['axis'] == 'y')               # winding so the face looks into the room
                def q(z0, z1):
                    pts = [P(u0, z0), P(u1, z0), P(u1, z1), P(u0, z1)]
                    return pts if fwd else pts[::-1]
                rid = r['id']
                bands = [(lo, hi, PAINT[rid])]
                if rid in DADO and lo < zb + 1.1:
                    bands = [(lo, min(hi, zb + 1.1), DADO[rid]), (min(hi, zb + 1.1), hi, PAINT[rid])]
                if rid in BAND and hi > zb + 2.35 and lo < zb + 2.1:
                    bands = [(lo, zb + 2.1, PAINT[rid]), (zb + 2.1, zb + 2.35, BAND[rid]), (zb + 2.35, hi, PAINT[rid])]
                for z0, z1, key in bands:
                    if z1 - z0 > 0.005:
                        walls_q.append((q(z0, z1), [IL.palette_uv(key)] * 4))
                        counts[key] = counts.get(key, 0) + 1
    quads_obj(f'{lid.upper()}_Finish_Walls', walls_q, PAL)
print('FINISH paints', counts)

for c in FINCOL.objects:
    c['level'] = 'finish'
render('AFTER')
bpy.ops.wm.save_as_mainfile(filepath=str(BLEND), compress=True)
print('SAVED', BLEND)
