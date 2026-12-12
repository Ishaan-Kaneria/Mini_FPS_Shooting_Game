import bpy,json,math,sys,os
from pathlib import Path
out=Path(bpy.data.filepath).parent
collections=[bpy.data.collections[name] for name in ['02_PROPOSED_MIXED_USE','06_INTERIOR_FINISH_DETAILS','07_PAINTED_SHOP_IDENTITY']]
decoration = bpy.data.collections.get('08_DECORATIVE_WALL_FINISHES')
if decoration is not None:
    collections.append(decoration)
objects=[o for c in collections for o in c.all_objects if o.type=='MESH' and not o.hide_render]
missing_uv=[o.name for o in objects if not o.data.uv_layers]
images=set();materials=set()
for obj in objects:
    for poly in obj.data.polygons:
        materials.add(obj.material_slots[poly.material_index].material)
for material in materials:
    if material.use_nodes:
        for node in material.node_tree.nodes:
            if node.type=='TEX_IMAGE' and node.image:images.add(node.image)
unpacked=[im.name for im in images if not im.packed_file]
assert not missing_uv,missing_uv
assert not unpacked,unpacked
floor=json.loads((out/'floor_ceiling_audit.json').read_text())
assert floor['failures']==[]
manifest=json.loads((out/'material_manifest.json').read_text())
assert manifest['hidden_structural_meshes']==[]
delta=manifest['approved_geometry_position_change_metres']
assert delta==0 or (delta<=.22001 and manifest.get('wall_cap_fix',{}).get('floor_vertices_unchanged'))
report={'visible_mesh_objects':len(objects),'used_materials':len(materials),'packed_material_images':len(images),
        'missing_uvs':missing_uv,'unpacked_images':unpacked,'hidden_structural_meshes':[],
        'approved_geometry_position_change_metres':delta,'floor_ceiling_failures':floor['failures'],
        'material_records':[{'name':m.name,'paint_hex':m.get('paint_hex'),'source':m.get('source_texture'),'tile_metres':m.get('tile_metres')} for m in sorted(materials,key=lambda m:m.name)]}
(out/'final_material_audit.json').write_text(json.dumps(report,indent=2))
print('FINAL_MATERIAL_AUDIT',json.dumps({k:v for k,v in report.items() if k!='material_records'}),flush=True)
sys.stdout.flush();os._exit(0)
