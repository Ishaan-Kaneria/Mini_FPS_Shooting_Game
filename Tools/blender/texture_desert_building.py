"""Apply the first sand/stone/blue PBR pass to the approved building, preserving its geometry.
Run: blender -b --factory-startup BuildingApproval/DesertMixedUse_v2/DesertMixedUse_Approval.blend
     --python Tools/blender/texture_desert_building.py
Optional -- --preview renders a small Cycles draft after saving the complete textured asset.
"""
import collections
import json
import math
import os
import shutil
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"BuildingApproval/DesertMixedUse_Textures_v1"
OUT.mkdir(exist_ok=True)
TEXTURES=OUT/"Textures"
TEXTURES.mkdir(exist_ok=True)
scene=bpy.context.scene
proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
context=bpy.data.collections["03_REVIEW_GROUND"]
maps={}
materials={}
manifest=[]

def linear(value):
    return value/12.92 if value<=.04045 else ((value+.055)/1.055)**2.4

def colour(value):
    return tuple(linear(int(value[i:i+2],16)/255) for i in [0,2,4])

def load_maps(texture):
    if texture in maps:
        return maps[texture]
    result={}
    source=ROOT/"Assets/ThirdParty/PolyHaven/Textures"/texture
    for suffix in ["diff.jpg","nor.jpg","mask.png"]:
        filename=f"{texture}_{suffix}"
        shutil.copy2(source/filename,TEXTURES/filename)
        image=bpy.data.images.load(str(TEXTURES/filename),check_existing=False)
        image.colorspace_settings.name="sRGB" if suffix=="diff.jpg" else "Non-Color"
        image.pack()
        result[suffix]=image
    maps[texture]=result
    return result

def pbr(name,texture,target,tile=3,rough_min=.6,normal=.3,metallic=0):
    material=bpy.data.materials.new("Desert_"+name)
    material.use_nodes=True
    material.diffuse_color=(*colour(target),1)
    material["tile_metres"]=tile
    material["source_texture"]=texture or "constant"
    material["target_srgb_hex"]=target
    nodes=material.node_tree.nodes
    links=material.node_tree.links
    shader=nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value=(*colour(target),1)
    shader.inputs["Metallic"].default_value=metallic
    shader.inputs["Roughness"].default_value=rough_min
    if texture:
        tex=load_maps(texture)
        uv=nodes.new("ShaderNodeTexCoord")
        diffuse=nodes.new("ShaderNodeTexImage");diffuse.image=tex["diff.jpg"]
        diffuse.label="Albedo · sRGB";diffuse.location=(-800,260)
        links.new(uv.outputs["UV"],diffuse.inputs["Vector"])
        # Normalise the scan's overall colour, retaining its photographic surface variation.
        means=json.loads((OUT/"source_means.json").read_text())
        tint=nodes.new("ShaderNodeMixRGB");tint.blend_type="MULTIPLY"
        tint.inputs[0].default_value=1
        tint.inputs[2].default_value=(*(min(4,c/max(.025,m)) for c,m in zip(colour(target),means[texture])),1)
        links.new(diffuse.outputs["Color"],tint.inputs[1])
        links.new(tint.outputs[0],shader.inputs["Base Color"])
        mask=nodes.new("ShaderNodeTexImage");mask.image=tex["mask.png"]
        mask.label="URP mask · linear; alpha is smoothness"
        links.new(uv.outputs["UV"],mask.inputs["Vector"])
        invert=nodes.new("ShaderNodeMath");invert.operation="SUBTRACT"
        invert.inputs[0].default_value=1
        links.new(mask.outputs["Alpha"],invert.inputs[1])
        clamp=nodes.new("ShaderNodeMath");clamp.operation="MAXIMUM"
        clamp.inputs[1].default_value=rough_min
        links.new(invert.outputs[0],clamp.inputs[0])
        links.new(clamp.outputs[0],shader.inputs["Roughness"])
        normal_image=nodes.new("ShaderNodeTexImage");normal_image.image=tex["nor.jpg"]
        normal_image.label="OpenGL tangent normal · linear"
        links.new(uv.outputs["UV"],normal_image.inputs["Vector"])
        normal_map=nodes.new("ShaderNodeNormalMap")
        normal_map.inputs["Strength"].default_value=normal
        links.new(normal_image.outputs["Color"],normal_map.inputs["Color"])
        links.new(normal_map.outputs["Normal"],shader.inputs["Normal"])
    materials[name]=material
    manifest.append({"name":material.name,"source":texture,"target_srgb_hex":target,
                     "tile_metres":tile,"roughness_min":rough_min,"normal_strength":normal,"metallic":metallic})
    return material

