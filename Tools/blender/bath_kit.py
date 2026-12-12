"""The shared Kesar bathroom kit (Inspection v4 repair, his brief 2026-12-09, reference: B teacher, first floor, Bath 2).

v3's toilet, basin and shower set were one-material blocks that blended into the wall at eye height. This kit is one
module for every bathroom of the set (homes, shops, the bungalow copy), replacing `wc_western`, `basin_mirror_a` and
`shower_set_a` in place: same footprints, same local frame (the wall behind is +y; the shower set's wall is +x), so the
approved positions and colliders stay valid.

- Toilet: an elliptical ceramic pedestal and bowl with a rolled rim, a water surface, a cistern with a lid and a
  chrome flush button; the SEAT (ring) and LID are separate objects, each on a rear hinge empty (TSEAT_/TLID_, the
  hinge line is the empty's local x), so the walkthrough can raise and lower them.
- Basin: pedestal, a basin with an inner bowl and drain, a chrome pillar tap with spout and handle; the mirror cabinet.
- Shower and geyser: a chrome two-handle mixer, riser rail with slider, a round head with a face plate and a hose, an
  enamelled 15-litre geyser with a dial, a red indicator, inlet and outlet pipes with valves; bucket and mug.
- Floor drain: a square chrome grate with slots (its own object) in the wet corner.

Materials are few and shared (KIT_*): glossy ceramic, chrome (metallic), a satin seat, matte rubber and plastic,
enamel; Unity reads the surface response from these names. Tiles: finish_textures 'bath_jade', 'bath_pearl'
(walls, to 2.1 m) and 'washroom_floor' (floor), at real scale, applied by building_model / the bungalow copy.

`cost()` reports triangles and materials of one complete set (the number the report quotes once).
"""
import math

import bpy

from interior_library import Mesh

N = 20                                     # segments round an ellipse (lod0)

MATS = {  # name: (base colour, metallic, roughness)
    'KIT_ceramic': ((0.93, 0.93, 0.91), 0.0, 0.08),
    'KIT_seat': ((0.96, 0.96, 0.95), 0.0, 0.35),
    'KIT_chrome': ((0.82, 0.83, 0.85), 1.0, 0.10),
    'KIT_water': ((0.55, 0.66, 0.70), 0.0, 0.05),
    'KIT_rubber': ((0.05, 0.05, 0.05), 0.0, 0.85),
    'KIT_enamel': ((0.90, 0.88, 0.84), 0.0, 0.30),
    'KIT_lamp_red': ((0.85, 0.08, 0.06), 0.0, 0.40),
    'KIT_plastic_red': ((0.70, 0.09, 0.08), 0.0, 0.60),
    'KIT_plastic_green': ((0.10, 0.48, 0.26), 0.0, 0.60),
    'KIT_mirror': ((0.80, 0.84, 0.86), 1.0, 0.04),
    'KIT_paint_white': ((0.92, 0.91, 0.88), 0.0, 0.50),
    'KIT_hose': ((0.75, 0.76, 0.78), 1.0, 0.30),
}


def mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    col, met, rough = MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*col, 1.0)
    b.inputs['Metallic'].default_value = met
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*col, 1.0)
    m.metallic = met
    m.roughness = rough
    m['kit'] = 1
    return m


# ---------------------------------------------------------------------- tiny geometry helpers
def ring(cx, cy, z, rx, ry, n=N, a0=0.0, a1=2 * math.pi):
    full = abs(a1 - a0 - 2 * math.pi) < 1e-6
    k = n if full else n + 1
    return [(cx + rx * math.cos(a0 + (a1 - a0) * i / n), cy + ry * math.sin(a0 + (a1 - a0) * i / n), z) for i in range(k)], full


def strip(M, m, A, B, closed=True, flip=False):
    """Quads between two rings of the same count (A below/outside B)."""
    i0 = len(M.v)
    M.v += A + B
    n = len(A)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        f = [i0 + i, i0 + j, i0 + n + j, i0 + n + i]
        M.face(f[::-1] if flip else f, m, [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])


