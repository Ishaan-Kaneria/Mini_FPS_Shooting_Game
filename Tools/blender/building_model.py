import os
"""Kesar Building Set: editable low-poly Blender model of one building type, rebuilt from nothing from PLANS/layout.json.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --threads 2 --factory-startup \
        --python Tools/blender/building_model.py -- BuildingApproval/KesarBuildingSet_v1/D_ShopHouse [--no-render] [--only A,B]

The general form of the bungalow session's kesar_bungalow.py (same collections, flat Workbench review materials, hinge
empties, collision preview, stats and QA), for any storey count and stair list: walls, slabs, stairs, door leaves and
collision boxes come from building_layout.py (the reading building_check.py uses); the module library from
building_modules.py. Writes MODEL/<Name>.blend (saved, then reopened for the stats and QA), RENDERS/*.jpg,
REPORTS/model_stats.json, REPORTS/model_qa.json, RENDERS/edges.json and RENDERS/cameras.json. Never touches Unity.
Conventions: 1 unit = 1 m, Z up, street toward -Y, origin at ground level on the plot's front centre line.
"""
import bpy, json, math, sys
from pathlib import Path
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
ROOT = Path(argv[0]).resolve()
RENDER = '--no-render' not in argv
sys.path.insert(0, str(Path(__file__).resolve().parent))
import building_layout as BL
import building_modules as BM
from building_modules import Geo

L = BL.load(ROOT)
H = BL.Building(L)
ROUTES = json.loads((ROOT / 'PLANS' / 'routes.json').read_text())
NAME = ROOT.name.split('_', 1)[1] if '_' in ROOT.name else ROOT.name
OUT = ROOT / 'MODEL' / f'{NAME}.blend'
REN = ROOT / 'RENDERS'
REN.mkdir(exist_ok=True)
TITLE = L['name']

bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
S.unit_settings.system = 'METRIC'; S.unit_settings.scale_length = 1.0

NAMES = ['01_Site', '02_Foundation', '03_Exterior_Walls', '04_Interior_Walls', '05_Doors', '06_Windows', '07_Roof',
         '08_Floors', '09_Staircases', '10_Furniture', '11_Gates_and_Fencing', '12_Garden', '13_Utilities',
         '14_Collision_Preview', '15_Review_Cameras', '16_Context']
COL = {}
for n in ['00_Module_Library'] + NAMES:
    c = bpy.data.collections.new(n); S.collection.children.link(c); COL[n] = c
for n, parent in (('07_Roof_Equipment', '07_Roof'), ('14a_Colliders', '14_Collision_Preview'),
                  ('14b_Routes', '14_Collision_Preview'), ('14c_Anchors', '14_Collision_Preview')):
    c = bpy.data.collections.new(n); COL[parent].children.link(c); COL[n] = c

K = BM.Kit(COL)
M, MC, MR = K.M, K.MC, K.MR
obj = K.obj
TAG = {lid: {'site': 'ST', 'roof': 'RF'}.get(lid, lid.upper()) for lid in H.order}
FLOORS = H.floors                     # e.g. gf, ff, sf, roof
ABOVE = {lid: FLOORS[i + 1:] for i, lid in enumerate(FLOORS)}

# footprint of the house (enclosed rooms of the first floor): which side of a wall is outside
fr = [r['rect'] for r in H.levels[H.first]['rooms'] if r['kind'] in BL.ENCLOSED]
HX0, HY0, HX1, HY1 = min(r[0] for r in fr), min(r[1] for r in fr), max(r[2] for r in fr), max(r[3] for r in fr)
HCX, HCY = (HX0 + HX1) / 2, (HY0 + HY1) / 2

# ---------------------------------------------------------------------- the derived structure
WALLS = H.walls()
SOLID_KINDS = {'wall', 'sill', 'header', 'parapet', 'mid_wall', 'fence_base', 'compound'}
SOLIDS = [BL.piece_box(p) for p in WALLS if p['kind'] in SOLID_KINDS]
SLABS = {}
for lid in FLOORS:
    rects, (za, zb) = H.slab_rects(lid)
    SLABS[lid] = [(r[0], r[1], za, r[2], r[3], zb) for r in rects]
mr, (mz0, mz1) = H.mumty_roof()
MUMTY_TOP = [(r[0], r[1], mz0, r[2], r[3], mz1) for r in mr]
SOLIDS += [b for v in SLABS.values() for b in v] + MUMTY_TOP

groups = {}
for p in WALLS:
    if p['kind'] == 'window_fill' or p['kind'] in ('rail', 'balustrade', 'grille', 'fence_base', 'compound'):
        continue
    lv = p['level']
    if p['kind'] == 'mid_wall':
        coll, mname = '09_Staircases', 'plaster_int'
    elif lv == H.last:
        coll, mname = '07_Roof', 'plaster_ext'
    elif p['kind'] == 'parapet' or abs(p['t'] - BL.EXT) < 1e-6:
        coll, mname = '03_Exterior_Walls', 'plaster_ext'
    else:
        coll, mname = '04_Interior_Walls', 'plaster_int'
    groups.setdefault((coll, lv, mname, p['kind'] == 'parapet'), []).append(p)
for (coll, lv, mname, par), ps in groups.items():
    g = Geo()
    for p in ps:
        b = BL.piece_box(p)
        own = next((s for s in SOLIDS if s == b), None)
        g.box(b, M[mname], cull=SOLIDS, own=own, mtop=M['stone'] if par else M['metal'], keep_top=True)
    g.build(K, f"{TAG[lv]}_{'Parapets' if par else coll.split('_', 1)[1]}", coll, lv)

# plinth and floors
g = Geo()
for b in SLABS[H.first]:
    g.box(b, M['plinth'], cull=SOLIDS, own=b, skip=('bottom',), mtop=M['floor'])
g.build(K, f'{TAG[H.first]}_Plinth_and_Floor', '02_Foundation', H.first)
for lid in FLOORS[1:]:
    g = Geo()
    for b in SLABS[lid]:
        g.box(b, M['slab_edge'], cull=SOLIDS, own=b, mtop=M['terrace'] if lid == H.last else M['floor'])
    g.build(K, f'{TAG[lid]}_Slab', '07_Roof' if lid == H.last else '08_Floors', lid)
g = Geo()
for b in MUMTY_TOP:
    g.box(b, M['slab_edge'], cull=SOLIDS, own=b, mtop=M['terrace'])
g.build(K, 'RF_Mumty_Roof', '07_Roof', H.last)

# floor inlays: wet rooms, open terraces below the roof (a different colour so the plans read)
for lid in FLOORS:
    g = Geo()
    for r in H.levels[lid]['rooms']:
        x0, y0, x1, y1 = r['rect']; z = H.z[lid] + 0.004
        m = {'wet': 'floor_wet', 'court': 'stone', 'covered': 'stone'}.get(r['kind'])
        if r['kind'] == 'terrace' and lid != H.last:
            m = 'terrace'
        if m:
            g.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], M[m])
    if g.f:
        g.build(K, f'{TAG[lid]}_Floor_Inlays', '08_Floors', lid)

# entrance steps (stepped site rooms rise toward the floor they join)
g = Geo()
for rid, (x0, y0, x1, y1), axis, sgn, n, rise in H.stepped():
    rr = rise / n
    for k in range(n):
        if axis == 'y':
            d = (y1 - y0) / n
            b = (x0, y0 + k * d, 0, x1, y1, (k + 1) * rr) if sgn > 0 else (x0, y0, 0, x1, y1 - k * d, (k + 1) * rr)
        else:
            d = (x1 - x0) / n
            b = (x0 + k * d, y0, 0, x1, y1, (k + 1) * rr) if sgn > 0 else (x0, y0, 0, x1 - k * d, y1, (k + 1) * rr)
        g.box(b, M['stone'], skip=('bottom',))
g.build(K, 'ST_Entrance_and_Back_Steps', '02_Foundation', 'site')

# ---------------------------------------------------------------------- stairs (a profile prism per flight side)
for fl in H.flights():
    st = next(s for s in H.stairs if s.id == fl['stair'])
    s = st.s
    g = Geo()
    zb, solid = fl['base'], fl['solid']
    for side in ('A', 'B'):
        tr = [t for t in fl['treads'] if t[0] == side]
        if not tr:
            continue
        x0, x1 = tr[0][1], tr[0][3]
        d = s if side == 'A' else -s                         # walking direction along y
        steps = sorted(tr, key=lambda t: d * t[2])
        land = fl['landing']
        if side == 'A':
            y_start, z_start = fl['foot_y'], zb
            y_end, z_end = (land[2] if s > 0 else land[4]), land[5]
        else:
            y_start, z_start = (land[2] if s > 0 else land[4]), land[5]
            y_end, z_end = (fl['top'][4] if s > 0 else fl['top'][2]), fl['top'][5]
        prof = [(y_start, z_start)]
        for t in steps:
            near, far = (t[2], t[4]) if d > 0 else (t[4], t[2])
            prof += [(near, t[5]), (far, t[5])]
        prof += [(y_end, z_end)]
        if solid:
            prof += [(y_end, zb), (y_start, zb)]
        else:
            prof += [(y_end, z_end - 0.32)]
            if side == 'B':
                prof += [(y_start, z_start - 0.32)]
        clean = [prof[0]]
        for p in prof[1:]:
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
    lo, hi = fl['storey']
    g.build(K, f"{TAG[lo]}_Stair_{lo}_to_{hi}", '09_Staircases', lo)

# nosings: a dark band on each tread's front edge and riser top, so every step reads (v4 repair, Patel's landing)
import palette as PALETTE  # noqa: E402
_nv, _nf, _nm = PALETTE.nosings([(fl, next(s for s in H.stairs if s.id == fl['stair']).s) for fl in H.flights()])
if _nf:
    _me = bpy.data.meshes.new('Stair_Nosings'); _me.from_pydata(_nv, [], _nf); _me.materials.append(_nm)
    obj('Stair_Nosings', _me, '09_Staircases', H.order[1] if len(H.order) > 1 else None)

# ---------------------------------------------------------------------- windows and sunshades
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
    kind = w.get('kind', 'window')
    obj(f"{TAG[p['level']]}_Window_{k:02d}", K.window_mod(round(width, 2), round(hgt, 2), kind), '06_Windows', p['level'], loc=(x, y, z), rot=rot)
    on_boundary = (p['axis'] == 'y' and min(abs(p['line'] - L['plot'][0]), abs(p['line'] - L['plot'][2])) < 0.2)
    if abs(p['t'] - BL.EXT) < 1e-6 and kind == 'window' and not on_boundary:     # no sunshade over a neighbour's plot
        out = 1 if ((y > HCY) if p['axis'] == 'x' else (x > HCX)) else -1
        if p['axis'] == 'x':
            loc, r = (x, y + out * BL.EXT / 2, H.z[p['level']] + w['head']), (0 if out > 0 else math.pi)
        else:
            loc, r = (x + out * BL.EXT / 2, y, H.z[p['level']] + w['head']), (-math.pi / 2 if out > 0 else math.pi / 2)
        obj(f"{TAG[p['level']]}_Sunshade_{k:02d}", K.chajja_mod(round(width, 2)), '06_Windows', p['level'], loc=loc, rot=r)

BACK_TO_WALL = []                                   # v5 repairs: every fixture/furniture/shutter change, reported

# rolling shutters (rolled up), on shutter openings
for lid in FLOORS:
    for o in H.levels[lid]['openings']:
        if o['kind'] != 'shutter':
            continue
        head = o.get('head') or 2.7
        a, b = H.space[o['a']][1], H.space[o['b']][1]
        outside = a if a['kind'] not in BL.ENCLOSED else b
        oc = BL.centre(outside['rect'])
        if o['dir'] == 'x':
            loc = (o['at'][0], o['at'][1], H.z[lid]); rot = 0.0 if oc[1] < o['at'][1] else math.pi
        else:
            loc = (o['at'][0], o['at'][1], H.z[lid]); rot = -math.pi / 2 if oc[0] > o['at'][0] else math.pi / 2
        w_ = round(o['w'], 2); head_ = round(head, 2)
        obj(f"{TAG[lid]}_Shutter_{o['a']}_{o['b']}", K.shutter_mod(w_, head_), '05_Doors', lid, loc=loc, rot=rot)
        # v4 (his brief 2026-12-09): the slatted curtain is its own leaf on a ROLL_ empty at the head; it rolls up into
        # the drum (scale z 1 -> 0.04 about the head, i.e. it rises vertically) and a shop left shut is locked.
        e = obj(f"ROLL_{TAG[lid]}_{o['a']}_{o['b']}", None, '05_Doors', lid, loc=(loc[0], loc[1], loc[2] + head_ - 0.02), rot=rot)
        e.empty_display_size = 0.3
        e['kind'] = 'shutter'; e['roll_scale'] = 0.04
        if o.get('down'):
            e['normally_shut'] = True
            # v5: a down shutter that one of the plan's player routes passes through is the way in (shut, raised with
            # E); only a shop nobody's route enters is locked and says so
            on_route = any(abs(q[3] - H.z[lid]) < 0.3 and (abs(q[2] - o['at'][1]) < 0.6 and abs(q[1] - o['at'][0]) < o['w'] / 2
                                                         if o['dir'] == 'x' else abs(q[1] - o['at'][0]) < 0.6 and abs(q[2] - o['at'][1]) < o['w'] / 2)
                           for rt in ROUTES.get('routes', []) if rt.get('agent') == 'player' for q in rt.get('points3', []))
            e['locked'] = not on_route
            if on_route:
                BACK_TO_WALL.append(dict(level=lid, lib='shutter', was=o['at'], now=o['at'], wall='down on a player route: unlocked'))
        else:
            e.scale = (1, 1, 0.04)
        def _curtain(g, w=w_, hd=head_):
            g.box((-w / 2, -0.045, -hd + 0.02, w / 2, -0.025, 0.0), M['shutter'], skip=('top', '-x', '+x'))
            for i in range(1, int(hd / 0.3)):
                g.box((-w / 2, -0.055, -i * 0.3 - 0.01, w / 2, -0.045, -i * 0.3 + 0.01), M['metal'], skip=('bottom', 'top', '-x', '+x', '+y'))
            g.box((-w / 2, -0.06, -hd + 0.02, w / 2, -0.02, -hd + 0.09), M['steel'])
            g.box((-0.15, -0.075, -hd + 0.05, 0.15, -0.06, -hd + 0.12), M['steel'])
        obj(f"Shutter_{TAG[lid]}_{o['a']}_{o['b']}", K.module(f'MOD_Shutter_Curtain_{w_:.2f}x{head_:.2f}', _curtain), '05_Doors', lid, parent=e)

# ---------------------------------------------------------------------- doors and gates on hinge empties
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
    e['level'] = lf['level']; e['opening'] = lf['id']; e['kind'] = lf['kind']
    if lf.get('slide'):
        e['slide_m'] = lf['width'] * 0.95
        e['open_deg'] = 0.0
        e['note'] = 'Sliding gate: translate along local +X by -slide_m to open (it slides inside the plot along the wall).'
        mesh = K.sliding_gate_mod(round(lf['width'], 3), round(lf['height'], 3))
    else:
        e['open_deg'] = 90.0 * turn
        e['note'] = 'Hinge line = local Z. Rotate about local Z by open_deg to open (positive = toward the swing side).'
        main = lf['level'] == H.first and H.space[lf['a']][0] in ('site', H.first) and H.space[lf['a']][1]['kind'] in ('covered', 'paving')
        mesh = K.door_mod(round(lf['width'], 3), round(lf['height'], 3), lf['kind'], main)
    if lf.get('normally_shut'):
        e['normally_shut'] = True
    o_ = obj(f"{'Gate' if lf['kind'] == 'gate' else 'Door'}_{lf['id']}_{'L' if lf['sign'] > 0 else 'R'}", mesh, coll, lf['level'], parent=e)
    if lf['kind'] == 'door' and not lf.get('slide'):
        o_['leaf_w'] = round(lf['width'], 3); o_['leaf_h'] = round(lf['height'], 3); o_['leaf_main'] = bool(main)


