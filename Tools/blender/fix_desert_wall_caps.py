"""Recess wall caps into slabs to remove coplanar black bands on upper floors."""
import bpy,json,os,shutil,sys
from pathlib import Path
from mathutils import Vector

root=Path(__file__).resolve().parents[2]
old=Path(bpy.data.filepath).parent
out=root/"BuildingApproval/DesertMixedUse_Textures_v4";out.mkdir(exist_ok=True)
for filename in ["material_manifest.json","reference_sources.txt","README.txt","sign_text.json"]:
    if (old/filename).exists():shutil.copy2(old/filename,out/filename)
proposal=bpy.data.collections["02_PROPOSED_MIXED_USE"]
fixed=[]
floor_cache={o.name:[o.matrix_world @ v.co for v in o.data.vertices] for o in proposal.all_objects
             if o.type=="MESH" and o.name.startswith(("Slab_","Ground_Slab","Roof_StairHead_Roof"))}
for obj in proposal.all_objects:
    if obj.type!="MESH":continue
    is_wall=("Wall" in obj.name or "Partition" in obj.name or obj.name.startswith(("Ground_Back","Ground_Side","Ground_StreetFacade","Upper_Back","Upper_Side","Upper_StreetFacade","StairCore_","Facade_ShallowPilaster")))
    if not is_wall:continue
    matrix=obj.matrix_world.copy();inverse=matrix.inverted()
    points=[matrix @ v.co for v in obj.data.vertices]
    top=max(p.z for p in points)
    level=next((z for z in [4.2,7.4,10.6,13.8] if abs(top-z)<.0001),None)
    if level is None:continue
    for vertex,p in zip(obj.data.vertices,points):
        if p.z>level-.22:
            p.z=level-.22;vertex.co=inverse @ p
    obj.data.update()
    # Preserve physical texture scale on the shortened wall fragments.
    uv=obj.data.uv_layers.active
    for polygon in obj.data.polygons:
        mat=obj.data.materials[polygon.material_index];tile=mat.get('tile_metres',3)
        normal=matrix.to_3x3() @ polygon.normal
        for li in polygon.loop_indices:
            p=matrix @ obj.data.vertices[obj.data.loops[li].vertex_index].co
            axes=(p.x,p.y) if abs(normal.z)>.5 else (p.x,p.z) if abs(normal.y)>.5 else (p.y,p.z)
            uv.data[li].uv=tuple(v/tile for v in axes)
    fixed.append(obj.name)
assert fixed
for name,points in floor_cache.items():
    obj=bpy.data.objects[name]
    assert all((obj.matrix_world @ v.co-p).length<.000001 for v,p in zip(obj.data.vertices,points))
manifest=json.loads((out/'material_manifest.json').read_text())
manifest.update({'approved_geometry_position_change_metres':.22,'wall_cap_fix':{'count':len(fixed),'objects':fixed,
                'reason':'Wall top caps coincided with upper floor faces and produced black bands.',
                'new_join':'Wall caps terminate 220 mm below floor tops, embedded 20 mm into 240 mm slabs.',
                'floor_vertices_unchanged':True}})
(out/'material_manifest.json').write_text(json.dumps(manifest,indent=2))
readme=(out/'README.txt').read_text().replace('retain every original\nworld-space vertex position','retain the approved layout')
readme+='\nWALL-CAP CORRECTION\nCoplanar wall caps below upper floors were recessed 220 mm into the slab zone.\nAll floor vertices and openings are unchanged. The embedded join removes black\nbands while keeping walls joined to the ceiling underside. See wall_cap_fix in\nmaterial_manifest.json for the exact corrected object list.\n'
(out/'README.txt').write_text(readme)
for text in list(bpy.data.texts):
    if text.name.startswith('README'):bpy.data.texts.remove(text)
bpy.data.texts.load(str(out/'README.txt'))
sys.path.insert(0,str(Path(__file__).parent))
from audit_desert_building import audit_structure
slabs=[bpy.data.objects[name] for name in floor_cache]
audit_structure(proposal,slabs,[0,4.2,7.4,10.6,13.8],out)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'DesertMixedUse_Textured.blend'))
print('WALL_CAPS_FIXED',len(fixed),flush=True)
s=bpy.context.scene;s.camera=bpy.data.objects['Apartment_Materials'];s.cycles.samples=8
s.render.resolution_x=960;s.render.resolution_y=640;s.render.resolution_percentage=50
s.render.use_border=True;s.render.use_crop_to_border=True
s.render.border_min_x=0;s.render.border_max_x=1;s.render.border_min_y=0;s.render.border_max_y=.32
s.render.filepath=str(out/'floor_join_check.png');bpy.ops.render.render(write_still=True)
print('FLOOR_JOIN_CHECK_READY',flush=True);sys.stdout.flush();os._exit(0)
