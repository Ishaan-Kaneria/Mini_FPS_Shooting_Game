"""Kesar library, street and yard items (v6, his brief 2026-12-12: every low-poly blockout becomes a library model).

The plans' site, utility and shop-floor placeholders that had no library model yet: the street's bicycles, wheelie bins,
handcarts, the pol's chabutro and hand pump, the chawl's tap stand and sleeping mats, the meter board and voice box on
the walls, the EV charge post, the sump lid, the tactile strip, garden shrubs, grain sack stacks, plain steel shelving
and the arcade's spice stand.

Same footprint as each plan type's BOX (building_layout.FURNITURE), so every approved position and collider stays valid.
Conventions as the other library modules: origin at the bottom centre (a wall item: its bottom centre on the wall),
back toward +y, front toward -y, LOD0 and LOD1 from the same parameters, tints on the shared masters only, a budget, a
box and a physics entry. Registered into the shop and set modules (imported at the end of interior_library_shop.py).
"""
import math
import random

import interior_library as IL
import interior_library_set as S
import interior_library_shop as P
from interior_library import Mesh, block, lathe
from interior_library_set import tint, wood, box, cyl, _lo

S.TINTS.update({
    'bin_green': ((0.20, 0.42, 0.24), 'wear', 0.10), 'bin_blue': ((0.16, 0.30, 0.55), 'wear', 0.10),
    'concrete': ((0.62, 0.61, 0.58), 'grain', 0.25), 'cast_iron': ((0.18, 0.20, 0.20), 'wear', 0.20),
    'tactile_yellow': ((0.90, 0.72, 0.12), 'grain', 0.15), 'leaf_green': ((0.24, 0.42, 0.18), 'weave', 0.30),
    'leaf_dark': ((0.15, 0.30, 0.12), 'weave', 0.30), 'mattress_blue': ((0.30, 0.38, 0.55), 'weave', 0.25),
    'spice_red': ((0.70, 0.16, 0.08), 'grain', 0.30), 'spice_turmeric': ((0.88, 0.66, 0.10), 'grain', 0.30),
    'spice_green': ((0.38, 0.46, 0.20), 'grain', 0.30), 'spice_brown': ((0.45, 0.26, 0.12), 'grain', 0.30),
})


def _bar(M, mat, p0, p1, r=0.012):
    """A square tube between two points (a frame member): four faces, open ends."""
    (x0, y0, z0), (x1, y1, z1) = p0, p1
    d = (x1 - x0, y1 - y0, z1 - z0); L = math.sqrt(sum(c * c for c in d)) or 1e-6
    u = (d[0] / L, d[1] / L, d[2] / L)
    a = (0.0, 0.0, 1.0) if abs(u[2]) < 0.9 else (1.0, 0.0, 0.0)
    n1 = (u[1] * a[2] - u[2] * a[1], u[2] * a[0] - u[0] * a[2], u[0] * a[1] - u[1] * a[0])
    l1 = math.sqrt(sum(c * c for c in n1)); n1 = tuple(c / l1 * r for c in n1)
    n2 = (u[1] * n1[2] - u[2] * n1[1], u[2] * n1[0] - u[0] * n1[2], u[0] * n1[1] - u[1] * n1[0])
    i = len(M.v)
    for p in (p0, p1):
        for s1, s2 in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            M.v.append(tuple(p[k] + s1 * n1[k] + s2 * n2[k] for k in range(3)))
    for k in range(4):
        a0, a1 = i + k, i + (k + 1) % 4
        M.face([a0, a1, a1 + 4, a0 + 4], mat, [(0, 0), (1, 0), (1, L), (0, L)])


