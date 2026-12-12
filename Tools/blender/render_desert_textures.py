"""Render material approval views from the saved textured building."""
import json
import os
import sys
from pathlib import Path

import bpy
from mathutils import Vector

scene=bpy.context.scene
out=Path(bpy.data.filepath).parent
scene.render.resolution_percentage=100
scene.render.resolution_x=1200
scene.render.resolution_y=800
scene.cycles.samples=40
scene.cycles.adaptive_threshold=.055
def camera(name,position,target,lens):
    result=bpy.data.objects.get(name)
    if result is None:
        result=bpy.data.objects.new(name,bpy.data.cameras.new(name))
        bpy.data.collections["04_REVIEW_CAMERAS"].objects.link(result)
    result.location=position
    result.rotation_euler=(Vector(target)-result.location).to_track_quat("-Z","Y").to_euler()
    result.data.lens=lens
    return result
detail=camera("Shopfront_Material_Detail",(-14,-14,7.8),(-6.4,0,3.4),42)
street=camera("Street_Exterior_Materials",(-23,-38,3.2),(0,4,7.4),43)
shop=camera("Shop_Interior_Materials",(-9.25,.9,1.6),(-8.9,6.5,1.8),22)
apartment=camera("Apartment_Materials",(-2.8,4.6,5.8),(-8,2.2,5.8),24)
views=[("01_textured_exterior",street.name),("02_textured_shopfront",detail.name),
       ("03_textured_shop_interior",shop.name),("04_textured_apartment",apartment.name),
       ("05_textured_terrace","Roof_Terrace"),("06_textured_ceiling","Top_Floor_Ceiling_Proof")]
if any(version in str(out) for version in ["Textures_v2","Textures_v3","Textures_v4"]):
    sys.path.insert(0,str(Path(__file__).parent))
    from audit_desert_building import audit_structure
    proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
    slabs=[o for o in proposal.all_objects if o.name.startswith(("Slab_","Ground_Slab","Roof_StairHead_Roof"))]
    audit_structure(proposal,slabs,[0,4.2,7.4,10.6,13.8],out)
    manifest=json.loads((out/"material_manifest.json").read_text())
    assert not manifest["hidden_structural_meshes"]
    assert manifest["approved_geometry_max_position_change_metres"]==0
scene.camera=street
scene.frame_set(1)
# Persist the extra material-inspection camera and final render settings in the editable asset.
bpy.ops.wm.save_as_mainfile(filepath=str(out/"DesertMixedUse_Textured.blend"))
for filename,camera_name in views:
    path=out/(filename+".png")
    if path.exists() and "--overwrite" not in sys.argv:
        with path.open("rb") as file:
            file.seek(-8,2)
            if file.read()==b"IEND\xaeB`\x82":continue
    scene.render.resolution_x=1200 if filename.startswith("01") else 960
    scene.render.resolution_y=800 if filename.startswith("01") else 640
    scene.cycles.samples=40 if filename.startswith("01") else 32
    scene.cycles.adaptive_threshold=.055 if filename.startswith("01") else .07
    scene.camera=bpy.data.objects[camera_name]
    scene.render.filepath=str(path)
    print("RENDERING_MATERIAL_VIEW",camera_name,flush=True)
    bpy.ops.render.render(write_still=True)
print("MATERIAL_VIEWS_COMPLETE",flush=True)
sys.stdout.flush()
os._exit(0)