wall=pbr("Sand_Plaster","white_stucco","D8BF98",3,.8,.35)
inside=pbr("Interior_Limewash","white_stucco","E8DFCF",3,.84,.20)
trim=pbr("Pale_Stone_Trim","concrete_wall_008","E7DDC7",3,.75,.2)
base=pbr("Stone_Plints","sandstone_blocks_08","C6B696",3,.8,.3)
floor=pbr("Interior_Tiles","large_floor_tiles_02","B8B0A0",2.4,.66,.32)
roof=pbr("Roof_Concrete","concrete_wall_008","B4AA94",4,.86,.35)
steps=pbr("Stair_Concrete","concrete_wall_008","C7BDAB",3,.79,.25)
blue=pbr("Blue_Shutters","painted_metal_shutter","63848C",4,.57,.3,.08)
frame=pbr("Window_Frames",None,"454F50",1,.4,0,.65)
rail=pbr("Painted_Rails",None,"536A70",1,.53,0,.12)
wood=pbr("Shop_Joinery",None,"84715B",1,.66)
fabric=pbr("Neutral_Furniture",None,"A19A87",1,.87)
linen=pbr("Bedding",None,"D5CFBD",1,.94)
paving=pbr("Pavement","concrete_pavers","B9AE97",3,.84,.35)
sand=pbr("Context_Sand","dense_sand","AD9775",4,.93,.25)
glass=pbr("Window_Glass",None,"FDFEFF",1,.025)
glass.node_tree.nodes.get("Principled BSDF").inputs["Transmission Weight"].default_value=1
glass.node_tree.nodes.get("Principled BSDF").inputs["IOR"].default_value=1.45

def choose(obj,normal,centre):
    name=obj.name
    old=obj.material_slots[0].material.name if obj.material_slots else ""
    if obj.name=="Review_Ground": return sand
    if obj.name=="Review_Pavement": return paving
    if "Glazing" in name or "SlidingLeaf" in name: return glass
    if "Shutter" in name: return blue
    if "FrontFrame" in name or "Mullion" in name or "LeafEdge" in name: return frame
    if "Window" in name and any(s in name for s in ["Jamb","Head"]): return frame
    if "Handrail" in name or "OuterRail" in name or "Guard" in name or "Rail" in name or "_Post" in name: return rail
    if name.startswith("Stair_L"): return steps
    if "PierBase" in name or "StonePier" in name: return base
    if ("Stock" in name and "Wall" not in name) or "Counter" in name or "Shelf" in name or "Kitchen" in name: return wood
    if "Pillow" in name or "_Bed" in name: return linen
    if "Sofa" in name or "Table" in name: return fabric
    if "Basin" in name: return trim
    if name.startswith(("Slab_","Ground_Slab")):
        if normal.z<-.5: return inside
        if normal.z>.5: return roof if centre.z>13.5 else floor
        return trim
    if name=="Roof_StairHead_Roof": return roof if normal.z>.5 else inside
    if "Roof_" in name: return trim if "Coping" in name or "Cap" in name or "Cornice" in name else wall
    if old in ["Clay_Trim","Clay_Structure"] or "Sill" in name or "Hood" in name: return trim
    if name.startswith(("Ground_StreetFacade","Upper_StreetFacade")):
        return wall if normal.y<-.5 else inside
    if name.startswith(("Ground_Side","Upper_Side")):
        return wall if normal.x*centre.x>0 else inside
    if name.startswith(("Ground_Back","Upper_Back")):
        return wall if normal.y>.5 else inside
    if name.startswith(("Facade_","L1_Balcony","L2_Balcony","L3_Balcony","Shop_Pier","Entry_")): return wall
    return inside

# Convert the shared unit boxes to physical local sizes, then project UVs in world metres.
# This makes the repeat scale independent of the dimensions of each wall fragment.
counts=collections.Counter()
max_error=0
objects=[obj for group in [proposal,context] for obj in group.all_objects if obj.type=="MESH"]
original={}
for obj in objects:
    matrix=obj.matrix_world.copy()
    before=[matrix @ v.co for v in obj.data.vertices]
    old_material=obj.material_slots[0].material if obj.material_slots else None
    original[obj.name]=before
    mesh=obj.data.copy()
    obj.data=mesh
    scale=obj.scale.copy()
    for vertex in mesh.vertices:
        vertex.co=Vector(tuple(vertex.co[i]*scale[i] for i in range(3)))
    obj.scale=(1,1,1)
    mesh.update()
    choices=[]
    face_materials=[]
    # Keep old material metadata available until all face decisions have been made.
    for polygon in mesh.polygons:
        points=[before[i] for i in polygon.vertices]
        centre=sum(points,Vector())/len(points)
        normal=(points[1]-points[0]).cross(points[2]-points[0]).normalized()
        material=choose(obj,normal,centre)
        if material not in choices: choices.append(material)
        face_materials.append((material,normal))
    mesh.materials.clear()
    for material in choices: mesh.materials.append(material)
    for slot in obj.material_slots: slot.link="DATA"
    uv=mesh.uv_layers.new(name="UV_Metres")
    for polygon,(material,normal) in zip(mesh.polygons,face_materials):
        polygon.material_index=choices.index(material)
        tile=material["tile_metres"]
        counts[material.name]+=1
        for index in polygon.loop_indices:
            p=before[mesh.loops[index].vertex_index]
            coords=(p.x,p.y) if abs(normal.z)>.5 else (p.x,p.z) if abs(normal.y)>.5 else (p.y,p.z)
            uv.data[index].uv=(coords[0]/tile,coords[1]/tile)
    obj["texture_pass"]="sand_stone_blue_v1"
