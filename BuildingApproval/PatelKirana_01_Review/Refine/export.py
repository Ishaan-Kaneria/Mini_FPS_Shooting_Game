"""Run on Refine/Patel_Refined.blend: writes PatelRefined.fbx and Slots.tsv (same steps as Walk/export_play.py)."""
import bpy,math
from mathutils import Vector,Matrix
from pathlib import Path
s=bpy.context.scene;s.frame_set(1)
out=Path(bpy.data.filepath).parent
meshes=[o for o in s.objects if o.type=='MESH' and not o.users_collection[0].name.startswith(('00','14','16'))]
def select(objects):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:
  o.hide_select=False;o.hide_viewport=False;o.hide_set(False);o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 assert set(bpy.context.selected_objects)==set(objects), [o.name for o in set(objects)-set(bpy.context.selected_objects)]
def export(name):
 print("Area",sum(p.area for o in bpy.context.selected_objects if o.type=="MESH" for p in o.data.polygons))
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},use_custom_props=True,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',axis_forward='-Z',axis_up='Y',use_triangles=False,use_mesh_modifiers=True)
parents=set()
for o in meshes:
 p=o.parent
 while p:parents.add(p);p=p.parent
deps=bpy.context.evaluated_depsgraph_get()
for ob in meshes:
 if ob.modifiers:
  print("apply",ob.name,[m.type for m in ob.modifiers])
  data=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),depsgraph=deps)
  ob.modifiers.clear();ob.data=data
def marker(name,pose,parent=None):
 m=bpy.data.objects.new(name,None);s.collection.objects.link(m);m.parent=parent;m.matrix_world=pose
 return m
markers=[marker('Map'+k,Matrix.Translation(v)) for k,v in [('Origin',(0,0,0)),('East',(1,0,0)),('North',(0,1,0))]]
for o in parents:
 n=o.name
 if not n.startswith(('HINGE_','TLID_','TSEAT_','ROLL_')):continue
 mat=o.matrix_world.copy()
 if n.startswith('ROLL_'):
  t,r,sc=mat.decompose()
  o.matrix_world=Matrix.LocRotScale(t,r,(sc.x,sc.y,1))
  mat=Matrix.LocRotScale(t,r,(sc.x,sc.y,.04))
 elif n.startswith(('TLID_','TSEAT_')):mat=mat@Matrix.Rotation(math.radians(-100 if n.startswith('TLID') else -95),4,'X')
 elif o.get('slide_m'):mat=mat@Matrix.Translation((-o['slide_m'],0,0))
 else:mat=mat@Matrix.Rotation(math.radians(o['open_deg']),4,'Z')
 markers.append(marker('Pose_'+n,mat,o.parent))
bpy.context.view_layer.update()
for item in meshes:
 if item.data.users>1:item.data=item.data.copy()
bpy.context.view_layer.update()
select(meshes+list(parents-set(meshes))+markers)
fbx=Path(bpy.data.filepath).stem.replace('_','')
export(fbx)
print('marker count',len(markers))

import bpy
from pathlib import Path
out=Path(bpy.data.filepath).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/(fbx+'.fbx')),use_image_search=True)
with (out/'Slots.tsv').open('w') as f:
 for o in bpy.context.scene.objects:
  if o.type=='MESH':
   print(o.name,*[m.name if m else 'Empty' for m in o.data.materials],sep='\t',file=f)

