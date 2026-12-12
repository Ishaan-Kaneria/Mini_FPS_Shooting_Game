"""Photographic interior materials, finish details and scan-based furnishings for the approved shell."""
import collections
import json
import math
import os
import re
import shutil
import sys
from pathlib import Path

import bpy
from mathutils import Matrix,Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"BuildingApproval/DesertMixedUse_Textures_v2"
TEX=OUT/"Textures";TEX.mkdir(exist_ok=True)
scene=bpy.context.scene
proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
dressing=bpy.data.collections.new("06_INTERIOR_FINISH_DETAILS")
scene.collection.children.link(dressing)
means=json.loads((OUT/"source_means.json").read_text())
manifest=json.loads((ROOT/"BuildingApproval/DesertMixedUse_Textures_v1/material_manifest.json").read_text())
sources=[]

def linear(v): return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def rgb(value): return tuple(linear(int(value[i:i+2],16)/255) for i in [0,2,4])

def image(path,colour=False):
    target=TEX/path.name
    if not target.exists(): shutil.copy2(path,target)
    result=bpy.data.images.load(str(target),check_existing=True)
    result.colorspace_settings.name="sRGB" if colour else "Non-Color"
    result.pack()
    return result

def photo_material(name,texture,hexvalue,tile,rough=.7,normal=.3):
    mat=bpy.data.materials["Desert_Sand_Plaster"].copy()
    mat.name="Desert_"+name
    mat["tile_metres"]=tile
    mat["source_texture"]=texture
    mat["target_srgb_hex"]=hexvalue
    mat.diffuse_color=(*rgb(hexvalue),1)
    base=ROOT/"Assets/ThirdParty/PolyHaven/Textures"/texture
    for node in mat.node_tree.nodes:
        if node.type=="TEX_IMAGE":
            suffix="diff.jpg" if node.image.name.endswith("diff.jpg") else "nor.jpg" if node.image.name.endswith("nor.jpg") else "mask.png"
            node.image=image(base/(texture+"_"+suffix),suffix=="diff.jpg")
        elif node.type=="MIX_RGB":
            node.inputs[2].default_value=(*(min(4,c/max(.025,m)) for c,m in zip(rgb(hexvalue),means[texture])),1)
        elif node.type=="MATH" and node.operation=="MAXIMUM": node.inputs[1].default_value=rough
        elif node.type=="NORMAL_MAP": node.inputs["Strength"].default_value=normal
    sources.append({"material":mat.name,"source":texture,"reference":"https://polyhaven.com/a/"+texture,
                    "target_srgb_hex":hexvalue,"tile_metres":tile,"roughness_min":rough})
    return mat

plaster=photo_material("Interior_Photographic_Plaster","white_plaster_02","DED8C9",3,.84,.27)
ceiling=photo_material("Ceiling_Painted_Plaster","painted_plaster_wall","EAE7DC",3,.92,.18)
shop_floor=photo_material("Shop_Terrazzo","terrazzo_tiles","BEB29C",2,.67,.32)
room_floor=photo_material("Residential_Ceramic","interior_tiles","C9BEA9",1.8,.55,.30)
timber=photo_material("Worn_Timber_Joinery","wood_shutter","967755",2,.68,.32)
stone=bpy.data.materials["Desert_Pale_Stone_Trim"]
metal=bpy.data.materials["Desert_Window_Frames"]
blue=bpy.data.materials["Desert_Blue_Shutters"]

def cloth_material():
    mat=bpy.data.materials.new("Desert_Woven_Cloth");mat.use_nodes=True;mat["tile_metres"]=1.5
    n=mat.node_tree.nodes;l=mat.node_tree.links;p=n.get("Principled BSDF")
    folder=ROOT/"Assets/Fairground/ThirdParty/Fabric061"
    for suffix,input_name,colour in [("Color","Base Color",True),("Roughness","Roughness",False),("NormalGL","Normal",False)]:
        node=n.new("ShaderNodeTexImage");node.image=image(folder/f"Fabric061_2K-JPG_{suffix}.jpg",colour)
        if input_name=="Normal":
            normal=n.new("ShaderNodeNormalMap");normal.inputs["Strength"].default_value=.24
            l.new(node.outputs[0],normal.inputs["Color"]);l.new(normal.outputs[0],p.inputs["Normal"])
        else:l.new(node.outputs[0],p.inputs[input_name])
    return mat
cloth=cloth_material()

