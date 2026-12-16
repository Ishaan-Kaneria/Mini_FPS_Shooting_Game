import bpy
from mathutils import Vector
s=bpy.context.scene; s.frame_set(1)
def bb(o):
    c=[o.matrix_world@Vector(v) for v in o.bound_box]; return tuple(round(f(p[i] for p in c),2) for f in (min,max) for i in range(3))
print('FRAME',s.frame_start,s.frame_end,[c.name for c in bpy.data.collections][:60])
for o in sorted(s.objects,key=lambda o:o.name):
    if o.name.startswith('Loose_'): continue
    p=o.parent.name if o.parent else '-'
    cp={k:(round(v,2) if isinstance(v,float) else v) for k,v in o.items() if not k.startswith('_') and isinstance(v,(int,float,str))}
    if o.type=='MESH': print('M',o.name,bb(o),len(o.data.polygons),[m.name for m in o.data.materials if m],'P='+p,cp,o.hide_viewport or '')
    else: print(o.type[0],o.name,tuple(round(x,2) for x in o.matrix_world.translation),'P='+p,cp)
