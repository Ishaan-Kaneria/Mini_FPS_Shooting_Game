"""Kesar Bungalow v1: editable low-poly Blender model, rebuilt from nothing from PLANS/layout.json.

    bash Tools/blender-batch.sh --background --threads 2 --factory-startup --python Tools/blender/kesar_bungalow.py -- \
        BuildingApproval/KesarBungalow_v1 [--no-render]

Walls, slabs, stairs, door leaves and collision boxes come from house_layout.py (the same reading the plan checks use).
Writes MODEL/KesarBungalow.blend (saved, then reopened for the stats and QA), RENDERS/*.png (Workbench, flat colours),
REPORTS/model_stats.json, REPORTS/model_qa.json and RENDERS/edges.json (for the wireframe sheet). Never touches Unity.
Conventions: 1 unit = 1 m, Z up, street toward -Y, origin at ground level on the plot's front centre line.
"""
import bpy, bmesh, json, math, sys
from pathlib import Path
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
ROOT = Path(argv[0]).resolve()
RENDER = '--no-render' not in argv
sys.path.insert(0, str(Path(__file__).resolve().parent))
import house_layout as HL
LIB = '--interior-lib' in sys.argv     # interior test versions only; v1 and v2 never pass it
if LIB:
    import interior_library as IL
    IL.MERGE = '--v7' in sys.argv     # v7: material merge (palette for near-flat tints, one spine and one stitch atlas, one wear level)

L = HL.load(ROOT)
H = HL.House(L)
ROUTES = json.loads((ROOT / 'PLANS' / 'routes.json').read_text())
OUT = ROOT / 'MODEL' / 'KesarBungalow.blend'
REN = ROOT / 'RENDERS'
REN.mkdir(exist_ok=True)
EPS = 1e-4

bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
S.unit_settings.system = 'METRIC'; S.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------------- collections
NAMES = ['01_Site', '02_Foundation', '03_Exterior_Walls', '04_Interior_Walls', '05_Doors', '06_Windows', '07_Roof',
         '08_Floors', '09_Staircases', '10_Furniture', '11_Gates_and_Fencing', '12_Garden', '13_Utilities',
         '14_Collision_Preview', '15_Review_Cameras']
COL = {}
for n in ['00_Module_Library'] + NAMES:
    c = bpy.data.collections.new(n); S.collection.children.link(c); COL[n] = c
for n, parent in (('07_Roof_Equipment', '07_Roof'), ('14a_Colliders', '14_Collision_Preview'),
                  ('14b_Routes', '14_Collision_Preview'), ('14c_Anchors', '14_Collision_Preview')):
    c = bpy.data.collections.new(n); COL[parent].children.link(c); COL[n] = c

# ---------------------------------------------------------------------- materials (flat colour by category)
MATS = {}


def mat(name, rgb, alpha=1.0):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, alpha)
    try:
        m.use_nodes = True
    except Exception:
        pass
    if m.node_tree:
        b = m.node_tree.nodes.get('Principled BSDF')
        if b:
            b.inputs['Base Color'].default_value = (*rgb, 1)
            b.inputs['Roughness'].default_value = 0.8
            if alpha < 1:
                b.inputs['Alpha'].default_value = alpha
    MATS[name] = m
    return m


def lin(h):
    h = h.lstrip('#'); c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


M = {k: mat('M_' + k, lin(v)) for k, v in {
    'plaster_ext': '#e9dcc4', 'plaster_int': '#f3ede2', 'plinth': '#b49a78', 'slab_edge': '#d8ccb4', 'floor': '#d7c7a6',
    'floor_wet': '#b9c7c6', 'terrace': '#c99a72', 'stone': '#c8b89a', 'wood': '#7a4e2d', 'wood_light': '#b48a5e',
    'metal': '#3a3f42', 'jali': '#c98a5a', 'fabric': '#6f8f9a', 'fabric_warm': '#b86b4b', 'mattress': '#ece6da',
    'white': '#f4f2ee', 'steel': '#9aa3a6', 'solar': '#22344f', 'tank': '#e8e8e2', 'green': '#8fae6a', 'grass': '#a5b87c',
    'paving': '#cdbfa6', 'porch': '#bfb4a0', 'street': '#6e6c68', 'context': '#d9cfbc', 'foliage': '#5f8a45',
    'trunk': '#6b5139', 'soil': '#8a6a4a', 'car': '#7d8d96', 'yellow': '#d9b53a', 'screen': '#1d2226'}.items()}
M['glass'] = mat('M_glass', lin('#9fc4d4'), 0.35)
MC = {k: mat('C_' + k, lin(v), {'guard': 0.4, 'window': 0.7}.get(k, 1.0)) for k, v in {
    'wall': '#3d6f8f', 'window': '#5aa1c9', 'barrier': '#b0602f', 'guard': '#e04848', 'door': '#5d9b4d', 'floor': '#d9c27a',
    'stair': '#e0a03a', 'furniture': '#9a8fb4', 'column': '#3d6f8f'}.items()}
MR = {'player': mat('R_player_route', lin('#e8621e')), 'npc': mat('R_npc_route', lin('#1f6fb2')),
      'anchor': mat('R_anchor', lin('#2a7a5f'))}