def remap_uv(obj):
    matrix=obj.matrix_world.copy()
    uv=obj.data.uv_layers.active or obj.data.uv_layers.new(name="UV_Metres")
    for polygon in obj.data.polygons:
        mat=obj.material_slots[polygon.material_index].material
        tile=mat.get("tile_metres",1)
        points=[matrix @ obj.data.vertices[i].co for i in polygon.vertices]
        normal=(points[1]-points[0]).cross(points[2]-points[0]).normalized()
        for loop_index in polygon.loop_indices:
            p=matrix @ obj.data.vertices[obj.data.loops[loop_index].vertex_index].co
            axes=(p.x,p.y) if abs(normal.z)>.5 else (p.x,p.z) if abs(normal.y)>.5 else (p.y,p.z)
            uv.data[loop_index].uv=tuple(v/tile for v in axes)

original_positions={obj.name:[obj.matrix_world @ v.co for v in obj.data.vertices]
                    for obj in proposal.all_objects if obj.type=="MESH"}
original_visibility={obj.name:obj.hide_render for obj in proposal.all_objects if obj.type=="MESH"}
for object_index,obj in enumerate(list(proposal.all_objects)):
    if obj.type!="MESH":continue
    for slot in obj.material_slots:
        if slot.material.name=="Desert_Interior_Limewash":slot.material=plaster
        if slot.material.name=="Desert_Shop_Joinery":slot.material=timber
        if slot.material.name=="Desert_Bedding":slot.material=cloth
        if "StockroomWall" in obj.name:slot.material=plaster
    if obj.name.startswith(("Slab_","Ground_Slab","Roof_StairHead_Roof")):
        for mat in [ceiling,shop_floor,room_floor]:
            if mat.name not in obj.data.materials:obj.data.materials.append(mat)
        for polygon in obj.data.polygons:
            centre=obj.matrix_world @ polygon.center
            normal=obj.matrix_world.to_3x3() @ polygon.normal
            if normal.z<-.5: polygon.material_index=list(obj.data.materials).index(ceiling)
            elif normal.z>.5 and centre.z<13.5:
                polygon.material_index=list(obj.data.materials).index(shop_floor if centre.z<1 else room_floor)
    remap_uv(obj)
    if object_index%300==0:print("REMAP_SURFACES",object_index,flush=True)