# ---------------------------------------------------------------------- balustrades, rails, grilles, compound
def bays(p, maker, h, coll, name, z):
    length = p['v'] - p['u']
    n = max(1, round(length / 1.0))
    w = round(length / n, 3)
    for i in range(n):
        u = p['u'] + i * length / n
        loc, rot = ((u, p['line'], z), 0.0) if p['axis'] == 'x' else ((p['line'], u, z), math.pi / 2)
        obj(f'{name}_{i + 1}', maker(w, h), coll, p['level'], loc=loc, rot=rot)


cnt = {}
fence = Geo()
for p in WALLS:
    kind = p['kind']
    if kind not in ('rail', 'balustrade', 'grille', 'fence_base', 'compound'):
        continue
    cnt[kind] = cnt.get(kind, 0) + 1
    tag = f"{TAG[p['level']]}_{kind.title()}_{cnt[kind]:02d}"
    if kind == 'balustrade':
        bays(p, K.jali_bay, p['z1'] - p['z0'], '03_Exterior_Walls', tag, p['z0'])
    elif kind == 'rail':
        bays(p, K.rail_bay, p['z1'] - p['z0'], '09_Staircases', tag, p['z0'])
    elif kind == 'grille':
        bays(p, K.grille_bay, p['z1'] - p['z0'], '11_Gates_and_Fencing', tag, p['z0'])
    else:
        b = BL.piece_box(p)
        fence.box(b, M['plaster_ext'] if kind == 'compound' else M['plinth'], cull=SOLIDS, own=next((s for s in SOLIDS if s == b), None),
                  skip=('bottom',), mtop=M['stone'])
for o in H.levels['site']['openings']:
    if o['kind'] == 'gate' and o['dir'] == 'x':
        hgt = H._gate_height(o) + 0.15
        for e in (o['at'][0] - o['w'] / 2, o['at'][0] + o['w'] / 2):
            y = o['at'][1]
            fence.box((e - 0.15, y - 0.17, 0, e + 0.15, y + 0.17, hgt), M['plinth'], skip=('bottom',), mtop=M['stone'])
if fence.f:
    fence.build(K, 'ST_Compound_Wall_and_Fence_Base', '11_Gates_and_Fencing', 'site')

# ---------------------------------------------------------------------- canopies (porch, pergola, steel canopy)
for cid, lid, (x0, y0, x1, y1), soffit, posts, *rest in H.canopies():
    kind = rest[0] if rest else 'slab'
    g = Geo()
    z = H.z[lid] if lid != 'site' else 0.0
    for (x, y) in posts:
        g.box((x - 0.05, y - 0.05, z, x + 0.05, y + 0.05, soffit), M['steel'] if kind == 'steel_canopy' else M['pergola'], skip=('bottom',))
    if kind == 'pergola':
        g.box((x0, y0, soffit, x0 + 0.1, y1, soffit + 0.15), M['pergola']); g.box((x1 - 0.1, y0, soffit, x1, y1, soffit + 0.15), M['pergola'])
        n = int((y1 - y0) / 0.4)
        for i in range(n + 1):
            yy = y0 + i * (y1 - y0) / n
            g.box((x0 - 0.1, yy - 0.03, soffit + 0.15, x1 + 0.1, yy + 0.03, soffit + 0.25), M['pergola'])
        for i in range(5):                                  # creeper clumps on the slats
            g.blob(x0 + (i + 0.5) * (x1 - x0) / 5, y1 - 0.4 - (i % 2) * 1.6, soffit + 0.32, 0.55, 0.16, M['creeper'])
    elif kind == 'steel_canopy':
        g.box((x0, y0, soffit, x1, y0 + 0.1, soffit + 0.12), M['steel'])
        g.face([(x0 - 0.1, y0 - 0.2, soffit + 0.12), (x1 + 0.1, y0 - 0.2, soffit + 0.12), (x1 + 0.1, y1, soffit + 0.4), (x0 - 0.1, y1, soffit + 0.4)], M['solar'])
        g.face([(x0 - 0.1, y1, soffit + 0.37), (x1 + 0.1, y1, soffit + 0.37), (x1 + 0.1, y0 - 0.2, soffit + 0.09), (x0 - 0.1, y0 - 0.2, soffit + 0.09)], M['steel'])
    elif kind == 'tiled_roof':                            # a gable of clay tiles, ridge along x, eaves overhanging
        rise = (rest[1] if len(rest) > 1 else None) or 1.6
        ym, e = (y0 + y1) / 2, 0.35
        zt = soffit + rise
        g.face([(x0, y0 - e, soffit - 0.1), (x1, y0 - e, soffit - 0.1), (x1, ym, zt), (x0, ym, zt)], M['roof_tile'])
        g.face([(x1, y1 + e, soffit - 0.1), (x0, y1 + e, soffit - 0.1), (x0, ym, zt), (x1, ym, zt)], M['roof_tile'])
        g.face([(x1, y0 - e, soffit - 0.16), (x0, y0 - e, soffit - 0.16), (x0, ym, zt - 0.06), (x1, ym, zt - 0.06)], M['wood'])
        g.face([(x0, y1 + e, soffit - 0.16), (x1, y1 + e, soffit - 0.16), (x1, ym, zt - 0.06), (x0, ym, zt - 0.06)], M['wood'])
        for xx in (x0, x1):                               # gable ends (plastered)
            pts = [(xx, y0, soffit), (xx, y1, soffit), (xx, ym, zt - 0.08)]
            g.face(pts if xx == x1 else pts[::-1], M['plaster_ext'])
        g.box((x0, ym - 0.08, zt - 0.02, x1, ym + 0.08, zt + 0.08), M['roof_tile'])
    else:
        g.box((x0, y0, soffit, x1, y1, soffit + 0.15), M['slab_edge'])
    g.build(K, f'{TAG[lid]}_Canopy_{cid}', '01_Site' if lid == 'site' else '07_Roof', lid)

# ---------------------------------------------------------------------- site surfaces and context (not counted)
SURF = {'garden': ('grass', 0.0), 'paving': ('paving', 0.01), 'covered': ('porch', 0.01), 'street': ('street', -0.02)}
g = Geo()
site_rects = []
for r in H.levels['site']['rooms']:
    if r.get('stepped'):
        continue
    mname, dz = SURF.get(r['kind'], ('paving', 0.01))
    x0, y0, x1, y1 = r['rect']; site_rects.append(r['rect'])
    g.face([(x0, y0, dz), (x1, y0, dz), (x1, y1, dz), (x0, y1, dz)], M[mname])
g.build(K, 'ST_Ground_Surfaces', '01_Site', 'site')
SX0, SY0 = min(r[0] for r in site_rects), min(r[1] for r in site_rects)
SX1, SY1 = max(r[2] for r in site_rects), max(r[3] for r in site_rects)
g = Geo()
for poly in ([(SX0 - 20, SY0 - 6), (SX1 + 20, SY0 - 6), (SX1 + 20, SY1 + 8), (SX0 - 20, SY1 + 8)],):
    g.face([(x, y, -0.03) for x, y in poly], M['context'])
# neighbours: a row building repeats on its party walls; a detached house gets low neighbouring compounds
party = L.get('frontage', {}).get('party_walls')
ctx = []
if party:
    w = HX1 - HX0
    hh = H.top[H.last] - H.h['mumty_clear'] + H.h['parapet']
    for sgn, hgt in ((-1, H.z[FLOORS[-2]] + H.h['parapet']), (1, hh + 0.4)):      # one lower, one taller: a real row varies
        ox = sgn * w
        ctx.append((HX0 + ox + 0.02, HY0 - 0.6, HX1 + ox - 0.02, HY1 + 0.6, hgt))
else:
    px0, py0, px1, py1 = L['plot']
    for ox in (-(px1 - px0) - 1.0, (px1 - px0) + 1.0):
        ctx.append((px0 + ox + 1.5, py0 + 5.0, px1 + ox - 1.5, py1 - 3.0, 6.6))
g.build(K, 'CTX_Ground', '16_Context', 'site')
g = Geo()
for (x0, y0, x1, y1, hh) in ctx:
    g.box((x0, y0, 0, x1, y1, hh), M['context'], skip=('bottom',))
g.build(K, 'CTX_Neighbours', '16_Context', 'site')
for m in H.levels['site'].get('marks', []) or []:
    if m['kind'] == 'car':
        car = m['rect']; g = Geo()
        g.box((car[0], car[1], 0.18, car[2], car[3], 0.85), M['car'], skip=('bottom',))
        g.box((car[0] + 0.1, car[1] + 1.2, 0.85, car[2] - 0.1, car[3] - 1.0, 1.4), M['glass'], skip=('bottom',))
        for wx in (car[0] + 0.05, car[2] - 0.25):
            for wy in (car[1] + 0.6, car[3] - 0.9):
                g.box((wx, wy, 0, wx + 0.2, wy + 0.6, 0.6), M['metal'], skip=('bottom',))
        g.build(K, 'CTX_Car_for_Scale', '16_Context', 'site')

# ---------------------------------------------------------------------- furniture and equipment
UTIL = {'charge_post', 'voice_box', 'sump_lid', 'tactile_strip', 'wash_sink', 'washing_machine', 'clothes_line', 'meter_board', 'bins'}
ROOF_EQUIP = {'solar_canopy', 'awg_unit', 'ac_unit', 'water_tank', 'solar_rack'}
GARDEN = {'shrub', 'planter', 'bench', 'tulsi'}
FURN = []
LIB = None
LIBMESH = {}
if '--interior-lib' in argv:
    import interior_library_set as LIB
    import interior_library_shop                                # registers the shop items into LIB.ITEMS
def lib_mesh(lib, params):
    key = (lib, json.dumps(params or {}, sort_keys=True))
    if key not in LIBMESH:
        mk = LIB.make if lib in LIB.ITEMS else LIB.IL.make           # shared bungalow items (fan, switch, clock, frame)
        LIBMESH[key] = mk(lib, f"LIB_{lib}_{len(LIBMESH):02d}", **(params or {}))[0]
        if lib in LAYERED:
            lift_layers(LIBMESH[key], LAYERED[lib])
    return LIBMESH[key]


# 2026-12-11 (his brief: replace blocky doors with the approved shared library): with the interior library, every hinged
# door leaf uses the library's panelled leaf (door_leaf_panel, the bungalow's), one shared mesh per size, in place of
# the blockout slab. Same hinge frame (hinge at the origin, the leaf along +x, centred on y), so colliders and swings
# keep their place.
if LIB:
    _door_meshes = {}
    for o_ in list(bpy.data.objects):
        if 'leaf_w' not in o_:
            continue
        key_ = (o_['leaf_w'], o_['leaf_h'], bool(o_['leaf_main']))
        if key_ not in _door_meshes:
            _door_meshes[key_] = LIB.IL.make('door_leaf_panel', f'LIB_door_{len(_door_meshes):02d}', width=key_[0], height=key_[1],
                                             main=key_[2], wood='sheesham_teak' if key_[2] else 'sheesham_honey')[0]
        o_.data = _door_meshes[key_]
    print('DOORS library leaves', sum(1 for o_ in bpy.data.objects if 'leaf_w' in o_), 'meshes', len(_door_meshes))


# v5 (his brief: the bedspread flickers on the mattress): cloth laid on furniture is pushed off what it covers.
LAYERED = {'bed_double': ('print',)}            # the block-printed sheet over the quilted mattress
LIFTED = {}


def lift_layers(me, keys, d=0.004):
    """Every face of a cloth material (name containing one of `keys`) moves `d` metres along its own normal; a vertex
    shared by several such faces moves once, along their mean normal. Coplanar sheet-on-mattress pairs then never fight."""
    from mathutils import Vector
    mats = [i for i, m in enumerate(me.materials) if m and any(k in m.name.lower() for k in keys)]
    if not mats:
        return
    acc = {}
    for p in me.polygons:
        if p.material_index in mats:
            for v in p.vertices:
                acc.setdefault(v, Vector()); acc[v] += p.normal
    for v, n in acc.items():
        if n.length > 1e-6:
            me.vertices[v].co += n.normalized() * d
    me.update()
    LIFTED[me.name] = len(acc)



# ---------------------------------------------------------------------- the shared bathroom kit (bath_kit.py)
import bath_kit as BK  # noqa: E402
import finish_linings as FL  # noqa: E402
import finish_textures as FTX  # noqa: E402
BK_LIBS = {'wc_western', 'basin_mirror_a', 'shower_set_a'}
BK_MESH = {}


def kit_mesh(lib, params):
    p = params or {}
    if lib not in BK_MESH:
        if lib == 'wc_western':
            body, seat, lid_ = BK.toilet()
            BK_MESH[lib] = body.build('KIT_toilet'); BK_MESH['seat'] = seat.build('KIT_toilet_seat'); BK_MESH['lid'] = lid_.build('KIT_toilet_lid')
        elif lib == 'basin_mirror_a':
            BK_MESH[lib] = BK.basin(p.get('width', 0.5), p.get('depth', 0.4), p.get('height', 0.85)).build('KIT_basin')
        else:
            BK_MESH[lib] = BK.shower(p.get('width', 0.9), p.get('depth', 0.9)).build('KIT_shower')
            BK_MESH['drain'] = BK.drain().build('KIT_drain')
    return BK_MESH[lib]




LIB_FOR = {'wc': 'wc_western', 'basin': 'basin_mirror_a', 'shower': 'shower_set_a', 'sofa3': 'sofa_3seat',
           'bed_double': 'bed_double', 'swing': 'jhula', 'wardrobe': 'almirah_steel',
           # 2026-12-11 (his brief): every placeholder with a matching approved library model uses it; a record that already
           # names a variety (a sofa, a plastic or study chair) keeps it, since this applies only where no lib is given
           'chair': 'dining_chair', 'dining_table': 'dining_table_6', 'coffee_table': 'coffee_table', 'desk': 'study_desk',
           'nightstand': 'nightstand', 'bookshelf': 'bookshelf_open', 'armchair': 'armchair_set',   # (shoe cabinet, fridge: the cabinet kit)
           'outdoor_table': 'table_garden_round', 'bench': 'bench_steel', 'wall_screen': 'tv_wall',
           'washing_machine': 'washing_machine_front', 'rug': 'rug_dhurrie', 'floor_cushion': 'floor_cushion',
           'charpai': 'charpai', 'pooja_shelf': 'pooja_mandir_wall', 'wash_sink': 'wash_sink_chokdi',
           # v6 (his brief 2026-12-12: every low-poly blockout becomes a library model): the street, yard and utility items,
           # on every level including the site (interior_library_outdoor.py for the ones that had no model)
           'planter': 'planter_pot', 'tulsi': 'tulsi_vrindavan', 'gaddi': 'gaddi_bolster', 'bicycle': 'bicycle', 'bins': 'bins_pair',
           'chabutro': 'chabutro', 'hand_pump': 'hand_pump', 'handcart': 'handcart', 'meter_board': 'meter_board',
           'sack_stack': 'sack_stack', 'shrub': 'shrub', 'sump_lid': 'sump_lid', 'tactile_strip': 'tactile_strip',
           'tap_stand': 'tap_stand', 'mat_bed': 'mat_bed', 'shelves': 'shelves_steel', 'spice_display': 'spice_display',
           'voice_box': 'voice_box', 'charge_post': 'charge_post', 'photocopier': 'photocopier', 'sign_board': 'sign_board_civic',
           'solar_canopy': 'solar_canopy', 'counter_n': 'kitchen_platform_a', 'counter_w': 'kitchen_platform_a'}     # v5: no blockout box where a model exists
