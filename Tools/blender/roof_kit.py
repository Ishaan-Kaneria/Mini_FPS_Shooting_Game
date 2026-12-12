"""The shared Kesar roof kit (Inspection v4 repair, his brief 2026-12-09, reference: the electronics shop's roof).

v3's tanks were plain prisms, the solar racks a slab, the drying lines a wire with two flat sheets. One module for
every roof of the set, replacing `water_tank`, `solar_rack` and `clothes_line` in place (same footprint and frame, so
the plan's clear roof paths stay clear); each household varies by a seed taken from its name: tank colour and type,
panel count and tilt, the drying stand's form and the garments on it.

- Water tank: a 1,000-litre ribbed polyethylene tank (black, blue or white), shoulder and dome, a screw lid with a grip,
  inlet with a float valve, outlet and overflow pipes, on a low brick plinth.
- Solar rack: one or two panels (cells drawn as a dark grid on a frame), an aluminium A-frame with diagonal bracing,
  feet plates, a junction box and its cable.
- Drying stand: two steel posts with T-arms and three nylon lines (or a folding aluminium stand); slot empties
  (LINESLOT_*) along the lines where a garment can hang.
- Garments (separate objects, `garments()`): shirt, kurta, towel, saree length, dupatta, child's frock, trousers. Each is
  a cloth sheet of its own outline with folds (a gathered wave across, a sag between the pegs), a hem band along the
  bottom, plastic pegs at the attachment points (PEG_*), and the top row of vertices in the vertex group "pin" (where
  Unity's cloth holds). Object origin = the attachment line's centre; the sheet hangs down -z and faces -y.

No collider changes: the plan's furniture boxes stay as they were.
"""
import math
import random

import bpy

import bath_kit as BK
from bath_kit import box, cyl, ring, strip, cap, tube
from interior_library import Mesh

TANKS = {'black': (0.06, 0.06, 0.07), 'blue': (0.10, 0.27, 0.55), 'white': (0.88, 0.88, 0.86)}
CLOTH = {'saffron': (0.88, 0.45, 0.08), 'indigo': (0.16, 0.20, 0.45), 'white': (0.92, 0.92, 0.88), 'green': (0.18, 0.48, 0.30),
         'pink': (0.86, 0.42, 0.55), 'maroon': (0.45, 0.08, 0.12), 'sky': (0.45, 0.66, 0.85), 'yellow': (0.92, 0.78, 0.20),
         'grey': (0.45, 0.46, 0.48)}


def _m(name, col, met=0.0, rough=0.7):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*col, 1)
    b.inputs['Metallic'].default_value = met
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*col, 1)
    m['kit'] = 1
    return m


def seed_of(name):
    return sum((i + 1) * ord(c) for i, c in enumerate(name)) % 100000


