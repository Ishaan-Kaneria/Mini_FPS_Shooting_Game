"""Exports a building's saved review model for the isolated PC walkthrough (BuildingApproval/WALKTHROUGH_PROPOSAL.md, W1).

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/export_walkthrough.py -- BuildingApproval/KesarBungalow_v2 Assets/FPSKit_Generated/Walkthrough/Source

Opens <folder>/MODEL/KesarBungalow.blend (never saves it) and writes <out>/KesarBungalow_v2.fbx with:
- the furnished model as reviewed;
- every door and gate leaf posed open at its open_deg, except leaves marked normally_shut (bolted);
- the collision boxes the plan checks probe (COL_<level>_<kind>, from house_layout.colliders()), minus the shut-door ones
  (the posed leaves carry their own colliders in Unity);
- WT_Spawn: the street in front of the wicket gate, facing the house;
- WT_Route_000..: the player route from PLANS/routes.json, for the laptop look-round.
Colliders, spawn and route travel in the same file as the model, so the Unity side never converts axes itself.
"""
import json
import math
import sys
from pathlib import Path

import bpy

argv = sys.argv[sys.argv.index('--') + 1:]
ROOT, OUT = Path(argv[0]).resolve(), Path(argv[1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT / 'MODEL' / 'KesarBungalow.blend'))
S = bpy.context.scene

# leaves: open everything a resident uses; the bolted 0.3 m leaf stays shut
opened = shut = 0
for o in bpy.data.objects:
    if o.name.startswith('HINGE_'):
        if o.get('normally_shut'):
            shut += 1
            continue
        o.rotation_euler.z += math.radians(o['open_deg'])
        opened += 1

DROP = ('14b_Routes', '14c_Anchors', '15_Review_Cameras', '00_Module_Library')
keep = set()
for c in bpy.data.collections:
    if c.name in DROP:
        continue
    for o in c.objects:
        if o.type == 'MESH' and o.name.endswith('_door') and o.name.startswith('COL_'):
            continue                    # shut doors and gates: the posed leaves collide instead
        if o.type in ('MESH', 'EMPTY'):
            keep.add(o)


def empty(name, loc, rz=0.0):
    e = bpy.data.objects.new(name, None)
    S.collection.objects.link(e)
    e.location = loc
    e.rotation_euler = (0, 0, rz)
    keep.add(e)
    return e


routes = json.loads((ROOT / 'PLANS' / 'routes.json').read_text())
sx, sy = routes['start'][1]
empty('WT_Spawn', (sx, sy - 1.5, 0.0))                  # a few steps back on the street, looking north at the gate
player = next(r for r in routes['routes'] if r['agent'] == 'player')
for i, (_, x, y, z) in enumerate(player['points3']):
    empty(f'WT_Route_{i:03d}', (x, y, z))

for o in bpy.context.view_layer.objects:
    o.select_set(False)
vl = {o.name for o in bpy.context.view_layer.objects}
for lc in bpy.context.view_layer.layer_collection.children:
    if lc.name not in DROP:
        lc.exclude = False
        lc.hide_viewport = False
for c in bpy.data.collections:
    c.hide_viewport = False
for o in keep:
    if o.name in {x.name for x in bpy.context.view_layer.objects}:
        o.hide_set(False)
        o.hide_viewport = False
        o.select_set(True)

fbx = OUT / f'{ROOT.name}.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx), use_selection=True, object_types={'MESH', 'EMPTY'},
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, path_mode='STRIP', use_custom_props=False)
n_col = sum(1 for o in keep if o.name.startswith('COL_'))
meta = dict(source=str(ROOT.name), fbx=fbx.name, objects=len(keep), colliders_objects=n_col, leaves_open=opened,
            leaves_shut=shut, route_points=len(player['points3']),
            note='Blender x east, y north, z up; the FBX is Y-up (forward -Z), Unity reads it as a rotation, never a mirror.')
(OUT / f'{fbx.stem}.json').write_text(json.dumps(meta, indent=1))
print('EXPORTED', json.dumps(meta))