bpy.context.view_layer.update()
for obj in objects:
    for expected,vertex in zip(original[obj.name],obj.data.vertices):
        max_error=max(max_error,(obj.matrix_world @ vertex.co-expected).length)
assert max_error<.00002,f"Texture pass moved geometry by {max_error} metres"

# Physical render lighting is kept separate from the game asset collections.
lights=bpy.data.collections.new("05_TEXTURE_PREVIEW_LIGHTING")
scene.collection.children.link(lights)
def light(name,kind,at,power,colour_value=(1,1,1),size=1):
    data=bpy.data.lights.new(name,kind)
    data.energy=power;data.color=colour_value
    if kind=="AREA": data.shape="DISK";data.size=size
    obj=bpy.data.objects.new(name,data);lights.objects.link(obj);obj.location=at
    return obj
sun=light("Desert_Daylight","SUN",(0,0,24),2.3,(1,.87,.70))
sun.rotation_euler=(math.radians(32),math.radians(-22),math.radians(-28))
sun.data.angle=.12
fill=light("Facade_Soft_Fill","AREA",(-16,-22,20),1600,(.83,.9,1),20)
fill.rotation_euler=(Vector((0,5,7))-fill.location).to_track_quat("-Z","Y").to_euler()
for z,ys in [(3.8,[3.5,7.8]),(7.0,[3.5,13.5]),(10.2,[3.5,13.5]),(13.4,[3.5,13.5])]:
    for y in ys:
        for x in [-8.5,-3.8,3.8,8.5]:
            light("Interior_Preview_Fill","AREA",(x,y,z),95,(1,.94,.83),2.1)
world=bpy.data.worlds.new("Desert_Daylight_World")
world.use_nodes=True
world.node_tree.nodes["Background"].inputs[0].default_value=(.48,.63,.82,1)
world.node_tree.nodes["Background"].inputs[1].default_value=.4
scene.world=world
scene.render.engine="CYCLES"
scene.cycles.device="CPU"
scene.cycles.samples=32
scene.cycles.use_adaptive_sampling=True
scene.cycles.adaptive_threshold=.06
scene.cycles.use_denoising=True
scene.cycles.max_bounces=8
scene.cycles.diffuse_bounces=3
scene.cycles.glossy_bounces=3
scene.cycles.transmission_bounces=6
scene.render.resolution_x=1200
scene.render.resolution_y=800
scene.render.resolution_percentage=100
scene.view_settings.view_transform="AgX"
scene.view_settings.exposure=0
scene.camera=bpy.data.objects["Exterior"]
scene.frame_set(1)
report={"palette":"Warm sand plaster, pale stone trim, muted blue shutters",
        "materials":manifest,"material_face_counts":dict(counts),"mesh_objects":len(objects),
        "max_geometry_position_change_metres":max_error,
        "mapping":"UV coordinates projected from original world metres, with per-material repeat lengths.",
        "mask_channels":{"R":"metallic","G":"ambient occlusion","B":"height","A":"smoothness"},
        "normal_convention":"OpenGL tangent normals; normal and packed mask sampled as Non-Color",
        "provenance":"Existing project Poly Haven CC0 assets. Originals are unchanged.",
        "lighting":"Blender preview lighting only; not Unity lightmaps or runtime lights.",
        "scope":"First material approval pass. Unity town scene is unchanged."}
(OUT/"material_manifest.json").write_text(json.dumps(report,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"DesertMixedUse_Textured.blend"))
print("TEXTURED_MODEL_SAVED",json.dumps({"objects":len(objects),"materials":len(materials),"max_geometry_delta":max_error}),flush=True)
if "--preview" in sys.argv:
    scene.render.resolution_percentage=50
    scene.cycles.samples=12
    scene.render.filepath=str(OUT/"draft_exterior.png")
    bpy.ops.render.render(write_still=True)
    print("DRAFT_RENDER_COMPLETE",flush=True)
sys.stdout.flush()
os._exit(0)