# ---------------------------------------------------------------------- water tank
def tank(seed, h=1.2):
    rng = random.Random(seed)
    col = rng.choice(list(TANKS))
    T = _m(f'KIT_tank_{col}', TANKS[col], 0.0, 0.55)
    B, Ch, P = _m('KIT_brick_plinth', (0.55, 0.24, 0.16), 0, 0.9), BK.mat('KIT_chrome'), _m('KIT_pvc_grey', (0.55, 0.56, 0.58), 0, 0.6)
    M = Mesh()
    box(M, B, -0.62, -0.62, 0.0, 0.62, 0.62, 0.12, skip=('bottom',))
    r, ribs, z0, zt = 0.56, rng.choice((14, 16, 18)), 0.12, 0.12 + h * 0.82
    n = ribs * 2
    def ribbed(z, rr):
        return [(rr * (1.0 if i % 2 == 0 else 0.93) * math.cos(2 * math.pi * i / n), rr * (1.0 if i % 2 == 0 else 0.93) * math.sin(2 * math.pi * i / n), z) for i in range(n)]   # v5: ribs read from the street
    rows = [ribbed(z0, r * 0.97), ribbed(z0 + 0.05, r)] + [ribbed(z0 + (zt - z0) * k / 4, r) for k in range(1, 5)]
    for A, Bb in zip(rows, rows[1:]):
        strip(M, T, A, Bb)
    for zb in (z0 + (zt - z0) * 0.33, z0 + (zt - z0) * 0.66):                 # two moulded hoops round the body
        hoop = [ribbed(zb - 0.025, r * 1.025), ribbed(zb + 0.025, r * 1.025)]
        strip(M, T, ribbed(zb - 0.035, r), hoop[0]); strip(M, T, hoop[0], hoop[1]); strip(M, T, hoop[1], ribbed(zb + 0.035, r))
    dome = [[(x * f, y * f, zt + (1 - f) * 0.35) for x, y, _ in rows[-1]] for f in (0.85, 0.55, 0.3)]
    for A, Bb in zip([rows[-1]] + dome, dome):
        strip(M, T, A, Bb)
    cap(M, T, dome[-1], True)
    lz = zt + (1 - 0.3) * 0.35
    cyl(M, T, 0, 0, lz - 0.01, lz + 0.05, 0.2, 16)                         # screw lid
    box(M, T, -0.12, -0.02, lz + 0.05, 0.12, 0.02, lz + 0.09)                # its grip
    a = rng.uniform(0, 2 * math.pi)
    ca, sa = math.cos(a), math.sin(a)
    tube(M, P, [(ca * 0.62, sa * 0.62, zt - 0.05), (ca * 0.5, sa * 0.5, zt - 0.05)], 0.025)              # inlet
    cyl(M, Ch, ca * 0.45, sa * 0.45, zt - 0.08, zt - 0.02, 0.03, 8)                                        # float valve body
    tube(M, P, [(-ca * 0.5, -sa * 0.5, 0.2), (-ca * 0.7, -sa * 0.7, 0.2), (-ca * 0.7, -sa * 0.7, 0.0)], 0.03)   # outlet
    tube(M, P, [(sa * 0.55, -ca * 0.55, zt - 0.15), (sa * 0.68, -ca * 0.68, zt - 0.2), (sa * 0.68, -ca * 0.68, 0.15)], 0.02)  # overflow
    return M, col


# ---------------------------------------------------------------------- air-water unit and AC condenser (v5: no blank boxes)
def awg(seed, w=0.8, d=0.8, h=1.4):
    """The 2300 roof air-water generator: a powder-coated cabinet on a steel stand, louvred intake sides, a round fan
    grille on top, a front service panel with a status light, and its pipe down to the roof."""
    rng = random.Random(seed)
    Cb = _m('KIT_awg_body', rng.choice(((0.78, 0.80, 0.80), (0.62, 0.66, 0.68), (0.85, 0.84, 0.78))), 0.1, 0.5)
    St, Dk, Ln = _m('KIT_steel_stand', (0.35, 0.36, 0.38), 0.7, 0.45), _m('KIT_grille_dark', (0.08, 0.09, 0.10), 0.3, 0.6), _m('KIT_led_teal', (0.1, 0.8, 0.75), 0, 0.3)
    P = _m('KIT_pvc_grey', (0.55, 0.56, 0.58), 0, 0.6)
    M = Mesh(); hx, hy = w / 2 - 0.02, d / 2 - 0.02
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(M, St, sx * hx - 0.03 * (sx > 0), sy * hy - 0.03 * (sy > 0), 0.0, sx * hx + 0.03 * (sx < 0), sy * hy + 0.03 * (sy < 0), 0.18)
    box(M, St, -hx, -hy, 0.15, hx, hy, 0.19)
    box(M, Cb, -hx, -hy, 0.19, hx, hy, h - 0.05)
    box(M, Cb, -hx - 0.015, -hy - 0.015, h - 0.05, hx + 0.015, hy + 0.015, h)                       # lid rim
    for k in range(9):                                                                              # louvres, both sides
        z = 0.35 + k * (h - 0.6) / 9
        for sx in (-1, 1):
            box(M, Dk, sx * hx - 0.01 * (sx < 0), -hy + 0.08, z, sx * hx + 0.012 * (sx > 0), hy - 0.08, z + 0.035)
    cyl(M, Dk, 0, 0, h, h + 0.04, min(hx, hy) * 0.78, 20)                                           # fan grille
    for k in (-1, 1):
        box(M, St, -min(hx, hy) * 0.78, k * 0.01 - 0.01, h + 0.04, min(hx, hy) * 0.78, k * 0.01 + 0.01, h + 0.05)   # guard bars
    cyl(M, St, 0, 0, h + 0.04, h + 0.07, 0.06, 12)                                                  # hub
    box(M, Cb, -hx + 0.08, -hy - 0.012, 0.35, hx - 0.08, -hy, h - 0.25)                             # service panel
    box(M, Ln, hx - 0.16, -hy - 0.02, h - 0.33, hx - 0.12, -hy - 0.012, h - 0.29)                   # status light
    tube(M, P, [(hx - 0.1, hy, 0.3), (hx - 0.1, hy + 0.12, 0.3), (hx - 0.1, hy + 0.12, 0.0)], 0.025)  # water out
    return M


