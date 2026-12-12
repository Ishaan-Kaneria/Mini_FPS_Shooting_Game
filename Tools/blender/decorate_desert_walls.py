"""Feature wallpaper, stencilled interior borders and exterior geometric paint accents."""
import bpy,json,os,shutil,sys
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"BuildingApproval/DesertMixedUse_Textures_v5"
OLD=Path(bpy.data.filepath).parent
scene=bpy.context.scene
proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
decor=bpy.data.collections.new("08_DECORATIVE_WALL_FINISHES")
scene.collection.children.link(decor)
for name in ["material_manifest.json","reference_sources.txt","README.txt","floor_ceiling_audit.json"]:
    if (OLD/name).exists():shutil.copy2(OLD/name,OUT/name)

def image(name):
    result=bpy.data.images.load(str(OUT/"DecorTextures"/name))
    result.colorspace_settings.name="sRGB";result.pack()
    return result
paper_image=image("arabesque_wallpaper_albedo.png")
outside_image=image("exterior_geometric_albedo.png")
border_image=image("interior_stencil_border_albedo.png")

def patterned_material(name,template,albedo,roughness,normal_strength,mirror=False):
    mat=bpy.data.materials[template].copy();mat.name=name
    n=mat.node_tree.nodes;l=mat.node_tree.links;p=n.get("Principled BSDF")
    texture=n.new("ShaderNodeTexImage");texture.image=albedo;texture.extension="EXTEND" if mirror else "REPEAT"
    uv=n.new("ShaderNodeTexCoord")
    if mirror:
        separate=n.new("ShaderNodeSeparateXYZ");l.new(uv.outputs["UV"],separate.inputs[0])
        pingpong=n.new("ShaderNodeMath");pingpong.operation="PINGPONG";pingpong.inputs[1].default_value=1
        l.new(separate.outputs["X"],pingpong.inputs[0])
        combine=n.new("ShaderNodeCombineXYZ")
        l.new(pingpong.outputs[0],combine.inputs["X"]);l.new(separate.outputs["Y"],combine.inputs["Y"])
        l.new(combine.outputs[0],texture.inputs["Vector"])
    else:l.new(uv.outputs["UV"],texture.inputs["Vector"])
    l.new(texture.outputs["Color"],p.inputs["Base Color"])
    for node in n:
        if node.type=="MATH" and node.operation=="MAXIMUM":node.inputs[1].default_value=roughness
        elif node.type=="NORMAL_MAP":node.inputs["Strength"].default_value=normal_strength
    return mat

paper=patterned_material("Decor_Arabesque_Feature_Wallpaper","Paint_Interior_Ivory",paper_image,.88,.12,True)
paper["uv_scale_metres"]=[2.8,3.3]
outside=patterned_material("Decor_Exterior_Geometric_Paint","Paint_Cream_Cornice",outside_image,.77,.22)
outside["tile_metres"]=.55

def bordered_material(original,base):
    mat=original.copy();mat.name=original.name+"_Decorative_Border"
    n=mat.node_tree.nodes;l=mat.node_tree.links;p=n.get("Principled BSDF")
    old=p.inputs["Base Color"].links[0].from_socket
    uv=n.new("ShaderNodeTexCoord");split=n.new("ShaderNodeSeparateXYZ");l.new(uv.outputs["UV"],split.inputs[0])
    u=n.new("ShaderNodeMath");u.operation="MULTIPLY";u.inputs[1].default_value=3/.9;l.new(split.outputs["X"],u.inputs[0])
    geometry=n.new("ShaderNodeNewGeometry");position=n.new("ShaderNodeSeparateXYZ");l.new(geometry.outputs["Position"],position.inputs[0])
    origin=base+1.06
    v=n.new("ShaderNodeMapRange");v.clamp=False;v.inputs["From Min"].default_value=origin;v.inputs["From Max"].default_value=origin+.18
    l.new(position.outputs["Z"],v.inputs["Value"])
    vector=n.new("ShaderNodeCombineXYZ");l.new(u.outputs[0],vector.inputs["X"]);l.new(v.outputs[0],vector.inputs["Y"])
    texture=n.new("ShaderNodeTexImage");texture.image=border_image;l.new(vector.outputs[0],texture.inputs["Vector"])
    low=n.new("ShaderNodeMath");low.operation="GREATER_THAN";low.inputs[1].default_value=origin;l.new(position.outputs["Z"],low.inputs[0])
    high=n.new("ShaderNodeMath");high.operation="LESS_THAN";high.inputs[1].default_value=origin+.18;l.new(position.outputs["Z"],high.inputs[0])
    mask=n.new("ShaderNodeMath");mask.operation="MULTIPLY";l.new(low.outputs[0],mask.inputs[0]);l.new(high.outputs[0],mask.inputs[1])
    blend=n.new("ShaderNodeMixRGB");l.new(mask.outputs[0],blend.inputs[0]);l.new(old,blend.inputs[1]);l.new(texture.outputs[0],blend.inputs[2])
    l.new(blend.outputs[0],p.inputs["Base Color"])
    return mat

borders={}
for mat in list(bpy.data.materials):
    if mat.name.startswith("Paint_Shop_") and mat.name.endswith("_Band"):
        borders[mat.name]=bordered_material(mat,0)
    elif mat.name.startswith("Paint_Corridor_Band_"):
        try:base=float(mat.name.rsplit("_",1)[1])
        except ValueError:continue
        borders[mat.name]=bordered_material(mat,base)

original={obj.name:[obj.matrix_world @ vertex.co for vertex in obj.data.vertices]
          for obj in proposal.all_objects if obj.type=="MESH"}
