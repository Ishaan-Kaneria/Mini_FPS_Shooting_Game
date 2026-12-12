"""Street palettes for the Kesar set (Inspection v4 repair, 2026-12-09): Codex's Finishes_v3 maps on the surfaces the
player sees from the street and on the roofs and stairs, one coherent palette per frontage.

`apply(objs, pal, H, L)` swaps the flat review materials for textured ones and gives those faces world-scale UVs
(box projection in metres / the map's real size, so a brick is a brick on every wall):
- M_plaster_ext, outward faces -> the frontage colour (rose, ochre, courtyard blue or pistachio); faces of the same
  material that look into an indoor room (an exterior wall's inner face, a parapet's back in a stair cabin) take the
  interior plaster instead, so a room never shows the facade colour on one wall;
- M_plinth and the entrance steps' M_stone -> the porch/plinth map (brick or basalt);
- M_terrace -> Roof Paver; the stair flights' M_stone -> Stair Kota (treads, risers and landings alike).
Never touches furniture, library pieces, colliders or linings.
"""
import bpy
from mathutils import Vector

import finish_textures as FT

INDOOR = {'room', 'circulation', 'stair', 'wet', 'service', 'loft', 'shop'}


def box_uv(o, faces, size, world=True):
    """World (or local, for shared module meshes) box-projected UVs in metres / size on the given face indices."""
    me = o.data
    lay = me.uv_layers.active or me.uv_layers.new(name='UVMap')
    M = o.matrix_world if world else None
    R = (o.matrix_world.to_3x3() if world else None)
    for fi in faces:
        p = me.polygons[fi]
        n = (R @ p.normal) if R else p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            w = (M @ v) if M else v
            if ax == 2:
                u = (w.x / size, w.y / size)
            elif ax == 0:
                u = (w.y / size, w.z / size)
            else:
                u = (w.x / size, w.z / size)
            lay.data[li].uv = u


def _level_at(H, L, z):
    best = None
    for lv in L['levels']:
        try:
            zl = H.z[lv['id']]
        except (KeyError, TypeError):
            continue
        if zl <= z + 0.05 and (best is None or zl > best[1]):
            best = (lv, zl)
    return best[0] if best else L['levels'][0]


def _indoor(H, L, p):
    lv = _level_at(H, L, p.z)
    for r in lv['rooms']:
        x0, y0, x1, y1 = r['rect']
        if x0 - 1e-3 <= p.x <= x1 + 1e-3 and y0 - 1e-3 <= p.y <= y1 + 1e-3 and r['kind'] in INDOOR:
            return True
    return False


def apply(objs, pal, H, L):
    """pal: dict(facade=key, plinth=key, roof='roof_paver', stair='stair_kota'); a key of None leaves that surface."""
    if not pal:
        return {}
    swap = {'M_plaster_ext': pal.get('facade'), 'M_plinth': pal.get('plinth'), 'M_terrace': pal.get('roof', 'roof_paver')}
    interior = bpy.data.materials.get('M_plaster_int')
    stats = {}
    shared_done = set()
    for o in objs:
        if o.type != 'MESH' or o.name.startswith(('COL_', 'MOD_', 'LIB_', 'CTX_', 'ROUTE_', 'ANCHOR_')) or o.get('finish') or o.get('prop'):
            continue
        me = o.data
        world = me.users == 1
        if not world and me.name in shared_done:
            continue
        names = [m.name if m else '' for m in me.materials]
        stairs = '_Stair_' in o.name
        steps = o.name.startswith('ST_Entrance')
        local = dict(swap)
        if stairs:
            local['M_stone'] = pal.get('stair', 'stair_kota')
        if steps and pal.get('plinth'):
            local['M_stone'] = pal['plinth']
        hits = {k: v for k, v in local.items() if v and k in names}
        if not hits:
            continue
        slot = {}
        for k, key in hits.items():
            m = FT.material(key)
            if m.name not in names:
                me.materials.append(m)
                names.append(m.name)
            slot[names.index(k)] = (names.index(m.name), key)
        int_slot = None
        if 'M_plaster_ext' in hits and interior is not None:
            if interior.name not in names:
                me.materials.append(interior); names.append(interior.name)
            int_slot = names.index(interior.name)
        R = o.matrix_world.to_3x3()
        by_key = {}
        for p in me.polygons:
            if p.material_index not in slot:
                continue
            new, key = slot[p.material_index]
            if stairs and names[p.material_index] == 'M_stone' and (R @ p.normal).normalized().z < -0.3:
                if interior is not None:                         # a flight's soffit is plastered, not stone (v4)
                    if interior.name not in names:
                        me.materials.append(interior); names.append(interior.name)
                    p.material_index = names.index(interior.name)
                continue
            if int_slot is not None and names[p.material_index] == 'M_plaster_ext' and world:
                c = o.matrix_world @ p.center
                n = (R @ p.normal).normalized()
                if abs(n.z) < 0.5 and _indoor(H, L, c + n * 0.25):
                    p.material_index = int_slot
                    continue
            p.material_index = new
            by_key.setdefault(key, []).append(p.index)
        for key, faces in by_key.items():
            box_uv(o, faces, FT.size(key), world)
            stats[key] = stats.get(key, 0) + len(faces)
        if not world:
            shared_done.add(me.name)
    return stats


def nosings(flights, mat_name='M_stair_nosing', width=0.045):
    """A darker nosing band on every tread's front edge (top and the riser just below it), the way a kota stair is
    finished, so each step reads from above and below. Returns one mesh's (verts, faces, material)."""
    m = bpy.data.materials.get(mat_name)
    if not m:
        m = bpy.data.materials.new(mat_name)
        m.use_nodes = True
        b = m.node_tree.nodes.get('Principled BSDF')
        b.inputs['Base Color'].default_value = (0.16, 0.17, 0.16, 1)
        b.inputs['Roughness'].default_value = 0.45
        m.diffuse_color = (0.16, 0.17, 0.16, 1)
    V, F = [], []
    for fl, s in flights:
        for side, x0, y0, x1, y1, zt in fl['treads']:
            d = s if side == 'A' else -s                       # climbing direction along y
            yf = y0 if d > 0 else y1                           # the front (nosing) edge: the side you arrive from
            yb = yf + d * width
            z = zt + 0.004
            i = len(V)
            V += [(x0 + 0.01, min(yf, yb), z), (x1 - 0.01, min(yf, yb), z), (x1 - 0.01, max(yf, yb), z), (x0 + 0.01, max(yf, yb), z)]
            F.append((i, i + 1, i + 2, i + 3))
            yr = yf - d * 0.004                                # the riser face just below the edge, facing down the stair
            i = len(V)
            q = [(x0 + 0.01, yr, zt - 0.035), (x1 - 0.01, yr, zt - 0.035), (x1 - 0.01, yr, zt + 0.0), (x0 + 0.01, yr, zt + 0.0)]
            V += q if d > 0 else q[::-1]
            F.append((i, i + 1, i + 2, i + 3))
    return V, F, m