def ac(seed, w=0.8, d=0.3, h=0.6):
    """Split-AC outdoor condenser: a white casing on wall brackets or feet, a round fan grille in front, fins at the
    side, the copper pipe pair with insulation."""
    rng = random.Random(seed)
    Cb, Dk = _m('KIT_ac_body', (0.90, 0.90, 0.88), 0.05, 0.45), _m('KIT_grille_dark', (0.08, 0.09, 0.10), 0.3, 0.6)
    St, Cu = _m('KIT_steel_stand', (0.35, 0.36, 0.38), 0.7, 0.45), _m('KIT_insulation', (0.15, 0.15, 0.16), 0, 0.9)
    M = Mesh(); hx, hy = w / 2, d / 2
    for sx in (-1, 1):
        box(M, St, sx * (hx - 0.12) - 0.02, -hy, 0.0, sx * (hx - 0.12) + 0.02, hy, 0.06)
    box(M, Cb, -hx, -hy, 0.06, hx, hy, h)
    fx = -hx + 0.08 + (h - 0.06) * 0.42
    cy_ = (0.06 + h) / 2
    r = (h - 0.06) * 0.40
    A = [(fx + r * math.cos(2 * math.pi * i / 20), -hy - 0.012, cy_ + r * math.sin(2 * math.pi * i / 20)) for i in range(20)]
    B = [(x, -hy, z) for x, _, z in A]
    strip(M, Dk, A, B)
    box(M, Dk, fx - r * 0.95, -hy - 0.006, cy_ - r * 0.95, fx + r * 0.95, -hy, cy_ + r * 0.95)            # the dark fan behind
    for k in range(-3, 4):                                                                          # grille bars
        box(M, Cb, fx - r, -hy - 0.016, cy_ + k * r / 3.5 - 0.004, fx + r, -hy - 0.012, cy_ + k * r / 3.5 + 0.004)
    for k in range(8):                                                                              # side fins
        z = 0.1 + k * (h - 0.16) / 8
        box(M, Dk, hx, -hy + 0.03, z, hx + 0.006, hy - 0.03, z + 0.02)
    tube(M, Cu, [(hx - 0.06, hy, 0.25), (hx - 0.06, hy + 0.06, 0.25), (hx - 0.06, hy + 0.06, h + 0.4)], 0.022)
    return M


