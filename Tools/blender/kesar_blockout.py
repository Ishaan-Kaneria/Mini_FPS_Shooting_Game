"""Generate a new metric Blender study. Run only in a fresh background process."""
import json
import re
import sys
from pathlib import Path

import bpy

version = sys.argv[sys.argv.index("--") + 1]
assert re.fullmatch(r"[A-Za-z0-9_-]+", version) and bpy.app.background
out = Path(__file__).resolve().parents[2] / "BuildingApproval" / version
out.mkdir(exist_ok=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
clay = bpy.data.materials.new("Untextured limestone")
clay.diffuse_color = (.72, .62, .49, 1)
catalog = {}
faces = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]


def start(name, x, y):
    global root, group, parts
    group = bpy.data.collections.new(name)
    scene.collection.children.link(group)
    root = bpy.data.objects.new(name, None)
    group.objects.link(root)
    root.location = (x, y, 0)
    parts = catalog[name] = []


def box(label, x, y, base, w, d, h):
    assert min(w,d,h) > 0 and base >= 0
    parts.append([label,x,y,base,w,d,h])
    mesh = bpy.data.meshes.new(label)
    mesh.from_pydata([(i*w/2,j*d/2,k*h/2) for k in (-1,1)
                      for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]], [], faces)
    assert not mesh.validate()
    mesh.update()
    obj = bpy.data.objects.new(label, mesh)
    group.objects.link(obj)
    obj.parent = root
    obj.location = (x,y,base+h/2)
    mesh.materials.append(clay)


start("Family home", -13, -10)
box("Ground floor",0,.7,0,8,8.6,3.2)
box("Upper floor",-.8,1.4,3.2,6.4,7.2,3.2)
box("Porch canopy",0,-4.3,2.85,8,1.4,.35)
for x in (-3.8, 1.3, 3.8):
    box("Porch pier",x,-4.8,0,.4,.4,2.85)
box("Terrace edge",0,-4.88,3.2,8,.24,.75)
box("Return",3.88,0,3.2,.24,9.52,.75)

start("Tenement", 13, -10)
for i in range(4):
    z = i*3.2
    box("Residential floor",0,.8,z,16,10.4,3.2)
    box("Gallery slab",0,-5.2,z+2.95,16,1.6,.25)
    if i:
        box("Gallery edge",0,-5.9,z,16,.2,.85)
for x in (-7.8,0,7.8):
    box("Gallery pier",x,-5.65,0,.4,.4,2.95)
box("Stair head",-4,2,12.8,4,5,2.6)

start("Shop row", -13, 10)
box("Shop hall",0,1,0,18,6,4)
for x in (-8.75,-3,3,8.75):
    box("Bay divider",x,-2.85,0,.5,1.7,3.3)
box("Arcade canopy",0,-3,3.3,18,2,.35)
box("Fascia",0,-3.8,3.65,18,.4,.65)

start("Corner apartments",13,10)
box("Shop base",-1,1,0,10,8,4)
box("Corner arcade",0,0,3.65,12,10,.35)
for x,y in [(-5.75,-4.75),(.25,-4.75),(5.75,-4.75),(5.75,.25),(5.75,4.75)]:
    box("Arcade pier",x,y,0,.5,.5,3.65)
box("First floor",0,0,4,12,10,3.2)
box("Setback floor",-1,1,7.2,10,8,3.2)
box("Front parapet",0,-4.88,7.2,12,.24,.8)
box("Side parapet",5.88,.12,7.2,.24,9.76,.8)

for name, blocks in catalog.items():
    assert min(b[3] for b in blocks) == 0
    print(name, len(blocks)*12, "triangles")
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == 'VIEW_3D':
            area.spaces.active.region_3d.view_distance = 64
            area.spaces.active.shading.color_type = 'MATERIAL'
(out / "blocks.json").write_text(json.dumps(catalog, indent=2))
path = str(out / "Kesar.blend")
bpy.ops.wm.save_as_mainfile(filepath=path)
bpy.ops.wm.open_mainfile(filepath=path)
for name, blocks in catalog.items():
    assert len(bpy.data.objects[name].children) == len(blocks)
print("Verified saved collections")