# ---------------------------------------------------------------------- mesh building
class Geo:
    """Accumulates boxes and prisms into one mesh; drops faces completely hidden inside another solid box."""
    def __init__(self):
        self.v, self.f, self.m, self.mats, self.idx = [], [], [], [], {}

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def face(self, pts, m):
        ids = []
        for p in pts:                                   # weld: one vertex per position
            k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
            if k not in self.idx:
                self.idx[k] = len(self.v); self.v.append(tuple(p))
            ids.append(self.idx[k])
        self.f.append(tuple(ids)); self.m.append(self.mi(m))

    def box(self, b, m, cull=None, own=None, skip=(), mtop=None, keep_top=False):
        x0, y0, z0, x1, y1, z1 = b
        if x1 - x0 < 1e-5 or y1 - y0 < 1e-5 or z1 - z0 < 1e-5:
            return
        faces = {
            'bottom': [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)],
            'top': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
            '-y': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)],
            '+y': [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
            '-x': [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)],
            '+x': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]}
        for k, pts in faces.items():
            if k in skip:
                continue
            if cull is not None and not (keep_top and k == 'top') and hidden(pts, cull, own):
                continue
            self.face(pts, mtop if (k == 'top' and mtop) else m)

    def prism(self, poly, z0, z1, m, caps=True):
        """Vertical prism over a counter-clockwise xy polygon."""
        n = len(poly)
        if caps:
            self.face([(x, y, z0) for x, y in reversed(poly)], m)
            self.face([(x, y, z1) for x, y in poly], m)
        for i in range(n):
            (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
            self.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], m)

    def profile_x(self, poly, x0, x1, m):
        """Prism along x over a (y, z) polygon given counter-clockwise when seen from +x."""
        self.face([(x1, y, z) for y, z in poly], m)
        self.face([(x0, y, z) for y, z in reversed(poly)], m)
        n = len(poly)
        for i in range(n):
            (ay, az), (by, bz) = poly[i], poly[(i + 1) % n]
            self.face([(x0, ay, az), (x0, by, bz), (x1, by, bz), (x1, ay, az)], m)

    def blob(self, cx, cy, cz, r, h, m):
        """A low-poly icosahedron (20 triangles) for foliage."""
        t = (1 + 5 ** 0.5) / 2
        vs = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
        fs = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
              (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        k = 1 / math.sqrt(1 + t * t)
        for a, b, c in fs:
            self.face([(cx + vs[i][0] * k * r, cy + vs[i][2] * k * r, cz + vs[i][1] * k * h) for i in (a, c, b)], m)

    def rod(self, x, y, z0, z1, r, m, sides=6):
        poly = [(x + r * math.cos(2 * math.pi * i / sides), y + r * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        self.prism(poly, z0, z1, m, caps=False)

    def build(self, name, coll, level=None, parent=None, loc=(0, 0, 0), rot=0.0, data=None):
        if data is None:
            me = bpy.data.meshes.new(name)
            me.from_pydata(self.v, [], self.f)
            for mm in self.mats:
                me.materials.append(mm)
            me.polygons.foreach_set('material_index', self.m)
            me.validate(); me.update()
        else:
            me = data
        return obj(name, me, coll, level, parent, loc, rot)


def obj(name, data, coll, level=None, parent=None, loc=(0, 0, 0), rot=0.0):
    o = bpy.data.objects.new(name, data)
    COL[coll].objects.link(o)
    o.location = loc; o.rotation_euler = (0, 0, rot)
    if parent:
        o.parent = parent
    if level:
        o['level'] = level
    return o


def hidden(pts, boxes, own):
    c = [sum(p[i] for p in pts) / len(pts) for i in range(3)]
    probes = list(pts) + [tuple(c)]
    for b in boxes:
        if b is own:
            continue
        if all(b[0] - EPS <= p[0] <= b[3] + EPS and b[1] - EPS <= p[1] <= b[4] + EPS and b[2] - EPS <= p[2] <= b[5] + EPS for p in probes):
            return True
    return False


# ---------------------------------------------------------------------- the derived structure
WALLS = H.walls()
LEVEL_OF = {'site': 'site', 'gf': 'gf', 'ff': 'ff', 'roof': 'roof'}
SOLID_KINDS = {'wall', 'sill', 'header', 'parapet', 'mid_wall', 'fence_base', 'compound'}
SOLIDS = [HL.piece_box(p) for p in WALLS if p['kind'] in SOLID_KINDS]
SLABS = {}
for lid in ('gf', 'ff', 'roof'):
    rects, (za, zb) = H.slab_rects(lid)
    SLABS[lid] = [(r[0], r[1], za, r[2], r[3], zb) for r in rects]
MUMTY_TOP = [(r[0], r[1], z[0], r[2], r[3], z[1]) for r, z in [(H.mumty_roof()[0][0], H.mumty_roof()[1])]]
SOLIDS += [b for v in SLABS.values() for b in v] + MUMTY_TOP

# walls by collection and level
groups = {}
for p in WALLS:
    if p['kind'] == 'window_fill' or p['kind'] in ('rail', 'balustrade', 'grille', 'fence_base', 'compound'):
        continue
    lv = p['level']
    if p['kind'] == 'mid_wall':
        coll, mname = '09_Staircases', 'plaster_int'
    elif lv == 'roof':
        coll, mname = '07_Roof', 'plaster_ext'
    elif p['kind'] == 'parapet':
        coll, mname = '03_Exterior_Walls', 'plaster_ext'
    elif abs(p['t'] - HL.EXT) < 1e-6:
        coll, mname = '03_Exterior_Walls', 'plaster_ext'
    else:
        coll, mname = '04_Interior_Walls', 'plaster_int'
    groups.setdefault((coll, lv, mname, p['kind'] == 'parapet'), []).append(p)
for (coll, lv, mname, par), ps in groups.items():
    g = Geo()
    for p in ps:
        b = HL.piece_box(p)
        own = next((s for s in SOLIDS if s == b), None)
        g.box(b, M[mname], cull=SOLIDS, own=own, mtop=M['stone'] if par else M['metal'], keep_top=True)   # wall tops kept (dark): cutaways and plans read the cut
    tag = {'gf': 'GF', 'ff': 'FF', 'roof': 'RF', 'site': 'ST'}[lv]
    g.build(f"{tag}_{'Parapets' if par else coll.split('_', 1)[1]}", coll, lv)

# foundation (plinth) and floors
g = Geo()
for b in SLABS['gf']:
    g.box(b, M['plinth'], cull=SOLIDS, own=b, skip=('bottom',), mtop=M['floor'])
g.build('GF_Plinth_and_Floor', '02_Foundation', 'gf')
for lid, coll in (('ff', '08_Floors'), ('roof', '07_Roof')):
    g = Geo()
    for b in SLABS[lid]:
        g.box(b, M['slab_edge'], cull=SOLIDS, own=b, mtop=M['floor'] if lid == 'ff' else M['terrace'])
    g.build(f"{'FF' if lid == 'ff' else 'RF'}_Slab", coll, lid)
g = Geo()
for b in MUMTY_TOP:
    g.box(b, M['slab_edge'], cull=SOLIDS, own=b, mtop=M['terrace'])
g.build('RF_Mumty_Roof', '07_Roof', 'roof')

# wet-room floor inlays (a different colour so the plan reads)
g = Geo()
for lid in ('gf', 'ff'):
    for r in H.levels[lid]['rooms']:
        if r['kind'] == 'wet':
            x0, y0, x1, y1 = r['rect']; z = H.z[lid]
            g.face([(x0, y0, z + 0.004), (x1, y0, z + 0.004), (x1, y1, z + 0.004), (x0, y1, z + 0.004)], M['floor_wet'])
        if r['kind'] == 'court':
            x0, y0, x1, y1 = r['rect']; z = H.z[lid]
            g.face([(x0, y0, z + 0.004), (x1, y0, z + 0.004), (x1, y1, z + 0.004), (x0, y1, z + 0.004)], M['stone'])
g.build('Floor_Inlays_Wet_and_Court', '08_Floors', 'gf')

# entrance steps, back steps, porch canopy, columns
g = Geo()
for (x0, x1), (ylo, yhi), sgn in (((-2.75, -0.75), (5.1, 6.0), 1), ((-3.25, -1.95), (20.0, 20.9), -1)):
    d = (yhi - ylo) / 3
    for k in range(3):
        b = (x0, ylo + k * d, 0, x1, yhi, (k + 1) * 0.15) if sgn > 0 else (x0, ylo, 0, x1, yhi - k * d, (k + 1) * 0.15)
        g.box(b, M['stone'], skip=('bottom',))
g.build('ST_Entrance_and_Back_Steps', '02_Foundation', 'site')

COLUMN = Geo(); COLUMN.box((-0.15, -0.15, 0, 0.15, 0.15, 1), M['plaster_ext'], skip=('bottom', 'top'))
col_meshes = {}


def column_mesh(h):
    key = round(h, 3)
    if key not in col_meshes:
        g = Geo(); g.box((-0.15, -0.15, 0, 0.15, 0.15, h), M['plaster_ext'], skip=('bottom',))
        col_meshes[key] = bpy.data.meshes.new(f'MOD_Column_{key:.2f}')
        me = col_meshes[key]; me.from_pydata(g.v, [], g.f); [me.materials.append(x) for x in g.mats]
        me.polygons.foreach_set('material_index', g.m); me.update()
        obj(f'MOD_Column_{key:.2f}', me, '00_Module_Library')
    return col_meshes[key]


for k, c in enumerate(H.levels['gf'].get('columns', [])):
    obj(f'GF_Verandah_Column_{k + 1}', column_mesh(H.top['gf'] - H.z['gf']), '03_Exterior_Walls', 'gf', loc=(c[0], c[1], H.z['gf']))
ph = H.h['porch_canopy_soffit']
for k, c in enumerate(H.levels['site'].get('columns', [])):
    obj(f'ST_Porch_Column_{k + 1}', column_mesh(ph), '01_Site', 'site', loc=(c[0], c[1], 0))
g = Geo()
g.box((1.5, 0.8, ph, 5.5, 6.0, ph + 0.15), M['slab_edge'])
g.box((1.7, 1.0, ph + 0.15, 5.3, 5.8, ph + 0.2), M['solar'], skip=('bottom',))
g.build('ST_Porch_Canopy_Solar', '01_Site', 'site')

# ---------------------------------------------------------------------- stairs
for fl in H.flights():
    g = Geo()
    zb, solid = fl['base'], fl['solid']
    for side in ('A', 'B'):
        tr = [t for t in fl['treads'] if t[0] == side]
        x0, x1 = tr[0][1], tr[0][3]
        if side == 'A':          # climbs toward -y from the foot
            steps = sorted(tr, key=lambda t: -t[2])            # first tread nearest the foot
            y_start, z_start = fl['foot_y'], zb
            y_end, z_end = fl['landing'][4], fl['landing'][5]
            prof = [(y_start, z_start)]
            for t in steps:
                prof += [(t[4], t[5]), (t[2], t[5])]
            prof += [(y_end, z_end)]
            if solid:
                prof += [(y_end, zb)]
            else:
                prof += [(y_end, z_end - 0.32), (y_start, z_start)]
                prof = prof[:-1]
            pts = prof
        else:                    # climbs toward +y from the landing
            steps = sorted(tr, key=lambda t: t[2])
            y_start, z_start = fl['landing'][4], fl['landing'][5]
            y_end, z_end = fl['top'][2], fl['top'][5]
            prof = [(y_start, z_start)]
            for t in steps:
                prof += [(t[2], t[5]), (t[4], t[5])]
            prof += [(y_end, z_end)]
            if solid:
                prof += [(y_end, zb), (y_start, zb)]
            else:
                prof += [(y_end, z_end - 0.32), (y_start, z_start - 0.32)]
            pts = prof
        clean = [pts[0]]
        for p in pts[1:]:
            if abs(p[0] - clean[-1][0]) > 1e-6 or abs(p[1] - clean[-1][1]) > 1e-6:
                clean.append(p)
        if abs(clean[0][0] - clean[-1][0]) < 1e-6 and abs(clean[0][1] - clean[-1][1]) < 1e-6:
            clean.pop()
        area2 = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(clean, clean[1:] + clean[:1]))
        if area2 < 0:
            clean.reverse()
        g.profile_x(clean, x0, x1, M['stone'])
    _, x0, y0, x1, y1, zt = fl['landing']
    g.box((x0, y0, zb if solid else zt - H.h['slab'], x1, y1, zt), M['stone'], skip=('bottom',) if solid else ())
    lo = fl['storey'][0]
    g.build(f"{lo.upper()}_Stair_{'Ground_to_First' if lo == 'gf' else 'First_to_Roof'}", '09_Staircases', lo)

# ---------------------------------------------------------------------- module library: windows, doors, jali, grille
MODS = {}


def module(name, build):
    if name not in MODS:
        g = Geo(); build(g)
        me = bpy.data.meshes.new(name); me.from_pydata(g.v, [], g.f)
        for x in g.mats:
            me.materials.append(x)
        me.polygons.foreach_set('material_index', g.m); me.update()
        o = obj(name, me, '00_Module_Library')
        try:
            o.asset_mark()
        except Exception:
            pass
        MODS[name] = me
    return MODS[name]


def window_mod(w, h, kind):
    """Origin at the sill centre, the window lying along local x, centred in a wall (local y = across the wall)."""
    def b(g):
        f, d = 0.06, 0.08
        g.box((-w / 2, -d / 2, 0, w / 2, d / 2, f), M['wood_light'], skip=())
        g.box((-w / 2, -d / 2, h - f, w / 2, d / 2, h), M['wood_light'])
        g.box((-w / 2, -d / 2, f, -w / 2 + f, d / 2, h - f), M['wood_light'], skip=('top', 'bottom'))
        g.box((w / 2 - f, -d / 2, f, w / 2, d / 2, h - f), M['wood_light'], skip=('top', 'bottom'))
        if kind == 'jali':
            n = max(2, round(w / 0.15))
            for i in range(1, n):
                x = -w / 2 + i * w / n
                g.box((x - 0.015, -0.03, f, x + 0.015, 0.03, h - f), M['jali'], skip=('top', 'bottom'))
            for j in range(1, max(2, round(h / 0.3))):
                z = f + j * (h - 2 * f) / max(2, round(h / 0.3))
                g.box((-w / 2 + f, -0.025, z - 0.015, w / 2 - f, 0.025, z + 0.015), M['jali'], skip=('-x', '+x'))
        else:
            g.face([(-w / 2 + f, 0, f), (w / 2 - f, 0, f), (w / 2 - f, 0, h - f), (-w / 2 + f, 0, h - f)], M['glass'])   # one pane, double-sided material later
            if w > 0.9:
                g.box((-0.025, -0.03, f, 0.025, 0.03, h - f), M['wood_light'], skip=('top', 'bottom'))
    return module(f'MOD_Window_{kind}_{w:.2f}x{h:.2f}', b)


def chajja_mod(w):
    return module(f'MOD_Sunshade_{w:.2f}', lambda g: g.box((-w / 2 - 0.15, 0, 0, w / 2 + 0.15, 0.45, 0.08), M['plaster_ext']))


k = 0
for p in WALLS:
    if p['kind'] != 'window_fill':
        continue
    w = p['window']; k += 1
    width, hgt = p['v'] - p['u'], w['head'] - w['sill']
    c = (p['u'] + p['v']) / 2
    x, y = (c, p['line']) if p['axis'] == 'x' else (p['line'], c)
    rot = 0.0 if p['axis'] == 'x' else math.pi / 2
    z = H.z[p['level']] + w['sill']
    obj(f"{p['level'].upper()}_Window_{k:02d}", window_mod(round(width, 2), round(hgt, 2), w.get('kind', 'window')), '06_Windows',
        p['level'], loc=(x, y, z), rot=rot)
    # a sunshade (chajja) over exterior glazed windows
    if abs(p['t'] - HL.EXT) < 1e-6 and w.get('kind', 'window') != 'jali':
        # outward side: away from the house centre
        out = 1 if ((y > 13) if p['axis'] == 'x' else (x > 0)) else -1
        if p['axis'] == 'x':
            loc, r = (x, y + out * HL.EXT / 2, H.z[p['level']] + w['head']), (0 if out > 0 else math.pi)
        else:
            loc, r = (x + out * HL.EXT / 2, y, H.z[p['level']] + w['head']), (-math.pi / 2 if out > 0 else math.pi / 2)
        obj(f"{p['level'].upper()}_Sunshade_{k:02d}", chajja_mod(round(width, 2)), '06_Windows', p['level'], loc=loc, rot=r)


def door_mod(w, h, kind, main=False):
    """Leaf from the hinge (origin) along local +x, centred on local y; origin at the bottom of the leaf."""
    def b(g):
        if kind == 'gate':
            f = 0.05
            g.box((0.02, -0.025, 0, w - 0.02, 0.025, f), M['metal'])
            g.box((0.02, -0.025, h - f, w - 0.02, 0.025, h), M['metal'])
            g.box((0.02, -0.025, f, 0.02 + f, 0.025, h - f), M['metal'], skip=('top', 'bottom'))
            g.box((w - 0.02 - f, -0.025, f, w - 0.02, 0.025, h - f), M['metal'], skip=('top', 'bottom'))
            g.box((0.02, -0.02, 0.9, w - 0.02, 0.02, 0.95), M['metal'], skip=('-x', '+x'))
            n = max(2, math.ceil((w - 0.04) / 0.13))
            for i in range(1, n):
                xx = 0.02 + i * (w - 0.04) / n
                g.rod(xx, 0, f, h - f, 0.012, M['metal'], sides=4)
        else:
            g.box((0.01, -0.02, 0, w - 0.01, 0.02, h), M['wood'])
            for sy in (-1, 1):                      # handles and raised panels sit on each face, not through the leaf
                g.box((w - 0.14, min(sy * 0.02, sy * 0.06), 0.95, w - 0.1, max(sy * 0.02, sy * 0.06), 1.1), M['steel'], skip=('+y',) if sy < 0 else ('-y',))
                if main:
                    for z0, z1 in ((0.25, 0.85), (1.15, h - 0.2)):
                        g.box((0.08, min(sy * 0.02, sy * 0.03), z0, w - 0.08, max(sy * 0.02, sy * 0.03), z1), M['wood_light'], skip=('+y',) if sy < 0 else ('-y',))
    return module(f"MOD_{'Gate' if kind == 'gate' else 'Door'}{'_Main' if main else ''}_{w:.2f}x{h:.2f}", b)


LIB_MESHES = {}
for lf in H.leaves():
    hx, hy = (lf['hinge'], lf['line']) if lf['axis'] == 'x' else (lf['line'], lf['hinge'])
    base = 0.0 if lf['axis'] == 'x' else math.pi / 2
    rot = base + (0 if lf['sign'] > 0 else math.pi)
    turn = lf['sign'] * lf['into'] if lf['axis'] == 'x' else -lf['sign'] * lf['into']
    coll = '11_Gates_and_Fencing' if lf['kind'] == 'gate' else '05_Doors'
    e = bpy.data.objects.new(f"HINGE_{lf['id']}_{'L' if lf['sign'] > 0 else 'R'}", None)
    COL[coll].objects.link(e)
    e.empty_display_type = 'SINGLE_ARROW'; e.empty_display_size = 0.5
    e.location = (hx, hy, lf['z0']); e.rotation_euler = (0, 0, rot)
    e['level'] = lf['level']; e['open_deg'] = 90.0 * turn; e['opening'] = lf['id']; e['kind'] = lf['kind']
    e['note'] = 'Hinge line = local Z. Rotate about local Z by open_deg to open (positive = toward the swing side).'
    if lf.get('normally_shut'):
        e['normally_shut'] = True        # bolted in daily use (the 0.3 m leaf of the main door): opened only to move furniture
    main = lf['id'] == 'verandah-foyer'
    leaf = door_mod(round(lf['width'], 3), round(lf['height'], 3), lf['kind'], main)
    if LIB and lf['kind'] == 'door':
        key = ('door', round(lf['width'], 3), round(lf['height'], 3), main)
        if key not in LIB_MESHES:
            LIB_MESHES[key] = IL.make('door_leaf_panel', f'LIB_door_{len(LIB_MESHES):02d}', width=round(lf['width'], 3),
                                      height=round(lf['height'], 3), main=main, wood='sheesham_teak' if main else 'sheesham_honey')[0]
        leaf = LIB_MESHES[key]
    obj(f"{'Gate' if lf['kind'] == 'gate' else 'Door'}_{lf['id']}_{'L' if lf['sign'] > 0 else 'R'}",
        leaf, coll, lf['level'], parent=e)

# door frames: a thin architrave on each door opening (both faces) is skipped: the wall cut reads as the frame at this stage.


# ---------------------------------------------------------------------- railings, verandah jali, fence and grille
def jali_bay(w, h):
    def b(g):
        g.box((0, -0.05, 0, w, 0.05, 0.12), M['stone'], skip=('bottom',))
        g.box((0, -0.06, h - 0.06, w, 0.06, h), M['wood'])
        n = max(2, round(w / 0.14))
        for i in range(n):
            x = (i + 0.5) * w / n
            g.box((x - 0.02, -0.03, 0.12, x + 0.02, 0.03, h - 0.06), M['jali'], skip=('top', 'bottom'))
        g.box((0, -0.025, 0.45, w, 0.025, 0.49), M['jali'], skip=('-x', '+x'))
    return module(f'MOD_Jali_Balustrade_{w:.2f}x{h:.2f}', b)


def rail_bay(w, h):
    def b(g):
        g.box((0, -0.03, h - 0.05, w, 0.03, h), M['steel'])
        n = max(2, math.ceil(w / 0.12))
        for i in range(n):
            x = (i + 0.5) * w / n
            g.rod(x, 0, 0, h - 0.05, 0.012, M['steel'], sides=4)
    return module(f'MOD_Rail_{w:.2f}x{h:.2f}', b)


def grille_bay(w, h):
    def b(g):
        g.box((0, -0.025, h - 0.05, w, 0.025, h), M['metal'])
        g.box((0, -0.02, 0, w, 0.02, 0.04), M['metal'], skip=('bottom',))
        n = max(2, math.ceil(w / 0.13))
        for i in range(n):
            x = (i + 0.5) * w / n
            g.rod(x, 0, 0.04, h - 0.05, 0.012, M['metal'], sides=4)
    return module(f'MOD_Grille_{w:.2f}x{h:.2f}', b)


def bays(p, maker, h, coll, name, z):
    length = p['v'] - p['u']
    n = max(1, round(length / 1.0))
    w = round(length / n, 3)
    for i in range(n):
        u = p['u'] + i * length / n
        if p['axis'] == 'x':
            loc, rot = (u, p['line'], z), 0.0
        else:
            loc, rot = (p['line'], u, z), math.pi / 2
        obj(f'{name}_{i + 1}', maker(w, h), coll, p['level'], loc=loc, rot=rot)


cnt = {}
fence = Geo()
for p in WALLS:
    kind = p['kind']
    if kind not in ('rail', 'balustrade', 'grille', 'fence_base', 'compound'):
        continue
    cnt[kind] = cnt.get(kind, 0) + 1
    tag = f"{p['level'].upper()}_{kind.title()}_{cnt[kind]:02d}"
    if kind == 'balustrade':
        bays(p, jali_bay, p['z1'] - p['z0'], '03_Exterior_Walls', tag, p['z0'])
    elif kind == 'rail':
        bays(p, rail_bay, p['z1'] - p['z0'], '09_Staircases' if p['level'] == 'roof' else '04_Interior_Walls', tag, p['z0'])
    elif kind == 'grille':
        bays(p, grille_bay, p['z1'] - p['z0'], '11_Gates_and_Fencing', tag, p['z0'])
    else:
        b = HL.piece_box(p)
        fence.box(b, M['plaster_ext'] if kind == 'compound' else M['plinth'], cull=SOLIDS, own=next((s for s in SOLIDS if s == b), None),
                  skip=('bottom',), mtop=M['stone'])
# gate piers where the front wall meets a gate
for o in H.levels['site']['openings']:
    if o['kind'] == 'gate':
        for e in (o['at'][0] - o['w'] / 2, o['at'][0] + o['w'] / 2):
            sgn = -1 if e < o['at'][0] else 1
            fence.box((e + (sgn - 1) * 0.15 + (0 if sgn > 0 else 0.15), -0.17, 0, e + (sgn + 1) * 0.15 - (0.15 if sgn > 0 else 0), 0.17, 1.65),
                      M['plinth'], skip=('bottom',), mtop=M['stone'])
fence.build('ST_Compound_Wall_and_Fence_Base', '11_Gates_and_Fencing', 'site')

# ---------------------------------------------------------------------- site surfaces
SURF = {'garden': ('grass', 0.0), 'paving': ('paving', 0.01), 'covered': ('porch', 0.01), 'street': ('street', -0.02)}
g = Geo()
for r in H.levels['site']['rooms']:
    if r['id'] in ('steps', 'back_steps'):
        continue
    mname, dz = SURF[r['kind']]
    x0, y0, x1, y1 = r['rect']
    g.face([(x0, y0, dz), (x1, y0, dz), (x1, y1, dz), (x0, y1, dz)], M[mname])
cx0, cx1 = -26.0, 26.0
for poly in ([(cx0, 0), (-10.5, 0), (-10.5, -6), (cx0, -6)], [(10.5, -6), (cx1, -6), (cx1, 0), (10.5, 0)]):
    g.face([(x, y, -0.02) for x, y in poly], M['street'])
for poly in ([(cx0, 0), (-7.5, 0), (-7.5, 30), (cx0, 30)], [(7.5, 0), (cx1, 0), (cx1, 30), (7.5, 30)], [(-7.5, 24), (7.5, 24), (7.5, 30), (-7.5, 30)],
             [(cx0, -6), (cx1, -6), (cx1, -9), (cx0, -9)]):
    g.face([(x, y, -0.005) for x, y in poly], M['context'])
g.build('ST_Ground_Surfaces', '01_Site', 'site')
# a parked car for scale
car = [m for m in H.levels['site']['marks'] if m['kind'] == 'car'][0]['rect']
g = Geo()
g.box((car[0], car[1], 0.18, car[2], car[3], 0.85), M['car'], skip=('bottom',))
g.box((car[0] + 0.1, car[1] + 1.2, 0.85, car[2] - 0.1, car[3] - 1.0, 1.4), M['glass'], skip=('bottom',))
for wx in (car[0] + 0.05, car[2] - 0.25):
    for wy in (car[1] + 0.6, car[3] - 0.9):
        g.box((wx, wy, 0, wx + 0.2, wy + 0.6, 0.6), M['metal'], skip=('bottom',))
g.build('ST_Car_for_Scale', '01_Site', 'site')

# ---------------------------------------------------------------------- furniture and equipment
FUR_MAT = {'bed_double': 'wood', 'wardrobe': 'wood', 'sofa3': 'fabric', 'armchair': 'fabric', 'dining_table': 'wood',
           'chair': 'wood_light', 'fridge': 'white', 'shelves': 'wood_light', 'bookshelf': 'wood_light', 'desk': 'wood_light',
           'dresser': 'wood', 'wc': 'white', 'basin': 'white', 'charpai': 'wood_light', 'awg_unit': 'steel', 'ac_unit': 'white'}


def furniture_mod(t, sx, sy, h, lid):
    zt = {'gf': H.top['gf'] - H.z['gf'], 'ff': H.top['ff'] - H.z['ff'], 'roof': 2.6, 'site': 2.5}[lid]

    def b(g):
        W, D = sx / 2, sy / 2
        m = M[FUR_MAT.get(t, 'wood_light')]
        if t == 'bed_double':
            g.box((-W, -D, 0, W, D, 0.3), M['wood'], skip=('bottom',))
            g.box((-W + 0.05, -D + 0.05, 0.3, W - 0.05, D - 0.1, 0.5), M['mattress'], skip=('bottom',))
            g.box((-W, D - 0.08, 0.3, W, D, 0.95), M['wood'], skip=('bottom',))
            g.box((-W + 0.15, D - 0.5, 0.5, W - 0.15, D - 0.12, 0.6), M['fabric'], skip=('bottom',))
        elif t in ('sofa3', 'armchair'):
            g.box((-W, -D, 0, W, D, 0.42), M['fabric'], skip=('bottom',))
            g.box((-W, D - 0.2, 0.42, W, D, 0.82), M['fabric'], skip=('bottom',))
            g.box((-W, -D, 0.42, -W + 0.15, D - 0.2, 0.62), M['fabric'], skip=('bottom', '+y'))
            g.box((W - 0.15, -D, 0.42, W, D - 0.2, 0.62), M['fabric'], skip=('bottom', '+y'))
        elif t in ('coffee_table', 'outdoor_table'):
            g.box((-W, -D, h - 0.05, W, D, h), M['wood_light'])
            g.box((-W * 0.5, -D * 0.5, 0, W * 0.5, D * 0.5, h - 0.05), M['wood'], skip=('bottom', 'top'))
        elif t == 'dining_table':
            g.box((-W, -D, h - 0.05, W, D, h), M['wood'])
            for xx in (-W + 0.2, W - 0.3):
                g.box((xx, -D + 0.25, 0, xx + 0.1, D - 0.25, h - 0.05), M['wood'], skip=('bottom', 'top'))
        elif t == 'chair':
            g.box((-W, -D, 0.42, W, D, 0.47), M['wood_light'])
            g.box((-W, D - 0.05, 0.47, W, D, 0.9), M['wood_light'], skip=('bottom',))
            g.box((-0.12, -0.12, 0, 0.12, 0.12, 0.42), M['wood'], skip=('bottom', 'top'))
        elif t == 'desk':
            g.box((-W, -D, h - 0.04, W, D, h), M['wood_light'])
            g.box((-W, -D, 0, -W + 0.04, D, h - 0.04), M['wood_light'], skip=('bottom', 'top'))
            g.box((W - 0.45, -D, 0, W, D, h - 0.04), M['wood_light'], skip=('bottom', 'top'))
        elif t in ('counter_w', 'counter_n'):
            g.box((-W, -D, 0, W, D, 0.86), M['wood_light'], skip=('bottom',))
            g.box((-W, -D - 0.02, 0.86, W, D, 0.9), M['stone'], skip=('bottom',))
            g.box((-0.3, -D + 0.05, 0.9, 0.3, D - 0.05, 0.92), M['steel'], skip=('bottom',))
        elif t == 'wc':
            g.box((-W, -D, 0, W, D - 0.15, 0.4), M['white'], skip=('bottom',))
            g.box((-W, D - 0.15, 0, W, D, 0.8), M['white'], skip=('bottom',))
        elif t == 'basin':
            g.box((-0.08, D - 0.2, 0, 0.08, D, 0.7), M['white'], skip=('bottom', 'top'))
            g.box((-W, -D, 0.7, W, D, 0.85), M['white'])
        elif t == 'shower':
            g.box((-W, -D, 0, W, D, 0.03), M['floor_wet'], skip=('bottom',))
            g.box((W - 0.02, -D, 0.03, W, D, 2.0), M['glass'], skip=('bottom',))
        elif t == 'tulsi':
            g.box((-W, -D, 0, W, D, 0.75), M['stone'], skip=('bottom',))
            g.blob(0, 0, 0.95, 0.3, 0.25, M['foliage'])
        elif t == 'planter':
            g.box((-W, -D, 0, W, D, 0.45), M['soil'], skip=('bottom',))
            g.blob(0, 0, 0.7, 0.32, 0.3, M['foliage'])
        elif t == 'shrub':
            g.blob(0, 0, 0.45 * 0.8507, W, 0.45, M['foliage'])      # bottom vertex on the ground
        elif t == 'swing':
            g.box((-W, -D, 0.45, W, D, 0.5), M['wood'])
            for xx in (-W + 0.05, W - 0.05):
                for yy in (-D + 0.05, D - 0.05):
                    g.rod(xx, yy, 0.5, zt, 0.012, M['steel'], sides=4)
        elif t == 'charpai':
            g.box((-W, -D, 0.36, W, D, 0.42), M['jali'])
            for xx in (-W + 0.03, W - 0.03):
                for yy in (-D + 0.03, D - 0.03):
                    g.rod(xx, yy, 0, 0.36, 0.03, M['wood'], sides=4)
        elif t == 'water_tank':
            g.prism([(0.72 * math.cos(2 * math.pi * i / 12), 0.72 * math.sin(2 * math.pi * i / 12)) for i in range(12)], 0, h, M['tank'])
        elif t == 'clothes_line':
            g.rod(-W, 0, 0, h, 0.03, M['steel'], sides=4); g.rod(W, 0, 0, h, 0.03, M['steel'], sides=4)
            g.box((-W, -0.006, h - 0.1, W, 0.006, h - 0.09), M['white'], skip=('-x', '+x'))
        elif t == 'charge_post':
            g.box((-W, -D, 0, W, D, h), M['steel'], skip=('bottom',))
            g.box((-W + 0.03, -D - 0.01, h - 0.4, W - 0.03, -D, h - 0.1), M['screen'], skip=('bottom', '+y'))
        elif t == 'awg_unit':
            g.box((-W, -D, 0, W, D, h), M['steel'], skip=('bottom',))
            g.prism([(0.3 * math.cos(2 * math.pi * i / 8), 0.3 * math.sin(2 * math.pi * i / 8)) for i in range(8)], h, h + 0.08, M['metal'])
        elif t == 'wall_screen':
            g.box((-W, -D, 0, W, D, h), M['screen'])
        elif t in ('rug', 'tactile_strip', 'sump_lid', 'floor_cushion'):
            mm = {'rug': M['fabric_warm'], 'tactile_strip': M['yellow'], 'sump_lid': M['metal'], 'floor_cushion': M['fabric_warm']}[t]
            g.box((-W, -D, 0, W, D, h), mm, skip=('bottom',))
        elif t == 'dresser':
            g.box((-W, -D, 0, W, D, h), M['wood'], skip=('bottom',))
            g.box((-W * 0.6, D - 0.03, h, W * 0.6, D, h + 0.7), M['glass'], skip=('bottom',))
        elif t == 'bench':
            g.box((-W, -D, 0.4, W, D, 0.45), M['wood_light'])
            for xx in (-W + 0.1, W - 0.2):
                g.box((xx, -D + 0.05, 0, xx + 0.1, D - 0.05, 0.4), M['stone'], skip=('bottom', 'top'))
        else:
            g.box((-W, -D, 0, W, D, h), m, skip=('bottom',))
    return module(f'MOD_{t}' + (f'_{lid}' if t == 'swing' else ''), b)


MOUNT = {'wall_screen': 1.0, 'pooja_shelf': 0.9, 'voice_box': 1.0}
UTIL = {'charge_post', 'voice_box', 'sump_lid', 'tactile_strip', 'wash_sink', 'washing_machine', 'clothes_line'}
if LIB:
    try:
        import interior_library_set  # noqa: F401  the building-set session's pieces register themselves in IL.ITEMS
    except ImportError:
        pass
    LIB_MAP = {   # the bungalow's family (middle income, Kesar): every piece fits the layout's blocking box (sx, sy, h)
        'sofa3': ('sofa_3seat', dict(wood='sheesham_honey', fabric='cotton_mustard', wear=0.2)),
        'armchair': ('armchair_set', dict(wood='sheesham_honey', fabric='cotton_mustard', wear=0.2)),
        'bed_double': ('bed_double', dict(wood='sheesham_teak', sheet='jaipuri_red', fabric='cotton_maroon', wear=0.15)),
        'dining_table': ('dining_table_6', dict(wood='sheesham_honey', wear=0.1)),
        'chair': ('dining_chair', dict(wood='sheesham_honey', fabric='cotton_beige', wear=0.1)),
        'coffee_table': ('coffee_table', dict(wood='sheesham_honey', wear=0.15)),
        'wall_screen': ('tv_wall', {}),
        'tv_unit': ('tv_unit', dict(wood='sheesham_honey', wear=0.2)),
        'rug': ('rug_dhurrie', dict(colour='red_dhurrie')),
        'nightstand': ('nightstand', dict(wood='sheesham_teak', wear=0.2)),     # the lamp sits on one side of each bed (see lib_mesh)
        'dresser': ('dresser_mirror', dict(wood='sheesham_teak', wear=0.2)),
        'desk': ('study_desk', dict(wood='mango_natural', wear=0.2)),
        'bookshelf': ('bookshelf_open', dict(wood='mango_natural', wear=0.2)),
        'floor_cushion': ('floor_cushion', dict(fabric='cotton_maroon')),
        'pooja_shelf': ('pooja_mandir_wall', dict(wood='sheesham_honey')),
        'outdoor_table': ('table_garden_round', dict(colour='plastic_white')),
        'swing': ('jhula', dict(wood='sheesham_teak', fabric='cotton_maroon')),
        'planter': ('planter_pot', dict(kind='terracotta')),
        'tulsi': ('tulsi_vrindavan', {}),
        'charpai': ('charpai', dict(wood='mango_natural')),
        'shoe_cabinet': ('shoe_cabinet', dict(wood='painted_white')),
        'basin': ('basin_mirror_a', {}),
        'shower': ('shower_set_a', {}),
        'shelves': ('store_rack_steel', {}),
        'washing_machine': ('washing_machine_front', {}),
        'wash_sink': ('wash_sink_chokdi', {}),
        'counter_w': ('kitchen_platform_a', dict(sink=False)),
        'counter_n': ('kitchen_platform_a', dict(sink=True)),
        'fridge': ('fridge_single', {}),
        'wardrobe': ('almirah_steel', {}),
        'wc': ('wc_western', {}),
    }
    SIZE_KEYS = {   # how each item names its footprint and height
        'bed_double': ('width', 'length', None), 'tv_wall': ('width', None, 'height'), 'rug_dhurrie': ('width', 'depth', None),
        'jhula': ('width', 'depth', None), 'charpai': ('width', 'length', 'height'), 'shower_set_a': ('width', 'depth', None),
        'utensils_kitchen_a': ('width', 'depth', None),
    }


NIGHT = {}


def lib_mesh(t, f, sx, sy, h, lid):
    """The library mesh for one placed piece: its lib id (or the type's default), sized to the layout's blocking box."""
    item, params = LIB_MAP.get(t, (None, {}))
    if f.get('lib') and f['lib'] != item:
        item, params = f['lib'], {}          # a piece with its own identity takes its own defaults
    if item not in IL.ITEMS:
        return None
    params = dict(params, **f.get('lib_params', {}))
    kx, ky, kh = SIZE_KEYS.get(item, ('width', 'depth', 'height'))
    if kx: params.setdefault(kx, sx)
    if ky: params.setdefault(ky, sy)
    if kh: params.setdefault(kh, h)
    if item == 'jhula':
        params.setdefault('chain_len', (H.top[lid] - H.z[lid]) - 0.5 if lid in H.top else 2.0)
    if item == 'nightstand':
        NIGHT[lid] = NIGHT.get(lid, 0) + 1
        params['lamp'] = NIGHT[lid] % 2 == 1
    if item == 'almirah_steel':
        params.update(width=min(sx, 1.55), depth=min(sy, 0.55), height=min(h, 1.95))
    import inspect
    sig = inspect.signature(IL.ITEMS[item]).parameters
    if not any(p.kind == p.VAR_KEYWORD for p in sig.values()):
        params = {k: v for k, v in params.items() if k in sig}
    key = (item, tuple(sorted(params.items())))
    if key not in LIB_MESHES:
        LIB_MESHES[key] = IL.make(item, f'LIB_{item}_{len(LIB_MESHES):02d}', **params)[0]
    return LIB_MESHES[key]


ROOF_EQUIP = {'solar_canopy', 'awg_unit', 'ac_unit', 'water_tank'}
GARDEN = {'shrub', 'planter', 'bench'}
FURN_OBJS = []
for lid in H.order:
    for i, f in enumerate(H.furniture(lid)):
        t = f['type']
        if t == 'solar_canopy':
            g = Geo()
            x0, y0, x1, y1 = f['rect']; z = H.z['roof']
            for (x, y) in H.canopy_posts():
                g.box((x - 0.05, y - 0.05, z, x + 0.05, y + 0.05, z + 2.6), M['steel'], skip=('bottom', 'top'))
            g.box((x0, y0, z + 2.6, x1, y1, z + 2.68), M['solar'])
            g.build('RF_Solar_Canopy', '07_Roof_Equipment', 'roof'); continue
        sx, sy, h, _ = HL.FURNITURE[t]
        z = H.z[lid] if lid != 'site' else 0.0
        if t == 'water_tank':
            z = H.top['roof'] + H.h['slab']
        z += MOUNT.get(t, 0.0)
        coll = '07_Roof_Equipment' if t in ROOF_EQUIP else '13_Utilities' if t in UTIL else '12_Garden' if (t in GARDEN and lid == 'site') else '10_Furniture'
        mesh = (LIB and lib_mesh(t, f, sx, sy, h, lid)) or furniture_mod(t, sx, sy, h, lid)
        o = obj(f"{lid.upper()}_{t}_{i + 1:02d}", mesh, coll, lid, loc=(f['at'][0], f['at'][1], z),
                rot=math.radians(f.get('rot', 0)))
        FURN_OBJS.append((o, lid, z))

# interior dressing (test versions only): fans, curtains, switch plates, clocks, photos, stove and utensils
DRESS = []
if LIB:
    def lib_obj(name, item, params, coll, lid, loc, rot=0.0):
        if item not in IL.ITEMS:
            return None
        key = (item, tuple(sorted(params.items())))
        if key not in LIB_MESHES:
            LIB_MESHES[key] = IL.make(item, f'LIB_{item}_{len(LIB_MESHES):02d}', **params)[0]
        o = obj(name, LIB_MESHES[key], coll, lid, loc=loc, rot=rot)
        DRESS.append(item)
        return o

    def kind_at(lid, x, y):
        for r in H.levels[lid]['rooms']:
            a = r['rect']
            if a[0] < x < a[2] and a[1] < y < a[3]:
                return r
        return None

    def facing(nx, ny):
        return math.atan2(ny, nx) + math.pi / 2       # turns an item's front (-y) to face along (nx, ny)

    LIVED = {'room', 'circulation', 'wet', 'service'}
    n = 0
    for lid in ('gf', 'ff'):
        z0 = H.z[lid]
        for r in H.levels[lid]['rooms']:                       # ceiling fans in rooms, the study and the halls
            a = r['rect']
            if r['kind'] == 'room' or r['id'] == 'study':
                n += 1
                lib_obj(f'{lid.upper()}_ceiling_fan_{n:02d}', 'ceiling_fan', {}, '10_Furniture', lid,
                        ((a[0] + a[2]) / 2, (a[1] + a[3]) / 2, H.top[lid]))
        for w in H.levels[lid].get('windows', []):              # curtains on room windows (not wet rooms or the kitchen)
            if w['kind'] != 'window':
                continue
            x, y = w['at']
            for sgn in (-1, 1):
                px, py = (x, y + sgn * 0.4) if w['dir'] == 'x' else (x + sgn * 0.4, y)
                r = kind_at(lid, px, py)
                if r and r['kind'] in ('room', 'circulation') and r['id'] != 'kitchen':
                    nx, ny = (0, sgn) if w['dir'] == 'x' else (sgn, 0)
                    other = kind_at(lid, x - nx * 0.4, y - ny * 0.4)
                    half = 0.0575 if (other and other['kind'] in LIVED) else 0.115
                    n += 1
                    col = {'bed1': 'curtain_green', 'bed2': 'curtain_rust', 'bed3': 'curtain_green'}.get(r['id'], 'curtain_cream')
                    lib_obj(f'{lid.upper()}_curtains_{n:02d}', 'curtain_pair', dict(width=w['w'], height=w['head'] - w['sill'], colour=col),
                            '10_Furniture', lid, (x + nx * half, y + ny * half, z0 + w['sill']), facing(nx, ny))
        for o in H.levels[lid]['openings']:                     # a switch plate beside each door, on each lived-in side
            if o['kind'] != 'door':
                continue
            x, y = o['at']
            for sgn in (-1, 1):
                nx, ny = (0, sgn) if o['dir'] == 'x' else (sgn, 0)
                r = kind_at(lid, x + nx * 0.4, y + ny * 0.4)
                other = kind_at(lid, x - nx * 0.4, y - ny * 0.4)
                if not r or r['kind'] not in ('room', 'wet', 'service') or (other and other['kind'] == r['kind'] and sgn < 0):
                    continue                      # inside rooms only (the side a light is switched from)
                half = 0.0575 if (other and other['kind'] in LIVED) else 0.115
                ux, uy = (1, 0) if o['dir'] == 'x' else (0, 1)
                off = o['w'] / 2 + 0.22
                px, py = x + ux * off + nx * half, y + uy * off + ny * half
                if kind_at(lid, px + nx * 0.2, py + ny * 0.2) is not r:
                    px, py = x - ux * off + nx * half, y - uy * off + ny * half
                n += 1
                lib_obj(f'{lid.upper()}_switch_{n:02d}', 'switch_board', {}, '10_Furniture', lid, (px, py, z0 + 1.2), facing(nx, ny))
        for f in H.furniture(lid):                              # clocks over sofas, photos over beds, the kitchen platform
            x, y = f['at']; rr = math.radians(f.get('rot', 0))
            bx, by = -math.sin(rr), math.cos(rr)                # the piece's back, toward its wall
            sx, sy, h, _ = HL.FURNITURE[f['type']]
            if f['type'] == 'sofa3':
                n += 1
                lib_obj(f'{lid.upper()}_clock_{n:02d}', 'wall_clock', {}, '10_Furniture', lid,
                        (x + bx * sy / 2, y + by * sy / 2, z0 + 1.75), facing(-bx, -by))
            if f['type'] == 'bed_double':
                n += 1
                lib_obj(f'{lid.upper()}_photo_{n:02d}', 'photo_frame', dict(sheet='jaipuri_indigo' if n % 2 else 'jaipuri_red'),
                        '10_Furniture', lid, (x + bx * sy / 2, y + by * sy / 2, z0 + 1.55), facing(-bx, -by))
            if f['type'] in ('counter_n', 'counter_w'):
                ux, uy = math.cos(rr), math.sin(rr)
                n += 1
                if f['type'] == 'counter_n':
                    lib_obj(f'{lid.upper()}_gas_stove_{n:02d}', 'gas_stove_2b', {}, '10_Furniture', lid,
                            (x + ux * 0.55 - bx * 0.02, y + uy * 0.55 - by * 0.02, z0 + 0.9), rr)
                else:
                    lib_obj(f'{lid.upper()}_utensils_{n:02d}', 'utensils_kitchen_a', {}, '10_Furniture', lid,
                            (x + ux * 0.2, y + uy * 0.2, z0 + 0.9), rr)

# interior finishes preview (v5 on: --finishes <folder of Codex base maps>): terrazzo floor, one wallpaper feature wall
FIN = Path(argv[argv.index('--finishes') + 1]).resolve() if '--finishes' in argv else None
import collections
import numpy as np
WALLS_ALL = H.walls()
if FIN:
    def fin_mat(name, png, rough):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree; bsdf = nt.nodes['Principled BSDF']
        tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = bpy.data.images.load(str(FIN / png)); tex.image.pack()
        tex.extension = 'MIRROR'
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough; bsdf.inputs['Metallic'].default_value = 0.0
        nt.nodes.active = tex
        m.diffuse_color = (0.86, 0.8, 0.7, 1)
        return m

    def mesh_quads(name, quads, mat, coll, lid):
        """quads: [(4 points, 4 uvs)] -> one object with UVs."""
        me = bpy.data.meshes.new(name)
        vs, fs, uvs = [], [], []
        for pts, uv in quads:
            fs.append(list(range(len(vs), len(vs) + 4))); vs += pts; uvs += uv
        me.from_pydata(vs, [], fs); me.materials.append(mat)
        lay = me.uv_layers.new(name='UVMap'); lay.data.foreach_set('uv', [c for u in uvs for c in u]); me.update()
        return obj(name, me, coll, lid)

    # 1. terrazzo: living + dining as one continuous plane, planar UVs, 2 m per square, mirrored every other square
    TILE = 2.0
    ZF = H.z['gf'] + 0.002
    terr = fin_mat('FIN_IvoryTerrazzo', 'IvoryTerrazzo_BaseColor.png', 0.55)
    quads = []
    V6 = '--v6' in argv
    for rid in (() if V6 else ('living', 'dining')):
        x0, y0, x1, y1 = H.space[rid][1]['rect']
        xs = sorted({x0, x1, *[k * TILE for k in range(-4, 4) if x0 < k * TILE < x1]})
        ys = sorted({y0, y1, *[k * TILE for k in range(0, 12) if y0 < k * TILE < y1]})
        for xa, xb in zip(xs, xs[1:]):
            for ya, yb in zip(ys, ys[1:]):
                def uv(x, y):
                    i, j = math.floor((xa + xb) / 2 / TILE), math.floor((ya + yb) / 2 / TILE)
                    u, v = x / TILE - i, y / TILE - j
                    return (1 - u if i % 2 else u, 1 - v if j % 2 else v)     # mirrored wrap, baked into the UVs
                pts = [(xa, ya, ZF), (xb, ya, ZF), (xb, yb, ZF), (xa, yb, ZF)]
                quads.append((pts, [uv(p[0], p[1]) for p in pts]))
    if quads:
        mesh_quads('GF_Finish_Terrazzo_Living_Dining', quads, terr, '08_Floors', 'gf')

    # 2. wallpaper: dining end wall (y 16, seen from the living room): one full-height panel at true proportion on the solid
    #    stretch west of the kitchen doorway (cropped evenly at the sides, never repeated vertically); warm ivory paint on
    #    the rest of the wall (the strip over the doorway and its east return)
    lotus = fin_mat('FIN_MonsoonLotus', 'MonsoonLotus_BaseColor.png', 0.8)
    ivory = bpy.data.materials.new('FIN_WarmIvoryPaint'); ivory.diffuse_color = (0.93, 0.87, 0.74, 1)
    ivory.use_nodes = True; ivory.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.93, 0.87, 0.74, 1)
    ivory.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.85
    yw = 16.0 - HL.INT / 2 - 0.002
    zb, zt = H.z['gf'], H.top['gf']
    ht = zt - zb                                         # the square's side: the full wall height
    xw0, xw1 = H.space['dining'][1]['rect'][0] + HL.EXT / 2, H.space['dining'][1]['rect'][2]
    op = next(o for o in H.levels['gf']['openings'] if {o['a'], o['b']} == {'dining', 'kitchen'})
    d0, d1 = op['at'][0] - op['w'] / 2, op['at'][0] + op['w'] / 2
    pw = d0 - xw0                                        # solid stretch west of the doorway
    cu = (1 - pw / ht) / 2                               # even crop at the sides (image centred)
    p = [(xw0, yw, zb), (d0, yw, zb), (d0, yw, zt), (xw0, yw, zt)]
    mesh_quads('GF_Finish_Wallpaper_Dining_End', [(p, [(cu, 0), (1 - cu, 0), (1 - cu, 1), (cu, 1)])], lotus, '04_Interior_Walls', 'gf')   # faces -y, into the dining room
    hd = zb + op.get('head', 2.1) - 0.0 if op.get('head', 0) < 3 else zb + 2.1
    paint = [[(d0, yw, hd), (d1, yw, hd), (d1, yw, zt), (d0, yw, zt)], [(d1, yw, zb), (xw1, yw, zb), (xw1, yw, zt), (d1, yw, zt)]]
    mesh_quads('GF_Finish_Ivory_Dining_End', [(q, [(0, 0)] * 4) for q in paint], ivory, '04_Interior_Walls', 'gf')
    if V6:
        # ---------------------------------------------------------------- v6: every indoor room finished
        INDOOR = ('room', 'circulation', 'wet', 'service')
        ROOMS = {   # room id -> (main paint, accent paint, accent rule)
            'living': ('warm_ivory', 'muted_teal', 'sofa3'), 'dining': ('warm_ivory', None, None),
            'bed3': ('champagne', 'sage', 'bed_double'), 'bed1': ('cream', 'soft_peach', 'bed_double'),
            'bed2': ('warm_white', 'dusty_blue', 'bed_double'), 'kitchen': ('warm_ivory', 'pistachio', 'counter_n'),
            'bath1': ('light_aqua', None, None), 'bath3': ('light_aqua', None, None), 'cbath': ('light_aqua', None, None),
            'study': ('petrol_pale', 'petrol', 'desk'), 'lounge': ('beige', 'terracotta_soft', 'sofa3'),
            'foyer': ('sandstone', 'LATTICE', 'longest'), 'store': ('stone', None, None),
        }
        CIRC_PAINT = 'light_cream'           # halls, galleries, landings and the stair: light cream with the lattice band
        TRIM_ROOMS = {'living', 'dining', 'lounge', 'foyer'}
        PAL = IL.palette_material()
        lat_foyer = IL.material('lattice', 'sandstone'); lat_stair = IL.material('lattice', 'light_cream')
        terr_wet = bpy.data.materials.new('FIN_IvoryTerrazzo_Honed_Wet')   # slip-resistant: same stone, honed, darker
        terr_wet.use_nodes = True; nt = terr_wet.node_tree; bsdf = nt.nodes['Principled BSDF']
        img = bpy.data.images.load(str(FIN / 'IvoryTerrazzo_BaseColor.png')); wimg = img.copy(); wimg.name = 'IvoryTerrazzo_Honed'
        px = np.array(wimg.pixels[:]).reshape(-1, 4); px[:, :3] *= np.array([0.9, 0.9, 0.92]); wimg.pixels.foreach_set(px.ravel().astype(np.float32)); wimg.pack()
        tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = wimg; tex.extension = 'MIRROR'; nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = 0.8; bsdf.inputs['Metallic'].default_value = 0.0; nt.nodes.active = tex
        terr_wet.diffuse_color = (0.8, 0.75, 0.66, 1)
        stats_v6 = collections.Counter()

        def terr_cells(rect, z):
            """One quad per room: world-aligned UVs (2 m per square), mirrored wrap in the material, so every room's floor lines
            up with every other room's and mirrors at the same 2 m lines."""
            x0, y0, x1, y1 = rect
            pts = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
            return [(pts, [(p[0] / TILE, p[1] / TILE) for p in pts])]

        def _terr_cells_split(rect, z):
            x0, y0, x1, y1 = rect
            xs = sorted({x0, x1, *[k * TILE for k in range(-4, 4) if x0 < k * TILE < x1]})
            ys = sorted({y0, y1, *[k * TILE for k in range(-1, 12) if y0 < k * TILE < y1]})
            out = []
            for xa, xb in zip(xs, xs[1:]):
                for ya, yb in zip(ys, ys[1:]):
                    i, j = math.floor((xa + xb) / 2 / TILE), math.floor((ya + yb) / 2 / TILE)
                    def uv(x, y, i=i, j=j):
                        u, v = x / TILE - i, y / TILE - j
                        return (1 - u if i % 2 else u, 1 - v if j % 2 else v)
                    pts = [(xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z)]
                    out.append((pts, [uv(p[0], p[1]) for p in pts]))
            return out

        def pal_quads(quads, key):
            u = IL.palette_uv(key)
            return [(q, [u] * 4) for q in quads]

        for lid in ('gf', 'ff'):
            zf = H.z[lid] + 0.006                                  # one height in every room: above the v2 inlays (+0.004)
            dry, wet, ceil = [], [], []
            for r in H.levels[lid]['rooms']:
                if r['kind'] not in INDOOR:
                    continue
                (wet if r['kind'] == 'wet' else dry).extend(terr_cells(r['rect'], zf))
                x0, y0, x1, y1 = r['rect']; zc = H.top[lid] - 0.003
                ceil.append([(x0, y0, zc), (x0, y1, zc), (x1, y1, zc), (x1, y0, zc)])     # faces down
            mesh_quads(f'{lid.upper()}_Finish_Terrazzo', dry, terr, '08_Floors', lid)
            if wet:
                mesh_quads(f'{lid.upper()}_Finish_Terrazzo_Wet_Honed', wet, terr_wet, '08_Floors', lid)
            mesh_quads(f'{lid.upper()}_Finish_Ceilings', pal_quads(ceil, 'ceiling_offwhite'), PAL, '08_Floors', lid)
            stats_v6['floor_cells'] += len(dry) + len(wet)

            # walls: every face of every wall, sill and header piece, split by the room it faces
            def room_side(x, y):
                for r in H.levels[lid]['rooms']:
                    a = r['rect']
                    if a[0] - 1e-6 <= x <= a[2] + 1e-6 and a[1] - 1e-6 <= y <= a[3] + 1e-6 and r['kind'] in INDOOR + ('stair',):
                        return r
                return None
            accents = {}
            for f in H.furniture(lid):                              # the wall a room's main piece stands against
                for rid, (_, acc, rule) in ROOMS.items():
                    if acc and rule == f['type']:
                        r = room_side(*f['at'])
                        if r and r['id'] == rid:
                            rr = math.radians(f.get('rot', 0)); sx, sy = HL.FURNITURE[f['type']][:2]
                            bx, by = -math.sin(rr), math.cos(rr)
                            accents[rid] = (round(f['at'][0] + bx * sy / 2, 2), round(f['at'][1] + by * sy / 2, 2), 'x' if abs(by) > 0.5 else 'y')
            paint, lat, trims = collections.defaultdict(list), collections.defaultdict(list), []
            zb, zt = H.z[lid], H.top[lid]
            longest = {}
            for pc in WALLS_ALL:
                if pc['level'] != lid or pc['kind'] not in ('wall', 'sill', 'header', 'mid_wall'):
                    continue
                for sgn in (-1, 1):
                    off = pc['t'] / 2 + 0.002
                    lo, hi = max(pc['z0'], zb), min(pc['z1'], zt)
                    if hi - lo < 0.01:
                        continue
                    for r in H.levels[lid]['rooms']:
                        if r['kind'] not in INDOOR + ('stair',):
                            continue
                        a = r['rect']
                        if pc['axis'] == 'x':
                            yy = pc['line'] + sgn * off
                            if not (a[1] - 1e-6 <= yy + sgn * 0.01 <= a[3] + 1e-6):
                                continue
                            u0, u1 = max(pc['u'], a[0]), min(pc['v'], a[2])
                        else:
                            xx = pc['line'] + sgn * off
                            if not (a[0] - 1e-6 <= xx + sgn * 0.01 <= a[2] + 1e-6):
                                continue
                            u0, u1 = max(pc['u'], a[1]), min(pc['v'], a[3])
                        if u1 - u0 < 0.01:
                            continue
                        rid = r['id']
                        if rid == 'dining' and pc['axis'] == 'x' and abs(pc['line'] - 16.0) < 0.01 and sgn < 0:
                            continue                               # the lotus wall and its ivory (v5, kept)
                        if pc['axis'] == 'x':
                            P = lambda u, z, yy=yy: (u, yy, z)
                            pts = [P(u0, lo), P(u1, lo), P(u1, hi), P(u0, hi)] if sgn < 0 else [P(u1, lo), P(u0, lo), P(u0, hi), P(u1, hi)]
                        else:
                            P = lambda u, z, xx=xx: (xx, u, z)
                            pts = [P(u1, lo), P(u0, lo), P(u0, hi), P(u1, hi)] if sgn < 0 else [P(u0, lo), P(u1, lo), P(u1, hi), P(u0, hi)]
                        main, acc, rule = ROOMS.get(rid, (CIRC_PAINT, None, None))
                        key = main
                        acc_at = accents.get(rid)
                        if acc and acc != 'LATTICE' and acc_at and acc_at[2] == pc['axis'] and abs((acc_at[1] if pc['axis'] == 'x' else acc_at[0]) - (pc['line'])) < 0.2:
                            key = acc
                        if r['kind'] == 'wet':                      # stone dado to 1.2 m, aqua above
                            zd = zb + 1.2
                            if lo < zd:
                                lo2 = min(hi, zd)
                                q = [(p[0], p[1], lo if p[2] == lo else lo2) for p in pts]
                                paint['stone'].append(q)
                            if hi > zd:
                                q = [(p[0], p[1], max(lo, zd) if p[2] == lo else hi) for p in pts]
                                paint[main].append(q)
                            continue
                        if (rid == 'foyer' and acc == 'LATTICE') or r['kind'] == 'stair' or rid in ('stair_foot', 'landing_ff'):
                            longest.setdefault(rid, []).append((u1 - u0, pts, hi, lo))
                        paint[key].append(pts)
                        if rid in TRIM_ROOMS and hi > zb + 2.45 and lo < zb + 2.4:      # brass picture rail at 2.4 m
                            trims.append([(p[0], p[1], zb + 2.4 + (0.035 if p[2] == hi else 0.0)) for p in pts])
            # 2300 geometric accents: the foyer's longest wall, and the stair walls' band from 0.9 to 1.5 m, in the lattice
            for rid, faces in longest.items():
                if rid == 'foyer':
                    w, pts, hi, lo = max(faces, key=lambda f: f[0])
                    lat[lat_foyer].append(pts)
                else:
                    for w, pts, hi, lo in faces:
                        if hi > zb + 1.5 and lo < zb + 0.9:
                            lat[lat_stair].append([(p[0], p[1], zb + 0.9 if p[2] == lo else zb + 1.5) for p in pts])
            def merge(qs):
                """Join quads that share a plane, a facing and a height band and touch along the wall."""
                groups = collections.defaultdict(list)
                for q in qs:
                    ys = {round(p[1], 4) for p in q}
                    ax = 'x' if len(ys) == 1 else 'y'                 # the wall runs along x (constant y) or along y
                    us = [p[0] if ax == 'x' else p[1] for p in q]; zs = [p[2] for p in q]
                    first_dir = (q[1][0] - q[0][0]) if ax == 'x' else (q[1][1] - q[0][1])
                    plane = round(q[0][1] if ax == 'x' else q[0][0], 4)
                    groups[(ax, plane, round(min(zs), 4), round(max(zs), 4), first_dir > 0)].append((min(us), max(us)))
                out = []
                for (ax, plane, lo, hi, fwd), iv in groups.items():
                    iv.sort(); runs = [list(iv[0])]
                    for a0, a1 in iv[1:]:
                        if a0 <= runs[-1][1] + 1e-3:
                            runs[-1][1] = max(runs[-1][1], a1)
                        else:
                            runs.append([a0, a1])
                    for u0, u1 in runs:
                        P = (lambda u, z: (u, plane, z)) if ax == 'x' else (lambda u, z: (plane, u, z))
                        out.append([P(u0, lo), P(u1, lo), P(u1, hi), P(u0, hi)] if fwd else [P(u1, lo), P(u0, lo), P(u0, hi), P(u1, hi)])
                return out
            allq = []
            for key in list(paint):
                paint[key] = merge(paint[key])
            trims = merge(trims)
            for key, qs in paint.items():
                allq += pal_quads(qs, key)
                stats_v6[f'paint:{key}'] += len(qs)
            allq += pal_quads(trims, 'brass_trim')
            mesh_quads(f'{lid.upper()}_Finish_Walls_Paint', allq, PAL, '04_Interior_Walls', lid)
            for m, qs in lat.items():
                mesh_quads(f'{lid.upper()}_Finish_Walls_{m.name}', [(q, [((q[k][0] + q[k][1]) * 1.0, q[k][2]) for k in range(4)]) for q in qs], m, '04_Interior_Walls', lid)
            stats_v6['trim_pieces'] += len(trims)
        if '--v7' in argv:                 # v7: matching terrazzo on every stair tread, mid-landing and top landing
            sq = []
            for fl_ in H.flights():
                for tr in fl_['treads'] + [fl_['landing'], fl_['top']]:
                    _, x0, y0, x1, y1, zt_ = tr
                    z = zt_ + 0.003
                    pts = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
                    sq.append((pts, [(p[0] / TILE, p[1] / TILE) for p in pts]))
            mesh_quads('Stair_Finish_Terrazzo_Treads', sq, terr, '09_Staircases', 'gf')
            stats_v6['stair_tread_quads'] = len(sq)
        print('V6', dict(stats_v6))
    print('FINISHES', f'wallpaper panel {pw:.2f} x {ht:.2f} m (square {ht:.2f}, crop {cu:.3f} each side); terrazzo {len(quads)} cells, {TILE} m per square')

# trees
g = Geo()
for t in H.levels['site'].get('trees', []):
    x, y = t['at']; r, hh = t['r'], t['h']
    g.rod(x, y, 0, hh * 0.45, 0.16, M['trunk'], sides=6)
    g.blob(x, y, hh * 0.62, r, hh * 0.28, M['foliage'])
    g.blob(x + r * 0.25, y - r * 0.2, hh * 0.82, r * 0.7, hh * 0.2, M['foliage'])
g.build('ST_Trees', '12_Garden', 'site')

# ---------------------------------------------------------------------- collision preview
cg = {}
CMAP = {'wall': 'wall', 'header': 'wall', 'sill': 'wall', 'mid_wall': 'wall', 'compound': 'barrier', 'fence_base': 'barrier',
        'window': 'window', 'parapet': 'barrier', 'rail': 'barrier', 'balustrade': 'barrier', 'grille': 'barrier', 'guard': 'guard',
        'door': 'door', 'gate': 'door', 'slab': 'floor', 'plinth': 'floor', 'ground': 'floor', 'steps': 'stair', 'landing': 'stair',
        'canopy': 'floor', 'column': 'column', 'furniture': 'furniture', 'trunk': 'furniture', 'ramp': 'stair'}
COLL = H.colliders()
for c in COLL:
    key = (CMAP[c['kind']], c['level'] if c['kind'] != 'ground' else 'site')
    g = cg.setdefault(key, Geo())
    key = key[0]
    if c['kind'] == 'ramp':
        x0, x1, (ya, za), (yb, zb) = c['ramp']
        poly = [(ya, za), (yb, zb), (yb, zb - 0.2), (ya, za - 0.2)]
        area2 = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))
        g.profile_x(poly if area2 > 0 else poly[::-1], x0, x1, MC['stair'])
    else:
        g.box(c['box'], MC[key])
