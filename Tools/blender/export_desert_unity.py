"""Export the decorated building to Unity-ready geometry and material inputs."""
import array
import collections
import json
import math
import os
import struct
import sys
import zlib
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

out = Path("Assets/Art/DesertMixedUse/Source").resolve()
out.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
groups = ["02_PROPOSED_MIXED_USE", "06_INTERIOR_FINISH_DETAILS",
          "07_PAINTED_SHOP_IDENTITY", "08_DECORATIVE_WALL_FINISHES"]
depsgraph = bpy.context.evaluated_depsgraph_get()
geometry = collections.defaultdict(lambda: array.array("f"))
source_materials = {}
colliders = []

def unity(vec):
    return vec[0], vec[2], vec[1]

def texture_file(image):
    suffix = Path(bpy.path.abspath(image.filepath)).suffix or ".png"
    target = out / (image.name.rsplit(".", 1)[0] + suffix)
    if image.packed_file:
        target.write_bytes(image.packed_file.data)
    else:
        target.write_bytes(Path(bpy.path.abspath(image.filepath)).read_bytes())
    return target.name

def write_color(name, image, tint, wash, wash_color):
    w, h = image.size
    if max(abs(x-1) for x in tint) < .001 and wash == 0:
        return texture_file(image)
    data = np.empty(w*h*4, dtype=np.float32)
    image.pixels.foreach_get(data)
    pixels = data.reshape(h,w,4)[::-1,:,:3]
    # Packed JPEG/PNG byte buffers contain encoded sRGB, while shader tints are linear.
    if not image.is_float:
        pixels = np.where(pixels <= .04045, pixels / 12.92, ((pixels + .055) / 1.055) ** 2.4)
    if w == h and w > 1024 and w % 1024 == 0:
        scale = w // 1024
        pixels = pixels.reshape(1024,scale,1024,scale,3).mean(axis=(1,3))
        w = h = 1024
    pixels = (pixels * np.asarray(tint)) * (1-wash) + np.asarray(wash_color)*wash
    pixels = np.clip(pixels,0,1)
    srgb = np.where(pixels <= .0031308, pixels * 12.92, 1.055 * pixels ** (1/2.4) - .055)
    encoded = np.rint(srgb * 255).astype(np.uint8)

    def chunk(kind, contents):
        return struct.pack(">I",len(contents))+kind+contents+struct.pack(">I",zlib.crc32(kind+contents))

    rows = b"".join(b"\0"+row.tobytes() for row in encoded)
    (out / (name+".png")).write_bytes(b"\x89PNG\r\n\x1a\n"
        +chunk(b"IHDR",struct.pack(">IIBBBBB",w,h,8,2,0,0,0))
        +chunk(b"IDAT",zlib.compress(rows,1))+chunk(b"IEND",b""))
    return name+".png"

def material_info(material, index):
    nodes = material.node_tree.nodes
    pbr = next(n for n in nodes if n.type=="BSDF_PRINCIPLED")
    base = pbr.inputs["Base Color"]
    n = base.links[0].from_node if base.is_linked else None
    # Dust and lower-wall bands use position in Blender. Export the actual scanned
    # finish and preserve the independent wallpaper, stencil and sign artwork.
    while n and n.type=="MIX_RGB" and n.inputs[0].is_linked and n.inputs[1].is_linked:
        n = n.inputs[1].links[0].from_node
    wash, wash_color = 0, (0,0,0)
    if n and n.type=="MIX_RGB" and n.blend_type=="MIX" and n.inputs[1].is_linked:
        wash, wash_color = n.inputs[0].default_value, tuple(n.inputs[2].default_value[:3])
        n=n.inputs[1].links[0].from_node
    tint=(1,1,1)
    if n and n.type=="MIX_RGB" and n.blend_type=="MULTIPLY" and n.inputs[1].is_linked:
        tint=tuple(n.inputs[2].default_value[:3])
        n=n.inputs[1].links[0].from_node
    # Target diffuse reflectance for the arena's strong daylight and ambient light.
    adjustments = {
        "Desert_Ceiling_Painted_Plaster": ((.52,.49,.44), .32),
        "Desert_Shop_Terrazzo": ((.62,.50,.39), .12),
        "Desert_Residential_Ceramic": ((.72,.64,.55), .12),
        "Desert_Worn_Timber_Joinery": ((.60,.47,.40), .12),
        "Paint_Interior_Ivory": ((.74,.67,.57), .36),
    }
    adjustment = adjustments.get(material.name)
    if "Decorative_Border" in material.name:
        adjustment = ((.74,.67,.57), .36)
    if adjustment:
        multiplier, wash = adjustment
        tint = tuple(a*b for a,b in zip(tint,multiplier))
        wash_color = tuple(a*b for a,b in zip(wash_color,multiplier))
    albedo=write_color(f"Albedo_{index:02}",n.image,tint,wash,wash_color) if n and n.type=="TEX_IMAGE" else ""
    normal=""
    strength=1
    normal_input=pbr.inputs["Normal"]
    if normal_input.is_linked:
        node=normal_input.links[0].from_node
        if node.type=="NORMAL_MAP" and node.inputs["Color"].is_linked:
            source=node.inputs["Color"].links[0].from_node
            if source.type=="TEX_IMAGE":
                normal=texture_file(source.image)
                strength=node.inputs["Strength"].default_value
    return dict(name=material.name, albedo=albedo, normal=normal, normalStrength=strength,
                color=list(base.default_value[:3]) if not albedo else [1,1,1],
                roughness=pbr.inputs["Roughness"].default_value or .72,
                metallic=pbr.inputs["Metallic"].default_value,
                glass=pbr.inputs["Transmission Weight"].default_value>.5,
                emissive=pbr.inputs["Emission Strength"].default_value>0)