def _wheel(M, mat, cx, cy, cz, r, w=0.03, n=12, spokes=None):
    """A wheel in the x-z plane (axle along y): a square-section tyre ring, optional spokes to a hub."""
    i = len(M.v); t = 0.025
    for k in range(n):
        a = 2 * math.pi * k / n
        for rr, yy in ((r, -w / 2), (r, w / 2), (r - t, w / 2), (r - t, -w / 2)):
            M.v.append((cx + rr * math.cos(a), cy + yy, cz + rr * math.sin(a)))
    for k in range(n):
        b0, b1 = i + 4 * k, i + 4 * ((k + 1) % n)
        for q in range(4):
            M.face([b0 + q, b1 + q, b1 + (q + 1) % 4, b0 + (q + 1) % 4], mat, [(0, 0), (1, 0), (1, 1), (0, 1)])
    if spokes:
        for k in range(spokes):
            a = 2 * math.pi * k / spokes
            _bar(M, tint('steel'), (cx, cy, cz), (cx + (r - t) * math.cos(a), cy, cz + (r - t) * math.sin(a)), 0.004)


def bicycle(width=1.7, depth=0.5, height=1.0, colour='sign_red', lod='lod0'):
    """A roadster bicycle on its side stand: two spoked wheels, a diamond frame, saddle, handlebar and a rear carrier."""
    M = Mesh(); fr = tint(colour, 0.3); rub = tint('black_rubber'); st = tint('steel', 0.3)
    r = 0.34; xb, xf = -0.55, 0.55; zc = r
    for x in (xb, xf):
        _wheel(M, rub, x, 0.0, zc, r, spokes=8 if _lo(lod) else None)
    seat, head, bb = (-0.18, 0.0, 0.88), (0.38, 0.0, 0.92), (-0.05, 0.0, 0.32)
    for p0, p1 in ((bb, seat), (seat, head), (bb, head), (bb, (xb, 0.0, zc)), (seat, (xb, 0.0, zc)), (head, (xf, 0.0, zc))):
        _bar(M, fr, p0, p1, 0.015)
    block(M, tint('black_rubber'), (-0.2, 0.0, 0.88), (0.24, 0.12, 0.06), r=0.03, vseg=1)
    _bar(M, st, (0.36, -0.25, 1.0), (0.36, 0.25, 1.0), 0.012)
    _bar(M, st, head, (0.36, 0.0, 1.0), 0.012)
    box(M, st, (xb - 0.2, -0.09, 0.78, xb + 0.2, 0.09, 0.8))
    _bar(M, st, (-0.3, 0.0, 0.35), (-0.36, 0.12, 0.0), 0.008)                     # side stand
    return M


def bins_pair(width=1.0, depth=0.5, height=1.0, lod='lod0'):
    """Two wheelie bins side by side, wet (green) and dry (blue), lids shut, wheels at the back."""
    M = Mesh(); W = width / 2
    for k, col in enumerate(('bin_green', 'bin_blue')):
        cx = -W / 2 + k * W; c = tint(col, 0.2)
        block(M, c, (cx, 0.0, 0.05), (W - 0.06, depth - 0.06, height - 0.12), r=0.03, vseg=1, taper=0.9)
        block(M, c, (cx, 0.0, height - 0.07), (W - 0.03, depth - 0.02, 0.05), r=0.02, vseg=1)
        box(M, tint('black_rubber'), (cx - W / 2 + 0.05, depth / 2 - 0.02, height - 0.12, cx + W / 2 - 0.05, depth / 2 + 0.01, height - 0.09))
        for s in (-1, 1):
            cyl(M, tint('black_rubber'), cx + s * (W / 2 - 0.08), depth / 2 - 0.06, 0.0, 0.1, 0.05, sides=6)
    return M


