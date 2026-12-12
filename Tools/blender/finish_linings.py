"""Shared wall linings for the Kesar finishing work (2026-12-09, Inspection v4 repair): one place that decides where a
room's wall faces are and where every opening in them is, so no wallpaper, tile or band can cover a doorway or a
window again.

The v3 bug: the bungalow copy cut its wallpaper only at the openings of its own room, and kept every window of the
wall line (even those outside the room) as a piece to wrap, so neem wallpaper strips appeared in the kitchen next door
and filled the back doorway seen from the wash. Here every opening and window of the wall line is used, from every
level (a site-level door in a ground-floor wall included), and every piece is clipped to the room's own span.

Room rule (his note, 2026-12-09): a room's walls are finished alike. A wallpaper, tile or band goes on all of its walls,
never on one wall alone.

No bpy at import: `panels()` is plain geometry; `build()` makes a Blender object.
"""
import building_layout as BL

SIDES = ('x0', 'x1', 'y0', 'y1')


def inner_line(H, lid, rect, side):
    """(axis, line, lo, hi, inward) of one wall's inner face: axis 'x' for the west/east walls (line is an x), 'y' for
    the south/north walls; lo..hi is the span between the neighbouring walls' faces; inward is +1/-1 along the axis."""
    x0, y0, x1, y1 = rect

    def half(line_axis, line, a, b):
        best = None
        for p in H.walls():
            if p['level'] == lid and p['axis'] == line_axis and abs(p['line'] - line) < 1e-3 and p['u'] < b and p['v'] > a \
                    and p.get('kind') in ('wall', 'mid_wall', None):
                best = max(best or 0.0, p['t'] / 2)
        return best if best is not None else BL.INT / 2
    hx0, hx1 = half('y', x0, y0, y1), half('y', x1, y0, y1)
    hy0, hy1 = half('x', y0, x0, x1), half('x', y1, x0, x1)
    if side == 'x1':
        return 'x', x1 - hx1, y0 + hy0, y1 - hy1, -1
    if side == 'x0':
        return 'x', x0 + hx0, y0 + hy0, y1 - hy1, 1
    if side == 'y1':
        return 'y', y1 - hy1, x0 + hx0, x1 - hx1, -1
    return 'y', y0 + hy0, x0 + hx0, x1 - hx1, 1


def holes(H, L, rect, side, zf, lo, hi):
    """Every door, open way, gate, shutter and window on this wall line, from any level, as (a, b, zbot, ztop) in world
    z, clipped to lo..hi; the ones outside the span are dropped."""
    x0, y0, x1, y1 = rect
    want = {'x0': x0, 'x1': x1, 'y0': y0, 'y1': y1}[side]
    out = []
    lint = L['heights'].get('lintel', 2.1)
    for lv in L['levels']:
        try:
            z = H.z[lv['id']]
        except (KeyError, TypeError):
            z = 0.0
        for o in lv.get('openings', []) + lv.get('windows', []):
            if o.get('kind') == 'stairlink':
                continue
            d = o['dir']
            if (side[0] == 'y') != (d == 'x'):
                continue
            line = o['at'][1] if d == 'x' else o['at'][0]
            if abs(line - want) > 0.2:
                continue
            c = o['at'][0] if d == 'x' else o['at'][1]
            a, b = max(lo, c - o['w'] / 2), min(hi, c + o['w'] / 2)
            if b - a < 0.01:
                continue
            bot = z + (o.get('sill') or 0.0)
            top = z + (o.get('head') or (lint if o.get('kind') in ('door', 'window', 'vent', 'jali') else 99.0))
            out.append((a, b, bot, top))
    return out


def panels(axis, line, inward, lo, hi, z0, z1, hs, offset=0.006):
    """Quads covering lo..hi x z0..z1 of one wall face minus the holes, as (four points, four (u, z) pairs); the face
    sits `offset` metres off the wall (toward the room) and faces the room."""
    cuts = sorted((a, b) for a, b, bot, top in hs if bot < z1 and top > z0)
    rects, u = [], lo
    for a, b in cuts:
        if a > u:
            rects.append((u, a, z0, z1))
        u = max(u, b)
    if u < hi:
        rects.append((u, hi, z0, z1))
    for a, b, bot, top in hs:                         # the wall left above and below each opening
        if top < z1 and top > z0 - 1e-6:
            rects.append((a, b, max(z0, top), z1))
        if bot > z0 and bot < z1 + 1e-6:
            rects.append((a, b, z0, min(z1, bot)))
    # an opening below another (a vent over a door) leaves overlapping strips: keep the strips only where no hole is
    out = []
    for a, b, za, zb in rects:
        if b - a < 0.01 or zb - za < 0.01:
            continue
        if any(a < hb and b > ha and za < ht and zb > hbot for ha, hb, hbot, ht in hs if not (za >= ht - 1e-6 or zb <= hbot + 1e-6)):
            continue
        L = line + inward * offset
        if axis == 'x':
            P = [(L, a, za), (L, b, za), (L, b, zb), (L, a, zb)]      # winds to +x
            if inward < 0:                                          # face the room (v4 fix: was inverted, culled in Unity)
                P = P[::-1]
            uv = [(p[1], p[2]) for p in P]
        else:
            P = [(a, L, za), (b, L, za), (b, L, zb), (a, L, zb)]      # winds to -y
            if inward > 0:
                P = P[::-1]
            uv = [(p[0], p[2]) for p in P]
        out.append((P, uv))
    return out