# ---------------------------------------------------------------------- solar rack
def solar(seed, w=2.0, d=1.0):
    rng = random.Random(seed + 7)
    n = rng.choice((1, 2))
    tilt = math.radians(rng.choice((15, 20, 24)))
    Al, Pn, Gr, Jb = _m('KIT_alu', (0.70, 0.71, 0.72), 1.0, 0.35), _m('KIT_pv_cells', (0.05, 0.09, 0.20), 0.2, 0.15), \
        _m('KIT_pv_grid', (0.75, 0.77, 0.80), 1.0, 0.3), _m('KIT_junction', (0.85, 0.85, 0.82), 0, 0.5)
    M = Mesh()
    pw = w / n - 0.04
    depth = min(d - 0.1, 0.95)
    zlo = 0.35
    zhi = zlo + depth * math.sin(tilt)
    ylo, yhi = -depth * math.cos(tilt) / 2, depth * math.cos(tilt) / 2
    for k in range(n):
        x0 = -w / 2 + 0.02 + k * (pw + 0.04)
        def P(u, v, lift=0.0):                       # u across, v up the slope (0..1)
            return (x0 + u * pw, ylo + v * (yhi - ylo), zlo + v * (zhi - zlo) + lift)
        i = len(M.v)
        M.v += [P(0, 0, 0.03), P(1, 0, 0.03), P(1, 1, 0.03), P(0, 1, 0.03)]
        M.face([i, i + 1, i + 2, i + 3], Pn, [(0, 0), (1, 0), (1, 1), (0, 1)])
        i = len(M.v)                                  # the underside
        M.v += [P(0, 0, 0.0), P(0, 1, 0.0), P(1, 1, 0.0), P(1, 0, 0.0)]
        M.face([i, i + 1, i + 2, i + 3], Al, [(0, 0)] * 4)
        for u in [j / 6 for j in range(7)]:                               # cell grid lines
            i = len(M.v)
            M.v += [P(u - 0.004, 0, 0.032), P(u + 0.004, 0, 0.032), P(u + 0.004, 1, 0.032), P(u - 0.004, 1, 0.032)]
            M.face([i, i + 1, i + 2, i + 3], Gr, [(0, 0)] * 4)
        for v in [j / 10 for j in range(11)]:
            i = len(M.v)
            M.v += [P(0, v - 0.004, 0.032), P(1, v - 0.004, 0.032), P(1, v + 0.004, 0.032), P(0, v + 0.004, 0.032)]
            M.face([i, i + 1, i + 2, i + 3], Gr, [(0, 0)] * 4)
    # the A-frame: legs, rails, braces, feet
    for x in (-w / 2 + 0.05, 0.0, w / 2 - 0.05) if n == 2 else (-w / 2 + 0.05, w / 2 - 0.05):
        tube(M, Al, [(x, ylo, 0.0), (x, ylo, zlo)], 0.02, n=4)
        tube(M, Al, [(x, yhi, 0.0), (x, yhi, zhi)], 0.02, n=4)
        tube(M, Al, [(x, ylo, zlo), (x, yhi, zhi)], 0.018, n=4)
        tube(M, Al, [(x, ylo, 0.05), (x, yhi, zhi * 0.8)], 0.012, n=4)                              # diagonal brace
        box(M, Al, x - 0.06, ylo - 0.06, 0.0, x + 0.06, ylo + 0.06, 0.01, skip=('bottom',))
        box(M, Al, x - 0.06, yhi - 0.06, 0.0, x + 0.06, yhi + 0.06, 0.01, skip=('bottom',))
    box(M, Jb, -0.08, yhi - 0.02, zhi - 0.25, 0.08, yhi + 0.03, zhi - 0.1)
    tube(M, _m('KIT_cable', (0.04, 0.04, 0.04), 0, 0.7), [(0.0, yhi + 0.03, zhi - 0.2), (0.0, yhi + 0.1, 0.05), (0.4, yhi + 0.2, 0.02)], 0.008, n=4)
    return M, n, round(math.degrees(tilt))


# ---------------------------------------------------------------------- drying stand and its slots
def drying(seed, w=3.4, h=1.8):
    """Posts with T-arms and three lines (or a folding aluminium stand); returns (Mesh, slot list of (x, y, z))."""
    rng = random.Random(seed + 13)
    St, Ny = _m('KIT_steel_post', (0.35, 0.37, 0.38), 1.0, 0.45), _m('KIT_nylon', (0.90, 0.90, 0.88), 0, 0.6)
    M = Mesh()
    W = w / 2
    folding = rng.random() < 0.35
    lines = []
    if folding:
        W = min(W, 0.9)
        for x in (-W, W):
            tube(M, St, [(x, -0.3, 0.0), (x, 0.0, h * 0.62)], 0.012, n=4)
            tube(M, St, [(x, 0.3, 0.0), (x, 0.0, h * 0.62)], 0.012, n=4)
        for k, y in enumerate((-0.18, -0.06, 0.06, 0.18)):
            z = h * 0.62 - abs(y) * 0.6
            tube(M, St, [(-W, y, z), (W, y, z)], 0.006, n=4)
            lines.append((y, z))
    else:
        for x in (-W, W):
            cyl(M, St, x, 0, 0.0, h, 0.03, 8)
            box(M, St, x - 0.03, -0.22, h - 0.04, x + 0.03, 0.22, h, skip=())
            box(M, St, x - 0.12, -0.12, 0.0, x + 0.12, 0.12, 0.02, skip=('bottom',))
        for y in (-0.18, 0.0, 0.18):
            sag = 0.03
            pts = [(-W + 0.02 + (2 * W - 0.04) * k / 8, y, h - 0.03 - sag * math.sin(math.pi * k / 8)) for k in range(9)]
            tube(M, Ny, pts, 0.004, n=4)
            lines.append((y, h - 0.03 - sag * 0.6))
    slots = []
    for y, z in lines[:2] if folding else lines:
        span = 2 * W - 0.3
        k = max(2, int(span / 0.62))
        for i in range(k):
            slots.append((-W + 0.15 + span * (i + 0.5) / k, y, z))
    return M, slots, 'folding stand' if folding else 'posts and lines'