counts={"wallpaper_faces":0,"exterior_pattern_faces":0,"border_faces":0}
for obj in proposal.all_objects:
    if obj.type!="MESH":continue
    matrix=obj.matrix_world.copy()
    uv=obj.data.uv_layers.active
    for polygon in obj.data.polygons:
        normal=(matrix.to_3x3().inverted().transposed() @ polygon.normal).normalized()
        centre=matrix @ polygon.center
        current=obj.data.materials[polygon.material_index]
        target=None;mapping=None
        west=(obj.name.startswith("Upper_Side") and centre.x<-11.7 and normal.x>.5)
        east=(obj.name.startswith(("FrontUnit_CorridorWall","StairCore_Wall")) and centre.x>0 and normal.x>.5)
        if (west or east) and centre.z>=4.2:
            target=paper;mapping="paper";counts["wallpaper_faces"]+=1
        elif "Balcony" in obj.name and "_Apron" in obj.name and "Cap" not in obj.name and normal.y<-.5:
            target=outside;mapping="balcony";counts["exterior_pattern_faces"]+=1
        elif obj.name.startswith("Entry_Lintel") and normal.y<-.5:
            target=outside;mapping="entry";counts["exterior_pattern_faces"]+=1
        elif current.name in borders:
            target=borders[current.name];counts["border_faces"]+=1
        if target is None:continue
        if target.name not in obj.data.materials:obj.data.materials.append(target)
        polygon.material_index=list(obj.data.materials).index(target)
        if mapping:
            points=[matrix @ obj.data.vertices[i].co for i in polygon.vertices]
            xmin=min(p.x for p in points);zmin=min(p.z for p in points)
            for li in polygon.loop_indices:
                p=matrix @ obj.data.vertices[obj.data.loops[li].vertex_index].co
                if mapping=="paper":
                    base=max(z for z in [4.2,7.4,10.6] if z<=centre.z+.001)
                    uv.data[li].uv=(p.y/2.8,(p.z-base)/3.3)
                elif mapping=="balcony":uv.data[li].uv=((p.x-xmin)/.55,(p.z-zmin)/.60)
                else:uv.data[li].uv=((p.x-xmin)/.28,(p.z-zmin)/.28)

# A single framed exterior stencil panel between side-wall windows.
mesh=bpy.data.meshes.new("Exterior_Painted_Feature_Panel")
x,y,z=-12.13,8.5,2.1
mesh.from_pydata([(x,y-.9,z-.9),(x,y-.9,z+.9),(x,y+.9,z+.9),(x,y+.9,z-.9)],[],[(0,1,2,3)])
panel=bpy.data.objects.new("Exterior_Painted_Feature_Panel",mesh);decor.objects.link(panel);mesh.materials.append(outside)
uv=mesh.uv_layers.new(name="UV_Decor")
for li,coords in zip(range(4),[(0,0),(0,3),(3,3),(3,0)]):uv.data[li].uv=coords
counts["exterior_pattern_faces"]+=1

delta=max((obj.matrix_world @ vertex.co-p).length for obj in proposal.all_objects if obj.type=="MESH" for vertex,p in zip(obj.data.vertices,original[obj.name]))
assert delta==0
assert counts["wallpaper_faces"]>10 and counts["exterior_pattern_faces"]>=7 and counts["border_faces"]>0
manifest=json.loads((OUT/"material_manifest.json").read_text())
manifest.update({"decoration_pass":{"wallpaper":"Original built-in ImageGen arabesque artwork; prompt saved in wallpaper_prompt.txt",
                "exterior":"Original exact-repeat geometric stencil artwork on balcony aprons, entrance and one side feature panel",
                "interior":"Feature wallpaper on selected apartment walls; 180 mm stencil borders at shop/corridor paint transitions",
                "counts":counts,"approved_geometry_change_metres":delta,
                "wallpaper_mapping":"Mirrored horizontal repeat, upright vertical mapping within each storey"}})
(OUT/"material_manifest.json").write_text(json.dumps(manifest,indent=2))
readme=(OUT/"README.txt").read_text()+'''\nDECORATIVE FINISH PASS\nThe latest version adds original arabesque wallpaper on apartment feature walls,\ngeometric painted balcony/entry accents and a side-wall feature panel, plus\npatterned shop/corridor borders. Plain peach and cream surfaces remain around\nthe accents. Decorative textures are packed into the model. Floors, ceilings,\nopenings and the corrected wall-cap joins are unchanged by this pass.\nWallpaper artwork uses built-in ImageGen; the exact prompt is wallpaper_prompt.txt.\nExterior/border artwork is original deterministic geometric design.\n'''
(OUT/"README.txt").write_text(readme)
for text in list(bpy.data.texts):
    if text.name.startswith("README"):bpy.data.texts.remove(text)
bpy.data.texts.load(str(OUT/"README.txt"))
scene.camera=bpy.data.objects["Street_Exterior_Materials"];scene.frame_set(1)
scene.render.use_border=False;scene.render.use_crop_to_border=False
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"DesertMixedUse_Textured.blend"))
print("DECORATIVE_FINISHES_SAVED",json.dumps(counts),flush=True)
scene.camera=bpy.data.objects["Apartment_Materials"];scene.render.resolution_percentage=60;scene.cycles.samples=12
scene.render.filepath=str(OUT/"draft_wallpaper_room.png")
bpy.ops.render.render(write_still=True)
print("WALLPAPER_DRAFT_READY",flush=True);sys.stdout.flush();os._exit(0)