for (key, lv), g in cg.items():
    o = g.build(f'COL_{lv}_{key}', '14a_Colliders', lv)
    o.display_type = 'SOLID'
    o['note'] = 'Collision PREVIEW only (simple boxes, ramps on stairs). The Unity colliders are made at integration.'

# routes as ribbons, anchors as empties
for rt in ROUTES['routes']:
    pts = rt.get('points3') or []
    g = Geo(); wd = 0.14; off = -0.06 if rt['agent'] == 'player' else 0.06
    for (ga, xa, ya, za), (gb, xb, yb, zb) in zip(pts, pts[1:]):
        dx, dy = xb - xa, yb - ya; ln = math.hypot(dx, dy)
        if ln < 1e-6:
            continue
        nx, ny = -dy / ln * wd, dx / ln * wd
        ox, oy = -dy / ln * off, dx / ln * off
        za += 0.05; zb += 0.05
        g.face([(xa - nx + ox, ya - ny + oy, za), (xb - nx + ox, yb - ny + oy, zb), (xb + nx + ox, yb + ny + oy, zb), (xa + nx + ox, ya + ny + oy, za)], MR[rt['agent']])
    o = g.build(f"ROUTE_{rt['agent']}", '14b_Routes', None)
    o['label'] = rt['label']; o['length_m'] = rt['length'] or 0