def cap(M, m, R, up=True):
    i0 = len(M.v)
    M.v += R
    c = (sum(p[0] for p in R) / len(R), sum(p[1] for p in R) / len(R), sum(p[2] for p in R) / len(R))
    M.v.append(c)
    n = len(R)
    for i in range(n):
        j = (i + 1) % n
        f = [i0 + i, i0 + j, i0 + n]
        M.face(f if up else f[::-1], m, [(0, 0), (1, 0), (0.5, 1)])


def box(M, m, x0, y0, z0, x1, y1, z1, skip=()):
    i = len(M.v)
    M.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    F = {'bottom': [0, 3, 2, 1], 'top': [4, 5, 6, 7], '-y': [0, 1, 5, 4], '+y': [2, 3, 7, 6], '-x': [3, 0, 4, 7], '+x': [1, 2, 6, 5]}
    for k, f in F.items():
        if k not in skip:
            M.face([i + a for a in f], m, [(0, 0), (1, 0), (1, 1), (0, 1)])


def tube(M, m, pts, r, n=8):
    """A round pipe along a polyline (world-aligned rings, good for straight runs and right-angle bends)."""
    import mathutils
    rings = []
    for k, p in enumerate(pts):
        a = mathutils.Vector(pts[max(k - 1, 0)]); b = mathutils.Vector(pts[min(k + 1, len(pts) - 1)])
        d = (b - a).normalized()
        u = d.orthogonal().normalized(); v = d.cross(u).normalized()
        rings.append([tuple(mathutils.Vector(p) + r * (math.cos(2 * math.pi * i / n) * u + math.sin(2 * math.pi * i / n) * v)) for i in range(n)])
    for A, B in zip(rings, rings[1:]):
        strip(M, m, A, B)


def cyl(M, m, cx, cy, z0, z1, r, n=12, top=True, bottom=False):
    A, _ = ring(cx, cy, z0, r, r, n); B, _ = ring(cx, cy, z1, r, r, n)
    strip(M, m, A, B)
    if top:
        cap(M, m, B, True)
    if bottom:
        cap(M, m, A, False)