def chabutro(width=1.0, depth=1.0, height=2.6, lod='lod0'):
    """The pol's chabutro (bird feeder): a stepped stone base, a slender carved column and an octagonal feeding
    platform with a small domed canopy."""
    M = Mesh(); s = 8; stn = tint('kota_stone', 0.3); pl = IL.fl('plaster_ochre')
    lathe(M, stn, (0, 0, 0), [(width / 2, 0.0), (width / 2, 0.3), (width * 0.36, 0.3), (width * 0.36, 0.5)], sides=s)
    lathe(M, pl, (0, 0, 0.5), [(0.09, 0.0), (0.07, 0.6), (0.08, 1.1), (0.07, 1.6)], sides=s)
    lathe(M, stn, (0, 0, 2.1), [(0.1, 0.0), (0.45, 0.05), (0.45, 0.12), (0.0, 0.12)], sides=s)
    lathe(M, pl, (0, 0, 2.22), [(0.08, 0.0), (0.08, 0.1), (0.3, 0.14), (0.18, 0.3), (0.0, 0.38)], sides=s)
    if _lo(lod):
        for k in range(4):
            a = k * math.pi / 2 + 0.4
            cyl(M, tint('wheat'), 0.3 * math.cos(a), 0.3 * math.sin(a), 2.22, 2.25, 0.06, sides=5)
    return M


def hand_pump(width=0.4, depth=0.6, height=1.0, lod='lod0'):
    """A cast-iron India-Mark hand pump on a concrete apron: the barrel, the spout to the front, the lever behind."""
    M = Mesh(); ci = tint('cast_iron'); s = 10 if _lo(lod) else 6
    box(M, tint('concrete', 0.4), (-width / 2, -depth / 2, 0.0, width / 2, depth / 2, 0.08))
    lathe(M, ci, (0, 0.05, 0.08), [(0.07, 0.0), (0.06, 0.05), (0.06, 0.72), (0.07, 0.76), (0.0, 0.8)], sides=s)
    _bar(M, ci, (0.0, 0.0, 0.62), (0.0, -0.26, 0.58), 0.025)
    _bar(M, ci, (0.0, -0.26, 0.58), (0.0, -0.28, 0.5), 0.02)
    _bar(M, ci, (0.0, 0.05, 0.86), (0.0, 0.29, 0.98), 0.018)
    return M


def handcart(width=1.6, depth=0.8, height=0.9, lod='lod0'):
    """The hath-gaadi: a timber bed on two big spoked wheels, two pull handles at the front and a rest leg."""
    M = Mesh(); wd = wood('mango_natural', 0.5); st = tint('steel_dark', 0.4)
    r = 0.33
    box(M, wd, (-0.65, -depth / 2, 0.62, 0.55, depth / 2, 0.68))
    for k in range(3 if _lo(lod) else 1):
        x = -0.6 + k * 0.5
        box(M, wd, (x, -depth / 2, 0.68, x + 0.05, depth / 2, 0.7))
    for y in (-depth / 2 + 0.02, depth / 2 - 0.02):
        _wheel(M, tint('black_rubber'), -0.1, y, r, r, w=0.04, spokes=8 if _lo(lod) else None)
        _bar(M, wd, (0.55, y * 0.8, 0.65), (width / 2, y * 0.7, 0.85), 0.02)
    _bar(M, st, (-0.1, -depth / 2, r), (-0.1, depth / 2, r), 0.015)
    _bar(M, wd, (-0.6, 0.0, 0.62), (-0.6, 0.0, 0.0), 0.02)
    return M


def meter_board(width=0.6, depth=0.15, height=0.8, lod='lod0'):
    """The service meter board on the wall: a grey steel enclosure with two smart meters behind a window, the main
    switch, and the incoming conduit going up. Origin: its bottom centre on the wall (back at +y)."""
    M = Mesh(); W, D = width / 2, depth
    box(M, tint('almirah_grey', 0.3), (-W, -D, 0.0, W, 0.0, height), skip=('+y',))
    for k in range(2):
        x = -W + 0.08 + k * 0.26
        box(M, tint('plastic_white'), (x, -D - 0.005, 0.38, x + 0.18, -D, 0.62), skip=('+y',))
        box(M, tint('screen_teal'), (x + 0.04, -D - 0.008, 0.52, x + 0.14, -D - 0.005, 0.57), skip=('+y',))
    box(M, tint('black_rubber'), (-0.08, -D - 0.03, 0.12, 0.08, -D, 0.24), skip=('+y',))
    cyl(M, tint('steel_dark'), W - 0.08, -0.05, height, height + 0.6, 0.02, sides=6)
    return M