# the bungalow's (approved v7) finishes for the pieces LIB_FOR fills in, so a shop's or home's chair matches the bungalow's
LIB_DEFAULT_PARAMS = {'chair': dict(wood='sheesham_honey', fabric='cotton_beige'), 'dining_table': dict(wood='sheesham_honey'),
                      'nightstand': dict(wood='sheesham_teak', wear=0.2), 'desk': dict(wood='mango_natural', wear=0.2),
                      'bookshelf': dict(wood='mango_natural', wear=0.2), 'floor_cushion': dict(fabric='cotton_maroon'),
                      'pooja_shelf': dict(wood='sheesham_honey'), 'outdoor_table': dict(colour='plastic_white'),
                      'charpai': dict(wood='mango_natural'), 'rug': dict(colour='red_dhurrie'),
                      'counter_n': dict(width=2.14), 'counter_w': dict(width=2.435)}
AGAINST = {'sofa3': 0.05, 'bed_double': 0.02, 'wardrobe': 0.01, 'almirah_steel': 0.01, 'swing': 0.35}   # back-to-wall gap


def back_to_wall(f, lid, half=None, side_half=None, gap=0.01, slide=True, near=None, side_gap=0.2, flush_open=None):
    """v5 (his brief: a toilet with its cistern to the room and its bowl to the corner): the toilet and the basin stand
    with their back (the kit's local +y) on the nearest wall face of their room, 1 cm off it, at least 0.40 m from a side
    wall; the plan's position along that wall is kept. Returns the furniture record with 'at' and 'lib_rot' set."""
    x, y = f['at']
    room = next((r for r in H.levels[lid]['rooms'] if r['rect'][0] - 1e-3 <= x <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= y <= r['rect'][3] + 1e-3), None)
    if not room:
        return f
    faces = {s_: FL.inner_line(H, lid, room['rect'], s_) for s_ in ('x0', 'x1', 'y0', 'y1')}
    if half is None:
        half = 0.325 if f['lib'] == 'wc_western' else (f.get('lib_params') or {}).get('depth', 0.4) / 2
        side_half = 0.20 if f['lib'] == 'wc_western' else (f.get('lib_params') or {}).get('width', 0.5) / 2
    ROT = {'x1': -90, 'x0': 90, 'y1': 0, 'y0': 180}                   # local +y onto the wall's outward normal
    OPP = {'x1': 'x0', 'x0': 'x1', 'y1': 'y0', 'y0': 'y1'}

    def clearance(s_):
        axis, line = faces[s_][0], faces[s_][1]
        return abs((x if axis == 'x' else y) - line) - half
    if near is None:                                                  # fixtures: always on the nearest wall
        s_ = min(faces, key=clearance)
    else:                                                             # furniture: keep the plan's facing when its back is on a wall
        planned = {0: 'y1', 180: 'y0', 90: 'x0', 270: 'x1'}.get(int(f.get('rot', 0)) % 360)
        if planned is None:
            return f
        if clearance(planned) <= near:
            s_ = planned
        elif clearance(OPP[planned]) <= near:
            s_ = OPP[planned]                                         # backwards (front against the wall): turned round
        else:
            return f                                                  # free-standing on purpose: left as planned
    axis, line, lo, hi, inward = faces[s_]
    rot = ROT[s_]
    off = line + inward * (half + gap)
    g = dict(f)
    clear = side_half + (side_gap if slide else 0.0)
    along = y if axis == 'x' else x
    if hi - lo > 2 * clear:
        v = min(max(along, lo + clear), hi - clear)
    elif slide and flush_open is not None and hi - lo >= side_half * 2 + flush_open:
        # v5f, the D narrow-room queen (side_half over its posts): flush 5 mm off the side wall nearer its plan place,
        # headboard on its wall, the whole walkway (>= flush_open) on the other side
        v = lo + side_half + 0.005 if along - lo < hi - along else hi - side_half - 0.005
        g['flush'] = 'lo' if along - lo < hi - along else 'hi'
    elif slide and flush_open is None and hi - lo > side_half * 2 + side_gap:
        # the approved (v5c) rule everywhere else: a bed too wide to walk round both sides stands flush on one side wall
        v = lo + side_half + 0.01 if along - lo < hi - along else hi - side_half - 0.01
        g['flush'] = 'lo' if along - lo < hi - along else 'hi'
    else:
        v = (lo + hi) / 2
    g['at'] = (off, v) if axis == 'x' else (v, off)
    g['lib_rot'] = rot
    BACK_TO_WALL.append(dict(level=lid, lib=f.get('lib') or f['type'], was=[round(x, 2), round(y, 2), f.get('lib_rot', f.get('rot', 0))],
                             now=[round(g['at'][0], 2), round(g['at'][1], 2), rot], wall=s_))
    return g


def kit_parts(o, lib):
    """The toilet's seat and lid on their rear hinge empties (TSEAT_/TLID_: rotate about the empty's local x to
    raise), the shower corner's floor drain; all parented to the fixture so they follow it."""
    col = o.users_collection[0]

    def child(name, data, parent, loc):
        c = bpy.data.objects.new(name, data)
        col.objects.link(c)
        c.parent = parent
        c.location = loc
        c['level'] = o.get('level')
        return c
    if lib == 'wc_western':
        for tag, key in (('TSEAT', 'seat'), ('TLID', 'lid')):
            h = child(f'{tag}_{o.name}', None, o, BK.HINGE)
            h.empty_display_size = 0.05
            child(f'{tag.lower()}_{o.name}', BK_MESH[key], h, (0, 0, 0))
    elif lib == 'shower_set_a':
        child(f'drain_{o.name}', BK_MESH['drain'], o, (0.12, 0.22, 0.002))


# ---------------------------------------------------------------------- the shared cabinet kit (cabinet_kit.py)
import cabinet_kit as CK  # noqa: E402
CAB_MESH = {}
CAB_REPORT = []


def cab_kind(f):
    """v5d (his brief: every fridge, cupboard and almirah door opens): which cabinet-kit piece stands in for this one.
    The kirana reference (Patel, the approved v3 shop) keeps its own fridge."""
    t, lib = f['type'], f.get('lib')
    if t in ('wardrobe', 'almirah_steel') or lib == 'almirah_steel':
        return 'almirah_steel'
    if t == 'fridge' or lib == 'fridge_single':
        return 'fridge'
    if t == 'shoe_cabinet':
        return 'shoe_cabinet'
    if lib == 'visi_cooler' and 'patel_kirana' not in ROOT.name:
        return 'visi_cooler'
    if t == 'freezer_chest' or lib == 'freezer_chest':        # 2026-12-12: a lift-up lid and real ice-cream stock
        return 'freezer_chest'
    return None


def cab_body(kind, f, sx, sy, h):
    if kind == 'visi_cooler':
        return lib_mesh('visi_cooler', dict(f.get('lib_params') or {}, door=False))
    if kind == 'freezer_chest':
        return lib_mesh('freezer_chest', dict(f.get('lib_params') or {}, lid=False, stock=False))
    key = (kind, round(sx, 3), round(sy, 3), round(h, 3))
    if key not in CAB_MESH:
        body, leaves = CK.pieces(kind, sx, sy, h)
        CAB_MESH[key] = (body.build(f'KIT_CAB_{kind}_{len(CAB_MESH):02d}'),
                         [(lv[0].build(f'KIT_CAB_{kind}_{len(CAB_MESH):02d}_{lv[3]}'),) + tuple(lv[1:]) for lv in leaves])
    return CAB_MESH[key][0]


def cab_doors(o, kind, sx, sy, h):
    """Each door leaf on its own hinge empty (HINGE_cab_*: local z, open_deg, normally shut), parented to the piece so
    it follows it; the export lifts them to the top level at their world pose (FBX child-of-rotated-mesh bug, v5)."""
    if kind in ('visi_cooler', 'freezer_chest'):              # body from the library; the kit adds only the leaves
        key = (kind, round(sx, 3), round(sy, 3), round(h, 3))
        if key not in CAB_MESH:
            _, leaves = CK.pieces(kind, sx, sy, h)
            CAB_MESH[key] = (None, [(lv[0].build(f'KIT_CAB_{kind}_{len(CAB_MESH):02d}_{lv[3]}'),) + tuple(lv[1:]) for lv in leaves])
    else:
        key = (kind, round(sx, 3), round(sy, 3), round(h, 3))
    col = o.users_collection[0]
    for me, hp, deg, tag, *turn in CAB_MESH[key][1]:
        e = bpy.data.objects.new(f'HINGE_cab_{o.name}_{tag}', None)
        col.objects.link(e); e.parent = o; e.location = hp
        if turn:                                                  # the freezer lid: a hinge along the back edge
            e.rotation_euler = turn[0]
        e.empty_display_size = 0.1
        e['open_deg'] = deg; e['normally_shut'] = True
        e['kind'] = 'freezer' if kind == 'freezer_chest' else 'fridge' if kind in ('fridge', 'visi_cooler') else 'cupboard'
        e['level'] = o.get('level')
        c = bpy.data.objects.new(f'Door_cab_{o.name}_{tag}', me)
        col.objects.link(c); c.parent = e; c['level'] = o.get('level')
    CAB_REPORT.append(dict(piece=o.name, kind=kind, doors=len(CAB_MESH[key][1])))


# ---------------------------------------------------------------------- the shared roof kit (roof_kit.py)
import roof_kit as RK  # noqa: E402
from mathutils import Matrix as _Mx  # noqa: E402
RK_TYPES = {'water_tank', 'solar_rack', 'clothes_line', 'awg_unit', 'ac_unit'}
ROOF_REPORT = []


def roof_part(o, t, sx, sy, h):
    """The household's own tank, panels or drying stand (seeded by the building and the object), and on a stand its
    garments: separate objects with a 'pin' vertex group (top row), pegs, and LINESLOT_ empties where any garment can
    hang. The plan's furniture box (collider) is unchanged."""
    seed = RK.seed_of(L.get('name', '') + o.name)
    if t == 'water_tank':
        M, col = RK.tank(seed, h); o.data = M.build(f'KIT_tank_{o.name}'); ROOF_REPORT.append((o.name, f'{col} tank'))
    elif t == 'awg_unit':
        o.data = RK.awg(seed, sx, sy, h).build(f'KIT_awg_{o.name}'); ROOF_REPORT.append((o.name, 'air-water unit'))
    elif t == 'ac_unit':
        o.data = RK.ac(seed, sx, sy, h).build(f'KIT_ac_{o.name}'); ROOF_REPORT.append((o.name, 'AC condenser'))
    elif t == 'solar_rack':
        M, n, tilt = RK.solar(seed, sx, sy); o.data = M.build(f'KIT_solar_{o.name}'); ROOF_REPORT.append((o.name, f'{n} panel(s) at {tilt} deg'))
    else:
        M, slots, form = RK.drying(seed, sx, h); o.data = M.build(f'KIT_drying_{o.name}')
        col = o.users_collection[0]
        mw = _Mx.Translation(o.location) @ _Mx.Rotation(o.rotation_euler.z, 4, 'Z')
        for k, (x, y, z) in enumerate(slots):
            e = bpy.data.objects.new(f'LINESLOT_{o.name}_{k:02d}', None)
            col.objects.link(e); e.matrix_world = mw @ _Mx.Translation((x, y, z)); e.empty_display_size = 0.04
            e['level'] = o.get('level')
        hung = RK.garments(seed, slots)
        # v5d (his brief: garments hang clean, never into a wall, parapet, tank or the floor): each garment is tried
        # against the building's collision boxes (85 % of its box, as the tour checks it); a piece that would touch is
        # swapped for a shorter kind, and a slot with no kind that fits stays empty
        stand = (o.location.x, o.location.y)
        boxes = [c_['box'] for c_ in H.colliders() if 'box' in c_ and len(c_['box']) == 6 and not (c_['kind'] == 'furniture' and c_['box'][0] - 0.05 <= stand[0] <= c_['box'][3] + 0.05
                                                            and c_['box'][1] - 0.05 <= stand[1] <= c_['box'][4] + 0.05)]

        def fits(G, at):
            W_ = [at @ Vector(v_) for v_ in G.v]
            lo_ = [min(q[i] for q in W_) for i in range(3)]; hi_ = [max(q[i] for q in W_) for i in range(3)]
            c_ = [(lo_[i] + hi_[i]) / 2 for i in range(3)]; e_ = [(hi_[i] - lo_[i]) / 2 * 0.85 for i in range(3)]
            return not any(all(c_[i] - e_[i] < bx[i + 3] and c_[i] + e_[i] > bx[i] for i in range(3)) for bx in boxes)
        placed = []
        for k, (kind, colour, stripe, si) in enumerate(hung):
            at = mw @ _Mx.Translation(slots[si])
            for kd in [kind] + sorted((q for q in RK.OUTLINES if RK.OUTLINES[q][1] < RK.OUTLINES[kind][1]), key=lambda q: -RK.OUTLINES[q][1]):
                G_ = RK.garment(kd, colour, seed + k * 101, stripe and kd in ('towel', 'dupatta'))
                if fits(G_[0], at):
                    placed.append((kd, colour, stripe and kd in ('towel', 'dupatta'), si, G_)); break
            else:
                ROOF_REPORT.append((o.name, f'slot {si}: no garment fits (left empty)'))
        for k, (kind, colour, stripe, si, G_) in enumerate(placed):
            G, pegs, ncols = G_
            g = bpy.data.objects.new(f'GARMENT_{o.name}_{k:02d}', G.build(f'KIT_garment_{o.name}_{k:02d}'))
            col.objects.link(g)
            g.matrix_world = mw @ _Mx.Translation(slots[si])
            g['level'] = o.get('level'); g['garment'] = kind; g['slot'] = f'LINESLOT_{o.name}_{si:02d}'
            vg = g.vertex_groups.new(name='pin'); vg.add(list(range(ncols)), 1.0, 'REPLACE')
            pm = RK.peg_mesh(colour).build(f'KIT_peg_{o.name}_{k:02d}')
            for j, px in enumerate(pegs):
                pg = bpy.data.objects.new(f'PEG_{g.name}_{j}', pm); col.objects.link(pg); pg.parent = g; pg.location = (px, 0.0, 0.01)
        ROOF_REPORT.append((o.name, f'{form}, {len(slots)} slots, {len(placed)} garments'))


# v5 (his brief 2026-12-10): before anything is built from the plan (meshes and their collider boxes alike), every
# fixture and the big furniture take a model where one exists and stand back to their nearest wall: toilets and basins
# on it, sofas, beds, almirahs and the swing when they were within 0.9 m of one (a piece set free on purpose stays).
import shop_goods as _SG  # noqa: E402
TRADE = _SG.trade_of(ROOT.name)
TRADE_PLAN = {'electronics': 'electronics', 'hardware': 'hardware', 'pharmacy': 'pharmacy', 'stationery': 'stationery',
              'sweets': 'farsan', 'kirana': None}