# ---------------------------------------------------------------------- garments
OUTLINES = {   # width at the top, length, and a shape note (sleeves etc. drawn by the outline function)
    'shirt': (0.55, 0.75), 'kurta': (0.6, 1.0), 'towel': (0.7, 0.55), 'saree': (1.1, 1.2), 'dupatta': (0.5, 1.1),
    'frock': (0.4, 0.55), 'trousers': (0.42, 0.95),
}


def _outline(kind, u, v, W):
    """Half-width (x extent) of the garment at height fraction v (0 top .. 1 hem) for the cloth column u."""
    if kind == 'shirt':
        return W * (1.35 if v < 0.28 else 1.0)          # sleeves near the top
    if kind == 'kurta':
        return W * (1.3 if v < 0.22 else 0.95 + 0.15 * v)
    if kind == 'frock':
        return W * (1.0 + 0.6 * v)
    if kind == 'trousers':
        return W
    return W


def garment(kind, colour, seed, stripe=False):
    """One garment sheet (Mesh) with folds and a hem band, and its peg positions (local x)."""
    rng = random.Random(seed)
    W, Lg = OUTLINES[kind]
    cols, rows = 10, 12
    C = _m(f'KIT_cloth_{colour}', CLOTH[colour], 0.0, 0.92)
    if stripe:
        import finish_textures as FT
        C = FT.material('laundry_stripe')
    Hm = _m(f'KIT_hem_{colour}', tuple(c * 0.72 for c in CLOTH[colour]), 0.0, 0.92)
    M = Mesh()
    amp, waves, sag = rng.uniform(0.012, 0.03), rng.choice((2, 3, 4)), rng.uniform(0.01, 0.03)
    grid = []
    for r in range(rows + 1):
        v = r / rows
        row = []
        for c in range(cols + 1):
            u = c / cols
            hw = _outline(kind, u, v, W / 2)
            x = (u - 0.5) * 2 * hw
            if kind == 'trousers' and v > 0.35:              # two legs: a narrow gap opens down the middle
                x += (0.035 * (v - 0.35) / 0.65) * (1 if u >= 0.5 else -1)
            z = -v * Lg - sag * math.sin(math.pi * u) * (1 - v)       # the sag between the pegs, easing out down the sheet
            y = amp * math.sin(waves * math.pi * u + rng.uniform(-0.2, 0.2)) * (0.4 + v) + 0.008 * math.sin(7 * math.pi * v)
            row.append((x, y, z))
        grid.append(row)
    base = len(M.v)
    for row in grid:
        M.v += row
    for r in range(rows):
        for c in range(cols):
            a = base + r * (cols + 1) + c
            mat = Hm if r == rows - 1 else C                       # the hem band: the last row, a shade darker
            f = [a, a + 1, a + cols + 2, a + cols + 1]
            M.face(f, mat, [(c / cols, 1 - r / rows), ((c + 1) / cols, 1 - r / rows), ((c + 1) / cols, 1 - (r + 1) / rows), (c / cols, 1 - (r + 1) / rows)])
            M.face(f[::-1], mat, [(c / cols, 1 - r / rows)] * 4)   # the back of the cloth (both sides render)
    pegs = [grid[0][1][0], grid[0][cols - 1][0]] + ([grid[0][cols // 2][0]] if W > 0.8 else [])
    return M, pegs, (cols + 1)


def peg_mesh(colour):
    P = _m(f'KIT_peg_{colour}', CLOTH.get(colour, (0.9, 0.3, 0.2)), 0.0, 0.5)
    M = Mesh()
    box(M, P, -0.008, -0.012, -0.045, 0.008, 0.012, 0.012, skip=())
    return M


def garments(seed, slots, max_n=6):
    """Which garments a household hangs and where: [(kind, colour, stripe, slot index)], at most one per slot, varied by
    the household seed."""
    rng = random.Random(seed + 29)
    kinds = ['shirt', 'kurta', 'towel', 'saree', 'dupatta', 'frock', 'trousers']
    n = min(max_n, len(slots), rng.randint(3, 6))
    used = sorted(rng.sample(range(len(slots)), n))
    out = []
    for k, si in enumerate(used):
        kind = rng.choice(kinds)
        out.append((kind, rng.choice(list(CLOTH)), kind in ('towel', 'dupatta') and rng.random() < 0.6, si))
    return out