def sack_stack(width=1.0, depth=0.7, height=0.9, colour='sack_jute', lod='lod0'):
    """Grain sacks stacked three high (two, two, one), each a soft stitched block slumped a little."""
    M = Mesh(); rng = random.Random(77); c = tint(colour, 0.4)
    h = height / 3
    rows = [(0.0, (-width / 4, width / 4)), (h, (-width / 4, width / 4)), (2 * h, (0.0,))]
    for z, xs in rows:
        for x in xs:
            block(M, c, (x + rng.uniform(-0.02, 0.02), rng.uniform(-0.03, 0.03), z), (width / 2 - 0.02, depth - 0.04, h),
                  r=0.08, vseg=2 if _lo(lod) else 1, puff=0.03, wrinkle=0.01 if _lo(lod) else 0.0, seed=int(z * 10 + x * 10 + 50))
    return M


def shrub(width=0.9, depth=0.9, height=0.9, lod='lod0'):
    """A garden shrub (hibiscus or ixora): soft leaf clumps around a short stem, one darker inner clump."""
    M = Mesh(); rng = random.Random(31)
    cyl(M, tint('tea_brown'), 0, 0, 0.0, 0.2, 0.03, sides=5)
    n = 5 if _lo(lod) else 3
    for k in range(n):
        a = 2 * math.pi * k / n + rng.uniform(-0.3, 0.3)
        rr = width * 0.22
        sz = width * rng.uniform(0.42, 0.55)
        block(M, tint('leaf_green' if k % 2 else 'leaf_dark'), (rr * math.cos(a), rr * math.sin(a), 0.12 + rng.uniform(0, 0.1)),
              (sz, sz, height * rng.uniform(0.6, 0.85)), r=sz / 2.2, vseg=2 if _lo(lod) else 1, puff=0.05, seed=k)
    return M


def sump_lid(width=0.8, depth=0.8, height=0.03, lod='lod0'):
    """The underground water tank's lid in the paving: a steel frame, a chequered cover and a lifting ring."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('steel_dark', 0.5), (-W, -D, 0.0, W, D, height * 0.6))
    box(M, tint('steel', 0.5), (-W + 0.04, -D + 0.04, height * 0.6, W - 0.04, D - 0.04, height))
    if _lo(lod):
        for k in range(5):
            y = -D + 0.12 + k * (depth - 0.24) / 4
            box(M, tint('steel_dark', 0.5), (-W + 0.08, y - 0.005, height, W - 0.08, y + 0.005, height + 0.004))
    return M


def tactile_strip(width=0.4, depth=5.0, height=0.01, lod='lod0'):
    """The footway's tactile guide strip (hearing and sight first): yellow tiles with raised guiding bars along it."""
    M = Mesh(); W, D = width / 2, depth / 2; y_ = tint('tactile_yellow', 0.3)
    box(M, y_, (-W, -D, 0.0, W, D, height * 0.5))
    for k in range(4):
        x = -W + 0.06 + k * (width - 0.12) / 3
        box(M, y_, (x - 0.012, -D + 0.02, height * 0.5, x + 0.012, D - 0.02, height))
    return M


def tap_stand(width=1.6, depth=0.4, height=0.9, lod='lod0'):
    """The chawl's common tap: a concrete trough with a drain, a galvanised riser and two brass taps."""
    M = Mesh(); W, D = width / 2, depth / 2; cn = tint('concrete', 0.5)
    box(M, cn, (-W, -D, 0.0, W, D, 0.08))
    box(M, cn, (-W, -D, 0.08, W, -D + 0.06, 0.25)); box(M, cn, (-W, D - 0.06, 0.08, W, D, 0.25))
    box(M, cn, (-W, -D, 0.08, -W + 0.06, D, 0.25)); box(M, cn, (W - 0.06, -D, 0.08, W, D, 0.25))
    cyl(M, tint('steel', 0.4), 0, D - 0.08, 0.08, height, 0.025, sides=6)
    for s in (-1, 1):
        _bar(M, tint('steel', 0.4), (0, D - 0.08, height - 0.1), (s * 0.35, D - 0.08, height - 0.1), 0.02)
        _bar(M, tint('brass'), (s * 0.35, D - 0.08, height - 0.1), (s * 0.35, D - 0.2, height - 0.16), 0.015)
    return M


