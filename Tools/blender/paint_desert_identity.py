"""Middle Eastern cream/peach/blue-green painted identity over the photo-based material pass."""
import json,math,os,sys
from pathlib import Path
import bpy
from mathutils import Matrix,Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"BuildingApproval/DesertMixedUse_Textures_v3"
scene=bpy.context.scene
proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
decor=bpy.data.collections.new("07_PAINTED_SHOP_IDENTITY")
scene.collection.children.link(decor)
means=json.loads((OUT/"source_means.json").read_text())
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def rgb(h):return tuple(linear(int(h[i:i+2],16)/255) for i in [0,2,4])

def paint(name,h,template="Desert_Sand_Plaster",dust=False):
    mat=bpy.data.materials[template].copy();mat.name="Paint_"+name
    mat.diffuse_color=(*rgb(h),1);mat["paint_hex"]=h
    nodes=mat.node_tree.nodes;links=mat.node_tree.links
    shader=nodes.get("Principled BSDF")
    tint=next((n for n in nodes if n.type=="MIX_RGB"),None)
    if tint:
        source=mat.get("source_texture","white_stucco")
        tint.inputs[2].default_value=(*(min(4,c/max(.025,m)) for c,m in zip(rgb(h),means.get(source,means["white_stucco"]))),1)
        # Retain scan grain but reduce broad photographic stains under the painted finish.
        mix=nodes.new("ShaderNodeMixRGB");mix.blend_type="MIX";mix.inputs[0].default_value=.58
        mix.inputs[2].default_value=(*rgb(h),1);links.new(tint.outputs[0],mix.inputs[1])
        links.new(mix.outputs[0],shader.inputs["Base Color"])
    else:shader.inputs["Base Color"].default_value=(*rgb(h),1)
    if dust:
        geom=nodes.new("ShaderNodeNewGeometry")
        xyz=nodes.new("ShaderNodeSeparateXYZ");links.new(geom.outputs["Position"],xyz.inputs[0])
        height=nodes.new("ShaderNodeMapRange");height.clamp=True
        height.inputs["From Min"].default_value=.1;height.inputs["From Max"].default_value=1.05
        height.inputs["To Min"].default_value=.24;height.inputs["To Max"].default_value=0
        links.new(xyz.outputs["Z"],height.inputs["Value"])
        old=shader.inputs["Base Color"].links[0].from_socket if shader.inputs["Base Color"].is_linked else None
        layer=nodes.new("ShaderNodeMixRGB");layer.inputs[2].default_value=(*rgb("9D8A70"),1)
        if old:links.new(old,layer.inputs[1])
        else:layer.inputs[1].default_value=(*rgb(h),1)
        links.new(height.outputs[0],layer.inputs[0]);links.new(layer.outputs[0],shader.inputs["Base Color"])
    return mat

peach=paint("Peach_Wall","D7A28C",dust=True)
bleached=paint("Sun_Faded_Peach","E2B69D",dust=True)
cream=paint("Cream_Cornice","EDDFC2",dust=True)
ivory=paint("Interior_Ivory","E7DDC8","Desert_Interior_Photographic_Plaster")
teal=paint("Blue_Green_Metal","477A78","Desert_Blue_Shutters")
dark_teal=paint("Blue_Green_Frames","365D5C","Desert_Window_Frames")
rail=paint("Blue_Green_Rails","527C75","Desert_Painted_Rails")
rust=paint("Shop_Terracotta","A76450")
sign_teal=paint("Shop_Deep_Teal","315D5B")

def two_tone(name,h,base=0):
    mat=ivory.copy();mat.name=name
    n=mat.node_tree.nodes;l=mat.node_tree.links;p=n.get("Principled BSDF")
    existing=p.inputs["Base Color"].links[0].from_socket
    geom=n.new("ShaderNodeNewGeometry");xyz=n.new("ShaderNodeSeparateXYZ");l.new(geom.outputs["Position"],xyz.inputs[0])
    step=n.new("ShaderNodeMath");step.operation="LESS_THAN";step.inputs[1].default_value=base+1.12
    l.new(xyz.outputs["Z"],step.inputs[0])
    mix=n.new("ShaderNodeMixRGB");mix.inputs[2].default_value=(*rgb(h),1)
    l.new(existing,mix.inputs[1]);l.new(step.outputs[0],mix.inputs[0]);l.new(mix.outputs[0],p.inputs["Base Color"])
    return mat
shop_bands=[two_tone("Paint_Shop_Mint_Band","82A69B"),two_tone("Paint_Shop_Ochre_Band","C3A16F"),
            two_tone("Paint_Shop_Blue_Green_Band","719795"),two_tone("Paint_Shop_Peach_Band","C28F76")]
hall_bands={z:two_tone("Paint_Corridor_Band_"+str(z),"7F9A8B",z) for z in [0,4.2,7.4,10.6]}
original={o.name:[o.matrix_world @ v.co for v in o.data.vertices] for o in proposal.all_objects if o.type=="MESH"}
for obj in proposal.all_objects:
    if obj.type!="MESH":continue
    for poly in obj.data.polygons:
        old=obj.data.materials[poly.material_index]
        centre=obj.matrix_world @ poly.center
        mat=None
        if old.name=="Desert_Sand_Plaster":mat=bleached if centre.z>10.6 else peach
        elif old.name=="Desert_Pale_Stone_Trim":mat=cream
        elif old.name=="Desert_Blue_Shutters":mat=teal
        elif old.name=="Desert_Window_Frames":mat=dark_teal
        elif old.name=="Desert_Painted_Rails":mat=rail
        elif old.name=="Desert_Interior_Photographic_Plaster":
            if centre.z<4.2 and abs(centre.x)>1.35:
                index=0 if centre.x<-6.475 else 1 if centre.x<0 else 2 if centre.x<6.475 else 3
                mat=shop_bands[index]
            elif "Corridor" in obj.name or "StairCore" in obj.name:
                level=max(z for z in hall_bands if z<=centre.z+.01);mat=hall_bands[level]
            else:mat=ivory
        if "Balcony" in obj.name and any(s in obj.name for s in ["Apron","SideReturn"]):mat=cream
        if mat:
            if mat.name not in obj.data.materials:obj.data.materials.append(mat)
            poly.material_index=list(obj.data.materials).index(mat)

