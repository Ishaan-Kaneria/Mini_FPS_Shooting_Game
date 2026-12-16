import bpy,sys,math
from mathutils import Vector
out=sys.argv[sys.argv.index('--')+1]; which=sys.argv[sys.argv.index('--')+2]
s=bpy.context.scene; s.frame_set(1)
for c in bpy.data.collections:
    if c.name.startswith(('00','14','16')): c.hide_render=True
for o in s.objects:
    if o.name.startswith(('CTX_','ANCHOR','ROUTE','MOD_')): o.hide_render=True
s.render.engine='BLENDER_WORKBENCH'; sh=s.display.shading
sh.light='STUDIO'; sh.color_type='TEXTURE'; sh.show_cavity=False; sh.show_backface_culling=False
s.view_settings.view_transform='Standard'
s.render.image_settings.file_format='PNG'; s.render.resolution_percentage=100
cd=bpy.data.cameras.new('x'); cam=bpy.data.objects.new('x',cd); s.collection.objects.link(cam); s.camera=cam; cd.clip_start=.02
def shot(n,p,t,lens=18,w=800,h=500):
    cd.lens=lens; cam.location=p; cam.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler()
    s.render.resolution_x=w; s.render.resolution_y=h; s.render.filepath=f'{out}/{n}.png'; bpy.ops.render.render(write_still=True)
if which=='stairs':
    E=1.6
    shot('s1_hall_up',(2.35,2.1,.45+E),(2.35,5,2.6)); shot('s2_mid_up',(2.35,5.0,1.9+E),(1.2,5.5,3.2))
    shot('s3_landing',(2.4,6.2,2.1+E),(1.2,3.5,3.9)); shot('s4_land_ff',(1.2,2.2,3.75+E),(2.4,5,5.2))
    shot('s5_down',(1.2,2.2,3.75+E),(1.25,5,3.0)); shot('s6_ff_mid',(2.4,6.2,5.2+E),(1.2,3.5,7.0))
    shot('s7_land_sf',(1.2,2.2,6.75+E),(2.4,5,8.2)); shot('s8_sf_mid',(2.4,6.2,8.2+E),(1.2,3.0,10.2))
    for k,z in (('gf',.45),('ff',3.75),('sf',6.75)):
        shot(f'b_{k}_in',(0.85,7.6,z+E),(2.8,7.4,z+1.1),16); shot(f'b_{k}_door',(2.1,7.1,z+E),(0.6,7.7,z+1.1),16)
if which=='views':
    shot('v1_front',(-1.5,-7.5,4.6),(0,1.7,5.2),20); shot('v2_rear',(2.2,19,5.5),(0,11,4.5),20); shot('v3_shop',(-1.0,2.0,2.1),(-2.0,8,1.3),16); shot('v4_counter',(-1.9,1.95,1.75),(-1.85,3.2,1.05),20)
    shot('v5_cooler',(-1.2,2.5,1.8),(.2,2.3,1.35),22); shot('v6_living',(.2,7.8,5.4),(-1.8,2,4.6),16); shot('v7_kitchen',(-.9,8.95,5.4),(2.0,10.2,4.5),18); shot('v8_roof',(-2.6,9.5,11.8),(1.2,5,10.6),18)
    shot('v9_gate',(1.0,12.6,1.7),(1.6,16,.9),18); shot('v10_mumtydoor',(-1.6,3.4,11.4),(.6,2.6,10.8),22); shot('v11_store',(-.6,9.0,2.0),(2.2,10.6,1.2),18); shot('v12_side',(-9,6,5),(-3,5,4.5),22)
    shot('v13_wc',(1.5,7.2,1.35),(2.55,8.14,.75),30); shot('v14_jars',(-2.2,2.3,1.75),(-2.35,3.07,1.45),30); shot('v15_bed',(-.9,5.6,8.4),(-2.4,2.6,7.6),18)
if which=='objs':
    from itertools import count
    vis=[o for o in s.objects if o.type=='MESH' and not o.hide_render and not o.users_collection[0].name.startswith(('00','14','16'))]
    keys=[a for a in sys.argv[sys.argv.index('--')+3].split(',')]
    for k in keys:
        o=s.objects[k]; kids=[o]+[x for x in o.children_recursive if x.type=='MESH']
        hid=[x for x in vis if x not in kids and not x.hide_render]
        for x in hid: x.hide_render=True
        pts=[x.matrix_world@Vector(v) for x in kids for v in x.bound_box]; lo=Vector([min(p[i] for p in pts) for i in range(3)]); hi=Vector([max(p[i] for p in pts) for i in range(3)])
        c=(lo+hi)/2; r=(hi-lo).length
        f=o.matrix_world.to_3x3()@Vector((0.6,-1,0.45)); 
        shot('o_'+k,c+f.normalized()*r*1.35,c,40,420,420)
        for x in hid: x.hide_render=False