def mat_bed(width=1.0, depth=1.9, height=0.1, colour='mattress_blue', lod='lod0'):
    """A cotton gadla (floor mattress) rolled out for the night, a pillow at the head and a folded sheet at the foot."""
    M = Mesh()
    block(M, tint(colour, 0.3), (0, 0, 0), (width, depth, height * 0.8), r=0.04, vseg=1, puff=0.01)
    block(M, tint('enamel_white', 0.2), (0, depth / 2 - 0.22, height * 0.8), (width * 0.6, 0.3, 0.08), r=0.04, vseg=1, puff=0.02)
    block(M, IL.material('fabric', 'cotton_beige'), (0, -depth / 2 + 0.25, height * 0.8), (width * 0.9, 0.3, 0.05), r=0.02, vseg=1)
    return M


def shelves_steel(width=1.0, depth=0.4, height=2.0, shelves=5, lod='lod0'):
    """A slotted-angle steel rack (store room, back of a shop): four angle posts, five shelves, a few cartons and
    tins on it."""
    M = Mesh(); W, D = width / 2, depth / 2; st = tint('almirah_grey', 0.3); rng = random.Random(12)
    for x in (-W, W - 0.035):
        for y in (-D, D - 0.035):
            box(M, st, (x, y, 0.0, x + 0.035, y + 0.035, height), skip=('bottom',))
    for k in range(shelves):
        z = 0.1 + k * (height - 0.15) / (shelves - 1)
        box(M, st, (-W, -D, z - 0.015, W, D, z))
        if _lo(lod) and k < shelves - 1:
            x = -W + 0.05
            while x < W - 0.2:
                w = rng.uniform(0.18, 0.3)
                box(M, tint(rng.choice(['sack_jute', 'pack_white', 'tin_red', 'plastic_blue'])), (x, -D + 0.05, z, x + w, D - 0.05, z + rng.uniform(0.12, 0.25)))
                x += w + 0.04
    return M


def spice_display(width=1.2, depth=0.6, height=0.8, lod='lod0'):
    """The spice seller's tiered stand: three wooden steps, each with steel trays heaped in cones of chilli, turmeric,
    coriander and garam masala."""
    M = Mesh(); W, D = width / 2, depth / 2; wd = wood('sheesham_teak', 0.4)
    cols = ['spice_red', 'spice_turmeric', 'spice_green', 'spice_brown']
    for t in range(3):
        z = 0.35 + t * 0.15; y0 = -D + t * depth / 3
        box(M, wd, (-W, y0, 0.0, W, D, z))
        n = 4
        for j in range(n):
            cx = -W + (j + 0.5) * width / n; cy = y0 + depth / 6
            cyl(M, tint('steel'), cx, cy, z, z + 0.02, 0.11, sides=8 if _lo(lod) else 6)
            lathe(M, tint(cols[(j + t) % 4]), (cx, cy, z + 0.02), [(0.1, 0.0), (0.0, 0.09)], sides=8 if _lo(lod) else 5)
    return M


def voice_box(width=0.25, depth=0.15, height=0.35, lod='lod0'):
    """The street voice box by the door (hearing first: it announces the address and answers callers): a rounded
    grey body, a fabric speaker grille, a teal listening ring and a call button. Origin: its bottom centre on the wall."""
    M = Mesh(); W = width / 2
    block(M, tint('almirah_grey', 0.2), (0, -depth / 2, 0.0), (width, depth, height), r=0.03, vseg=1)
    box(M, IL.material('fabric', 'cotton_grey'), (-W + 0.03, -depth - 0.003, 0.14, W - 0.03, -depth, height - 0.04), skip=('+y',))
    box(M, tint('screen_teal'), (-0.03, -depth - 0.006, 0.06, 0.03, -depth, 0.1), skip=('+y',))   # listening light
    return M