def room_quads(H, L, lid, rect, z0, z1, sides=SIDES, offset=0.006):
    """All four (or the given) walls of one room between world heights z0 and z1."""
    zf = H.z[lid]
    quads = []
    for s in sides:
        axis, line, lo, hi, inward = inner_line(H, lid, rect, s)
        quads += panels(axis, line, inward, lo, hi, z0, z1, holes(H, L, rect, s, zf, lo, hi), offset)
    return quads


def build(name, quads, material, size, zf, collection='08_Floors', props=None):
    """One Blender object of the quads; UVs in metres / `size` (u along the wall, v above the floor `zf`)."""
    import bpy
    verts, faces, uvs = [], [], []
    for P, uv in quads:
        i = len(verts)
        verts += P
        faces.append((i, i + 1, i + 2, i + 3))
        uvs.append([(u / size, (z - zf) / size) for u, z in uv])
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    lay = me.uv_layers.new(name='UVMap')
    for f, uv in zip(me.polygons, uvs):
        for li, t in zip(f.loop_indices, uv):
            lay.data[li].uv = t
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    ob['finish'] = 1
    for k, v in (props or {}).items():
        ob[k] = v
    col = bpy.data.collections.get(collection) or bpy.context.scene.collection
    col.objects.link(ob)
    return ob


# wall-hung decorations that must never sit on glass: the household's photos, clocks, prints, calendars, mirrors, TVs
DECOR = ('photo', 'clock', 'print', 'calendar', 'mirror_wall', 'tv_wall', 'wall_shelf', 'pooja', 'switch', 'rate_board')


def clear_windows(objs, H, L, step=0.05):
    """Slides any wall-hung decoration that overlaps a window or door opening along its wall to the nearest clear
    spot (same height); returns [(name, moved metres)]. Objects need 'level' (custom property)."""
    from mathutils import Vector
    moved = []
    for o in objs:
        if o.type != 'MESH' or not any(k in o.name for k in DECOR):
            continue
        lid = o.get('level')
        lv = next((l for l in L['levels'] if l['id'] == lid), None)
        if lv is None:
            continue
        zf = H.z[lid]
        ops = [w for w in lv.get('windows', []) + lv.get('openings', []) if w.get('kind') != 'stairlink']
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        mn = [min(p[i] for p in pts) for i in range(3)]
        mx = [max(p[i] for p in pts) for i in range(3)]

        def hit(dx, dy):
            for w in ops:
                c, hw = w['at'], w['w'] / 2 + 0.05
                bot, top = zf + (w.get('sill') or 0.0) - 0.05, zf + (w.get('head') or 2.1) + 0.05
                if mx[2] < bot or mn[2] > top:
                    continue
                if w['dir'] == 'x' and abs((mn[1] + mx[1]) / 2 + dy - c[1]) < 0.25 and mn[0] + dx < c[0] + hw and mx[0] + dx > c[0] - hw:
                    return True
                if w['dir'] == 'y' and abs((mn[0] + mx[0]) / 2 + dx - c[0]) < 0.25 and mn[1] + dy < c[1] + hw and mx[1] + dy > c[1] - hw:
                    return True
            return False
        if not hit(0, 0):
            continue
        along_x = (mx[0] - mn[0]) >= (mx[1] - mn[1])
        best = None
        for k in range(1, 60):
            for sgn in (1, -1):
                d = sgn * k * step
                if not hit(d if along_x else 0, 0 if along_x else d):
                    best = d
                    break
            if best is not None:
                break
        if best is None:
            o.hide_render = o.hide_viewport = True
            moved.append((o.name, None))
            continue
        o.location.x += best if along_x else 0.0
        o.location.y += 0.0 if along_x else best
        moved.append((o.name, round(best, 2)))
    return moved


def nudge(ob, d):
    """Moves every face of a lining `d` metres along its own normal (each face gets its own vertices first), so it no
    longer shares a plane with the wall or paint under it."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.split_edges(bm, edges=list(bm.edges))
    bm.normal_update()
    for f in bm.faces:
        n = f.normal.copy()
        for v in f.verts:
            v.co += n * d
    bm.to_mesh(ob.data)
    bm.free()


def coplanar_overlaps(objs, tol=0.0015, min_area=0.004):
    """Pairs of faces from different objects that lie in one plane (within `tol` m), face the same way and overlap by
    more than `min_area` m^2: the depth fights that show as flickering wedges. Vertical axis-aligned faces and floors
    only (all linings are). Returns {(object a, object b): overlapping m^2}."""
    import collections
    bins = collections.defaultdict(list)
    for o in objs:
        if o.type != 'MESH':
            continue
        M = o.matrix_world
        for p in o.data.polygons:
            n = (M.to_3x3() @ p.normal).normalized()
            ax = max(range(3), key=lambda i: abs(n[i]))
            if abs(n[ax]) < 0.999 or p.area < min_area:
                continue
            vs = [M @ o.data.vertices[i].co for i in p.vertices]
            d = sum(v[ax] for v in vs) / len(vs)
            others = [i for i in range(3) if i != ax]
            box = tuple((min(v[i] for v in vs), max(v[i] for v in vs)) for i in others)
            bins[(ax, n[ax] > 0, round(d / tol))].append((o.name, d, box))
    out = collections.Counter()
    for (ax, sgn, k), items in bins.items():
        near = items + bins.get((ax, sgn, k + 1), [])
        for i, (na, da, ba) in enumerate(items):
            for nb, db, bb in near[i + 1:]:
                if na == nb or abs(da - db) > tol:
                    continue
                w = min(ba[0][1], bb[0][1]) - max(ba[0][0], bb[0][0])
                h = min(ba[1][1], bb[1][1]) - max(ba[1][0], bb[1][0])
                if w > 0.01 and h > 0.01 and w * h > min_area:
                    out[tuple(sorted((na, nb)))] += w * h
    return dict(out)