GROCERY_PLANS = {'staples', 'care', 'snacks', 'mixed', 'drinks', 'oil', 'tea'}
FOOD_TRADES = {'kirana', 'chai', 'sweets'}
TRADE_FIXES = []
KIOSK_AT = (0.54, 4.35)                                # shop_goods: every open shop's self-checkout spot (east wall)
PLATE = dict(y=(KIOSK_AT[1] - 0.32, KIOSK_AT[1] + 0.32), z=(1.95, 2.15))   # shop_goods' SIGN_paybar on the kiosk wall
if TRADE:
    # v5f (his brief): nothing hangs over the PAY HERE plate. Worked in the plane of the kiosk wall (along y, up z): each
    # wall piece's rectangle comes from the shop library's own size and mount rule (BOX, MOUNT_Z), floor pieces from
    # their plan size and height. A rate board on the plate moves BESIDE it (north, then south) with a 10 cm gap, its
    # centre at the plate's height; if neither side is clear it goes ABOVE the plate with an 8 cm gap. Reported.
    import interior_library_shop as _ILS
    gfl = H.levels.get('gf', {})

    def wall_rect(q):
        """(y0, y1, z0, z1) of a piece standing on, or hung on, the kiosk wall (x near KIOSK_AT); None otherwise."""
        if q['at'][0] < KIOSK_AT[0] - 0.45:
            return None
        lib = q.get('lib')
        if lib in _ILS.BOX:
            w_, d_, h_ = _ILS.BOX[lib]
        elif q.get('type') in BL.FURNITURE:
            w_, d_, h_ = BL.FURNITURE[q['type']][:3]
        else:
            return None
        if 'width' in (q.get('lib_params') or {}) and isinstance(q['lib_params']['width'], (int, float)):
            w_ = q['lib_params']['width']
        rot = int(q.get('rot', 0)) % 180
        along = w_ if rot == 90 else d_                      # rot 90/270: the piece's width runs along the wall (y)
        z = q.get('z')
        if z is None:
            z0, z1 = 0.0, h_
        else:
            m = _ILS.MOUNT_Z.get(lib, 'bottom')
            z0, z1 = (z - h_ / 2, z + h_ / 2) if m == 'centre' else (z - h_, z) if m == 'top' else (z, z + h_)
        return (q['at'][1] - along / 2, q['at'][1] + along / 2, z0, z1)

    def clash(r, others):
        return any(r[0] < o[1] and r[1] > o[0] and r[2] < o[3] and r[3] > o[2] for o in others)
    items = [q for q in (gfl.get('props', []) or []) + (gfl.get('furniture', []) or [])]
    for pr in items:
        if pr.get('lib') != 'rate_board' or abs(pr['at'][0] - KIOSK_AT[0]) > 0.3:
            continue
        r0 = wall_rect(pr)
        if not r0 or not (r0[0] < PLATE['y'][1] and r0[1] > PLATE['y'][0] and r0[2] < PLATE['z'][1] and r0[3] > PLATE['z'][0]):
            continue                                          # not over the plate
        bw, _, bh = _ILS.BOX['rate_board']
        others = [wall_rect(q) for q in items if q is not pr]
        others = [o for o in others if o]
        zc = sum(PLATE['z']) / 2
        tries = [('beside, north', PLATE['y'][1] + 0.10 + bw / 2, zc), ('beside, south', PLATE['y'][0] - 0.10 - bw / 2, zc),
                 ('above', KIOSK_AT[1], PLATE['z'][1] + 0.08 + bh / 2)]
        was = (list(pr['at']), pr.get('z'))
        for how, yc, z in tries:
            r = (yc - bw / 2, yc + bw / 2, z - bh / 2, z + bh / 2)
            if not clash(r, others) and r[3] < (H.top['gf'] - H.z['gf']) - 0.05:
                pr['at'] = [pr['at'][0], round(yc, 3)]; pr['z'] = round(z, 3)
                TRADE_FIXES.append(dict(rate_board=was, now=(pr['at'], pr['z']), placed=how, board_rect=[round(v, 3) for v in r], plate=PLATE))
                break
        else:
            TRADE_FIXES.append(dict(rate_board=was, placed='NOT MOVED: no clear wall beside or above the plate'))
for lid in H.order:                                    # v5: a trade's shelves hold its own goods; drinks crates only where food is sold
    for coll in ('furniture', 'props'):
        recs = H.levels[lid].get(coll, []) or []
        keep = []
        for f in recs:
            p_ = f.get('lib_params') or {}
            if TRADE and TRADE not in FOOD_TRADES and (f.get('lib') or '').startswith('crate_'):
                TRADE_FIXES.append(dict(level=lid, dropped=f.get('lib'), at=f['at'])); continue
            if TRADE and f.get('lib') == 'kirana_rack' and p_.get('plan') in GROCERY_PLANS and TRADE_PLAN.get(TRADE):
                TRADE_FIXES.append(dict(level=lid, rack=p_.get('variant'), was=p_['plan'], now=TRADE_PLAN[TRADE]))
                f = dict(f, lib_params=dict(p_, plan=TRADE_PLAN[TRADE]))
            keep.append(f)
        if coll in H.levels[lid]:
            H.levels[lid][coll][:] = keep
def bed_clearance(lid, recs, seg_hits=None):
    """v5f (his brief): every double bed keeps one usable side and its foot at least 0.71 m clear, with the headboard on a
    wall, and both reachable from the room's door by a 0.70 m player. Measured on the plan against the room's wall faces
    and every piece that gets a collider (blocking, 0.4 m tall or more). The side is measured where a person stands (the
    foot 0.15 m in to 0.55 m short of the head, where nightstands stand); reach is a flood of the player's centre (0.35 m
    clear of every box) from inside each door. A bed that passes where it is stays (the approved placement); otherwise,
    nearest first: slide along its head wall; the Indian standard 1.90 m length; another head wall; then, with the bed at
    its best places, one group of pieces in the way (a desk with its chair) slides along x or y. Nothing lands on a door's
    swing or a player route. Every change goes in the report; a bed nothing fixes is reported, never hidden."""
    FOOT = {0: (0, -1), 90: (1, 0), 180: (0, 1), 270: (-1, 0)}
    HEAD_ROT = {'y1': 0, 'y0': 180, 'x1': 270, 'x0': 90}
    RAD, G = 0.345, 0.025                               # 2.5 cm grid: a 0.72 m gap leaves a 3 cm window for the centre
    doors = [op for op in H.levels[lid].get('openings', []) or [] if op['kind'] in ('door', 'open', 'stairlink')]

    def room_of(x, y):
        return next((r for r in H.levels[lid]['rooms'] if r['rect'][0] - 1e-3 <= x <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= y <= r['rect'][3] + 1e-3), None)

    def overlap(a, b, pad=0.0):
        return a[0] < b[2] + pad and a[2] > b[0] - pad and a[1] < b[3] + pad and a[3] > b[1] - pad

    def collides(h):
        return not (h['type'] == '_dropped' or h.get('z') or not BL.FURNITURE.get(h['type'], (0, 0, 0, False))[3] or BL.FURNITURE[h['type']][2] < 0.4)

    def door_cells(rm, ibox):
        """Door zones (0.9 m deep inside the room) and the flood's start points (0.45 m in from each door)."""
        x0, y0, x1, y1 = rm['rect']; zones, starts = [], []
        for op in doors:
            x, y = op['at']; w = op.get('w', 0.9) / 2 + 0.05
            if abs(x - x0) < 0.05 and y0 <= y <= y1: zones.append((ibox[0], y - w, ibox[0] + 0.9, y + w)); starts.append((ibox[0] + 0.45, y))
            elif abs(x - x1) < 0.05 and y0 <= y <= y1: zones.append((ibox[2] - 0.9, y - w, ibox[2], y + w)); starts.append((ibox[2] - 0.45, y))
            elif abs(y - y0) < 0.05 and x0 <= x <= x1: zones.append((x - w, ibox[1], x + w, ibox[1] + 0.9)); starts.append((x, ibox[1] + 0.45))
            elif abs(y - y1) < 0.05 and x0 <= x <= x1: zones.append((x - w, ibox[3] - 0.9, x + w, ibox[3])); starts.append((x, ibox[3] - 0.45))
        return zones, starts

    def bands(bed, box):
        fx, fy = FOOT[int(bed['rot']) % 360]
        x0, y0, x1, y1 = box
        if fx == 0:
            hs, fs = (y1 - 0.55, y0 + 0.15) if fy < 0 else (y0 + 0.55, y1 - 0.15)
            return 'y', (min(hs, fs), max(hs, fs)), (x0 + 0.15, x1 - 0.15), fy
        hs, fs = (x1 - 0.55, x0 + 0.15) if fx < 0 else (x0 + 0.55, x1 - 0.15)
        return 'x', (min(hs, fs), max(hs, fs)), (y0 + 0.15, y1 - 0.15), fx

    def measure(bed, box, ibox, obst):
        """(left, right, foot): free widths beside the frame (-x/+x, or -y/+y, as the sides face) and beyond the foot. The
        foot is the best 0.70 m wide stretch of it (a player stands there; a piece may take the rest of the foot)."""
        ax, band, acr, fd = bands(bed, box)
        x0, y0, x1, y1 = box
        if ax == 'y':
            L = x0 - max([ibox[0]] + [o[2] for o in obst if o[1] < band[1] and o[3] > band[0] and o[2] <= x0 + 1e-6])
            R = min([ibox[2]] + [o[0] for o in obst if o[1] < band[1] and o[3] > band[0] and o[0] >= x1 - 1e-6]) - x1
        else:
            L = y0 - max([ibox[1]] + [o[3] for o in obst if o[0] < band[1] and o[2] > band[0] and o[3] <= y0 + 1e-6])
            R = min([ibox[3]] + [o[1] for o in obst if o[0] < band[1] and o[2] > band[0] and o[1] >= y1 - 1e-6]) - y1
        return round(L, 3), round(R, 3), round(foot_best(bed, box, ibox, obst)[0], 3)

    def foot_best(bed, box, ibox, obst, width=0.70):
        """(best clear depth over any 0.70 m of the foot, full-width clear depth)."""
        ax, band, acr, fd = bands(bed, box)
        x0, y0, x1, y1 = box
        lo, hi = (x0, x1) if ax == 'y' else (y0, y1)
        cols = [lo + 0.025 + 0.05 * i for i in range(int((hi - lo) / 0.05))]
        def depth(c):
            if ax == 'y':
                if fd < 0:
                    return y0 - max([ibox[1]] + [o[3] for o in obst if o[0] < c + 0.025 and o[2] > c - 0.025 and o[3] <= y0 + 1e-6])
                return min([ibox[3]] + [o[1] for o in obst if o[0] < c + 0.025 and o[2] > c - 0.025 and o[1] >= y1 - 1e-6]) - y1
            if fd < 0:
                return x0 - max([ibox[0]] + [o[2] for o in obst if o[1] < c + 0.025 and o[3] > c - 0.025 and o[2] <= x0 + 1e-6])
            return min([ibox[2]] + [o[0] for o in obst if o[1] < c + 0.025 and o[3] > c - 0.025 and o[0] >= x1 - 1e-6]) - x1
        d = [depth(c) for c in cols]
        n = max(1, int(round(width / 0.05)))
        best = max((min(d[i:i + n]) for i in range(0, max(1, len(d) - n + 1))), default=0.0)
        return best, min(d) if d else 0.0

    def reach(bed, box, ibox, obst, starts):
        """(left, right, foot) reachable: a flood of the player's centre from the doors over a 5 cm grid of the room."""
        infl = [(o[0] - RAD, o[1] - RAD, o[2] + RAD, o[3] + RAD) for o in obst + [box]]
        gx0, gy0 = ibox[0] + RAD, ibox[1] + RAD
        nx, ny = int((ibox[2] - ibox[0] - 2 * RAD) / G) + 1, int((ibox[3] - ibox[1] - 2 * RAD) / G) + 1
        if nx <= 0 or ny <= 0:
            return False, False, False
        free = lambda i, j: not any(a[0] < gx0 + i * G < a[2] and a[1] < gy0 + j * G < a[3] for a in infl)
        seen = set()
        for (sx_, sy_) in starts:
            c = (min(max(int(round((sx_ - gx0) / G)), 0), nx - 1), min(max(int(round((sy_ - gy0) / G)), 0), ny - 1))
            if free(*c):
                seen.add(c)
        stack = list(seen)
        while stack:
            i, j = stack.pop()
            for q in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if q not in seen and 0 <= q[0] < nx and 0 <= q[1] < ny and free(*q):
                    seen.add(q); stack.append(q)
        ax, band, acr, fd = bands(bed, box)
        x0, y0, x1, y1 = box
        got = [False, False, False]
        for (i, j) in seen:
            x, y = gx0 + i * G, gy0 + j * G
            if ax == 'y':
                if band[0] <= y <= band[1]:
                    if x < x0: got[0] = True
                    if x > x1: got[1] = True
                if acr[0] <= x <= acr[1] and ((fd < 0 and y < y0) or (fd > 0 and y > y1)): got[2] = True
            else:
                if band[0] <= x <= band[1]:
                    if y < y0: got[0] = True
                    if y > y1: got[1] = True
                if acr[0] <= y <= acr[1] and ((fd < 0 and x < x0) or (fd > 0 and x > x1)): got[2] = True
        return tuple(got)

    def judge(bed, ibox, obst, starts, margin=0.005):
        box = piece_box(bed)
        m = measure(bed, box, ibox, obst)
        if max(m[0], m[1]) < BED_NEED + margin or m[2] < BED_NEED + margin:
            return False, m, None
        r = reach(bed, box, ibox, obst, starts)
        ok = ((m[0] >= BED_NEED + margin and r[0]) or (m[1] >= BED_NEED + margin and r[1])) and r[2]
        return ok, m, r

    for k, bed in enumerate(recs):
        if bed['type'] != 'bed_double' or bed.get('z'):
            continue
        rm = room_of(*bed['at'])
        if not rm:
            continue
        faces = {s_: FL.inner_line(H, lid, rm['rect'], s_) for s_ in ('x0', 'x1', 'y0', 'y1')}
        ibox = (faces['x0'][1], faces['y0'][1], faces['x1'][1], faces['y1'][1])
        zones, starts = door_cells(rm, ibox)
        mine = {m for m, h in enumerate(recs) if h['type'] == 'nightstand' and math.hypot(h['at'][0] - bed['at'][0], h['at'][1] - bed['at'][1]) < 1.6}
        pieces = {m: piece_box(h) for m, h in enumerate(recs) if m != k and m not in mine and collides(h) and overlap(piece_box(h), ibox)}
        obst0 = list(pieces.values())
        ok0, m0, r0 = judge(bed, ibox, obst0, starts)
        if ok0:
            BED_SOLVED.append(dict(level=lid, room=rm['id'], bed=k, at=list(bed['at']), rot=bed['rot'], measured=m0, reach=r0, action='kept (approved placement passes)'))
            continue

        def inside(b_):
            return b_[0] >= ibox[0] - 1e-3 and b_[1] >= ibox[1] - 1e-3 and b_[2] <= ibox[2] + 1e-3 and b_[3] <= ibox[3] + 1e-3

        why = {}

        def placeable(b_, obst, tally=False):
            r_ = ('outside room' if not inside(b_) else 'overlaps a piece' if any(overlap(b_, o) for o in obst)
                  else 'door swing' if any(overlap(b_, z) for z in zones) else 'player route' if (seg_hits and seg_hits(b_, 0.0)) else None)
            if tally and r_:
                why[r_] = why.get(r_, 0) + 1
            return r_ is None

        def bed_spots(base):
            """Every candidate bed (own head wall first, then the others; 2.0 then 1.9 m long; nearest first)."""
            out = []
            ox, oy = base['at']
            for s_ in HEAD_ROT:
                for ln in ([None, 1.9] if (base.get('lib_params') or {}).get('length') is None else [None]):
                    cand = dict(base, rot=HEAD_ROT[s_])
                    if ln:
                        cand['lib_params'] = dict(base.get('lib_params') or {}, length=ln)
                    W, D = bed_overall(cand)
                    axis, line, lo, hi, inward = faces[s_]
                    off = line + inward * (D / 2 + 0.01)
                    vs = {round(lo + W / 2 + 0.005 + 0.05 * i, 3) for i in range(int((hi - lo) / 0.05) + 2)} | {round(hi - W / 2 - 0.005, 3)}
                    for v in vs:
                        if v - W / 2 < lo - 1e-3 or v + W / 2 > hi + 1e-3:
                            continue
                        c = dict(cand, at=(off, v) if axis == 'x' else (v, off))
                        cost = (HEAD_ROT[s_] != int(base['rot']) % 360) * 10 + (1 if ln else 0) * 3 + math.hypot(c['at'][0] - ox, c['at'][1] - oy)
                        out.append((cost, c, s_, ln))
            return sorted(out, key=lambda t: t[0])
        spots = bed_spots(bed)
        got = None
        for cost, c, s_, ln in spots:                                    # the bed alone
            if placeable(piece_box(c), obst0, tally=True):
                ok, m, r = judge(c, ibox, obst0, starts)
                if ok:
                    got = (c, m, r, s_, ln, None); break
                k_ = 'too narrow' if r is None else 'not reachable'
                if r is not None and os.environ.get('BEDDEBUG'):
                    print('BEDDEBUG', ROOT.name, lid, rm['id'], 'bed', [round(v, 3) for v in piece_box(c)], 'rot', c['rot'], 'm', m, 'reach', r,
                          'ibox', [round(v, 3) for v in ibox], 'starts', starts, 'obst', [[round(v, 3) for v in o] for o in obst0])
                why[k_] = why.get(k_, 0) + 1
        if not got:
            # groups: pieces within 0.15 m of each other move together (a desk and its chair)
            groups, left_ = [], set(pieces)
            while left_:
                g_ = {left_.pop()}; grew = True
                while grew:
                    grew = False
                    for m in list(left_):
                        if any(overlap(pieces[m], pieces[q], 0.15) for q in g_):
                            g_.add(m); left_.discard(m); grew = True
                groups.append(g_)
            groups = [g_ for g_ in groups if all(recs[m].get('lib') not in ('wc_western', 'basin_mirror_a') for m in g_)]
            for cost, c, s_, ln in spots[:40]:
                cb = piece_box(c)
                for g_ in groups:
                    rest = [pieces[m] for m in pieces if m not in g_]
                    if not placeable(cb, rest):
                        continue
                    for d_ in sorted({round(0.05 * i, 2) for i in range(1, 31)}):
                        for dx, dy in ((d_, 0), (-d_, 0), (0, d_), (0, -d_)):
                            moved = {m: (pieces[m][0] + dx, pieces[m][1] + dy, pieces[m][2] + dx, pieces[m][3] + dy) for m in g_}
                            if any(not placeable(b_, rest + [cb]) for b_ in moved.values()):
                                continue
                            ok, m, r = judge(c, ibox, rest + list(moved.values()), starts, margin=0.02)
                            if ok:
                                got = (c, m, r, s_, ln, (g_, dx, dy)); break
                        if got: break
                    if got: break
                if got: break
        if not got:
            BED_SOLVED.append(dict(level=lid, room=rm['id'], bed=k, at=list(bed['at']), rot=bed['rot'], measured=m0, reach=r0, action='NOT FIXED: no placement passes',
                                   spots=len(spots), rejected=why))
            continue
        c, m, r, s_, ln, mv = got
        dx, dy = c['at'][0] - bed['at'][0], c['at'][1] - bed['at'][1]
        turned = int(c['rot']) % 360 != int(bed['rot']) % 360
        rest_boxes = [b_ for q, b_ in pieces.items() if not (mv and q in mv[0])]
        if mv:
            for q in mv[0]:
                recs[q] = dict(recs[q], at=(recs[q]['at'][0] + mv[1], recs[q]['at'][1] + mv[2]))
            rest_boxes += [piece_box(recs[q]) for q in mv[0]]
        dropped = 0
        for mi in mine:                                                  # nightstands follow; dropped if they no longer fit
            h = recs[mi]
            nh = dict(h, at=(h['at'][0] + dx, h['at'][1] + dy))
            nb = piece_box(nh)
            if not turned and inside(nb) and not any(overlap(nb, o) for o in rest_boxes) and not overlap(nb, piece_box(c)):
                recs[mi] = nh
            else:
                recs[mi] = dict(h, type='_dropped'); dropped += 1
        act = f"head on {s_}" + (f", length {ln} m" if ln else "") + (", turned" if turned else (", slid" if (dx or dy) else ""))
        if mv:
            act += f"; moved {'+'.join(sorted(recs[q].get('lib') or recs[q]['type'] for q in mv[0]))} by ({mv[1]:+.2f}, {mv[2]:+.2f}) m"
        if dropped:
            act += f"; {dropped} nightstand(s) dropped"
        BED_SOLVED.append(dict(level=lid, room=rm['id'], bed=k, was=[list(bed['at']), bed['rot']], now_at=[round(c['at'][0], 3), round(c['at'][1], 3), c['rot']],
                               measured=m0, reach_was=r0, now=m, reach=r, action=act))
        recs[k] = c
    recs[:] = [r_ for r_ in recs if r_['type'] != '_dropped']


