import bpy,math,sys
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
s=bpy.context.scene; s.frame_set(1); dg=bpy.context.evaluated_depsgraph_get()
SK=('MOD_','CTX_','ANCHOR','ROUTE','COL_','NAV','LIB_','KIT_')
vis=[o for o in s.objects if o.type=='MESH' and not o.name.startswith(SK) and not o.users_collection[0].name.startswith(('00','14','16'))]
def inside(o,p):
    while o:
        if o==p: return True
        o=o.parent
def tris(o):
    o.data.calc_loop_triangles(); return [tuple(t.vertices) for t in o.data.loop_triangles]
W={}
for o in vis:
    v=[o.matrix_world@x.co for x in o.data.vertices]; t=tris(o)
    if t: W[o]=(BVHTree.FromPolygons(v,t,epsilon=0),[min(p[i] for p in v) for i in range(3)],[max(p[i] for p in v) for i in range(3)])
hs=[o for o in s.objects if o.type=='EMPTY' and o.name.startswith('HINGE_')]
for h in sorted(hs,key=lambda h:h.name):
    leaves=[o for o in vis if inside(o,h)]
    body=h.parent; H=h.matrix_world.copy(); hits={}; mx=1
    if h.get('slide_m'): pose=lambda f:H@Matrix.Translation((-h['slide_m']*f,0,0))
    else: pose=lambda f:H@Matrix.Rotation(math.radians(h['open_deg']*f),4,'Z')
    steps=24
    for k in range(1,steps+1):
        f=k/steps; M=pose(f)@H.inverted()
        for l in leaves:
            # shrink the leaf 8 mm so touching hinges do not count
            co=[l.matrix_world@x.co for x in l.data.vertices]; c=sum(co,Vector())/len(co)
            co=[M@(c+(p-c)*0.985) for p in co]; b=BVHTree.FromPolygons(co,tris(l),epsilon=0)
            lo=[min(p[i] for p in co) for i in range(3)]; hi=[max(p[i] for p in co) for i in range(3)]
            for o,(t,a,z) in W.items():
                if o in leaves or inside(o,h) or any(hi[i]<a[i] or lo[i]>z[i] for i in range(3)): continue
                n=b.overlap(t)
                if n: hits.setdefault(o.name,[]).append(round(f*100))
    print('SWEEP',h.name,h.get('slide_m') or h['open_deg'],'| body',body.name if body else '-', '|', {k:(v[0],v[-1],len(v)) for k,v in hits.items()} or 'CLEAR')
