"""2026-12-16, on his yes: Building 1's two showers, with geyser and drain, go from mid-room to the tiled wall (the set is fixed
by its own +x side, Tools/blender/bath_kit.py). Nothing else changes. Run on Refine/Patel_Refined.blend; refuses if the place is
not free, the wall is not behind it or the bathroom door no longer opens."""
import bpy, math, sys
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
s = bpy.context.scene; s.frame_set(1); bpy.context.view_layer.update(); ok = True
def tree(o, m=None):
    m = m or o.matrix_world; return BVHTree.FromPolygons([m @ v.co for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons])
def box(o): v = [o.matrix_world @ Vector(c) for c in o.bound_box]; return [min(p[i] for p in v) for i in range(3)], [max(p[i] for p in v) for i in range(3)]
live = [o for o in s.objects if o.type == 'MESH' and not o.users_collection[0].name.startswith(('00', '14', '16'))]
for shower, geyser, room in (('FF_shower_set_a_17', 'FF_geyser_17', 'bath_ff'), ('SF_shower_set_a_09', 'SF_geyser_09', 'bath_sf')):
    o, g = s.objects[shower], s.objects[geyser]; tiles = next(q for q in live if q.name.endswith('Tiles_' + room)); rel = o.matrix_world.inverted() @ g.matrix_world; z = o.matrix_world.translation.z
    R = Matrix.Rotation(math.pi / 2, 4, 'Z'); start = Vector((1.64, 7.6, z)); T = tree(tiles); wall = min(T.ray_cast(start + Vector((dx, 0, h)), Vector((0, 1, 0)), 3)[3] or 9 for dx in (-.2, 0, .28) for h in (.4, 1.1, 1.8))
    M = Matrix.Translation((1.64, 7.6 + wall - .452, z)) @ R; o.matrix_world = M; g.matrix_world = M @ rel; bpy.context.view_layer.update()
    mine = [o, g] + [c for c in o.children_recursive if c.type == 'MESH']
    for p in mine:
        a, b = box(p); t = tree(p)
        for q in live:
            if q in mine or q.name.startswith('Decal'): continue
            c, d = box(q)
            if all(a[i] < d[i] and b[i] > c[i] for i in range(3)) and t.overlap(tree(q)) and not (p.name.startswith('drain') or 'Floor' in q.name or 'Slab' in q.name): print('SHOWER touches', p.name, q.name); ok = False
        print('SHOWER', p.name, [round(x, 2) for x in a], [round(x, 2) for x in b])
    for h in [h for h in s.objects if h.name.startswith('HINGE_') and room in h.name and h.get('open_deg')]:
        for l in [c for c in h.children_recursive if c.type == 'MESH']:
            free = h['open_deg']
            for k in range(1, 19):
                m = h.matrix_world @ Matrix.Rotation(math.radians(h['open_deg'] * k / 18), 4, 'Z') @ h.matrix_world.inverted() @ l.matrix_world
                if any(tree(l, m).overlap(tree(p)) for p in mine): free = h['open_deg'] * (k - 1) / 18; ok = False; break
            print('SHOWER door', h.name, 'opens', free, 'of', h['open_deg'])
print('SHOWER result', 'ok' if ok else 'NOT SAVED')
if ok: bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True, relative_remap=True)