CAB_APPROACH = []                                      # v5f: what the cabinet approach pass did


def cabinet_approach(lid, recs, seg_hits=None, deep=0.85):
    """v5f (his brief): every cabinet-kit piece (fridge, almirah, wardrobe, shoe cabinet) keeps a clear approach the
    width of its front and 0.85 m deep: no other piece in it, and no door leaf at rest in it, shut or open (a room
    door's open leaf stands square to its wall, `width` long from its hinge, on its swing side). A piece whose approach
    is blocked slides along its wall, then tries the room's other walls (facing in), nearest first; it never lands in a
    door's swing square, on a player route or on another piece. Reported either way."""
    FRONT = {0: (0, -1), 90: (1, 0), 180: (0, 1), 270: (-1, 0)}      # local -y (the doors) for each rot
    ROT_FOR = {'y1': 0, 'y0': 180, 'x1': 270, 'x0': 90}               # back (local +y) on that wall
    leaves = [lf for lf in H.leaves() if lf['level'] == lid and not lf.get('slide')]
    open_boxes, swing_boxes = [], []
    for lf in leaves:
        w, h0, ln, s_, into = lf['width'], lf['hinge'], lf['line'], lf['sign'], lf['into']
        if lf['axis'] == 'x':          # wall along x at y = line; the open leaf runs along y from the hinge
            open_boxes.append((h0 - 0.04, min(ln, ln + into * w), h0 + 0.04, max(ln, ln + into * w)))
            xa, xb = sorted((h0, h0 + s_ * w)); swing_boxes.append((xa, min(ln, ln + into * w), xb, max(ln, ln + into * w)))
        else:
            open_boxes.append((min(ln, ln + into * w), h0 - 0.04, max(ln, ln + into * w), h0 + 0.04))
            ya, yb = sorted((h0, h0 + s_ * w)); swing_boxes.append((min(ln, ln + into * w), ya, max(ln, ln + into * w), yb))

    def overlap(a, b, pad=0.0):
        return a[0] < b[2] + pad and a[2] > b[0] - pad and a[1] < b[3] + pad and a[3] > b[1] - pad

    gap_boxes = []                                           # v5f: 0.6 m in front of each doorway, both sides, its own width
    for o in H.levels[lid].get('openings', []) or []:
        if o['kind'] not in ('door', 'open', 'stairlink'):
            continue
        (ox, oy), hw = o['at'], o['w'] / 2
        gap_boxes.append((ox - hw, oy - 0.6, ox + hw, oy + 0.6) if o.get('dir', 'x') == 'x' else (ox - 0.6, oy - hw, ox + 0.6, oy + hw))
    for o in H.levels[lid].get('openings', []) or []:             # 2026-12-11: a rolling shutter's curtain line and guides
        if o['kind'] == 'shutter':                                  # (nothing may stand where it comes down)
            (ox, oy), hw = o['at'], o['w'] / 2 + 0.1
            gap_boxes.append((ox - hw, oy - 0.2, ox + hw, oy + 0.2) if o.get('dir', 'x') == 'x' else (ox - 0.2, oy - hw, ox + 0.2, oy + hw))

    def approach(f, side=0.0):
        """In front of the doors, `deep` (a shoe rack 0.6: used standing close), and `side` beyond each end (2026-12-11:
        a leaf opens past square, 100-110 degrees, so its edge swings a little beyond the piece's own width)."""
        x0, y0, x1, y1 = piece_box(f)
        dp = 0.6 if cab_kind(f) == 'shoe_cabinet' else deep
        fx, fy = FRONT[int(f.get('rot', 0)) % 360]
        if fx > 0: return (x1, y0 - side, x1 + dp, y1 + side)
        if fx < 0: return (x0 - dp, y0 - side, x0, y1 + side)
        if fy > 0: return (x0 - side, y1, x1 + side, y1 + dp)
        return (x0 - side, y0 - dp, x1 + side, y0)

    def collides(h):
        return not (h['type'] == '_dropped' or h.get('z') or not BL.FURNITURE.get(h['type'], (0, 0, 0, False))[3] or BL.FURNITURE[h['type']][2] < 0.4)

    for k, f in enumerate(recs):
        if f['type'] == '_dropped' or f.get('z') or not cab_kind(f) or cab_kind(f) in ('visi_cooler', 'freezer_chest'):   # a lid lifts: no approach to keep
            continue
        # 2026-12-11: a tall plant (tulsi) blocks a door leaf too, collider or not
        others = [piece_box(h) for m, h in enumerate(recs) if m != k and (collides(h) or (h['type'] != '_dropped' and not h.get('z')
                  and BL.FURNITURE.get(h['type'], (0, 0, 0.0, False))[2] >= 0.4))]
        def blockers(g):
            a_ = approach(g, 0.12)
            return [o for o in others if overlap(a_, o, -0.005)] + [o for o in open_boxes if overlap(a_, o, -0.005)] \
                + [o for o in gap_boxes if overlap(piece_box(g), o, -0.005)]
        b0 = blockers(f)
        if not b0:
            continue
        x, y = f['at']
        # 2026-12-11 (his rule: no design faults; every fridge and almirah is real storage): every cabinet with a blocked
        # approach moves, not only the shoe cabinets; a fridge or almirah stays in its own room
        rm = next((r for r in H.levels[lid]['rooms'] if r['rect'][0] - 1e-3 <= x <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= y <= r['rect'][3] + 1e-3), None)
        if not rm:
            continue
        # its own room first; failing that a room its doors lead to (v5f: the D hall is all passage, so the otla
        # porch, where shoes come off anyway, takes the cabinet)
        def other(o):
            return o['b'] if o['a'] == rm['id'] else o['a']
        nb = [rm] + ([r for o in H.levels[lid].get('openings', []) or [] if o['kind'] in ('door', 'open') and rm['id'] in (o['a'], o['b'])
                      for r in H.levels[lid]['rooms'] if r['id'] == other(o)] if cab_kind(f) == 'shoe_cabinet' else [])
        done = None
        for rm_ in nb:
            if done:
                break
            faces = {s_: FL.inner_line(H, lid, rm_['rect'], s_) for s_ in ('x0', 'x1', 'y0', 'y1')}
            ibox = (faces['x0'][1], faces['y0'][1], faces['x1'][1], faces['y1'][1])
            sx, sy = BL.FURNITURE[f['type']][:2]
            cands = []
            for s_, (axis, line, lo, hi, inward) in faces.items():
                off = line + inward * (sy / 2 + 0.01)
                for i in range(int((hi - lo) / 0.05) + 1):
                    v = lo + sx / 2 + 0.01 + 0.05 * i
                    if v + sx / 2 > hi - 0.005:
                        break
                    g = dict(f, rot=ROT_FOR[s_], at=(off, v) if axis == 'x' else (v, off))
                    cost = (ROT_FOR[s_] != int(f.get('rot', 0)) % 360) * 10 + math.hypot(g['at'][0] - x, g['at'][1] - y)
                    cands.append((cost, g, s_))
            for cost, g, s_ in sorted(cands, key=lambda t: t[0]):
                pb = piece_box(g); ap = approach(g)
                if not (ibox[0] - 1e-3 <= ap[0] and ap[2] <= ibox[2] + 1e-3 and ibox[1] - 1e-3 <= ap[1] and ap[3] <= ibox[3] + 1e-3):
                    continue
                if any(overlap(pb, o) for o in others) or any(overlap(pb, o) for o in swing_boxes) or blockers(g):
                    continue
                if seg_hits and seg_hits(pb, 0.30):
                    continue
                if any(overlap(pb, o) for o in gap_boxes):       # v5f: never in a doorway's mouth (F h2_delo blocked its stair)
                    continue
                done = (g, s_, rm_['id']); break
        piece = f.get('lib') or f['type']
        if done:
            CAB_APPROACH.append(dict(level=lid, room=rm['id'], to_room=done[2], piece=piece, was=[list(f['at']), f.get('rot', 0)], now=[[round(done[0]['at'][0], 3), round(done[0]['at'][1], 3)], done[0]['rot']],
                                     wall=done[1], blocked_by=len(b0), action='moved: 0.85 m approach clear of pieces and open door leaves'))
            recs[k] = done[0]
        else:
            CAB_APPROACH.append(dict(level=lid, room=rm['id'], piece=piece, at=list(f['at']), blocked_by=len(b0), blockers=[[round(v, 3) for v in o] for o in b0], approach=[round(v, 3) for v in approach(f, 0.12)], action='NOT FIXED: no wall place with a clear approach'))


BED_POSTS = 0.11                                       # interior_library.bed: posts 0.055 m proud of the frame each side
BED_NEED = 0.71                                        # the 0.70 m player + 1 cm, beside one side and beyond the foot
BED_SOLVED = []                                        # v5f: what the bed clearance pass did to each bed


def bed_overall(f):
    """(width, length) of the bed mesh over its posts and headboard, from its library width/length."""
    p_ = f.get('lib_params') or {}
    return p_.get('width', 1.6) + BED_POSTS, p_.get('length', 2.0) + 0.011


def piece_box(f):
    """Plan box (x0, y0, x1, y1) of a furniture record: the bed by its mesh, everything else by its plan size."""
    t = f['type']
    sx, sy = bed_overall(f) if t == 'bed_double' else BL.FURNITURE[t][:2]      # as building_layout's collider boxes
    w, d = (sx, sy) if int(f.get('rot', 0)) % 180 == 0 else (sy, sx)
    x, y = f['at']
    return (x - w / 2, y - d / 2, x + w / 2, y + d / 2)