def box(name,at,size,mat):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c[i]*size[i] for i in range(3)) for c in [(-.5,-.5,-.5),(.5,-.5,-.5),(.5,.5,-.5),(-.5,.5,-.5),(-.5,-.5,.5),(.5,-.5,.5),(.5,.5,.5),(-.5,.5,.5)]],[],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    obj=bpy.data.objects.new(name,mesh);decor.objects.link(obj);obj.location=at
    mesh.materials.append(mat)
    uv=mesh.uv_layers.new(name="UV_Metres")
    for polygon in mesh.polygons:
        for li in polygon.loop_indices:
            v=mesh.vertices[mesh.loops[li].vertex_index].co
            uv.data[li].uv=((v.x+at[0])/mat.get("tile_metres",3),(v.z+at[2])/mat.get("tile_metres",3))
    return obj

def lettering(name,text,x,z,width,mat,y=-.43):
    data=bpy.data.curves.new(name,"FONT");data.body=text;data.align_x="CENTER";data.align_y="CENTER"
    data.size=.26;data.extrude=.001
    obj=bpy.data.objects.new(name,data);decor.objects.link(obj);obj.location=(x,y,z)
    obj.rotation_euler=(math.pi/2,0,0);data.materials.append(mat)
    bpy.context.view_layer.update()
    if obj.dimensions.x>width:obj.scale*=width/obj.dimensions.x
    return obj

spans=[(-11.875,-6.6),(-6.35,-1.35),(1.35,6.35),(6.6,11.875)]
names=["AL NOOR MARKET","BARAKA BAKERY","SAFA HARDWARE","AMAL HOUSEHOLD"]
for index,((a,b),name) in enumerate(zip(spans,names)):
    x=(a+b)/2
    box("Painted_Shop_Sign",(x,-.37,3.46),(b-a-.35,.08,.56),sign_teal if index%2==0 else rust)
    lettering("Shop_Lettering",name,x,3.46,b-a-.65,cream)
    for edge in [a+.2,b-.2]:box("Shopfront_Painted_Reveal",(edge,-.18,1.45),(.11,.12,2.9),teal)
lettering("Residential_Name","DAR AL AMAL",0,3.57,2.1,dark_teal,y=-.52)

# Small exterior fixtures add everyday context without changing rooms or circulation.
ac_case=paint("AC_Offwhite","CBC7B9")
for level in [4.2,7.4,10.6]:
    for x in [-3.7,3.7]:
        box("AC_Unit",(x,-.36,level+.48),(.76,.48,.44),ac_case)
        for i in range(6):box("AC_Grille",(x,-.61,level+.33+i*.055),(.65,.025,.016),dark_teal)
        for xx in [x-.24,x+.24]:box("AC_Bracket",(xx,-.28,level+.22),(.055,.48,.045),dark_teal)
        box("AC_Conduit",(x+.44,-.15,level+.65),(.04,.05,.42),cream)

# A photographic clear-sky environment supplies varied daylight and glass reflections.
hdr=ROOT/"Assets/ThirdParty/PolyHaven/HDRI/kloofendal_43d_clear_puresky_4k.hdr"
env=bpy.data.images.load(str(hdr));env.pack()
world=scene.world;world.use_nodes=True
nodes=world.node_tree.nodes;links=world.node_tree.links
environment=nodes.new("ShaderNodeTexEnvironment");environment.image=env
links.new(environment.outputs[0],nodes["Background"].inputs[0])
nodes["Background"].inputs[1].default_value=.22
bpy.context.view_layer.update()
delta=max((o.matrix_world @ v.co-p).length for o in proposal.all_objects if o.type=="MESH" for v,p in zip(o.data.vertices,original[o.name]))
assert delta==0
manifest=json.loads((ROOT/"BuildingApproval/DesertMixedUse_Textures_v2/material_manifest.json").read_text())
manifest.update({"art_direction":"Middle Eastern painted neighbourhood: cream, peach, blue-green",
                 "palette":"Peach wall paint, cream trim, blue-green metalwork and distinct shop fascias",
                 "approved_geometry_position_change_metres":delta,
                 "painted_identity":["Peach body and sun-faded upper paint","Cream cornices and balcony aprons",
                    "Blue-green shutters, frames and rails","Distinct fictional shop fascias","Two-tone shop and corridor wall paint","Exterior AC units and conduit"],
                 "architectural_references":["https://emiratesproperties.com/property/khalfan-bldg-19/","https://www.sultanrealestate.ae/properties/al-nakheel-building-3/"],
                 "note":"References guide colour placement and everyday shop context. No third-party facade photograph is pasted onto the model."})
(OUT/"material_manifest.json").write_text(json.dumps(manifest,indent=2))
scene.camera=bpy.data.objects["Exterior"];scene.frame_set(1)
scene.cycles.samples=40;scene.render.resolution_percentage=100
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"DesertMixedUse_Textured.blend"))
scene.render.resolution_percentage=60;scene.cycles.samples=16
scene.render.filepath=str(OUT/"draft_painted_exterior.png")
bpy.ops.render.render(write_still=True)
print("PAINTED_IDENTITY_DRAFT_READY",flush=True)
sys.stdout.flush();os._exit(0)