def charge_post(width=0.3, depth=0.25, height=1.3, lod='lod0'):
    """A scooter and car charge post at the gate: a rounded pillar, a small status screen, a coiled cable on its
    holster and a concrete footing."""
    M = Mesh()
    box(M, tint('concrete', 0.3), (-width / 2, -depth / 2, 0.0, width / 2, depth / 2, 0.08))
    block(M, tint('plastic_white', 0.1), (0, 0, 0.08), (width - 0.06, depth - 0.06, height - 0.08), r=0.05, vseg=1)
    box(M, tint('screen_teal'), (-0.06, -depth / 2 + 0.025, height - 0.35, 0.06, -depth / 2 + 0.03, height - 0.22), skip=('+y',))
    if _lo(lod):
        for k in range(3):
            lathe(M, tint('black_rubber'), (0.0, -depth / 2 + 0.01, height - 0.6 - k * 0.05),
                  [(0.08, 0.0), (0.08, 0.02)], sides=8)
    box(M, tint('black_rubber'), (-0.03, -depth / 2 - 0.02, height - 0.5, 0.03, -depth / 2 + 0.03, height - 0.42))
    return M


def sign_board_civic(width=3.0, depth=0.08, height=0.6, panel='sign_blue', lod='lod0'):
    """A civic name board standing in the forecourt planting: a low stone plinth, a blue panel with a white rule along
    its top (the station's lettering is on the fascia and the pylon; this board keeps the colour and the shape)."""
    M = Mesh(); W, D = width / 2, max(depth, 0.08) / 2
    box(M, tint('kota_stone', 0.3), (-W, -D - 0.06, 0.0, W, D + 0.06, height * 0.3))
    box(M, tint(panel, 0.1), (-W + 0.05, -D, height * 0.3, W - 0.05, D, height))
    box(M, tint('sign_white'), (-W + 0.1, -D - 0.004, height - 0.1, W - 0.1, -D, height - 0.07), skip=('+y',))
    return M


def solar_canopy(width=6.8, depth=5.6, height=2.6, lod='lod0'):
    """A roof solar canopy (shade for the plant and the drone crew): six steel posts, two beams, and a field of
    panels tilted 10 degrees to the south in rows."""
    M = Mesh(); W, D = width / 2, depth / 2; st = tint('steel_dark', 0.3); pv = IL.fl('screen')
    for x in (-W + 0.1, 0.0, W - 0.1):
        for y in (-D + 0.1, D - 0.1):
            hh = height - 0.25 + (0.25 if y > 0 else 0.0)
            box(M, st, (x - 0.05, y - 0.05, 0.0, x + 0.05, y + 0.05, hh), skip=('bottom',))
    for y, hh in ((-D + 0.1, height - 0.25), (D - 0.1, height)):
        box(M, st, (-W, y - 0.06, hh - 0.12, W, y + 0.06, hh))
    rows = 4 if _lo(lod) else 1
    for k in range(rows):
        y0 = -D + k * depth / rows; y1 = y0 + depth / rows - 0.04
        z0 = height - 0.25 + 0.25 * (y0 + D) / depth; z1 = height - 0.25 + 0.25 * (y1 + D) / depth
        i = len(M.v)
        M.v += [(-W, y0, z0 + 0.01), (W, y0, z0 + 0.01), (W, y1, z1 + 0.01), (-W, y1, z1 + 0.01)]
        M.face([i, i + 1, i + 2, i + 3], pv, [(0, 0), (1, 0), (1, 1), (0, 1)])
        M.face([i + 3, i + 2, i + 1, i], st, [(0, 0), (1, 0), (1, 1), (0, 1)])           # the frame underneath
    return M