for lid in H.order:
    if lid == 'site':
        continue
    recs = H.levels[lid].get('furniture', []) or []
    for k, f in enumerate(recs):
        t = f['type']
        if t == '_dropped':
            continue
        g = dict(f)
        if not g.get('lib') and t in LIB_FOR and LIB:
            g['lib'] = LIB_FOR[t]
            if t in LIB_DEFAULT_PARAMS and not g.get('lib_params'):
                g['lib_params'] = dict(LIB_DEFAULT_PARAMS[t])      # the approved v7 bungalow's finish for the same piece
        sx, sy = BL.FURNITURE[t][:2]
        if g.get('lib') in ('wc_western', 'basin_mirror_a') and not g.get('z'):
            g = back_to_wall(g, lid)
        elif t in AGAINST and not g.get('z') and g.get('on') != 'mumty_roof':
            if t == 'bed_double':
                # his decision 2026-12-10 (v5d): in a room with no more than 2.35 m clear across the bed, a 1.50 m Indian
                # queen bed (not 1.60) stands flush on one side wall, leaving 0.78 m for the 0.70 m player
                rm_ = next((r for r in H.levels[lid]['rooms'] if r['rect'][0] - 1e-3 <= g['at'][0] <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= g['at'][1] <= r['rect'][3] + 1e-3), None)
                if rm_:
                    s0 = 'x' if int(g.get('rot', 0)) % 180 == 0 else 'y'          # the bed's width runs along x when rot 0/180
                    a_, b_ = (FL.inner_line(H, lid, rm_['rect'], s0 + '0'), FL.inner_line(H, lid, rm_['rect'], s0 + '1'))
                    if abs(b_[1] - a_[1]) <= 2.35 and (ROOT.name.startswith('D_') or ROOT.name.startswith('B_')):   # B: his 2026-12-10 ruling (elder rooms)
                        # v5f: 1.50 m OVERALL (the library adds 0.055 m posts each side to the frame: frame 1.39 m), so
                        # flush on one side the other keeps 2.23 - 1.50 - 0.005 = 0.72 m for the 0.70 m player + 1 cm
                        g['lib_params'] = dict(g.get('lib_params') or {}, width=round(1.5 - BED_POSTS, 3))
                        BACK_TO_WALL.append(dict(level=lid, lib='bed_double', was=list(g['at']), now=list(g['at']), wall=f'queen 1.50 m overall (room {abs(b_[1] - a_[1]):.2f} m clear)'))
                queen = 'width' in (g.get('lib_params') or {})
                if queen:
                    sx = bed_overall(g)[0]
            g = back_to_wall(g, lid, half=sy / 2, side_half=sx / 2, gap=AGAINST[t], slide=(t == 'bed_double'), near=0.9,
                             side_gap=0.75 if t == 'bed_double' else 0.2,
                             flush_open=BED_NEED + 0.005 if t == 'bed_double' and 'width' in (g.get('lib_params') or {}) else None)
            if t == 'bed_double' and g is not f:                      # its nightstands move with it
                dx, dy = g['at'][0] - f['at'][0], g['at'][1] - f['at'][1]
                for m, h in enumerate(recs):
                    if h['type'] == 'nightstand' and math.hypot(h['at'][0] - f['at'][0], h['at'][1] - f['at'][1]) < 1.6:
                        nat = (h['at'][0] + dx, h['at'][1] + dy)
                        if g.get('flush'):                              # the flush side has no room for one: it goes
                            hx = (nat[0] - g['at'][0]) if int(g.get('lib_rot', 0)) % 180 == 0 else (nat[1] - g['at'][1])
                            if (hx < 0) == (g['flush'] == 'lo'):
                                recs[m] = dict(h, type='_dropped'); BACK_TO_WALL.append(dict(level=lid, lib='nightstand', was=list(h['at']), now=None, wall='bed flush: dropped'))
                                continue
                        recs[m] = dict(h, at=nat)
        if 'lib_rot' in g and g is not f:
            g['rot'] = g.pop('lib_rot')
        g.pop('flush', None)
        recs[k] = g
    recs[:] = [r_ for r_ in recs if r_['type'] != '_dropped']
    # v5: a blocking piece standing across one of the plan's player routes slides along its long side until a player
    # (0.35 m radius) passes it, staying in its room; reported, never silently left in the way
    zf_ = H.z[lid]
    segs = []
    for rt in ROUTES.get('routes', []):
        if rt.get('agent') != 'player' or not rt.get('points3'):
            continue
        P = [p_[1:] for p_ in rt['points3']]
        segs += [(a_, b_) for a_, b_ in zip(P, P[1:]) if abs(a_[2] - zf_) < 0.3 and abs(b_[2] - zf_) < 0.3]

    def seg_hits(rect, pad=0.30):
        x0, y0, x1, y1 = rect[0] - pad, rect[1] - pad, rect[2] + pad, rect[3] + pad
        for (ax, ay, _), (bx, by, _) in segs:
            for k in range(21):
                t = k / 20; px, py = ax + (bx - ax) * t, ay + (by - ay) * t
                if x0 < px < x1 and y0 < py < y1:
                    return True
        return False
    for k, g in enumerate(recs):
        sx_, sy_, _, blocks = BL.FURNITURE[g['type']]
        if not blocks or g.get('z') or not segs:
            continue
        w_, d_ = (sx_, sy_) if int(g.get('rot', 0)) % 180 == 0 else (sy_, sx_)
        x, y = g['at']
        if not seg_hits((x - w_ / 2, y - d_ / 2, x + w_ / 2, y + d_ / 2)):
            continue
        room = next((r for r in H.levels[lid]['rooms'] if r['rect'][0] - 1e-3 <= x <= r['rect'][2] + 1e-3 and r['rect'][1] - 1e-3 <= y <= r['rect'][3] + 1e-3), None)
        best = None
        for step in [i * 0.05 for i in range(1, 61)]:
            for sgn in (1, -1):
                nx, ny = (x + sgn * step, y) if w_ >= d_ else (x, y + sgn * step)
                r_ = (nx - w_ / 2, ny - d_ / 2, nx + w_ / 2, ny + d_ / 2)
                if room and not (r_[0] >= room['rect'][0] - 0.01 and r_[2] <= room['rect'][2] + 0.01 and r_[1] >= room['rect'][1] - 0.01 and r_[3] <= room['rect'][3] + 0.01):
                    continue
                if not seg_hits(r_):
                    best = (nx, ny); break
            if best:
                break
        BACK_TO_WALL.append(dict(level=lid, lib=g.get('lib') or g['type'], was=[x, y, g.get('rot', 0)],
                                 now=[round(best[0], 2), round(best[1], 2), g.get('rot', 0)] if best else None, wall='off the route' if best else 'ON THE ROUTE (no room to move)'))
        if best:
            recs[k] = dict(g, at=best)
    # an armchair turns to face the coffee table it belongs to (front = local -y), so the sofa, table, rug and chair read as
    # one seating group
    tables = [h for h in recs if h['type'] == 'coffee_table']
    for k, g in enumerate(recs):
        if g['type'] != 'armchair' or not tables:
            continue
        tb = min(tables, key=lambda h: math.hypot(h['at'][0] - g['at'][0], h['at'][1] - g['at'][1]))
        dx, dy = tb['at'][0] - g['at'][0], tb['at'][1] - g['at'][1]
        if math.hypot(dx, dy) > 3.0:
            continue
        r = max((0, 90, 180, 270), key=lambda a: math.sin(math.radians(a)) * dx - math.cos(math.radians(a)) * dy)
        if r != int(g.get('rot', 0)) % 360:
            BACK_TO_WALL.append(dict(level=lid, lib='armchair', was=[*g['at'], g.get('rot', 0)], now=[*g['at'], r], wall='faces table'))
            recs[k] = dict(g, rot=r)
    bed_clearance(lid, recs, seg_hits)
    cabinet_approach(lid, recs, seg_hits)

for lid in H.order:
    for i, f in enumerate(H.furniture(lid)):
        t = f['type']
        sx, sy, h, _ = BL.FURNITURE[t]
        zt = (H.top[lid] - H.z[lid]) if lid != 'site' else 2.5
        tag = f'{lid}' if t == 'swing' else ''
        z = f['z0'] if lid != 'site' else f.get('z', 0.0)
        coll = '07_Roof_Equipment' if t in ROOF_EQUIP else '13_Utilities' if t in UTIL else '12_Garden' if (t in GARDEN and lid == 'site') else '10_Furniture'
        mesh = K.furniture_mod(t, sx, sy, h, zt, tag)
        if LIB and not f.get('lib') and t in LIB_FOR:                              # v6: the site level too (the repair pass skips it)
            f = dict(f, lib=LIB_FOR[t])
            if t in LIB_DEFAULT_PARAMS and not f.get('lib_params'):
                f['lib_params'] = dict(LIB_DEFAULT_PARAMS[t])
        if LIB and (f.get('lib') in LIB.ITEMS or f.get('lib') in LIB.IL.ITEMS):    # shop/set/home or bungalow pieces                       # interior library mesh in place of the blockout box
            mesh = lib_mesh(f['lib'], f.get('lib_params'))
        if f.get('lib') in BK_LIBS:                                                # the shared bathroom kit (v4 repair)
            mesh = kit_mesh(f['lib'], f.get('lib_params'))
        if f.get('lib') == 'store_rack_steel' and TRADE and TRADE not in FOOD_TRADES:   # v5d: cartons, not rice and atta
            p_ = f.get('lib_params') or {}
            key_ = ('steel_cartons', p_.get('width', 1.0), p_.get('depth', 0.4), p_.get('height', 2.0))
            if key_ not in CAB_MESH:
                CAB_MESH[key_] = (CK.steel_rack_cartons(*key_[1:]).build(f'KIT_CAB_steelrack_{len(CAB_MESH):02d}'), [])
                TRADE_FIXES.append(dict(level=lid, store_rack='cartons'))
            mesh = CAB_MESH[key_][0]
        if t == 'sack_stack' and TRADE and TRADE not in FOOD_TRADES:              # v5d: no grain sacks outside food shops
            key_ = ('carton', round(sx, 3), round(sy, 3), round(h, 3))
            if key_ not in CAB_MESH:
                CAB_MESH[key_] = (CK.carton_stack(sx, sy, h).build(f'KIT_CAB_cartons_{len(CAB_MESH):02d}'), [])
                TRADE_FIXES.append(dict(level=lid, sacks='cartons'))
            mesh = CAB_MESH[key_][0]
        cab = cab_kind(f)
        if cab:                                                                    # v5d: the shared cabinet kit (doors open)
            mesh = cab_body(cab, f, sx, sy, h) or mesh
        o = obj(f"{TAG[lid]}_{f.get('lib') or t}_{i + 1:02d}", mesh, coll, lid, loc=(f['at'][0], f['at'][1], z),
                rot=math.radians(f.get('lib_rot', f.get('rot', 0))))
        o['expect_z'] = z
        if f.get('lib_params'):
            o['lib_params'] = json.dumps(f['lib_params'])                         # v5d: shop_shelves rebuilds racks from these
        FURN.append(o)
        if f.get('lib') in BK_LIBS:
            kit_parts(o, f['lib'])
        if cab:
            cab_doors(o, cab, sx, sy, h)
        if t in RK_TYPES:
            roof_part(o, t, sx, sy, h)


# surface and wall props (fit-outs): jars on the counter, a scale, kettles, strips, lights, frames. Not blocking: the
# checker never sees them (they sit on furniture or on walls); each stays its own object (physics: separable).
if LIB:
    for lv in L['levels']:
        for i, pr in enumerate(lv.get('props', [])):
            zb = H.z[lv['id']] if lv['id'] != 'site' else 0.0
            if pr.get('z_ceiling'):
                zb = H.top[lv['id']]
            if pr.get('on') in ('wardrobe', 'almirah_steel') and pr.get('z'):   # v5f: on a cupboard = on its BUILT top (the teacher's
                pr = dict(pr, z=BL.FURNITURE[pr['on']][2])          # trunk sat 0.30 m inside a 2.1 m wardrobe at z 1.8)
            o = obj(f"{TAG[lv['id']]}_PROP_{pr['lib']}_{i + 1:02d}", lib_mesh(pr['lib'], pr.get('lib_params')), '10_Furniture', lv['id'],
                    loc=(pr['at'][0], pr['at'][1], zb + pr.get('z', 0.0)), rot=math.radians(pr.get('rot', 0)))
            o['expect_z'] = pr.get('z', 0.0); o['prop'] = 1
            if pr.get('lib_params'):
                o['lib_params'] = json.dumps(pr['lib_params'])                     # v5d: shop_shelves
            FURN.append(o)

# wall decorations never on glass (v3: a frame across a bedroom window)
DECOR_MOVED = FL.clear_windows(FURN, H, L)

# room finishes (fit-outs): a floor of the kit's stone, painted walls with a dado band and a skirting, the shop's own
# colours. Thin linings on the inner wall faces, cut at doors and windows (the strip above an opening is kept).
FINS = ([(L.get('fitout') or {}).get('finish')] if (L.get('fitout') or {}).get('finish') else []) + list((L.get('home') or {}).get('finishes', []))
if LIB and FINS:
    import interior_library_set as SET
    from interior_library import Mesh as LMesh


def room_finish(FIN):
    """Linings for one room (a shop or a home's room): floor, skirting, dado, paint, optional conduit."""
    if True:
        lid = FIN['level']; zf, zc = H.z[lid], H.top[lid] - 0.001
        room = next(r for r in H.levels[lid]['rooms'] if r['id'] == FIN['room'])
        x0, y0, x1, y1 = room['rect']
        near = [b for b in SOLIDS if b[2] < zf + 1.0 and b[5] > zf + 1.0]
        nx = [b for b in near if b[3] - b[0] < b[4] - b[1]]          # walls running along y (west and east faces)
        ny = [b for b in near if b[3] - b[0] >= b[4] - b[1]]

        def face_at(side):
            """Inner face coordinate of the wall on one side of the room (from the solid wall boxes)."""
            if side == 'x0':
                c = [b[3] for b in nx if b[0] - 1e-3 <= x0 <= b[3] + 1e-3 and b[1] < y1 and b[4] > y0]
                return max(c) if c else x0
            if side == 'x1':
                c = [b[0] for b in nx if b[0] - 1e-3 <= x1 <= b[3] + 1e-3 and b[1] < y1 and b[4] > y0]
                return min(c) if c else x1
            if side == 'y0':
                c = [b[4] for b in ny if b[1] - 1e-3 <= y0 <= b[4] + 1e-3 and b[0] < x1 and b[3] > x0]
                return max(c) if c else y0
            c = [b[1] for b in ny if b[1] - 1e-3 <= y1 <= b[4] + 1e-3 and b[0] < x1 and b[3] > x0]
            return min(c) if c else y1
        fx0, fx1, fy0, fy1 = face_at('x0'), face_at('x1'), face_at('y0'), face_at('y1')
        lvd = next(l for l in L['levels'] if l['id'] == lid)
        holes = {'x0': [], 'x1': [], 'y0': [], 'y1': []}
        # every opening and window on the wall lines, from every level (a site-level door in a ground-floor wall
        # included) and of any room: the v3 bungalow leak was an opening the room's own list did not have
        for lvo in L['levels']:
          dz = (H.z[lvo['id']] if lvo['id'] in H.z else 0.0) - zf
          for o in lvo.get('openings', []) + lvo.get('windows', []):
            if o.get('kind') == 'stairlink':
                continue
            ax, w = o['dir'], o['w']; c = o['at']
            top = dz + (o.get('head') or L['heights']['lintel']); bot = dz + (o.get('sill') or 0.0)
            if top <= 0.0 or bot >= zc - zf:
                continue
            if ax == 'x':
                side = 'y0' if abs(c[1] - y0) < 0.2 else 'y1' if abs(c[1] - y1) < 0.2 else None
                if side: holes[side].append((c[0] - w / 2, c[0] + w / 2, bot, top))
            else:
                side = 'x0' if abs(c[0] - x0) < 0.2 else 'x1' if abs(c[0] - x1) < 0.2 else None
                if side: holes[side].append((c[1] - w / 2, c[1] + w / 2, bot, top))
        LM = LMesh()
        paint, dado, skirt = SET.tint(FIN['wall']), SET.tint(FIN.get('dado', FIN['wall'])), SET.tint(FIN.get('skirting', 'kota_stone'))
        # supplied texture finishes (finish_textures.py): a wallpaper above the dado on all walls or the listed sides
        # (x0 west, x1 east, y0 south, y1 north), UVs in metres / the texture's repeat size
        import finish_textures as FT
        wtex = FIN.get('wall_tex'); wmat = FT.material(wtex) if wtex else None
        wsides = {'x0', 'x1', 'y0', 'y1'}            # his rule (2026-12-09): a room's walls alike, never one feature wall
        bands = [(0.0, 0.1, skirt), (0.1, FIN.get('dado_h', 1.0), dado), (FIN.get('dado_h', 1.0), zc - zf, paint)]
        walls = {'x0': ((fx0 + 0.004, fy0), (fx0 + 0.004, fy1)), 'x1': ((fx1 - 0.004, fy1), (fx1 - 0.004, fy0)),
                 'y0': ((fx1, fy0 + 0.004), (fx0, fy0 + 0.004)), 'y1': ((fx0, fy1 - 0.004), (fx1, fy1 - 0.004))}
        for side, (pa, pb) in walls.items():
            u0, u1 = (pa[1], pb[1]) if side[0] == 'x' else (pa[0], pb[0])
            lo, hi = min(u0, u1), max(u0, u1)
            for za, zb, m in bands:
                cuts = sorted((max(lo, a), min(hi, b)) for a, b, bot, top in holes[side] if bot < zb and top > za and min(hi, b) > max(lo, a))
                segs, u = [], lo
                for a, b in cuts:
                    if a > u: segs.append((u, a))
                    u = max(u, b)
                if u < hi: segs.append((u, hi))
                # the strip above (or below) each cut opening inside this band
                for a, b, bot, top in holes[side]:
                    a, b = max(lo, a), min(hi, b)
                    if b <= a:
                        continue
                    if top < zb and top > za: segs.append((a, b, top, zb))
                    if bot > za and bot < zb: segs.append((a, b, za, bot))
                for sg in segs:
                    ua, ub = sg[0], sg[1]; zz0, zz1 = (sg[2], sg[3]) if len(sg) == 4 else (za, zb)
                    if ub - ua < 0.01 or zz1 - zz0 < 0.005: continue
                    if side[0] == 'x':
                        x = pa[0]; P = [(x, ua, zf + zz0), (x, ub, zf + zz0), (x, ub, zf + zz1), (x, ua, zf + zz1)]
                        if side == 'x1': P = P[::-1]
                        uv = [(p[1], p[2]) for p in P]
                    else:
                        y = pa[1]; P = [(ua, y, zf + zz0), (ub, y, zf + zz0), (ub, y, zf + zz1), (ua, y, zf + zz1)]
                        if side == 'y0': P = P[::-1]
                        uv = [(p[0], p[2]) for p in P]
                    mm = m
                    if wmat is not None and m is paint and side in wsides:
                        mm = wmat; sz = FT.size(wtex)
                        uv = [(u / sz, (v - zf) / sz) for u, v in uv]
                    i = len(LM.v); LM.v += P; LM.face([i, i + 1, i + 2, i + 3], mm, uv)
        # floor: kota slabs (600 mm), the grain master tinted; a sunk shop sits at the floor level
        ftex = FIN.get('floor_tex')
        if ftex:                                   # a supplied floor: one world grid (no per-room offset), no drawn joints
            fm, g = FT.material(ftex), FT.size(ftex)
            i = len(LM.v); z = zf + 0.003
            LM.v += [(fx0, fy0, z), (fx1, fy0, z), (fx1, fy1, z), (fx0, fy1, z)]
            LM.face([i, i + 1, i + 2, i + 3], fm, [(fx0 / g, fy0 / g), (fx1 / g, fy0 / g), (fx1 / g, fy1 / g), (fx0 / g, fy1 / g)])
            for th in FIN.get('thresholds', []):    # the floor carried through a doorway to the wall's centre line
                tx0, ty0, tx1, ty1 = th
                i = len(LM.v)
                LM.v += [(tx0, ty0, z), (tx1, ty0, z), (tx1, ty1, z), (tx0, ty1, z)]
                LM.face([i, i + 1, i + 2, i + 3], fm, [(tx0 / g, ty0 / g), (tx1 / g, ty0 / g), (tx1 / g, ty1 / g), (tx0 / g, ty1 / g)])
        fm = SET.tint(FIN['floor']) if (FIN.get('floor') and not ftex) else None
        if fm is not None:
            i = len(LM.v); z = zf + 0.003
            LM.v += [(fx0, fy0, z), (fx1, fy0, z), (fx1, fy1, z), (fx0, fy1, z)]
            LM.face([i, i + 1, i + 2, i + 3], fm, [(fx0 / 0.6, fy0 / 0.6), (fx1 / 0.6, fy0 / 0.6), (fx1 / 0.6, fy1 / 0.6), (fx0 / 0.6, fy1 / 0.6)])
            for k in range(1, int((fx1 - fx0) / 0.6) + 1):                       # slab joints
                x = fx0 + k * 0.6
                if x < fx1 - 0.05:
                    i = len(LM.v); LM.v += [(x - 0.004, fy0, z + 0.001), (x + 0.004, fy0, z + 0.001), (x + 0.004, fy1, z + 0.001), (x - 0.004, fy1, z + 0.001)]
                    LM.face([i, i + 1, i + 2, i + 3], SET.tint('steel_dark'), [(0, 0)] * 4)
            for k in range(1, int((fy1 - fy0) / 0.6) + 1):
                y = fy0 + k * 0.6
                if y < fy1 - 0.05:
                    i = len(LM.v); LM.v += [(fx0, y - 0.004, z + 0.001), (fx1, y - 0.004, z + 0.001), (fx1, y + 0.004, z + 0.001), (fx0, y + 0.004, z + 0.001)]
                    LM.face([i, i + 1, i + 2, i + 3], SET.tint('steel_dark'), [(0, 0)] * 4)
        # conduit: surface wiring along the wall at 2.6 m (the Indian shop's visible PVC runs), a drop to each switch board
        cz = zf + min(2.6, zc - zf - 0.15)
        for side in (('x0', 'y1') if FIN.get('conduit', True) else ()):
            (pa, pb) = walls[side]
            if side == 'x0':
                P = [(pa[0], fy0, cz), (pa[0], fy1, cz), (pa[0] + 0.02, fy1, cz + 0.02), (pa[0] + 0.02, fy0, cz + 0.02)]
            else:
                P = [(fx0, pa[1], cz), (fx1, pa[1], cz), (fx1, pa[1] - 0.02, cz + 0.02), (fx0, pa[1] - 0.02, cz + 0.02)]
            i = len(LM.v); LM.v += P; LM.face([i, i + 1, i + 2, i + 3], SET.tint('plastic_white') if 'plastic_white' in SET.TINTS else paint, [(0, 0)] * 4)
        me = LM.build(f"{TAG[lid]}_Finish_{FIN['room']}")
        o = obj(f"{TAG[lid]}_Finish_{FIN['room']}", me, '08_Floors', lid)
        o['finish'] = 1