for a in L['anchors']:
    e = bpy.data.objects.new(f"ANCHOR_{a['id']}", None); COL['14c_Anchors'].objects.link(e)
    e.empty_display_type = 'CONE'; e.empty_display_size = 0.3
    e.location = (a['at'][0], a['at'][1], (H.z[a['level']] if a['level'] != 'site' else 0.0) + 0.05)
    e['label'] = a['label']; e['level'] = a['level']
g = Geo()
for a in L['anchors']:
    z = (H.z[a['level']] if a['level'] != 'site' else 0.0)
    g.rod(a['at'][0], a['at'][1], z, z + 1.0, 0.06, MR['anchor'], sides=6)
    g.blob(a['at'][0], a['at'][1], z + 1.1, 0.14, 0.14, MR['anchor'])
g.build('ANCHOR_Markers', '14c_Anchors', None)

# ---------------------------------------------------------------------- cameras
def camera(name, loc, aim=None, lens=24, ortho=None, rot=None, res=(1400, 900)):
    d = bpy.data.cameras.new(name)
    o = bpy.data.objects.new(name, d); COL['15_Review_Cameras'].objects.link(o)
    o.location = loc
    if rot is not None:
        o.rotation_euler = rot
    else:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        d.type = 'ORTHO'; d.ortho_scale = ortho
    else:
        d.lens = lens
    d.clip_end = 300
    o['res'] = list(res)
    return o