OUTDOOR = dict(bicycle=bicycle, bins_pair=bins_pair, chabutro=chabutro, hand_pump=hand_pump, handcart=handcart,
               meter_board=meter_board, sack_stack=sack_stack, shrub=shrub, sump_lid=sump_lid, tactile_strip=tactile_strip,
               tap_stand=tap_stand, mat_bed=mat_bed, shelves_steel=shelves_steel, spice_display=spice_display,
               voice_box=voice_box, charge_post=charge_post, sign_board_civic=sign_board_civic, solar_canopy=solar_canopy)
BOX = dict(bicycle=(1.7, 0.5, 1.0), bins_pair=(1.0, 0.5, 1.0), chabutro=(1.0, 1.0, 2.6), hand_pump=(0.4, 0.6, 1.0),
           handcart=(1.6, 0.8, 0.9), meter_board=(0.6, 0.15, 0.8), sack_stack=(1.0, 0.7, 0.9), shrub=(0.9, 0.9, 0.9),
           sump_lid=(0.8, 0.8, 0.03), tactile_strip=(0.4, 5.0, 0.01), tap_stand=(1.6, 0.4, 0.9), mat_bed=(1.0, 1.9, 0.1),
           shelves_steel=(1.0, 0.4, 2.0), spice_display=(1.2, 0.6, 0.8), voice_box=(0.25, 0.15, 0.35), charge_post=(0.3, 0.25, 1.3),
           sign_board_civic=(3.0, 0.2, 0.6), solar_canopy=(6.8, 5.6, 2.6))
BUDGET = dict(bicycle=700, bins_pair=340, chabutro=260, hand_pump=160, handcart=600, meter_board=80, sack_stack=600, shrub=600,
              sump_lid=80, tactile_strip=60, tap_stand=140, mat_bed=300, shelves_steel=500, spice_display=400, voice_box=90,
              charge_post=200, sign_board_civic=60, solar_canopy=200)
_ph = P._ph
PHYS = {
    'bicycle': _ph('heavy', 'steel', 16, hp=120, grabbable=False, tips_over=True),
    'bins_pair': _ph('heavy', 'plastic', 20, hp=80, contents='rubbish spills', spill_tilt_deg=60),
    'chabutro': _ph('static', 'stone', 400),
    'hand_pump': _ph('static', 'steel', 80),
    'handcart': _ph('heavy', 'wood', 45, hp=150),
    'meter_board': _ph('mounted', 'steel', 8, mount=dict(break_impulse=200, keep_parts=True)),
    'sack_stack': _ph('heavy', 'fabric', 150, hp=200, contents='grain spills', stages=[(0.3, 'spill')]),
    'shrub': _ph('static', 'plant', 10),
    'sump_lid': _ph('static', 'steel', 25),
    'tactile_strip': _ph('static', 'stone', 0),
    'tap_stand': _ph('static', 'stone', 200),
    'mat_bed': _ph('movable', 'fabric', 6, hp=40),
    'shelves_steel': _ph('static', 'steel', 35, restock='grouped stock'),
    'spice_display': _ph('static', 'wood', 40, contents='spice spills', restock='grouped stock (daily)'),
    'voice_box': _ph('mounted', 'electronics', 1, hp=20, mount=dict(break_impulse=40, keep_parts=False), screen=True),
    'charge_post': _ph('static', 'electronics', 60, hp=200, stages=[(0.5, 'screen')], screen=True),
    'sign_board_civic': _ph('static', 'stone', 300),
    'solar_canopy': _ph('static', 'steel', 600),
}
P.ITEMS.update(OUTDOOR); P.BOX.update(BOX); P.BUDGET.update(BUDGET); P.PHYS.update(PHYS)
P.MOUNT_Z.update(meter_board='bottom', voice_box='bottom')
for _k, _f in OUTDOOR.items():
    S.ITEMS.setdefault(_k, _f); IL.ITEMS.setdefault(_k, _f)
S.BOX.update(BOX); S.BUDGET.update(BUDGET)