def add_shape(obj):
    name=obj.name
    if not any(t in name for t in ("Wall","Slab","Facade","Partition","Bathroom","Parapet","Stair_L","Roof_StairHead",
                                    "Glazing","SlidingLeaf","Shop_Pier","StonePier","_Apron","_SideReturn","Ground_Back",
                                    "Ground_Side","Upper_Back","Upper_Side","_Counter","_Kitchen")):
        return
    if len(obj.data.vertices)!=8:
        return
    points=[obj.matrix_world @ Vector(v) for v in obj.bound_box]
    lower=Vector(tuple(min(p[i] for p in points) for i in range(3)))
    upper=Vector(tuple(max(p[i] for p in points) for i in range(3)))
    size=upper-lower
    if min(size)<.004:
        return
    colliders.append(dict(name=name, center=unity((upper+lower)/2), size=unity(size)))

if "--materials-only" in sys.argv:
    manifest = json.loads((out/"Building.json").read_text())
    for index, record in enumerate(manifest["materials"]):
        material_info(bpy.data.materials[record["name"]], index)
    print("UNITY_MATERIALS_UPDATED",len(manifest["materials"]),flush=True)
    os._exit(0)

for group in groups:
    for obj in bpy.data.collections[group].all_objects:
        if obj.hide_render or obj.type not in {"MESH","FONT"}:
            continue
        evaluated=obj.evaluated_get(depsgraph)
        mesh=evaluated.to_mesh()
        matrix=obj.matrix_world.copy()
        normals=matrix.to_3x3().inverted().transposed()
        uv=mesh.uv_layers.active
        mesh.calc_loop_triangles()
        for tri in mesh.loop_triangles:
            if tri.material_index>=len(obj.material_slots):
                continue
            material=obj.material_slots[tri.material_index].material
            if not material:
                continue
            source_materials[material.name]=material
            target=geometry[material.name]
            for j in (0,2,1):
                loop=tri.loops[j]
                pos=matrix @ mesh.vertices[tri.vertices[j]].co
                normal=(normals @ mesh.corner_normals[loop].vector).normalized()
                u,v=uv.data[loop].uv if uv else (0,0)
                if material.name=="Decor_Arabesque_Feature_Wallpaper":
                    # Mirror seams are reproduced in the renderer using Mirror U wrapping.
                    pass
                target.extend((*unity(pos),*unity(normal),u,v))
        evaluated.to_mesh_clear()
        if group=="02_PROPOSED_MIXED_USE" and obj.type=="MESH":
            add_shape(obj)

records=[]
with (out/"Building.bytes").open("wb") as file:
    file.write(struct.pack("<I",len(geometry)))
    for index,(name,data) in enumerate(sorted(geometry.items())):
        records.append(material_info(source_materials[name],index))
        file.write(struct.pack("<I",len(data)//8))
        data.tofile(file)
(out/"Building.json").write_text(json.dumps(dict(materials=records,colliders=colliders),indent=2))
print("UNITY_EXPORT",len(records),"material groups",sum(len(g)//24 for g in geometry.values()),"triangles",len(colliders),"collision boxes",flush=True)
sys.stdout.flush()
os._exit(0)