for FIN in (FINS if LIB else []):
    room_finish(FIN)

# bathrooms and WCs: the shared tile (Bath Jade or Bath Pearl, the household's pick) on every wall up to the ceiling (v5), cut at
# every opening; the Washroom Floor tile across the floor. Paint above stays the room's own.
PAL = L.get('palette') or {}
FINISHED = {(f['level'], f['room']) for f in FINS}
WET_TILES = []
for lid in H.order:
    if lid == 'site':
        continue
    for r in H.levels[lid]['rooms']:
        if r['kind'] != 'wet' or (lid, r['id']) in FINISHED:
            continue
        zf = H.z[lid]
        wk, fk = PAL.get('bath', 'bath_jade'), 'washroom_floor'
        q = FL.room_quads(H, L, lid, r['rect'], zf + 0.0, H.top.get(lid, zf + 2.7) - 0.01)   # v5: tiled to the ceiling
        if q:
            FL.build(f"{TAG[lid]}_Tiles_{r['id']}", q, FTX.material(wk), FTX.size(wk), zf, props=dict(level=lid))
        ax0 = FL.inner_line(H, lid, r['rect'], 'x0'); ax1 = FL.inner_line(H, lid, r['rect'], 'x1')
        ay0 = FL.inner_line(H, lid, r['rect'], 'y0'); ay1 = FL.inner_line(H, lid, r['rect'], 'y1')
        fx0, fx1, fy0, fy1, z = ax0[1], ax1[1], ay0[1], ay1[1], zf + 0.005
        fo = FL.build(f"{TAG[lid]}_TileFloor_{r['id']}", [([(fx0, fy0, z), (fx1, fy0, z), (fx1, fy1, z), (fx0, fy1, z)],
                      [(fx0, fy0 + zf), (fx1, fy0 + zf), (fx1, fy1 + zf), (fx0, fy1 + zf)])], FTX.material(fk), FTX.size(fk), zf, props=dict(level=lid))
        WET_TILES.append(r['id'])

g = Geo()
for t in H.levels['site'].get('trees', []) or []:
    x, y = t['at']; r, hh = t['r'], t['h']
    g.rod(x, y, 0, hh * 0.45, 0.16, M['trunk'], sides=6)
    g.blob(x, y, hh * 0.62, r, hh * 0.28, M['foliage'])
    g.blob(x + r * 0.25, y - r * 0.2, hh * 0.82, r * 0.7, hh * 0.2, M['foliage'])
if g.f:
    g.build(K, 'ST_Trees', '12_Garden', 'site')

# ---------------------------------------------------------------------- collision preview, routes, anchors
CMAP = {'wall': 'wall', 'header': 'wall', 'sill': 'wall', 'mid_wall': 'wall', 'compound': 'barrier', 'fence_base': 'barrier',
        'window': 'window', 'parapet': 'barrier', 'rail': 'barrier', 'balustrade': 'barrier', 'grille': 'barrier',
        'door': 'door', 'gate': 'door', 'slab': 'floor', 'plinth': 'floor', 'ground': 'floor', 'steps': 'stair', 'landing': 'stair',
        'canopy': 'floor', 'column': 'column', 'furniture': 'furniture', 'trunk': 'furniture', 'ramp': 'stair'}
COLL = H.colliders()
cg = {}
for c in COLL:
    key = (CMAP.get(c['kind'], 'wall'), c['level'] if c['kind'] != 'ground' else 'site')
    g = cg.setdefault(key, Geo())
    if c['kind'] == 'ramp':
        x0, x1, (ya, za), (yb, zb) = c['ramp']
        poly = [(ya, za), (yb, zb), (yb, zb - 0.2), (ya, za - 0.2)]
        area2 = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))
        g.profile_x(poly if area2 > 0 else poly[::-1], x0, x1, MC['stair'])
    else:
        g.box(c['box'], MC[key[0]])
for (key, lv), g in cg.items():
    o = g.build(K, f'COL_{lv}_{key}', '14a_Colliders', lv)
    o['note'] = 'Collision PREVIEW only (simple boxes, ramps on stairs). The Unity colliders are made at integration.'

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
    if g.f:
        o = g.build(K, f"ROUTE_{rt['agent']}_{rt['label'][:40]}", '14b_Routes', None)
        o['label'] = rt['label']; o['length_m'] = rt.get('length') or 0
g = Geo()
for a in L['anchors']:
    z = H.z[a['level']] if a['level'] != 'site' else 0.0
    e = bpy.data.objects.new(f"ANCHOR_{a['id']}", None); COL['14c_Anchors'].objects.link(e)
    e.empty_display_type = 'CONE'; e.empty_display_size = 0.3
    e.location = (a['at'][0], a['at'][1], z + 0.05); e['label'] = a['label']; e['level'] = a['level']
    g.rod(a['at'][0], a['at'][1], z, z + 1.0, 0.06, MR['anchor'], sides=6)
    g.blob(a['at'][0], a['at'][1], z + 1.1, 0.14, 0.14, MR['anchor'])
g.build(K, 'ANCHOR_Markers', '14c_Anchors', None)