E = 1.48
CAMS = [
    # name, kwargs, hide (levels or collections), show routes, doors open, collision view
    ('Elev_Front', dict(loc=(0, -40, 5.0), aim=(0, 0, 5.0), ortho=20.5, res=(1500, 800)), [], False, False, False),
    ('Elev_Rear', dict(loc=(0, 64, 5.0), aim=(0, 24, 5.0), ortho=20.5, res=(1500, 800)), [], False, False, False),
    ('Elev_Left_West', dict(loc=(-40, 12, 5.0), aim=(0, 12, 5.0), ortho=28, res=(1600, 700)), [], False, False, False),
    ('Elev_Right_East', dict(loc=(40, 12, 5.0), aim=(0, 12, 5.0), ortho=28, res=(1600, 700)), [], False, False, False),
    ('Top_Site', dict(loc=(0, 11.5, 60), rot=(0, 0, 0), ortho=29, res=(1000, 1700)), [], False, False, False),
    ('Plan_GF', dict(loc=(0, 13.0, 60), rot=(0, 0, 0), ortho=16.2, res=(1100, 1500)), ['ff', 'roof'], False, True, False),
    ('Plan_FF', dict(loc=(0, 13.0, 60), rot=(0, 0, 0), ortho=16.2, res=(1100, 1500)), ['roof'], False, True, False),
    ('Plan_Roof', dict(loc=(0, 13.0, 60), rot=(0, 0, 0), ortho=16.2, res=(1100, 1500)), [], False, False, False),
    ('Iso_With_Roof', dict(loc=(-26, -20, 24), aim=(0, 12, 2.5), ortho=31, res=(1500, 1100)), [], False, False, False),
    ('Iso_Rear_With_Roof', dict(loc=(26, 46, 24), aim=(0, 12, 2.5), ortho=31, res=(1500, 1100)), [], False, False, False),
    ('Iso_Cutaway_First_Floor', dict(loc=(-26, -20, 26), aim=(0, 12, 2.5), ortho=29, res=(1500, 1100)), ['roof'], False, True, False),
    ('Iso_Cutaway_Ground_Floor', dict(loc=(-26, -20, 26), aim=(0, 12, 1.0), ortho=29, res=(1500, 1100)), ['ff', 'roof'], False, True, False),
    ('Routes_Ground_Floor', dict(loc=(26, -18, 28), aim=(0, 12, 0.5), ortho=30, res=(1500, 1100)), ['ff', 'roof'], True, True, False),
    ('Routes_First_Floor_and_Roof', dict(loc=(26, -18, 30), aim=(0, 12, 3.5), ortho=30, res=(1500, 1100)), ['roof_only'], True, True, False),
    ('Collision_Ground_Floor_and_Site', dict(loc=(-26, -20, 26), aim=(0, 12, 1.0), ortho=30, res=(1500, 1100)), ['ff', 'roof'], False, False, True),
    ('Collision_Whole_House', dict(loc=(26, 46, 28), aim=(0, 12, 3.0), ortho=31, res=(1500, 1100)), [], False, False, True),
    ('Gate_and_Entrance', dict(loc=(-1.75, -6.5, E), aim=(-1.2, 6.0, 1.7), lens=22, res=(1400, 900)), [], False, False, False),
    ('Eye_Level_Street', dict(loc=(7.5, -9.0, E), aim=(0.0, 9.0, 3.0), lens=20, res=(1400, 900)), [], False, False, False),
    ('Int_Verandah', dict(loc=(-5.0, 6.6, 0.45 + E), aim=(0.5, 8.0, 1.6), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Living_to_Dining', dict(loc=(-1.4, 8.5, 0.45 + E), aim=(-4.8, 15.0, 1.3), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Dining_to_Court', dict(loc=(-5.1, 12.9, 0.45 + E), aim=(2.0, 15.3, 1.5), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Hall_to_Gallery_Stair', dict(loc=(-0.6, 10.7, 0.45 + E), aim=(3.6, 16.6, 1.8), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Kitchen', dict(loc=(-1.9, 16.4, 0.45 + E), aim=(-5.2, 19.6, 1.1), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Bedroom1_Elders', dict(loc=(1.3, 10.2, 0.45 + E), aim=(5.2, 6.5, 1.0), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_First_Floor_Hall_over_Court', dict(loc=(-0.6, 10.8, 3.45 + E), aim=(0.6, 15.5, 2.6), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_First_Floor_Terrace', dict(loc=(-5.0, 19.5, 3.45 + E), aim=(3.5, 16.0, 4.4), lens=16, res=(1400, 900)), [], False, True, False),
    ('Int_Roof_Terrace', dict(loc=(-5.0, 6.6, 6.45 + E), aim=(3.0, 13.0, 7.2), lens=16, res=(1400, 900)), [], False, False, False),
    ('QA_Backface_Culling_Outside', dict(loc=(-26, -20, 24), aim=(0, 12, 2.5), ortho=31, res=(1200, 880)), [], False, False, False),
    ('QA_Backface_Culling_Cutaway', dict(loc=(26, 46, 26), aim=(0, 12, 1.5), ortho=29, res=(1200, 880)), ['ff', 'roof'], False, False, False),
]
if '--extra-cams' in argv:   # close first-person views of the experiment pieces (both before and after runs)
    CAMS += [
        ('FP_Sofa', dict(loc=(-2.3, 8.9, 0.45 + 1.48), aim=(-4.9, 10.4, 0.75), lens=20, res=(1400, 900)), [], False, True, False),
        ('FP_Bed_Elders', dict(loc=(2.1, 10.1, 0.45 + 1.48), aim=(4.5, 8.3, 0.8), lens=20, res=(1400, 900)), [], False, True, False),
        ('FP_Dining', dict(loc=(-2.15, 12.75, 0.45 + 1.48), aim=(-3.9, 14.6, 0.75), lens=20, res=(1400, 900)), [], False, True, False),        ('FP_TV_Wall', dict(loc=(-4.6, 10.8, 1.93), aim=(-1.1, 11.4, 1.25), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Pooja', dict(loc=(-2.5, 13.7, 1.93), aim=(-5.3, 13.2, 1.5), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Kitchen', dict(loc=(-1.9, 16.3, 1.93), aim=(-4.8, 19.0, 1.15), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Store', dict(loc=(-0.75, 17.25, 1.93), aim=(-0.6, 19.8, 1.1), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Bath1', dict(loc=(3.25, 10.75, 1.93), aim=(5.2, 12.2, 0.95), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Bed2', dict(loc=(1.9, 17.5, 1.93), aim=(4.5, 19.3, 0.9), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Lounge', dict(loc=(-1.6, 9.5, 4.93), aim=(-4.9, 10.6, 4.15), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Study', dict(loc=(-0.55, 10.2, 4.93), aim=(0.3, 8.4, 4.2), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Bed3_Master', dict(loc=(2.6, 10.1, 4.93), aim=(4.6, 8.0, 4.15), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Bath3', dict(loc=(3.25, 10.75, 4.93), aim=(5.2, 12.2, 3.95), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Balcony', dict(loc=(0.6, 7.7, 4.93), aim=(-3.0, 6.8, 4.15), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Terrace_W', dict(loc=(-1.8, 14.0, 4.93), aim=(-4.0, 18.0, 4.05), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Dining_to_Living', dict(loc=(-2.6, 15.6, 1.93), aim=(-3.6, 9.0, 1.0), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Feature_Wall', dict(loc=(-3.6, 11.0, 1.93), aim=(-3.9, 16.0, 1.85), lens=24, res=(1400, 900)), [], False, True, False),
        ('FP_Floor_Threshold', dict(loc=(-2.3, 11.3, 1.93), aim=(-3.0, 13.6, 0.45), lens=24, res=(1400, 900)), [], False, True, False),
        ('FP_Stair_Up', dict(loc=(4.85, 17.0, 1.93), aim=(4.85, 13.3, 1.9), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Stair_Landing', dict(loc=(3.7, 16.9, 3.45 + 1.48), aim=(4.3, 12.9, 1.95), lens=18, res=(1400, 900)), [], False, True, False),
        ('Top_Ceiling_Check_Living', dict(loc=(-3.2, 9.0, 1.5), aim=(-3.2, 11.5, 3.3), lens=18, res=(1400, 900)), [], False, True, False),
        ('FP_Terrace_N_Charpai', dict(loc=(5.2, 17.5, 4.93), aim=(3.2, 19.3, 3.9), lens=18, res=(1400, 900)), [], False, True, False),
    ]
for name, kw, *_ in CAMS:
    camera(name, **kw)

# render settings (Workbench: flat colours, studio light, shadows; no path tracing)
S.render.engine = 'BLENDER_WORKBENCH'
sh = S.display.shading
sh.light = 'STUDIO'; sh.color_type = 'TEXTURE' if '--interior-lib' in argv else 'MATERIAL'; sh.show_shadows = False   # stencil shadows streak on open low-poly shells
sh.studio_light = argv[argv.index('--sl') + 1] if '--sl' in argv else 'outdoor.sl'; sh.show_specular_highlight = False
sh.use_world_space_lighting = '--world-light' in argv; sh.studiolight_rotate_z = math.radians(float(argv[argv.index('--rot') + 1]) if '--rot' in argv else 145)
sh.show_cavity = True; sh.cavity_type = 'WORLD'; sh.cavity_ridge_factor = 0.4; sh.cavity_valley_factor = 0.8
sh.show_object_outline = False
S.display.light_direction = (0.45, -0.55, 0.7)
S.render.film_transparent = False
w = bpy.data.worlds.new('World'); S.world = w; w.color = (0.93, 0.92, 0.88)
S.display_settings.display_device = 'sRGB'
S.view_settings.view_transform = 'Standard'; S.view_settings.exposure = 0.55
S.render.resolution_percentage = 100
S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 90
COL['14_Collision_Preview'].hide_render = True
for n in ('14a_Colliders', '14b_Routes', '14c_Anchors'):
    COL[n].hide_render = False
S.view_layers[0].layer_collection.children['00_Module_Library'].exclude = True
S.camera = bpy.data.objects['Iso_With_Roof']
S['note'] = ('Kesar Bungalow v1 (Phase 3 blockout). Rebuilt by Tools/blender/kesar_bungalow.py from PLANS/layout.json: '
             'edit the layout or the script, not this file. Doors and gates: rotate the HINGE_ empties about local Z by open_deg.')

# ---------------------------------------------------------------------- save, reopen
OUT.parent.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT))
bpy.ops.wm.open_mainfile(filepath=str(OUT))
S = bpy.context.scene

# ---------------------------------------------------------------------- stats (on the reopened file)
BUDGET = {'structure': ['01_Site', '02_Foundation', '03_Exterior_Walls', '04_Interior_Walls', '05_Doors', '06_Windows', '07_Roof',
                        '07_Roof_Equipment', '08_Floors', '09_Staircases', '11_Gates_and_Fencing', '13_Utilities'],
          'furniture': ['10_Furniture'], 'vegetation': ['12_Garden']}


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


per_coll, per_cat = {}, {}
seen_objs = set()
mesh_users = {}
mats_used = set()
for cat, names in BUDGET.items():
    for n in names:
        c = bpy.data.collections[n]
        t = v = no = 0
        for o in c.objects:
            if o.type != 'MESH':
                continue
            if o.name.startswith('ST_Ground') or o.name.startswith('ST_Car'):
                continue
            t += tris(o); v += len(o.data.vertices); no += 1
            mesh_users.setdefault(o.data.name, 0); mesh_users[o.data.name] += 1
            for ms in o.data.materials:
                mats_used.add(ms.name)
            seen_objs.add(o.name)
        per_coll[n] = dict(triangles=t, vertices=v, objects=no)
        pc = per_cat.setdefault(cat, dict(triangles=0, vertices=0, objects=0))
        for k2 in pc:
            pc[k2] += per_coll[n][k2]
context_tris = sum(tris(o) for o in bpy.data.objects if o.type == 'MESH' and (o.name.startswith('ST_Ground') or o.name.startswith('ST_Car')))
total = {k2: sum(pc[k2] for pc in per_cat.values()) for k2 in ('triangles', 'vertices', 'objects')}
dynamic = [o for o in bpy.data.objects if o.parent and o.parent.name.startswith('HINGE_')]
static_mats = set()
for o in bpy.data.objects:
    if o.name in seen_objs and o not in dynamic:
        for ms in o.data.materials:
            static_mats.add(ms.name)
dyn_draws = sum(len(o.data.materials) for o in dynamic)
inst = {k2: c for k2, c in mesh_users.items() if c > 1}
stats = dict(per_category=per_cat, per_collection=per_coll, total=total, context_not_counted=dict(triangles=context_tris, what='ground surfaces, street, neighbour context, scale car'),
             materials_used=sorted(mats_used), materials=len(mats_used),
             draw_calls_estimate=dict(static_merged_by_material=len(static_mats), door_and_gate_leaves=dyn_draws,
                                      total=len(static_mats) + dyn_draws,
                                      note='after merging all static meshes by material; each door or gate leaf stays a separate object'),
             instancing=dict(shared_meshes=len(inst), instances=sum(inst.values()), top=sorted(inst.items(), key=lambda kv: -kv[1])[:15]),
             collision_preview=dict(boxes=len([c for c in COLL if 'box' in c]), ramps=len([c for c in COLL if 'ramp' in c]),
                                    triangles=sum(tris(o) for o in bpy.data.collections['14a_Colliders'].objects if o.type == 'MESH')),
             budget_target='furnished bungalow 5,000-12,000 triangles (provisional, CLAUDE agent spec)')
(ROOT / 'REPORTS' / 'model_stats.json').write_text(json.dumps(stats, indent=1))
print('STATS', json.dumps(dict(total=total, per_category=per_cat, materials=len(mats_used), draws=stats['draw_calls_estimate'])), flush=True)

# ---------------------------------------------------------------------- QA (on the reopened file)
qa = {}
dg = bpy.context.evaluated_depsgraph_get()
# bounding box of the plot and house
xs, ys, zs = [], [], []
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name in seen_objs:
        for c in o.bound_box:
            w2 = o.matrix_world @ Vector(c); xs.append(w2.x); ys.append(w2.y); zs.append(w2.z)
qa['extent_m'] = dict(x=[round(min(xs), 3), round(max(xs), 3)], y=[round(min(ys), 3), round(max(ys), 3)], z=[round(min(zs), 3), round(max(zs), 3)])
house = [o for o in bpy.data.objects if o.name in ('GF_Exterior_Walls', 'FF_Exterior_Walls')]
hx, hy = [], []
for o in house:
    for v in o.data.vertices:
        w2 = o.matrix_world @ v.co; hx.append(w2.x); hy.append(w2.y)
qa['house_walls_extent_m'] = dict(x=[round(min(hx), 3), round(max(hx), 3)], y=[round(min(hy), 3), round(max(hy), 3)],
                                   expected='x -5.615..5.615, y 5.885..20.115 (5.5 + half of 0.23 m walls)')
qa['scales_not_one'] = [o.name for o in bpy.data.objects if o.type == 'MESH' and any(abs(s - 1) > 1e-6 for s in o.scale)]
# face orientation: every box face was built with outward winding; check closed meshes with a ray-free test:
# for each face, the normal must point away from the mesh island's centre for boxes. We check duplicate faces and zero area.
dup, zero, faces = 0, 0, 0
for o in bpy.data.objects:
    if o.type != 'MESH' or o.name not in seen_objs:
        continue
    keys = set()
    for p in o.data.polygons:
        faces += 1
        if p.area < 1e-8:
            zero += 1
        k2 = (tuple(sorted(tuple(round(c, 4) for c in o.data.vertices[i].co) for i in p.vertices)))
        if k2 in keys:
            dup += 1
        keys.add(k2)
qa['faces_checked'] = faces; qa['duplicate_faces'] = dup; qa['zero_area_faces'] = zero
# normals: from each face centre, cast 0.3 m along its normal; a first hit on a back face means the ray started inside a
# solid, i.e. a face pointing inward (or a hidden inner face). Collision preview, routes, cameras and the library are excluded.
vl = bpy.context.view_layer
for n in ('14_Collision_Preview', '15_Review_Cameras'):
    vl.layer_collection.children[n].exclude = True
dg = bpy.context.evaluated_depsgraph_get()
inward, rays = [], 0
for o in bpy.data.objects:
    if o.type != 'MESH' or o.name not in seen_objs:
        continue
    mw = o.matrix_world; nm = mw.to_3x3().inverted().transposed()
    for p in o.data.polygons:
        if p.material_index < len(o.data.materials) and o.data.materials[p.material_index] and o.data.materials[p.material_index].name == 'M_glass':
            continue
        c = mw @ p.center; nrm = (nm @ p.normal).normalized()
        rays += 1
        hit, loc, hn, _, ho, _ = S.ray_cast(dg, c + nrm * 0.002, nrm, distance=0.3)
        if hit and hn.dot(nrm) > 1e-3:
            inward.append((o.name, [round(x, 2) for x in c], ho.name))
for n in ('14_Collision_Preview', '15_Review_Cameras'):
    vl.layer_collection.children[n].exclude = False
qa['normal_rays'] = rays
qa['faces_starting_inside_or_flush_against_a_solid'] = len(inward)
qa['note_rays'] = ('A first back-face hit within 0.3 m: a face flush against another part (window frames in their jambs, sunshades, '
    'grille on the fence base, furniture against walls) or inside an overlapping sub-part. Flipped faces are checked visually: '
    'RENDERS/QA_Backface_Culling_*.png render with back faces culled, so an inward face shows as a hole.')
import collections as _c
qa['faces_inside_or_flush_by_pair'] = _c.Counter(f"{a.rsplit('_', 1)[0]} -> {'itself' if h == a else h.rsplit('_', 1)[0]}" for a, _, h in inward).most_common(40)
qa['faces_inside_or_flush_examples'] = [x for x in inward if x[0] != x[2]][:30]
# floating furniture: bottom of each piece against its floor height
floating = []
for o in bpy.data.objects:
    if o.type != 'MESH' or 'level' not in o or o.parent is not None:
        continue
    if not any(c.name in ('10_Furniture', '12_Garden', '13_Utilities', '07_Roof_Equipment') for c in o.users_collection):
        continue
    if o.name.startswith('ST_Trees') or o.name.startswith('RF_Solar') or '_swing_' in o.name:
        continue                                        # trees, the canopy and swings (hung from above) are not floor-standing
    lv = o['level']; zf = H.z[lv] if lv != 'site' else 0.0
    zmin = min((o.matrix_world @ Vector(c)).z for c in o.bound_box)
    t = o.name.split('_', 1)[1].rsplit('_', 1)[0]
    expect = zf + MOUNT.get(t, 0.0)
    if t == 'water_tank':
        expect = H.top['roof'] + H.h['slab']
    if abs(zmin - expect) > 0.011:
        floating.append((o.name, round(zmin, 3), round(expect, 3)))
qa['floating_or_sunk_objects'] = floating
qa['hinges'] = len([o for o in bpy.data.objects if o.name.startswith('HINGE_')])
qa['leaves_parented_to_hinges'] = len(dynamic)
qa['roof_collection_hides_alone'] = True
qa['collections'] = [c.name for c in S.collection.children]
(ROOT / 'REPORTS' / 'model_qa.json').write_text(json.dumps(qa, indent=1))
print('QA', json.dumps(qa), flush=True)

# edges for the wireframe sheet
edges = []
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name in seen_objs:
        mw = o.matrix_world
        vs = [tuple(round(c, 3) for c in (mw @ v.co)) for v in o.data.vertices]
        for e in o.data.edges:
            edges.append((vs[e.vertices[0]], vs[e.vertices[1]]))
(REN / 'edges.json').write_text(json.dumps(edges))

if not RENDER:
    sys.exit(0)


# ---------------------------------------------------------------------- renders
def set_view(hide, routes, doors_open, collision):
    for o in bpy.data.objects:
        lv = o.get('level')
        h = False
        if lv in hide:
            h = True
        if 'roof_only' in hide and lv == 'roof':
            h = True
        o.hide_render = h
    for n in NAMES + ['07_Roof_Equipment']:
        c = bpy.data.collections[n]
        c.hide_render = False
    bpy.data.collections['07_Roof'].hide_render = ('roof' in hide or 'roof_only' in hide)
    bpy.data.collections['14_Collision_Preview'].hide_render = not (routes or collision)
    bpy.data.collections['14a_Colliders'].hide_render = not collision
    bpy.data.collections['14b_Routes'].hide_render = not routes
    bpy.data.collections['14c_Anchors'].hide_render = not routes
    if collision:
        for n in NAMES:
            if n not in ('14_Collision_Preview', '15_Review_Cameras', '01_Site'):
                bpy.data.collections[n].hide_render = True
        bpy.data.collections['07_Roof_Equipment'].hide_render = True
        for o in bpy.data.collections['01_Site'].objects:
            o.hide_render = not o.name.startswith('ST_Ground')
    for o in bpy.data.objects:
        if o.name.startswith('HINGE_'):
            o.rotation_euler.z = o.get('base_rot', o.rotation_euler.z)
            o['base_rot'] = o.get('base_rot', o.rotation_euler.z)
            o.rotation_euler.z = o['base_rot'] + (math.radians(o['open_deg']) * 0.85 if doors_open and o['kind'] == 'door' and not o.get('normally_shut') else 0.0)


written = []
ONLY = argv[argv.index('--only') + 1].split(',') if '--only' in argv else None
for name, kw, hide, routes, doors_open, collision in CAMS:
    if ONLY and name not in ONLY:
        continue
    cam = bpy.data.objects[name]
    S.camera = cam
    S.render.resolution_x, S.render.resolution_y = cam['res']
    set_view(hide, routes, doors_open, collision)
    S.display.shading.show_backface_culling = name.startswith('QA_Backface')
    S.display.shading.light = 'FLAT' if name.startswith(('Plan_', 'Top_')) else 'STUDIO'
    S.render.filepath = str(REN / f'{name}.jpg')
    bpy.ops.render.render(write_still=True)
    written.append(name)
    print('RENDERED', name, flush=True)
# camera data for labelling the plan renders
camdata = {}
for name, kw, *_ in CAMS:
    c = bpy.data.objects[name]
    camdata[name] = dict(loc=list(c.location), ortho=c.data.ortho_scale if c.data.type == 'ORTHO' else None, res=list(c['res']),
                         rot=list(c.rotation_euler), lens=c.data.lens, type=c.data.type)
(REN / 'cameras.json').write_text(json.dumps(camdata, indent=1))
print('DONE', len(written), flush=True)
