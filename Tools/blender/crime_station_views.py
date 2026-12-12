"""Eye-level interior views of the Crime-Data Station model (1.48 m above each floor), with the review renderer's settings.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/crime_station_views.py -- BuildingApproval/KesarCrimeDataStation_v1
"""
import math, sys
from pathlib import Path
import bpy
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
blend = next((root / 'MODEL').glob('*.blend'))
bpy.ops.wm.open_mainfile(filepath=str(blend))
S = bpy.context.scene
GF, FF, ROOF = 0.45, 4.05, 7.65
E = 1.48
VIEWS = [
    ('FP_Entrance_to_Reception', (0.0, 9.3, GF + E), (0.6, 13.6, GF + 1.0)),
    ('FP_Approach_Kiosks_from_Reception', (-0.6, 12.6, GF + E), (4.6, 10.1, GF + 1.15)),
    ('FP_At_the_Terminals', (3.85, 11.1, GF + E), (4.7, 10.1, GF + 1.2)),
    ('FP_Custody_Corridor', (1.0, 16.8, GF + E), (-10.5, 16.8, GF + 1.0)),
    ('FP_Lockup_Men', (-9.25, 18.3, GF + E), (-9.2, 21.9, GF + 0.4)),
    ('FP_Interview_Room', (-3.6, 18.3, GF + E), (-1.2, 21.0, GF + 0.8)),
    ('FP_Evidence_Store', (2.9, 18.2, GF + E), (2.9, 21.8, GF + 1.0)),
    ('FP_Control_Room', (0.0, 9.3, FF + E), (0.0, 15.6, FF + 1.5)),
    ('FP_Data_Vault', (-5.6, 11.8, FF + E), (-10.5, 13.0, FF + 1.0)),
    ('FP_Drone_Deck', (4.5, 16.6, ROOF + E), (-3.0, 10.5, ROOF + 0.2)),
    ('FP_Patrol_Bay', (3.5, 24.0, GF + E), (-5.5, 24.8, GF + 0.8)),
]
for o in bpy.data.objects:                 # doors open, as in a walk-through
    if o.name.startswith('HINGE_') and 'open_deg' in o.keys() and not o.get('normally_shut'):
        o.rotation_euler.z += math.radians(o['open_deg'])
for img in bpy.data.images:                # packed library textures: load their pixels before Workbench samples them
    if img.packed_file is not None:
        img.reload()
        _ = img.pixels[0] if len(img.pixels) else None
for c in bpy.data.collections:             # review overlays (route ribbons, anchor posts, collision preview) off in first person
    if c.name.startswith('14') or c.name.startswith('15'):
        c.hide_render = True
ONLY = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else None
for name, loc, aim in VIEWS:
    if ONLY and name not in ONLY:
        continue
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name)); S.collection.objects.link(cam)
    cam.location = loc; cam.data.lens = 16
    cam.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    S.camera = cam
    S.render.resolution_x, S.render.resolution_y = 1400, 900
    S.render.image_settings.file_format = 'JPEG'
    S.render.filepath = str(root / 'RENDERS' / f'{name}.jpg')
    bpy.ops.render.render(write_still=True)
    print('RENDERED', name, flush=True)
