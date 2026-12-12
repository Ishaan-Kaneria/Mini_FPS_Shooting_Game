"""Exports one finished Kesar building for the inspection walkthrough (2026-12-09). Never saves the .blend.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/export_inspection.py -- <out folder> <entry id> <model.blend> <folder with PLANS/layout.json>

Writes <out>/<id>.fbx (textures embedded) and <out>/<id>.json:
- the model as reviewed: door and gate leaves posed open on their hinges (except the ones the plan marks normally shut,
  like a neighbour's locked room), the plan's collision boxes as COL_ meshes (shut-door boxes dropped: the leaves
  collide), review cameras, routes, anchors, the module library and the street context dropped;
- the site surfaces and site colliders cut to the plot (x within the plot, y from the front footway or the plot edge),
  so buildings stand side by side on the walkthrough's own street;
- INS_O/X/Y/Z markers (plan origin and unit axes) so Unity maps plan metres exactly;
- JSON: plot, the kept front edge, each room's plan rectangle and floor/ceiling heights with its label, every mover
  (name, kind, normally shut, locked), each open shop's goods and checkout (PICKS, plan coordinates: shop_goods.py) and
  the garments on the drying lines.
"""
import json
import sys
from pathlib import Path

import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import building_layout as BL  # noqa: E402
try:                                                  # the Crime-Data Station's own furniture types (the bungalow session's)
    import civic_items  # noqa: E402,F401
except ImportError:
    pass