def box(name,at,size,mat,bevel=0):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c[i]*size[i] for i in range(3)) for c in
                     [(-.5,-.5,-.5),(.5,-.5,-.5),(.5,.5,-.5),(-.5,.5,-.5),
                      (-.5,-.5,.5),(.5,-.5,.5),(.5,.5,.5),(-.5,.5,.5)]],[],
                     [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    obj=bpy.data.objects.new(name,mesh);obj.location=at
    dressing.objects.link(obj)
    obj.data.materials.clear();obj.data.materials.append(mat)
    obj.matrix_world=Matrix.Translation(Vector(at))
    remap_uv(obj)
    if bevel:
        modifier=obj.modifiers.new("Small manufactured edge","BEVEL");modifier.width=bevel;modifier.segments=2
    return obj

# Skirting follows actual solid wall segments, leaving the existing doorway apertures open.
wall_prefixes=("Shop_PartyWall","Shop1_StockroomWall","Shop2_StockroomWall","Shop3_StockroomWall","Shop4_StockroomWall",
               "Shop1_RearWall","Shop2_RearWall","Shop3_RearWall","Shop4_RearWall","FrontUnit_","RearUnit_","L1_","L2_","L3_")
skirting=0
print("MATERIALS_AND_UVS_READY",flush=True)
for obj in list(proposal.all_objects):
    if obj.type!="MESH" or not obj.name.startswith(wall_prefixes):continue
    if not any(s in obj.name for s in ["Wall","Partition","Bathroom"]):continue
    points=[obj.matrix_world @ Vector(v) for v in obj.bound_box]
    low=Vector(tuple(min(p[i] for p in points) for i in range(3)))
    high=Vector(tuple(max(p[i] for p in points) for i in range(3)))
    if min(abs(low.z-z) for z in [0,4.2,7.4,10.6])>.01:continue
    dx,dy=high.x-low.x,high.y-low.y
    if dx>dy:
        for y in [low.y-.009,high.y+.009]:box("Interior_Skirting",((low.x+high.x)/2,y,low.z+.065),(dx,.018,.13),stone,.003);skirting+=1
    else:
        for x in [low.x-.009,high.x+.009]:box("Interior_Skirting",(x,(low.y+high.y)/2,low.z+.065),(.018,dy,.13),stone,.003);skirting+=1

# Real joinery edges and hardware make counters read as cabinets rather than solid blocks.
print("SKIRTING_READY",skirting,flush=True)
for obj in proposal.all_objects:
    if "_Counter" not in obj.name:continue
    x,y,z=obj.location
    box("Shop_Counter_Worktop",(x,y,.995),(.88,2.78,.07),stone,.012)
    for offset in [-.88,0,.88]:
        box("Shop_Cabinet_Door",(x-.413,y+offset,.49),(.028,.82,.76),timber,.007)
        box("Shop_Cabinet_Handle",(x-.45,y+offset+.22,.68),(.045,.15,.035),metal,.008)

# Visible luminaires sit just below intact ceiling slabs. Emitters are review lighting fixtures.
emitter=bpy.data.materials.new("Desert_Ceiling_Diffuser");emitter.use_nodes=True;emitter["tile_metres"]=1
bsdf=emitter.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value=(.85,.85,.8,1)
bsdf.inputs["Emission Color"].default_value=(1,.92,.78,1)
bsdf.inputs["Emission Strength"].default_value=2.5
for base,top in [(0,4.2),(4.2,7.4),(7.4,10.6),(10.6,13.8)]:
    coords=[(-9.24,3.4),(-3.85,3.4),(3.85,3.4),(9.24,3.4),(0,3),(0,7)]
    if base:coords +=[(-7,7),(7,7),(-7,13.8),(7,13.8)]
    for x,y in coords:
        z=top-.24
        box("Ceiling_Light_Frame",(x,y,z-.035),(1.15,.34,.07),metal,.012)
        box("Ceiling_Light_Diffuser",(x,y,z-.073),(1.06,.27,.012),emitter,.008)

# Import the project's photo-textured props, preserving their authored UVs.
print("FINISH_DETAILS_READY",flush=True)
prop_report=[]
def scanned_prop(asset):
    print("IMPORT_PHOTO_PROP",asset,flush=True)
    folder=ROOT/"Assets/ThirdParty/PolyHaven/Models"/asset
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(folder/(asset+".fbx")),use_anim=False)
    created=[obj for obj in bpy.data.objects if obj not in before]
    extras=[obj for obj in created if obj.type!="MESH"]
    meshes=[obj for obj in created if obj.type=="MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:obj.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0]
    if len(meshes)>1:bpy.ops.object.join()
    obj=bpy.context.view_layer.objects.active
    matrix=obj.matrix_world.copy();obj.parent=None;obj.data.transform(matrix);obj.matrix_world=Matrix.Identity(4)
    bounds=[vertex.co for vertex in obj.data.vertices]
    low=Vector(tuple(min(p[i] for p in bounds) for i in range(3)))
    high=Vector(tuple(max(p[i] for p in bounds) for i in range(3)))
    centre=Vector(((low.x+high.x)/2,(low.y+high.y)/2,low.z))
    for vertex in obj.data.vertices:vertex.co-=centre
    for col in list(obj.users_collection):col.objects.unlink(obj)
    dressing.objects.link(obj)
    mat=bpy.data.materials.new("Desert_Scan_"+asset);mat.use_nodes=True
    n=mat.node_tree.nodes;l=mat.node_tree.links;p=n.get("Principled BSDF")
    p.inputs["Roughness"].default_value=.74
    diffuse=n.new("ShaderNodeTexImage");diffuse.image=image(folder/(asset+"_diff.jpg"),True)
    l.new(diffuse.outputs[0],p.inputs["Base Color"])
    normal=n.new("ShaderNodeTexImage");normal.image=image(folder/(asset+"_nor.jpg"))
    normal_map=n.new("ShaderNodeNormalMap");normal_map.inputs["Strength"].default_value=.55
    l.new(normal.outputs[0],normal_map.inputs["Color"]);l.new(normal_map.outputs[0],p.inputs["Normal"])
    mask_path=folder/(asset+"_mask.png")
    if mask_path.exists():
        mask=n.new("ShaderNodeTexImage");mask.image=image(mask_path)
        subtract=n.new("ShaderNodeMath");subtract.operation="SUBTRACT";subtract.inputs[0].default_value=1
        l.new(mask.outputs["Alpha"],subtract.inputs[1]);l.new(subtract.outputs[0],p.inputs["Roughness"])
    obj.data.materials.clear();obj.data.materials.append(mat)
    for poly in obj.data.polygons:poly.material_index=0
    source_triangles=sum(len(p.vertices)-2 for p in obj.data.polygons)
    if source_triangles>4000:
        bpy.context.view_layer.objects.active=obj
        modifier=obj.modifiers.new("Small prop detail budget","DECIMATE")
        modifier.ratio=min(1,2600/source_triangles)
        modifier.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    prop_report.append({"asset":asset,"reference":"https://polyhaven.com/a/"+asset,
                        "source_triangles":source_triangles,"triangles":sum(len(p.vertices)-2 for p in obj.data.polygons)})
    for extra in extras:
        if extra.name in bpy.data.objects:bpy.data.objects.remove(extra,do_unlink=True)
    return obj

def replace_blocks(token,asset,rotate=False):
    blocks=[o for o in proposal.all_objects if token in o.name and o.type=="MESH"]
    if token=="_Stock":
        blocks=[o for o in blocks if re.fullmatch(r"Shop[1-4]_Stock(?:\.\d+)?",o.name)]
    assert all(not any(word in o.name for word in ["Wall","Slab","Ceiling","Stair"]) for o in blocks)
    template=scanned_prop(asset)
    if rotate:
        template.data.transform(Matrix.Rotation(math.pi/2,4,"Z"))
    for block in blocks:
        points=[block.matrix_world @ Vector(v) for v in block.bound_box]
        low=Vector(tuple(min(p[i] for p in points) for i in range(3)))
        high=Vector(tuple(max(p[i] for p in points) for i in range(3)))
        copy=template.copy();copy.data=template.data;dressing.objects.link(copy)
        dims=Vector(tuple(max(v.co[i] for v in template.data.vertices)-min(v.co[i] for v in template.data.vertices) for i in range(3)))
        fit=min((high[i]-low[i])/max(.001,dims[i]) for i in range(3))
        copy.scale=(fit,)*3;copy.location=((low.x+high.x)/2,(low.y+high.y)/2,low.z)
        copy.name="Furnished_"+block.name
        block.hide_render=True;block.hide_viewport=True
    bpy.data.objects.remove(template,do_unlink=True)

replace_blocks("_Sofa","sofa_02",True)
replace_blocks("_Table","painted_wooden_table")
replace_blocks("_Stock","wooden_crate_01")

# Shelf stock is contained within the existing shelf footprint, leaving shop aisles clear.
bottle=scanned_prop("plastic_bottle_gallon")
bounds=[v.co for v in bottle.data.vertices]
height=max(v.z for v in bounds)-min(v.z for v in bounds)
for shelf in [obj for obj in proposal.all_objects if "_Shelf" in obj.name]:
    for i in range(5):
        copy=bottle.copy();copy.data=bottle.data;dressing.objects.link(copy)
        size=.28+(i%2)*.02
        copy.scale=(size/height,)*3
        copy.location=(shelf.location.x,shelf.location.y-1.05+i*.50,shelf.location.z+.04)
        copy.name="Shop_Shelf_Stock"
bpy.data.objects.remove(bottle,do_unlink=True)

bpy.context.view_layer.update()
max_error=0
for name,points in original_positions.items():
    obj=bpy.data.objects[name]
    max_error=max(max_error,max((obj.matrix_world @ vertex.co-p).length for vertex,p in zip(obj.data.vertices,points)))
assert max_error==0
hidden_structure=[]
for name,hidden in original_visibility.items():
    allowed_furniture=bool(re.search(r"_(?:Sofa|Table)(?:\.\d+)?$",name) or re.fullmatch(r"Shop[1-4]_Stock(?:\.\d+)?",name))
    if bpy.data.objects[name].hide_render!=hidden and not allowed_furniture:hidden_structure.append(name)
assert not hidden_structure,f"Structural geometry hidden by dressing: {hidden_structure}"
manifest.update({"refinement":"Photographic interior materials and scanned props",
                 "new_photo_materials":sources,"prop_sources":prop_report,
                 "skirting_segments":skirting,"approved_geometry_max_position_change_metres":max_error,
                 "hidden_structural_meshes":hidden_structure,
                 "details":"Skirting, cabinet panels, worktops, handles, ceiling luminaires and shelf stock.",
                 "scope":"Blender texture and material review; Unity scene unchanged."})
(OUT/"material_manifest.json").write_text(json.dumps(manifest,indent=2))
scene.camera=bpy.data.objects["Exterior"];scene.frame_set(1)
scene.cycles.samples=32;scene.cycles.adaptive_threshold=.055
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"DesertMixedUse_Textured.blend"))
print("REALISTIC_TEXTURE_REFINEMENT_SAVED",json.dumps({"geometry_delta":max_error,"skirting":skirting,"props":prop_report}),flush=True)
scene.render.resolution_percentage=50;scene.cycles.samples=12
scene.camera=bpy.data.objects["Shop_Ceiling_Proof"]
scene.render.filepath=str(OUT/"draft_shop.png")
bpy.ops.render.render(write_still=True)
print("DRAFT_SHOP_COMPLETE",flush=True)
sys.stdout.flush();os._exit(0)
