"""Bilingual painted shop graphics and street context for the material review."""
import bpy,json,os,sys
from pathlib import Path
from mathutils import Vector

out=Path(bpy.data.filepath).parent
root=Path(__file__).resolve().parents[2]
scene=bpy.context.scene
decor=bpy.data.collections["07_PAINTED_SHOP_IDENTITY"]
boards=sorted([o for o in decor.objects if o.name.startswith("Painted_Shop_Sign")],key=lambda o:o.location.x)
for index,obj in enumerate(boards):
    material=bpy.data.materials.new(f"Painted_Sign_{index+1}");material.use_nodes=True
    material.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value=.83
    texture=material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image=bpy.data.images.load(str(out/"SignTextures"/f"shop_{index+1}_albedo.png"));texture.image.pack()
    material.node_tree.links.new(texture.outputs[0],material.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    obj.data.materials.append(material)
    width=max(v.co.x for v in obj.data.vertices)-min(v.co.x for v in obj.data.vertices)
    height=max(v.co.z for v in obj.data.vertices)-min(v.co.z for v in obj.data.vertices)
    for poly in obj.data.polygons:
        if poly.normal.y<-.5:
            poly.material_index=len(obj.data.materials)-1
            for loop_index in poly.loop_indices:
                p=obj.data.vertices[obj.data.loops[loop_index].vertex_index].co
                obj.data.uv_layers.active.data[loop_index].uv=(p.x/width+.5,p.z/height+.5)
for obj in decor.objects:
    if obj.name.startswith("Shop_Lettering"):obj.hide_render=True;obj.hide_viewport=True

# A review-only road places the shop frontage against a recognisable street surface.
context=bpy.data.collections["03_REVIEW_GROUND"]
material=bpy.data.materials["Desert_Roof_Concrete"].copy();material.name="Preview_Street_Asphalt"
for node in material.node_tree.nodes:
    if node.type=="TEX_IMAGE":
        suffix="diff.jpg" if node.image.name.endswith("diff.jpg") else "nor.jpg" if node.image.name.endswith("nor.jpg") else "mask.png"
        path=root/"Assets/ThirdParty/PolyHaven/Textures/asphalt_02"/("asphalt_02_"+suffix)
        node.image=bpy.data.images.load(str(path));node.image.pack()
        node.image.colorspace_settings.name="sRGB" if suffix=="diff.jpg" else "Non-Color"
    elif node.type=="MIX_RGB":node.inputs[2].default_value=(1,1,1,1)
mesh=bpy.data.meshes.new("Review_Street")
mesh.from_pydata([(-35,-16,-.27),(35,-16,-.27),(35,-3,-.27),(-35,-3,-.27)],[],[(0,1,2,3)])
obj=bpy.data.objects.new("Review_Street_Context_Only",mesh);context.objects.link(obj);mesh.materials.append(material)
uv=mesh.uv_layers.new(name="UV_Metres")
for loop in mesh.loops:
    p=mesh.vertices[loop.vertex_index].co;uv.data[loop.index].uv=(p.x/4,p.y/4)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=.45
glass=bpy.data.materials["Desert_Window_Glass"].node_tree.nodes.get("Principled BSDF")
glass.inputs["Base Color"].default_value=(.97,.99,1,1)
glass.inputs["Roughness"].default_value=.025
glass.inputs["IOR"].default_value=1.45
scene.camera=bpy.data.objects["Exterior"];scene.frame_set(1)
scene.render.resolution_percentage=100
for filename in ["README.txt","reference_sources.txt"]:
    if (out/filename).exists():bpy.data.texts.load(str(out/filename))
bpy.ops.wm.save_as_mainfile(filepath=str(out/"DesertMixedUse_Textured.blend"))
print("PAINTED_SIGNS_AND_REVIEW_CONTEXT_SAVED",flush=True)
sys.stdout.flush();os._exit(0)