import inspection_common as IC  # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:]
OUT, EID, BLEND, PLAN = Path(argv[0]).resolve(), argv[1], Path(argv[2]).resolve(), Path(argv[3]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
DROP = ('00_Module_Library', '14b_Routes', '14c_Anchors', '15_Review_Cameras', '16_Context')
LEVEL_NAME = {'site': 'Site', 'gf': 'Ground floor', 'ff': 'First floor', 'sf': 'Second floor', 'tf': 'Third floor', 'roof': 'Roof'}

L = json.loads((PLAN / 'PLANS' / 'layout.json').read_text())
H = BL.Building(L)
bpy.ops.wm.open_mainfile(filepath=str(BLEND))
SC = bpy.context.scene

keep = set()


def link(o):
    SC.collection.objects.link(o)
    keep.add(o)
    return o


# Movers (v4, his brief 2026-12-09): every leaf that moves is exported in its starting pose with a marker for the other
# pose, so Unity only blends between two transforms and never guesses an axis or a sign: SHUT_<name> is the closed pose
# of a leaf that starts open, OPEN_<name> the open pose of one that starts shut. Kinds: hinged doors and gates (turn about
# local z by open_deg), sliding gates (move along local x by -slide_m, along their track), rolling shutters (ROLL_: the
# curtain's scale z 1 -> roll_scale about the head, so it rises), toilet seats and lids (TSEAT_/TLID_: turn about local
# x, rear hinge, up to rest against the cistern).
from mathutils import Matrix  # noqa: E402
import math  # noqa: E402
# v5: a toilet's seat and lid hinges hung under the rotated fixture came out of the FBX turned down in front of the bowl
# (the exporter's empty-under-mesh axis handling); lifted to the top level at their world pose they export as built
HELD = set()                    # pieces whose movers were lifted off them: they stay in the shell with their doors (v5d)
for o in list(bpy.data.objects):
    if o.name.startswith(('TSEAT_', 'TLID_', 'HINGE_cab_')) and o.parent:              # v5d: cabinet doors too
        HELD.add(o.parent.name)
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
bpy.context.view_layer.update()
# v6 (his brief 2026-12-12: lock the lock-up doors): a cell door of the plan (a restricted door into a lock-up, or one the
# plan marks locked) exports locked and shut; the walkthrough's door script then refuses to open it for the player
CELL_DOORS = {f"{o['a']}-{o['b']}" for lv in L['levels'] for o in lv.get('openings', []) or []
              if o.get('kind') == 'door' and (o.get('locked') or (o.get('restricted') and str(o.get('label', '')).startswith('Lock-up')))}
hinges = []
for o in list(bpy.data.objects):
    n = o.name
    if not n.startswith(('HINGE_', 'ROLL_', 'TSEAT_', 'TLID_')):
        continue
    if n.startswith('ROLL_'):
        kind = 'roll'
        loc, rot, sc = o.matrix_world.decompose()
        closed = Matrix.LocRotScale(loc, rot, (sc.x, sc.y, 1.0))
        opened = Matrix.LocRotScale(loc, rot, (sc.x, sc.y, float(o.get('roll_scale', 0.04))))
        deg = 0.0
    elif n.startswith(('TSEAT_', 'TLID_')):
        kind = 'seat'
        closed = o.matrix_world.copy()
        deg = -95.0 if n.startswith('TSEAT_') else -100.0
        opened = closed @ Matrix.Rotation(math.radians(deg), 4, 'X')
    elif o.get('slide_m'):
        kind = 'slide'
        closed = o.matrix_world.copy()
        opened = closed @ Matrix.Translation((-float(o['slide_m']), 0.0, 0.0))
        deg = 0.0
    else:
        kind = 'hinge'
        closed = o.matrix_world.copy()
        deg = float(o.get('open_deg') or 0.0)
        opened = closed @ Matrix.Rotation(math.radians(deg), 4, 'Z')
    shut = bool(o.get('normally_shut')) or kind == 'seat'
    if n.startswith('HINGE_') and n[6:].rsplit('_', 1)[0] in CELL_DOORS:   # v6 (his brief): a lock-up door is locked, and shut
        o['locked'] = True; shut = True
    o.matrix_world = closed if shut else opened
    m = bpy.data.objects.new(('OPEN_' if shut else 'SHUT_') + n, None)
    m.matrix_world = opened if shut else closed
    link(m)
    hinges.append(dict(name=n, kind=kind, open_deg=deg, shut=shut, locked=bool(o.get('locked')),
                       label=o.get('kind', kind), leaves=[c.name for c in o.children]))
for c in bpy.data.collections:
    if c.name in DROP:
        continue
    for o in c.objects:
        if o.type == 'MESH' and o.name.startswith('COL_') and o.name.endswith('_door'):
            continue
        if o.type in ('MESH', 'EMPTY'):
            keep.add(o)
for lc in bpy.context.view_layer.layer_collection.children:
    if lc.name not in DROP:
        lc.exclude = False
        lc.hide_viewport = False

# the site cut to the plot: x within the plot (half a party wall spare), y from the front footway (D, E) or the plot edge
site = L['levels'][0]
front = max([r['rect'][3] for r in site['rooms'] if r['kind'] == 'street' and r['rect'][3] <= 0.01] or [0.0])
px0, py0, px1, py1 = L['plot']
site_objs = [o for o in keep if o.type == 'MESH' and (any(c.name == '01_Site' for c in o.users_collection) or o.name.startswith('COL_site'))]
cut = IC.clip_objects(site_objs, px0 - 0.12, px1 + 0.12, front)
IC.markers(link)

rooms = []
for lv in L['levels']:
    lid = lv['id']
    z0 = H.z.get(lid, 0.0) if hasattr(H.z, 'get') else H.z[lid]
    try:
        z1 = H.top[lid]
    except (KeyError, TypeError):
        z1 = z0 + 3.0
    # a repeated unit (h2_, u3_ ...) leaves its labels blank in the plan: it takes its twin's (h1_ordo -> h2_ordo), so the
    # directory never shows an empty room name (2026-12-11)
    def _label(r, rs=lv['rooms']):
        if r.get('label'):
            return r['label']
        tail = r['id'].split('_', 1)[1] if '_' in r['id'] else r['id']
        twin = next((q for q in rs if q.get('label') and q['id'] != r['id'] and '_' in q['id'] and q['id'].split('_', 1)[1] == tail), None)
        return twin['label'] if twin else r['id']
    for r in lv['rooms']:
        rooms.append(dict(level=lid, level_name=LEVEL_NAME.get(lid, lid), id=r['id'], label=_label(r),
                          kind=r['kind'], rect=r['rect'], z0=round(z0, 3), z1=round(z1, 3)))

# each open shop's goods, checkout and pay plate (shop_goods.py), and where it is inside
import shop_goods as SG  # noqa: E402
picks, shop = [], None
if SG.trade_of(EID) and 'closed' not in EID and 'gf' in H.z:
    sr = next((r for lv in L['levels'] if lv['id'] == 'gf' for r in lv['rooms'] if r['id'] == 'shop'), None)
    if sr:
        shop = dict(id=f'shop.kesar.{EID.lower()}', trade=SG.trade_of(EID), rect=sr['rect'], z0=H.z['gf'], z1=H.z['gf'] + 3.0)
        picks = SG.build(EID, shop['id'], link, keep, H.z['gf'])
        import shop_shelves as SS                                              # v5d: every display item a pickable unit
        picks += SS.split(EID, shop['id'], shop['trade'], link, keep, H.z['gf'])
# the garments on the drying lines and the line slots any garment can hang from (roof_kit.py)
garments = [dict(name=o.name, kind=o.get('garment', ''), slot=o.get('slot', ''), level=o.get('level', ''))
            for o in keep if o.name.startswith('GARMENT_')]
slots = [dict(name=o.name, at=list(o.matrix_world.translation)) for o in keep if o.name.startswith('LINESLOT_')]
# v5 (his brief: interiors streamed on demand): what goes in the building's interior scene in Unity. Furniture, props,
# utilities and the room finishes of the storeys (not the site, not the roof: both are seen from the street); never a
# mover, a shop pick, a kiosk, a sign, a garment, a collider, or anything with one of those below it.
KEEP_OUT = ('COL_', 'HINGE_', 'ROLL_', 'TSEAT_', 'TLID_', 'Door_', 'Gate_', 'Shutter_', 'PICK_', 'KIOSK_', 'SIGN_', 'GARMENT_',
            'LINESLOT_', 'PEG_', 'INS_', 'SHUT_', 'OPEN_', 'ROUTE_', 'ANCHOR_')


def _blocked(o):
    return o.name.startswith(KEEP_OUT) or o.name in HELD or any(_blocked(c) for c in o.children)


interior = []
for o in keep:
    if o.type != 'MESH' or o.parent is not None or _blocked(o):
        continue
    lv = o.get('level') or ''
    if lv in ('site', 'roof', '') or o.name.startswith(('ST_', 'RF_')):
        continue
    colls = {c.name for c in o.users_collection}
    if colls & {'10_Furniture', '13_Utilities'} or o.get('finish') or o.get('prop'):
        interior.append(o.name)
ntex = IC.save_textures(keep, OUT / 'Textures')
# every material's base-colour image, copied beside the FBX under its own name (Unity attaches any the importer misses)
import shutil  # noqa: E402
mats = []
for m in {m for o in keep if o.type == 'MESH' for m in o.data.materials if m}:
    if not m.use_nodes:
        continue
    for nd in m.node_tree.nodes:
        im = getattr(nd, 'image', None)
        if nd.type != 'TEX_IMAGE' or im is None:
            continue
        src = Path(bpy.path.abspath(im.filepath_raw or im.filepath))
        if not src.is_file():
            continue
        dst = OUT / 'Textures' / src.name
        if not dst.is_file() or dst.read_bytes() != src.read_bytes():       # v5d: a changed source replaces the copy (the
            shutil.copyfile(src, dst)                                       # English atlas never reached v5: Gujarati boards)
        mats.append(dict(name=m.name, image=src.name))
        break
missing = IC.export_fbx(OUT / f'{EID}.fbx', keep)
routes = []
rp = PLAN / 'PLANS' / 'routes.json'
if rp.is_file():
    for r in json.loads(rp.read_text()).get('routes', []):
        # the station's R2 (custody) and R3 (staff) are walked as well: his brief, 2026-12-10 (walked by the player's own
        # capsule, the same 0.35 m as a person; the inspection build has no NPC agents)
        if r.get('points3') and (r.get('agent') == 'player' or 'CrimeDataStation' in str(PLAN)):
            routes.append(dict(label=r.get('label', ''), points=[p[1:] for p in r['points3']]))
meta = dict(id=EID, routes=routes, mats=mats, name=L.get('name'), blend=str(BLEND), fbx=f'{EID}.fbx', plot=L['plot'], front=front, rooms=rooms, hinges=hinges,
            objects=len(keep), cut=cut, picks=picks, shop=shop, garments=garments, slots=slots, interior=interior, textures_written=ntex, not_in_view_layer=missing[:20],
            note='Plan metres: x east, y north (away from the street), z up. INS_* markers give the axes after import.')
(OUT / f'{EID}.json').write_text(json.dumps(meta, indent=1))
print('INSPECTION_EXPORTED', EID, len(keep), 'objects', len(hinges), 'hinges', cut, 'cut', ntex, 'textures', 'missing', len(missing))
