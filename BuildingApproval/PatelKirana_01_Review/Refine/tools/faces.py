import bpy,collections
s=bpy.context.scene
P=lambda v:'(%.2f,%.2f,%.2f)'%tuple(v)
for o in s.objects:
    if o.type!='MESH' or o.users_collection[0].name.startswith(('00','14','16')): continue
    n=o.name
    if any(k in n for k in('Interior_Walls','Exterior_Walls','Staircases','Finish_land','_Slab','RF_Roof','_Tiles_')):
        for p in o.data.polygons:
            c=o.matrix_world@p.center; nn=p.normal
            vs=[o.matrix_world@o.data.vertices[i].co for i in p.vertices]
            lo=[min(v[i] for v in vs) for i in range(3)]; hi=[max(v[i] for v in vs) for i in range(3)]
            tile='_Tiles_' in n
            if abs(nn.z)<.5 and (tile or (hi[0]>.55 and hi[1]>1.85 and lo[1]<6.7 and lo[0]<3.02 and p.area>.02)):
                print('FACE',n,p.index,P(lo),P(hi),'n',P(nn),o.data.materials[p.material_index].name if o.data.materials else '', len(vs))