def ycyl(M, m, cx, y0, y1, cz, r, n=12):
    """A cylinder lying along y (a knob or a pipe stub out of the wall)."""
    A = [(cx + r * math.cos(2 * math.pi * i / n), y0, cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    B = [(x, y1, z) for x, _, z in A]
    strip(M, m, A, B, flip=True)
    cap(M, m, A, False)


# ---------------------------------------------------------------------- the toilet
BOWL_Y = -0.08                     # bowl centre (the wall is at +y; footprint depth 0.65, half 0.325)
HINGE = (0.0, 0.155, 0.415)        # the seat and lid hinge line (local, along x)


def toilet():
    """Pedestal, bowl, rim, water, cistern; returns (body Mesh, seat Mesh, lid Mesh) in the toilet's frame; the seat
    and lid are given relative to the hinge (origin on the hinge line)."""
    C, W, Ch = mat('KIT_ceramic'), mat('KIT_water'), mat('KIT_chrome')
    M = Mesh()
    # pedestal: a waisted foot rising into the bowl
    prof = [(0.0, 0.115, 0.150, -0.02), (0.06, 0.105, 0.140, -0.03), (0.22, 0.120, 0.170, -0.05), (0.31, 0.165, 0.225, -0.07),
            (0.37, 0.180, 0.245, -0.08), (0.395, 0.182, 0.250, -0.08)]
    rings = [ring(0, cy, z, rx, ry)[0] for z, rx, ry, cy in prof]
    for A, B in zip(rings, rings[1:]):
        strip(M, C, A, B)
    # the rolled rim: outer top edge in to the inner lip
    lip_o = ring(0, BOWL_Y, 0.405, 0.176, 0.243)[0]
    lip_i = ring(0, BOWL_Y, 0.405, 0.150, 0.208)[0]
    strip(M, C, rings[-1], lip_o)
    strip(M, C, lip_i, lip_o, flip=True)              # flat rim top, facing up
    # inside the bowl: down to the water and the trap
    inner = [ring(0, BOWL_Y + dy, z, rx, ry)[0] for z, rx, ry, dy in ((0.395, 0.148, 0.205, 0.0), (0.35, 0.13, 0.17, 0.01), (0.30, 0.10, 0.12, 0.03))]
    strip(M, C, inner[0], lip_i, flip=True)
    for A, B in zip(inner[1:], inner):
        strip(M, C, A, B, flip=True)
    cap(M, W, ring(0, BOWL_Y + 0.03, 0.305, 0.10, 0.12)[0], True)
    # the back of the pan joining the cistern, and the cistern with its lid and flush button
    box(M, C, -0.12, 0.05, 0.0, 0.12, 0.30, 0.40, skip=('bottom',))
    box(M, C, -0.19, 0.155, 0.42, 0.19, 0.315, 0.78, skip=())
    box(M, C, -0.20, 0.145, 0.78, 0.20, 0.322, 0.805, skip=())
    cyl(M, Ch, 0.0, 0.235, 0.805, 0.812, 0.028, n=16)
    cyl(M, Ch, 0.0, 0.235, 0.812, 0.814, 0.012, n=8)
    # the hinge posts
    for x in (-0.075, 0.075):
        cyl(M, Ch, x, HINGE[1], 0.398, HINGE[2], 0.012, n=8)
    hx, hy, hz = HINGE
    seat = Mesh()
    S = mat('KIT_seat')
    top = [(x - hx, y - hy, z - hz) for x, y, z in ring(0, BOWL_Y, 0.425, 0.180, 0.248)[0]]
    topi = [(x - hx, y - hy, z - hz) for x, y, z in ring(0, BOWL_Y, 0.425, 0.115, 0.160)[0]]
    bot = [(x, y, z - 0.02) for x, y, z in top]
    boti = [(x, y, z - 0.02) for x, y, z in topi]
    strip(seat, S, topi, top, flip=True); strip(seat, S, bot, top); strip(seat, S, boti, topi, flip=True); strip(seat, S, boti, bot)
    for x in (-0.075, 0.075):                                   # the seat's hinge lugs
        box(seat, S, x - 0.02, -0.03, -0.012, x + 0.02, 0.01, 0.012)
    lid = Mesh()
    lt = [(x - hx, y - hy, z - hz) for x, y, z in ring(0, BOWL_Y - 0.005, 0.452, 0.178, 0.246)[0]]
    lb = [(x, y, z - 0.022) for x, y, z in lt]
    strip(lid, S, lb, lt)
    dome = [(x * 0.82, (y + hy - BOWL_Y) * 0.82 + BOWL_Y - hy, z + 0.008) for x, y, z in lt]
    strip(lid, S, lt, dome)
    cap(lid, S, dome, True)
    cap(lid, S, lb, False)
    for x in (-0.105, 0.105):
        box(lid, S, x - 0.018, -0.03, 0.012, x + 0.018, 0.012, 0.035)
    return M, seat, lid


# ---------------------------------------------------------------------- basin, shower, drain
def basin(width=0.5, depth=0.4, height=0.85):
    C, Ch, P, Mi = mat('KIT_ceramic'), mat('KIT_chrome'), mat('KIT_paint_white'), mat('KIT_mirror')
    M = Mesh(); hy = depth / 2
    cy = hy - 0.15
    prof = [(0.0, 0.10), (0.05, 0.075), (height - 0.22, 0.062), (height - 0.15, 0.10)]
    rings = [ring(0, cy, z, r, r * 0.85, 16)[0] for z, r in prof]
    for A, B in zip(rings, rings[1:]):
        strip(M, C, A, B)
    # the basin: a rounded slab with the bowl sunk into it
    o_b = ring(0, 0.0, height - 0.17, width / 2 - 0.02, depth / 2 - 0.02)[0]
    o_t = ring(0, 0.0, height, width / 2, depth / 2)[0]
    i_t = ring(0, -0.02, height, width / 2 - 0.05, depth / 2 - 0.08)[0]
    i_m = ring(0, -0.02, height - 0.08, width / 2 - 0.09, depth / 2 - 0.12)[0]
    i_b = ring(0, -0.02, height - 0.12, 0.05, 0.04)[0]
    strip(M, C, o_b, o_t); cap(M, C, o_b, False)
    strip(M, C, i_t, o_t, flip=True)
    strip(M, C, i_m, i_t, flip=True); strip(M, C, i_b, i_m, flip=True)
    cap(M, Ch, ring(0, -0.02, height - 0.118, 0.022, 0.022, 10)[0], True)          # drain
    # pillar tap: a base, a column, a spout reaching over the bowl and a lever
    cyl(M, Ch, 0, hy - 0.06, height, height + 0.02, 0.028, 12)
    cyl(M, Ch, 0, hy - 0.06, height + 0.02, height + 0.15, 0.016, 12)
    tube(M, Ch, [(0, hy - 0.06, height + 0.14), (0, hy - 0.14, height + 0.15), (0, hy - 0.17, height + 0.12)], 0.011)
    box(M, Ch, -0.008, hy - 0.06, height + 0.15, 0.008, hy - 0.01, height + 0.165)
    # the mirror cabinet above
    box(M, P, -width / 2 - 0.025, hy - 0.12, height + 0.35, width / 2 + 0.025, hy, height + 0.95)
    i = len(M.v)
    M.v += [(-width / 2 + 0.02, hy - 0.125, height + 0.4), (width / 2 - 0.02, hy - 0.125, height + 0.4),     # 5 mm proud (v5)
            (width / 2 - 0.02, hy - 0.125, height + 0.9), (-width / 2 + 0.02, hy - 0.125, height + 0.9)]
    M.face([i, i + 1, i + 2, i + 3], Mi, [(0, 0), (1, 0), (1, 1), (0, 1)])
    box(M, C, -width / 2 + 0.02, hy - 0.2, height + 0.29, width / 2 - 0.02, hy - 0.06, height + 0.305)   # glass shelf
    cyl(M, mat('KIT_plastic_green'), 0.17, hy - 0.14, height + 0.305, height + 0.4, 0.03, 10)            # tumbler
    return M


def shower(width=0.9, depth=0.9):
    Ch, E, H = mat('KIT_chrome'), mat('KIT_enamel'), mat('KIT_hose')
    M = Mesh(); hx, hy = width / 2, depth / 2
    wx = hx                                              # the +x wall face
    # mixer: body, two handles, a spout
    box(M, Ch, wx - 0.05, -0.08, 0.97, wx, 0.08, 1.03)
    for y in (-0.06, 0.06):
        cyl(M, Ch, wx - 0.07, y, 1.03, 1.06, 0.02, 10)
        box(M, Ch, wx - 0.085, y - 0.035, 1.055, wx - 0.055, y + 0.035, 1.065)
    tube(M, Ch, [(wx - 0.05, 0.0, 0.98), (wx - 0.14, 0.0, 0.97), (wx - 0.16, 0.0, 0.94)], 0.012)
    # riser rail with a slider, the head on a hose
    cyl(M, Ch, wx - 0.03, 0.14, 1.1, 2.0, 0.011, 8, top=True, bottom=True)
    box(M, Ch, wx - 0.06, 0.12, 1.62, wx - 0.015, 0.16, 1.68)
    tube(M, Ch, [(wx - 0.03, 0.14, 2.0), (wx - 0.18, 0.14, 2.02), (wx - 0.24, 0.14, 1.98)], 0.012)
    head = ring(wx - 0.26, 0.14, 1.97, 0.09, 0.09, 20)[0]
    face = [(x, y, z - 0.025) for x, y, z in head]
    strip(M, Ch, face, head); cap(M, Ch, head, True); cap(M, mat('KIT_rubber'), face, False)
    tube(M, H, [(wx - 0.05, 0.0, 0.97), (wx - 0.2, 0.05, 0.8), (wx - 0.3, 0.12, 1.0), (wx - 0.06, 0.14, 1.65)], 0.008, n=6)
    # the geyser (15 L) high on the wall, pipes down to the mixer with valves
    gy = -hy + 0.32
    A = [(wx - 0.19 + 0.17 * math.cos(2 * math.pi * i / 16), gy + 0.17 * math.sin(2 * math.pi * i / 16), 1.55) for i in range(16)]
    B = [(x, y, 2.05) for x, y, z in A]
    strip(M, E, A, B); cap(M, E, B, True)
    lo = [(wx - 0.19 + 0.12 * math.cos(2 * math.pi * i / 16), gy + 0.12 * math.sin(2 * math.pi * i / 16), 1.48) for i in range(16)]
    strip(M, E, lo, A); cap(M, E, lo, False)
    box(M, Ch, wx - 0.37, gy - 0.03, 1.76, wx - 0.355, gy + 0.03, 1.82)
    box(M, mat('KIT_lamp_red'), wx - 0.365, gy + 0.06, 1.88, wx - 0.355, gy + 0.08, 1.9)
    for dy in (-0.05, 0.05):
        tube(M, Ch, [(wx - 0.19, gy + dy, 1.48), (wx - 0.19, gy + dy, 1.40), (wx - 0.03, gy + dy, 1.40),
                     (wx - 0.03, -0.06 if dy < 0 else 0.06, 1.12), (wx - 0.03, -0.06 if dy < 0 else 0.06, 1.03)], 0.01, n=6)
        box(M, Ch, wx - 0.06, gy + dy - 0.015, 1.36, wx - 0.0, gy + dy + 0.015, 1.44)
    # bucket and mug (the Indian bathroom's own)
    R = mat('KIT_plastic_red')
    b0 = ring(wx - 0.3, -0.1, 0.0, 0.13, 0.13, 16)[0]; b1 = ring(wx - 0.3, -0.1, 0.3, 0.155, 0.155, 16)[0]
    bi = ring(wx - 0.3, -0.1, 0.3, 0.14, 0.14, 16)[0]; bb = ring(wx - 0.3, -0.1, 0.05, 0.12, 0.12, 16)[0]
    strip(M, R, b0, b1); strip(M, R, bi, b1, flip=True); strip(M, R, bb, bi, flip=True); cap(M, R, bb, True)
    cyl(M, mat('KIT_plastic_green'), wx - 0.55, 0.05, 0.0, 0.12, 0.065, 12)
    return M


def drain():
    Ch, Ru = mat('KIT_chrome'), mat('KIT_rubber')
    M = Mesh()
    box(M, Ch, -0.075, -0.075, 0.0, 0.075, 0.075, 0.006, skip=('bottom',))
    for k in range(5):
        y = -0.05 + k * 0.025
        box(M, Ru, -0.05, y - 0.005, 0.006, 0.05, y + 0.005, 0.0062, skip=('bottom',))
    return M


def cost():
    """Triangles and materials of one complete set (toilet with seat and lid, basin, shower with geyser, drain)."""
    b, s, l = toilet()
    parts = dict(toilet=b, seat=s, lid=l, basin=basin(), shower=shower(), drain=drain())
    tris = {k: m.tris() for k, m in parts.items()}
    mats = sorted({m.name for p in parts.values() for m in p.slots})
    return dict(tris=tris, total_tris=sum(tris.values()), materials=mats, n_materials=len(mats))