# ---------------------------------------------------------------------- cameras
def camera(name, loc, aim=None, lens=24, ortho=None, rot=None, res=(1400, 900)):
    d = bpy.data.cameras.new(name)
    o = bpy.data.objects.new(name, d); COL['15_Review_Cameras'].objects.link(o)
    o.location = loc
    o.rotation_euler = rot if rot is not None else (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        d.type = 'ORTHO'; d.ortho_scale = ortho
    else:
        d.lens = lens
    d.clip_start = 0.05; d.clip_end = 300
    o['res'] = list(res)
    return o


E = 1.48
px0, py0, px1, py1 = L['plot']
CX, CY = (px0 + px1) / 2, (py0 + py1) / 2
PW, PD = px1 - px0, py1 - py0
TOPZ = H.top[H.last] + H.h['slab']
ZMID = TOPZ / 2
span = max(PW + 4, PD + 4)
iso = max(PW, PD) * 1.45 + 8
LOWER = lambda lid: [x for x in ABOVE[lid]]          # levels to hide for a cutaway at lid
CAMS = [
    ('Elev_Front', dict(loc=(CX, py0 - 40, ZMID), aim=(CX, py0, ZMID), ortho=max(PW + 8, TOPZ + 4) * 1.15, res=(1500, 900)), [], False, False, False),
    ('Elev_Rear', dict(loc=(CX, py1 + 40, ZMID), aim=(CX, py1, ZMID), ortho=max(PW + 8, TOPZ + 4) * 1.15, res=(1500, 900)), [], False, False, False),
    ('Elev_Side_East', dict(loc=(px1 + 40, CY, ZMID), aim=(px1, CY, ZMID), ortho=max(PD + 8, TOPZ + 4) * 1.1, res=(1600, 800)), [], False, False, False),
    ('Iso_With_Roof', dict(loc=(CX - 26, py0 - 22, 26), aim=(CX, CY, ZMID * 0.8), ortho=iso, res=(1500, 1100)), [], False, False, False),
    ('Iso_Rear_With_Roof', dict(loc=(CX + 26, py1 + 22, 26), aim=(CX, CY, ZMID * 0.8), ortho=iso, res=(1500, 1100)), [], False, False, False),
    ('Top_Site', dict(loc=(CX, CY, 60), rot=(0, 0, 0), ortho=span + 6, res=(1100, 1500) if PD > PW else (1500, 1100)), [], False, False, False),
]
for lid in FLOORS:
    nm = {'gf': 'Ground_Floor', 'ff': 'First_Floor', 'sf': 'Second_Floor', 'roof': 'Roof'}.get(lid, lid)
    CAMS.append((f'Plan_{lid.upper()}', dict(loc=(CX, CY, 60), rot=(0, 0, 0), ortho=span, res=(1000, 1400) if PD > PW else (1400, 1000)), ABOVE[lid], False, lid != H.last, False))
    if lid != H.last:
        CAMS.append((f'Iso_Cutaway_{nm}', dict(loc=(CX - 26, py0 - 22, 26 + H.z[lid]), aim=(CX, CY, H.z[lid] + 1.0), ortho=iso * 0.95, res=(1500, 1100)), ABOVE[lid], False, True, False))
        CAMS.append((f'Iso_Cutaway_Rear_{nm}', dict(loc=(CX + 26, py1 + 22, 26 + H.z[lid]), aim=(CX, CY, H.z[lid] + 1.0), ortho=iso * 0.95, res=(1500, 1100)), ABOVE[lid], False, True, False))
        CAMS.append((f'Routes_{nm}', dict(loc=(CX + 26, py0 - 20, 28 + H.z[lid]), aim=(CX, CY, H.z[lid] + 0.5), ortho=iso, res=(1500, 1100)), ABOVE[lid], True, True, False))
CAMS += [
    ('Collision_Ground_Floor_and_Site', dict(loc=(CX - 26, py0 - 22, 26), aim=(CX, CY, 1.0), ortho=iso, res=(1500, 1100)), ABOVE[H.first], False, False, True),
    ('Collision_Whole_Building', dict(loc=(CX + 26, py1 + 22, 28), aim=(CX, CY, ZMID * 0.8), ortho=iso, res=(1500, 1100)), [], False, False, True),
    ('Collision_Upper_Floors', dict(loc=(CX - 26, py0 - 22, 32), aim=(CX, CY, ZMID), ortho=iso, res=(1500, 1100)), [H.last], False, False, True),
    ('QA_Backface_Culling_Outside', dict(loc=(CX - 26, py0 - 22, 26), aim=(CX, CY, ZMID * 0.8), ortho=iso, res=(1200, 880)), [], False, False, False),
    ('QA_Backface_Culling_Cutaway', dict(loc=(CX + 26, py1 + 22, 26), aim=(CX, CY, 1.5), ortho=iso, res=(1200, 880)), ABOVE[H.first], False, False, False),
]
# eye-level views, per type (camera xy, floor, aim xyz relative to that floor)
EYE = {
    'D_ShopHouse': [
        ('Eye_Bazaar_Street', 'site', (4.6, -5.6), (-0.4, 4.0, 3.6), 20),
        ('Eye_Footway_at_the_Otla', 'site', (-2.2, -1.2), (1.5, 3.0, 1.6), 18),
        ('Int_Shop_from_the_Shutter', 'gf', (0.0, 1.95), (-2.4, 8.4, 1.1), 15),
        ('Int_Shop_Shopkeeper_View', 'gf', (-2.2, 6.2), (-0.6, 0.0, 1.2), 15),
        ('Int_Home_Entrance_and_Stair', 'gf', (2.4, 2.0), (1.6, 6.4, 2.2), 15),
        ('Int_First_Living_and_Swing', 'ff', (0.3, 2.05), (-2.4, 8.3, 1.0), 15),
        ('Int_First_Kitchen_and_Chokdi', 'ff', (-1.6, 7.6), (1.6, 11.0, 1.0), 15),
        ('Int_Second_Bedroom_Parents', 'sf', (-0.8, 5.8), (-2.6, 2.0, 0.8), 15),
        ('Int_Second_Prayer_and_Passage', 'sf', (0.0, 2.1), (1.6, 10.6, 1.0), 15),
        ('Int_Roof_Terrace', 'roof', (-2.6, 1.2), (1.6, 10.6, 1.2), 16),
    ],
    'B_TwoBedHouse': [
        ('Eye_Street_and_Gates', 'site', (5.2, -6.0), (-0.6, 8.0, 3.0), 20),
        ('Eye_Wicket_and_Garden', 'site', (-2.0, -1.0), (-1.8, 6.0, 1.8), 17),
        ('Int_Otla_Swing', 'gf', (1.2, 5.35), (-5.6, 6.5, 0.9), 15),
        ('Int_Living_to_Kitchen', 'gf', (1.1, 7.1), (-5.0, 13.0, 1.1), 15),
        ('Int_Kitchen', 'gf', (-5.6, 11.3), (-2.6, 14.3, 1.0), 15),
        ('Int_Bedroom1', 'gf', (3.75, 5.25), (1.9, 9.3, 1.0), 15),
        ('Int_Lobby_Utility_and_Stair', 'gf', (0.85, 14.2), (0.6, 8.0, 1.4), 15),
        ('Int_First_Terrace_under_Canopy', 'ff', (-5.6, 5.4), (1.2, 9.0, 1.4), 15),
        ('Int_First_Bedroom2', 'ff', (-2.6, 10.0), (-5.6, 14.0, 0.8), 15),
        ('Int_Roof_Terrace', 'roof', (-2.5, 9.8), (-5.5, 14.2, 1.0), 16),
    ]}
_BT = (L.get('home') or {}).get('building') or ROOT.name                    # a home keeps its building type's views
for name, lid, (x, y), (ax, ay, az), lens in EYE.get(ROOT.name) or L.get('eye_views') or next((v for k2, v in EYE.items() if _BT.startswith(k2)), []):
    z = H.z[lid] if lid != 'site' else 0.0
    interior = name.startswith('Int_')
    hide = ABOVE[lid] if (interior and lid != H.last and False) else []
    CAMS.append((name, dict(loc=(x, y, z + E), aim=(ax, ay, z + az), lens=lens, res=(1400, 900)), hide, False, interior, False))
# fit-out review: shop views at a natural lens (22-28 mm), eye height, for judging realism against the bungalow v6
SHOPCAM = {'D_ShopHouse': [('Shop_Customer_at_the_Shutter', (-0.35, 2.05), (-2.0, 6.8, 1.15), 22),
                           ('Shop_Counter_Close', (-1.1, 2.15), (-2.1, 3.4, 0.85), 26),
                           ('Shop_Keeper_to_the_Street', (-2.2, 4.7), (-0.2, 1.0, 1.15), 22),
                           ('Shop_Racks_Down_the_Aisle', (-0.25, 4.0), (-2.5, 8.3, 1.2), 22),
                           ('Shop_Front_from_the_Footway', (0.9, -1.4), (-1.6, 3.5, 1.4), 24)]}
if L.get('fitout'):
    for name, (x, y), (ax, ay, az), lens in next((v for k2, v in SHOPCAM.items() if ROOT.name.startswith(k2)), []):
        lid = 'site' if 'Footway' in name else 'gf'
        z = H.z[lid] if lid != 'site' else 0.0
        CAMS.append((name, dict(loc=(x, y, z + E), aim=(ax, ay, z + az), lens=lens, res=(1400, 900)), [], False, lid != 'site', False))
for name, kw, *_ in CAMS:
    camera(name, **kw)

S.render.engine = 'BLENDER_WORKBENCH'
sh = S.display.shading
sh.light = 'STUDIO'; sh.color_type = 'TEXTURE' if '--interior-lib' in argv else 'MATERIAL'; sh.show_shadows = False
sh.studio_light = 'outdoor.sl'; sh.show_specular_highlight = False
sh.studiolight_rotate_z = math.radians(145)
sh.show_cavity = True; sh.cavity_type = 'WORLD'; sh.cavity_ridge_factor = 0.4; sh.cavity_valley_factor = 0.8
sh.show_object_outline = False
w = bpy.data.worlds.new('World'); S.world = w; w.color = (0.93, 0.92, 0.88)
S.display_settings.display_device = 'sRGB'
S.view_settings.view_transform = 'Standard'; S.view_settings.exposure = 0.55
S.render.resolution_percentage = 100
S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 88
S.view_layers[0].layer_collection.children['00_Module_Library'].exclude = True
S.camera = bpy.data.objects['Iso_With_Roof']
S['note'] = (f'{TITLE} (Kesar Building Set Phase 2 blockout). Rebuilt by Tools/blender/building_model.py from PLANS/layout.json: '
             'edit the layout or the script, not this file. Doors: rotate the HINGE_ empties about local Z by open_deg; '
             'sliding gates: move along local X by -slide_m. 16_Context (ground, neighbours, scale car) is not part of the asset.')

OUT.parent.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version = 0
# the street palette (finish_pass.py PALETTE -> layout 'palette'): facade colour, plinth and porch, roof pavers, stair kota
PALETTE_STATS = PALETTE.apply(list(bpy.data.objects), dict(PAL, stair='stair_kota', roof='roof_paver') if PAL else {}, H, L)
print('PALETTE', PAL, PALETTE_STATS, 'wet rooms tiled', WET_TILES, 'decor moved', DECOR_MOVED, 'roof', ROOF_REPORT)
(ROOT / 'REPORTS').mkdir(exist_ok=True)
(ROOT / 'REPORTS' / 'v4_repairs.json').write_text(json.dumps(dict(palette=PAL, palette_faces=PALETTE_STATS, wet_rooms_tiled=WET_TILES,
    decor_moved=DECOR_MOVED, roof=ROOF_REPORT, bath_kit=BK.cost(), back_to_wall=BACK_TO_WALL, bed_clearance=BED_SOLVED, cabinet_approach=CAB_APPROACH, cabinets=CAB_REPORT, lifted_cloth=LIFTED, trade_fixes=TRADE_FIXES), indent=1))
# v5 (his brief 2026-12-10): no coplanar fights. Every overlapping same-facing face pair is settled (the lower-ranked
# face 3 mm back); REPORTS/coplanar_v5.json lists them. Tools/blender/coplanar_audit.py re-checks the saved blend.
import coplanar_audit as CA  # noqa: E402
_settled = CA.resolve(0.003)
_dest = ROOT / 'REPORTS' / 'coplanar_v5.json'
_dest.parent.mkdir(parents=True, exist_ok=True)
_dest.write_text(json.dumps(dict(settled={k: list(v) for k, v in _settled.items()}), indent=1))
print('COPLANAR_SETTLED', len(_settled), 'objects', sum(v[1] for v in _settled.values()), 'faces')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT))
bpy.ops.wm.open_mainfile(filepath=str(OUT))
S = bpy.context.scene

# ---------------------------------------------------------------------- stats (on the reopened file)
BUDGET = {'structure': ['01_Site', '02_Foundation', '03_Exterior_Walls', '04_Interior_Walls', '05_Doors', '06_Windows', '07_Roof',
                        '07_Roof_Equipment', '08_Floors', '09_Staircases', '11_Gates_and_Fencing', '13_Utilities'],
          'furniture': ['10_Furniture'], 'vegetation': ['12_Garden']}


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


per_coll, per_cat, seen, users, mats_used = {}, {}, set(), {}, set()
for cat, names in BUDGET.items():
    for n in names:
        t = v = no = 0
        for o in bpy.data.collections[n].objects:
            if o.type != 'MESH' or o.name.startswith('ST_Ground'):
                continue
            t += tris(o); v += len(o.data.vertices); no += 1
            users[o.data.name] = users.get(o.data.name, 0) + 1
            mats_used.update(ms.name for ms in o.data.materials if ms)
            seen.add(o.name)
        per_coll[n] = dict(triangles=t, vertices=v, objects=no)
        pc = per_cat.setdefault(cat, dict(triangles=0, vertices=0, objects=0))
        for k2 in pc:
            pc[k2] += per_coll[n][k2]
total = {k2: sum(pc[k2] for pc in per_cat.values()) for k2 in ('triangles', 'vertices', 'objects')}
per_level = {}
for o in bpy.data.objects:
    if o.name in seen:
        lv = o.get('level', 'none'); per_level[lv] = per_level.get(lv, 0) + tris(o)
dynamic = [o for o in bpy.data.objects if o.parent and o.parent.name.startswith(('HINGE_', 'ROLL_', 'TSEAT_', 'TLID_'))]
static_mats = {ms.name for o in bpy.data.objects if o.name in seen and o not in dynamic for ms in o.data.materials if ms}
inst = {k2: c for k2, c in users.items() if c > 1}
COLL_TRIS = sum(tris(o) for o in bpy.data.collections['14a_Colliders'].objects if o.type == 'MESH')
stats = dict(building=TITLE, per_category=per_cat, per_collection=per_coll, per_level_triangles=per_level, total=total,
             context_not_counted=dict(triangles=sum(tris(o) for o in bpy.data.collections['16_Context'].objects if o.type == 'MESH'),
                                      what='ground, neighbour massing, scale car'),
             materials_used=sorted(mats_used), materials=len(mats_used),
             draw_calls_estimate=dict(static_merged_by_material=len(static_mats), door_and_gate_leaves=sum(len(o.data.materials) for o in dynamic),
                                      total=len(static_mats) + sum(len(o.data.materials) for o in dynamic),
                                      note='after merging all static meshes by material; each door or gate leaf stays a separate object'),
             instancing=dict(shared_meshes=len(inst), instances=sum(inst.values()), top=sorted(inst.items(), key=lambda kv: -kv[1])[:15]),
             collision_preview=dict(boxes=len([c for c in COLL if 'box' in c]), ramps=len([c for c in COLL if 'ramp' in c]), triangles=COLL_TRIS),
             budget_target=L.get('budget', 'see REPORTS/budget.md'))
(ROOT / 'REPORTS' / 'model_stats.json').write_text(json.dumps(stats, indent=1))
print('STATS', json.dumps(dict(total=total, per_category=per_cat, materials=len(mats_used), draws=stats['draw_calls_estimate'])), flush=True)

# ---------------------------------------------------------------------- QA (on the reopened file)
qa = {}
xs, ys, zs = [], [], []
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name in seen:
        for c in o.bound_box:
            w2 = o.matrix_world @ Vector(c); xs.append(w2.x); ys.append(w2.y); zs.append(w2.z)
qa['extent_m'] = dict(x=[round(min(xs), 3), round(max(xs), 3)], y=[round(min(ys), 3), round(max(ys), 3)], z=[round(min(zs), 3), round(max(zs), 3)])
qa['plot'] = L['plot']
qa['outside_plot'] = [o.name for o in bpy.data.objects if o.type == 'MESH' and o.name in seen and not o.name.startswith('ST_Ground')
                      and any(not (px0 - 0.2 <= (o.matrix_world @ Vector(c)).x <= px1 + 0.2 and py0 - 0.4 <= (o.matrix_world @ Vector(c)).y <= py1 + 0.2) for c in o.bound_box)]
qa['scales_not_one'] = [o.name for o in bpy.data.objects if o.type == 'MESH' and any(abs(s - 1) > 1e-6 for s in o.scale)]
dup = zero = faces = 0
for o in bpy.data.objects:
    if o.type != 'MESH' or o.name not in seen:
        continue
    keys = set()
    for p in o.data.polygons:
        faces += 1
        zero += p.area < 1e-8
        k2 = tuple(sorted(tuple(round(c, 4) for c in o.data.vertices[i].co) for i in p.vertices))
        dup += k2 in keys; keys.add(k2)
qa['faces_checked'] = faces; qa['duplicate_faces'] = dup; qa['zero_area_faces'] = zero
vl = bpy.context.view_layer
for n in ('14_Collision_Preview', '15_Review_Cameras', '16_Context'):
    vl.layer_collection.children[n].exclude = True
dg = bpy.context.evaluated_depsgraph_get()
inward, rays = [], 0
for o in bpy.data.objects:
    if o.type != 'MESH' or o.name not in seen:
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
for n in ('14_Collision_Preview', '15_Review_Cameras', '16_Context'):
    vl.layer_collection.children[n].exclude = False
import collections as _c
qa['normal_rays'] = rays
qa['faces_starting_inside_or_flush_against_a_solid'] = len(inward)
qa['note_rays'] = ('A first back-face hit within 0.3 m: a face flush against another part (frames in jambs, sunshades, furniture '
                   'against walls) or inside an overlapping sub-part. Flipped faces are checked visually in RENDERS/QA_Backface_Culling_*.')
qa['faces_inside_or_flush_by_pair'] = _c.Counter(f"{a.rsplit('_', 1)[0]} -> {'itself' if h == a else h.rsplit('_', 1)[0]}" for a, _, h in inward).most_common(30)
floating = []
for o in bpy.data.objects:
    if o.type != 'MESH' or 'expect_z' not in o or '_swing_' in o.name or '_ac_unit_' in o.name:
        continue
    zmin = min((o.matrix_world @ Vector(c)).z for c in o.bound_box)
    if abs(zmin - o['expect_z']) > 0.011:
        floating.append((o.name, round(zmin, 3), round(o['expect_z'], 3)))
qa['floating_or_sunk_objects'] = floating
qa['hinges'] = len([o for o in bpy.data.objects if o.name.startswith('HINGE_')])
qa['leaves_parented_to_hinges'] = len(dynamic)
qa['collections'] = [c.name for c in S.collection.children]
(ROOT / 'REPORTS' / 'model_qa.json').write_text(json.dumps(qa, indent=1))
print('QA', json.dumps({k: v for k, v in qa.items() if k not in ('faces_inside_or_flush_by_pair',)}), flush=True)

edges = []
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name in seen:
        mw = o.matrix_world
        vs = [tuple(round(c, 3) for c in (mw @ v.co)) for v in o.data.vertices]
        edges += [(vs[e.vertices[0]], vs[e.vertices[1]]) for e in o.data.edges]
(REN / 'edges.json').write_text(json.dumps(edges))

if not RENDER:
    sys.exit(0)


def set_view(hide, routes, doors_open, collision):
    for o in bpy.data.objects:
        o.hide_render = o.get('level') in hide
    ctx_off = bool(hide) or routes or collision
    for o in bpy.data.collections['16_Context'].objects:
        o.hide_render = ctx_off and not o.name.startswith('CTX_Ground')
    for n in NAMES + ['07_Roof_Equipment']:
        bpy.data.collections[n].hide_render = False
    bpy.data.collections['14_Collision_Preview'].hide_render = not (routes or collision)
    bpy.data.collections['14a_Colliders'].hide_render = not collision
    bpy.data.collections['14b_Routes'].hide_render = not routes
    bpy.data.collections['14c_Anchors'].hide_render = not routes
    if collision:
        for n in NAMES:
            if n not in ('14_Collision_Preview', '15_Review_Cameras', '16_Context'):
                bpy.data.collections[n].hide_render = True
        bpy.data.collections['07_Roof_Equipment'].hide_render = True
    for o in bpy.data.objects:
        if o.name.startswith('HINGE_'):
            o['base_rot'] = o.get('base_rot', o.rotation_euler.z)
            o['base_loc'] = o.get('base_loc', list(o.location))
            o.rotation_euler.z = o['base_rot']; o.location = o['base_loc']
            if doors_open and o['kind'] == 'door' and not o.get('normally_shut'):
                o.rotation_euler.z = o['base_rot'] + math.radians(o['open_deg']) * 0.85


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
camdata = {}
for name, kw, *_ in CAMS:
    c = bpy.data.objects[name]
    camdata[name] = dict(loc=list(c.location), ortho=c.data.ortho_scale if c.data.type == 'ORTHO' else None, res=list(c['res']),
                         rot=list(c.rotation_euler), lens=c.data.lens, type=c.data.type)
(REN / 'cameras.json').write_text(json.dumps(camdata, indent=1))
print('DONE', len(written), flush=True)
