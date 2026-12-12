"""Cabinet door swing check (2026-12-11, his rule: no design faults): every cabinet leaf (HINGE_cab_*) is swept from shut to
its open angle; any furniture piece its path crosses (footprint and height overlap) is a fault. Prints one SWING line per
blend: "clear" or the (hinge, piece, angle) list. Run by Tools/kesar-inspection-build.sh after the coplanar audit, and
the build stops on a fault.

    blender -b <file.blend> --python Tools/blender/cabinet_swing_check.py
"""
import bpy, math, mathutils, sys
SKIP=('Finish','Tile','Wall','Window','Sunshade','Slab','Plinth','Floor','Stair','Parapet','Roof','Canopy','Inlay','Rail','Mumty','Lining','Skirt','Dado','Paint','rug','dhurrie','mat_','Wallpaper','frame','clock','switch','fan','light','lamp','curtain','PROP_','planter')
def bb(o):
    pts=[o.matrix_world @ mathutils.Vector(c) for c in o.bound_box]
    return (min(p.x for p in pts),max(p.x for p in pts),min(p.y for p in pts),max(p.y for p in pts),min(p.z for p in pts),max(p.z for p in pts))
furn=[(o,bb(o)) for o in bpy.data.objects if o.type=='MESH' and o.name[:3] in('GF_','FF_','SF_','TF_','RF_') and not any(k.lower() in o.name.lower() for k in SKIP)]
bad=[]
for h in [o for o in bpy.data.objects if o.name.startswith('HINGE_cab_')]:
    leaf=[c for c in h.children if c.type=='MESH']
    if not leaf: continue
    L=leaf[0]; body=h.parent
    deg=float(h.get('open_deg') or 0)
    lb=bb(L); z0,z1=lb[4],lb[5]
    hw=h.matrix_world.translation
    # leaf tip: the leaf point farthest from the hinge, in the hinge's horizontal plane
    pts=[L.matrix_world @ v.co for v in L.data.vertices]
    tip=max(pts,key=lambda p:(p.x-hw.x)**2+(p.y-hw.y)**2)
    r=mathutils.Vector((tip.x-hw.x,tip.y-hw.y))
    for k in range(1,11):
        a=math.radians(deg*k/10); ca,sa=math.cos(a),math.sin(a)
        for f in (0.5,1.0):
            px=hw.x+(r.x*ca-r.y*sa)*f; py=hw.y+(r.x*sa+r.y*ca)*f
            for o,b in furn:
                if o==body or o.parent==body: continue
                if b[0]+0.01<px<b[1]-0.01 and b[2]+0.01<py<b[3]-0.01 and b[4]<z1-0.05 and b[5]>z0+0.05:
                    bad.append((h.name,o.name,round(deg*k/10))); break
            else: continue
            break
        else: continue
        break
print('SWING', bpy.data.filepath.split('/')[-1], len([o for o in bpy.data.objects if o.name.startswith('HINGE_cab_')]), 'leaves;', sorted(set(bad)) if bad else 'clear')
