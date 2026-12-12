"""Kesar interior library, shop refinement (building-set share): the kirana and chai fit-outs at bungalow-v6 quality.

Registers into interior_library_set.ITEMS (and from there into the shared IL.ITEMS), so building_model.py and IL.make
build these ids. Conventions as interior_library_set: pivot at the floor (or wall/ceiling mount) centre, back toward +y,
inside BOX, LOD0 + LOD1 from the same parameters, tints on the shared grayscale masters only.

Physics (PHYSICS_INTERIORS_PROPOSAL.md sections 2 and 10): every object a player can knock, carry or break is its own
item (jars, scale, kettle, patila, milk can, glass carrier, stools, crates, sacks). Background stock on a rack is ONE
grouped decorative mesh per bay (class Static, restocked as a whole by the shop's delivery: PHYS 'restock').
`variant` (an int) reshuffles stock and colours so repeated shops read as individually owned.
"""
import math
import bpy
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library as IL
import interior_library_set as S
from interior_library import Mesh, block, lathe
from interior_library_set import tint, wood, box, cyl, _lo

S.TINTS.update({
    'alu': ((0.56, 0.58, 0.60), 'wear', 0.08),             # aluminium patila, milk can: dull, not mirror steel
    'brass': ((0.70, 0.55, 0.25), 'wear', 0.06),
    'glass_clear': ((0.62, 0.70, 0.70), 'wear', 0.0),
    'tea_brown': ((0.55, 0.32, 0.15), 'wear', 0.0),
    'jar_red': ((0.75, 0.12, 0.10), 'wear', 0.0), 'jar_yellow': ((0.90, 0.72, 0.12), 'wear', 0.0),
    'jar_blue': ((0.15, 0.30, 0.65), 'wear', 0.0), 'jar_green': ((0.20, 0.55, 0.25), 'wear', 0.0),
    'plastic_red': ((0.72, 0.12, 0.10), 'wear', 0.04), 'plastic_blue': ((0.16, 0.32, 0.62), 'wear', 0.04),
    'plastic_white': ((0.88, 0.88, 0.85), 'wear', 0.04),
    'sack_jute': ((0.66, 0.55, 0.36), 'weave', 0.35), 'sack_white': ((0.86, 0.84, 0.78), 'weave', 0.25),
    'rice': ((0.92, 0.90, 0.84), 'grain', 0.20), 'dal_yellow': ((0.88, 0.66, 0.18), 'grain', 0.30),
    'wheat': ((0.78, 0.62, 0.38), 'grain', 0.30), 'sugar': ((0.95, 0.95, 0.93), 'grain', 0.10),
    'bottle_oil': ((0.85, 0.70, 0.20), 'print', 0.20), 'bottle_cola': ((0.25, 0.10, 0.06), 'print', 0.15),
    'pack_red': ((0.78, 0.18, 0.15), 'print', 0.35), 'pack_purple': ((0.42, 0.20, 0.50), 'print', 0.35),
    'pack_white': ((0.90, 0.88, 0.84), 'print', 0.35), 'pack_yellow': ((0.92, 0.78, 0.20), 'print', 0.35),
    'paint_green': ((0.32, 0.52, 0.40), 'wear', 0.06), 'paint_blue': ((0.30, 0.45, 0.62), 'wear', 0.06),
    'paint_cream': ((0.86, 0.80, 0.64), 'wear', 0.05), 'paint_pink': ((0.82, 0.58, 0.58), 'wear', 0.05),
    'sign_red': ((0.70, 0.14, 0.10), 'wear', 0.04), 'sign_blue': ((0.14, 0.26, 0.55), 'wear', 0.04),
    'sign_yellow': ((0.92, 0.75, 0.18), 'wear', 0.04), 'sign_white': ((0.94, 0.93, 0.90), 'wear', 0.0),
    'screen_teal': ((0.20, 0.75, 0.70), 'wear', 0.0),      # 2300 status glow (matte, no emission: Workbench preview)
    'tile_dado': ((0.84, 0.86, 0.82), 'weave', 0.05), 'kota_floor': ((0.47, 0.52, 0.45), 'grain', 0.22),
    'tube_white': ((0.96, 0.96, 0.94), 'wear', 0.0), 'terracotta': ((0.66, 0.36, 0.22), 'grain', 0.15),
})

PACK_TINTS = ['pack_red', 'pack_blue', 'pack_green', 'pack_orange', 'pack_purple', 'pack_white', 'pack_yellow', 'tin_red', 'tin_yellow']


import json as _json
_ATLAS = Path(__file__).resolve().parents[2] / 'BuildingApproval' / 'InteriorLibrary_v1' / 'ATLAS'
CELLS = _json.loads((_ATLAS / 'ShopAtlas_v2.json').read_text())['cells']


def atlas_mat():
    """The shop atlas (labels, signs, posters, boards): one material for every printed surface of a shop."""
    m = bpy.data.materials.get('LIB_shop_atlas')
    if m:
        return m
    import bpy as _b
    m = _b.data.materials.new('LIB_shop_atlas'); m.use_nodes = True; m.diffuse_color = (0.8, 0.8, 0.8, 1)
    nt = m.node_tree; bsdf = nt.nodes['Principled BSDF']
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = _b.data.images.load(str(_ATLAS / 'ShopAtlas_v2.png'), check_existing=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color']); bsdf.inputs['Roughness'].default_value = 0.7
    nt.nodes.active = tex; m['lib_master'] = 'shop_atlas'
    return m


def cell(name):
    return CELLS[name]['uv']


def band_uv(name):
    u0, v0, u1, v1 = cell(name)
    return ((u0 + u1) / 2, v1 - 0.12 * (v1 - v0))


def label_box(M, name, b, skip=('bottom',), front='-y'):
    """A box whose front face carries an atlas cell (a pack face, a sign, a poster); the other faces take the cell's
    brand-band colour. One material (the shop atlas) for any number of them."""
    x0, y0, z0, x1, y1, z1 = b
    am = atlas_mat(); u0, v0, u1, v1 = cell(name); bu = band_uv(name)
    i = len(M.v)
    M.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    F = {'bottom': [0, 3, 2, 1], 'top': [4, 5, 6, 7], '-y': [0, 1, 5, 4], '+y': [2, 3, 7, 6], '-x': [3, 0, 4, 7], '+x': [1, 2, 6, 5]}
    for k, q in F.items():
        if k in skip:
            continue
        uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)] if k == front else [bu] * 4
        M.face([i + a for a in q], am, uv)


def wrap_cell(M, f0, name, zlo, zhi):
    """Remap the faces of a lathe added since face index f0 so its label wraps once around: u around, v up the
    profile between zlo and zhi (profile z)."""
    am = atlas_mat(); u0, v0, u1, v1 = cell(name)
    for k in range(f0, len(M.f)):
        M.m[k] = M.slot(am)
        M.uv[k] = [(u0 + (b / 0.2) * (u1 - u0), v0 + min(1.0, max(0.0, (a - zlo) / max(1e-6, zhi - zlo))) * (v1 - v0)) for a, b in M.uv[k]]


# ---------------------------------------------------------------------- grouped background stock: a planogram, not a pattern
PACKS = _json.loads((_ATLAS / 'ShopAtlas_v2.json').read_text())['packs']
CATS = {   # category: (shape, products)
    'staples': ('pouch', ['rice_narmada', 'atta_sabar', 'sugar_tovan', 'salt_ran', 'dal_toor', 'poha', 'besan', 'jaggery']),
    'oil': ('bottle', ['oil_kesar', 'oil_sabar', 'ghee_shuddh', 'oil_hair']),
    'tea': ('carton', ['tea_vara', 'tea_himra', 'milk_dhenu', 'tea_vara']),
    'care': ('small', ['soap_luma', 'soap_aroha', 'paste_danta', 'shampoo_kesh', 'det_shubh', 'det_nila']),
    'snack': ('packet', ['bisc_mohan', 'bisc_luma', 'rusk_khari', 'snack_chevdo', 'snack_gathiya', 'noodle_vroom', 'papad']),
    'spice': ('tin', ['masala_tovan', 'masala_haldi', 'chilli_lal', 'pickle']),
    'misc': ('small', ['match_dipak', 'agarbatti', 'candle_jyot', 'cell_ura', 'cell_ura2', 'watertab']),
    'drinks': ('bottle', ['cola_basin', 'lemon_nimbu']),
    'bulk': ('carton', ['det_shubh', 'atta_sabar', 'oil_kesar', 'bisc_mohan', 'noodle_vroom']),
}
SHAPES = {'pouch': (0.12, 0.22, 0.07), 'carton': (0.10, 0.17, 0.07), 'bottle': (0.075, 0.25, 0.075), 'tin': (0.08, 0.12, 0.08),
          'small': (0.08, 0.1, 0.05), 'packet': (0.13, 0.19, 0.035)}


def _stock_row(M, rng, x0, x1, y0, y1, z, hmax, lod, cat='staples', fill=0.9, tidy=0.8):
    """One shelf of goods from one category: runs of 1-4 facings of a product, a duller block behind (depth of
    stock), sizes and gaps varied, tidy shops aligned to the front edge, untidy ones jittered."""
    shape, prods = CATS[cat]
    w0, h0, d0 = SHAPES[shape]
    x = x0 + 0.01
    lo = _lo(lod)
    while x < x1 - w0 * 0.9:
        pid = 'pack_' + rng.choice(prods)
        sc = rng.uniform(0.85, 1.15)
        w, h, dd = w0 * sc, min(hmax, h0 * rng.uniform(0.85, 1.15)), d0
        n = rng.choice([1, 2, 2, 3, 3, 4])
        span = min(n * w, x1 - x - 0.01)
        n = max(1, int(span / w + 1e-6)); span = n * w
        if span < w * 0.9:
            break
        if rng.random() > fill:                                  # sold out or not stocked: a gap
            x += span + 0.02; continue
        yj = (1 - tidy) * rng.uniform(0.0, 0.04)
        yf = y0 + 0.01 + yj
        if shape in ('bottle', 'tin') and lo:
            for j in range(n):
                cx = x + w * (j + 0.5); r = w * 0.45
                f0 = len(M.f)
                prof = [(r, 0.0), (r, h * 0.7), (r * 0.45, h * 0.85), (r * 0.4, h)] if shape == 'bottle' else [(r, 0.0), (r, h)]
                lathe(M, tint('pack_white'), (cx, yf + r, z), prof, sides=6)
                wrap_cell(M, f0, pid, 0.0, h * 0.7 if shape == 'bottle' else h)
            if y1 - yf > 2.2 * w:                                # the row behind, as one block
                label_box(M, pid, (x, yf + 2 * w * 0.45 + 0.01, z, x + span, y1, z + h * 0.7), skip=('bottom', '+y', '-y'))
        else:
            for j in range(n if lo else 1):
                a = x + (w * j if lo else 0); b = a + (w if lo else span)
                label_box(M, pid, (a + 0.003, yf, z, b - 0.003, min(y1, yf + dd), z + h), skip=('bottom', '+y'))
            if y1 - (yf + dd) > 0.05:
                label_box(M, pid, (x, yf + dd + 0.005, z, x + span, y1, z + h * rng.uniform(0.8, 1.0)), skip=('bottom', '+y', '-y'))
        if lo and shape == 'small' and rng.random() < 0.4 and hmax > 2 * h:        # a second layer stacked on top
            label_box(M, pid, (x + 0.003, yf, z + h, x + span - 0.003, yf + dd, z + 2 * h), skip=('bottom', '+y'))
        x += span + rng.uniform(0.004, 0.02 + (1 - tidy) * 0.03)


PLANS = {   # rack planograms, top shelf first (owners pick one per rack; the seed varies the products and runs)
    'staples': ['bulk', 'tea', 'staples', 'staples', 'staples', 'oil'],
    'care': ['bulk', 'care', 'care', 'misc', 'snack', 'drinks'],
    'snacks': ['bulk', 'snack', 'snack', 'spice', 'spice', 'oil'],
    'mixed': ['bulk', 'misc', 'tea', 'snack', 'staples', 'oil'],
}


def kirana_rack(width=1.8, depth=0.45, height=2.4, frame='wood', finish='sheesham_teak', shelves=6, plan='staples', variant=0, fill=0.9,
                tidy=0.8, strips=True, wear=0.2, lod='lod0'):
    """The kirana wall rack: wooden shelving (or slotted-angle steel in a newer shop) floor to near ceiling, stocked by
    a planogram (one category per shelf: bulk cartons on top, oil and tins at the bottom). Grouped decorative stock:
    one mesh, restocked whole. fill: stock density (an old shop runs low); tidy: how straight the facings are."""
    M = Mesh(); W, D = width / 2, depth / 2
    rng = random.Random(1000 + variant)
    if frame == 'steel':
        st = tint('steel_dark', wear)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(M, st, (sx * W - (0.035 if sx > 0 else 0), sy * D - (0.035 if sy > 0 else 0), 0, sx * W + (0.0 if sx > 0 else 0.035),
                            sy * D + (0.0 if sy > 0 else 0.035), height), skip=('bottom',))
        shelf_mat = tint('steel', wear)
    else:
        wd = wood(finish, wear)
        for x in (-W, W - 0.025):
            box(M, wd, (x, -D, 0, x + 0.025, D, height), skip=('bottom',))
        box(M, wd, (-W, D - 0.012, 0, W, D, height), skip=('bottom', '+y'))
        shelf_mat = wd
    zs = [0.06 + k * (height - 0.12) / shelves for k in range(shelves + 1)]
    for z in zs:
        box(M, shelf_mat, (-W + 0.025, -D, z - 0.022, W - 0.025, D - 0.012, z), skip=('bottom',) if z > 0.1 else ())
        if _lo(lod) and strips and z > 0.1 and z < zs[-1] - 0.01:
            box(M, tint('pack_white'), (-W + 0.025, -D - 0.004, z - 0.03, W - 0.025, -D, z), skip=('bottom', 'top', '+y'))
    plan_cats = PLANS.get(plan, PLANS['mixed'])
    for k, (a, b) in enumerate(reversed(list(zip(zs[:-1], zs[1:])))):     # top shelf first
        cat = plan_cats[k % len(plan_cats)]
        _stock_row(M, rng, -W + 0.03, W - 0.03, -D + 0.015, D - 0.015, a, b - a - 0.04, lod, cat, fill * rng.uniform(0.9, 1.0), tidy)
    return M


def wall_shelf_stock(width=1.2, depth=0.25, variant=0, cat='snack', fill=0.9, tidy=0.8, lod='lod0'):
    """A wall shelf on two brackets with a run of goods (chai stall: rusk, biscuits, tea cartons). Mounted; the goods
    are grouped decorative stock. Origin: the shelf's back centre on the wall at the plank top, facing -y."""
    M = Mesh(); W = width / 2; rng = random.Random(6000 + variant)
    box(M, wood('sheesham_teak', 0.2), (-W, -depth, -0.025, W, 0.0, 0.0), skip=())
    for x in (-W + 0.1, W - 0.12):
        box(M, tint('steel_dark'), (x, -depth + 0.05, -0.2, x + 0.02, 0.0, -0.025), skip=('+y',))
    _stock_row(M, rng, -W, W, -depth + 0.01, -0.01, 0.0, 0.26, lod, cat, fill, tidy)
    return M


def sign_board_shop(width=3.0, height=0.6, cell_name='sign_kirana_a', frame='steel_dark', variant=0, lod='lod0'):
    """The fascia board: the owner's sign (Gujarati over English) from the shop atlas on a thin steel frame, with a
    teal 2300 status dot. Origin: the board's bottom centre, facing -y."""
    M = Mesh(); W = width / 2
    box(M, tint(frame), (-W - 0.02, -0.05, -0.02, W + 0.02, 0.0, height + 0.02), skip=('+y',))
    label_box(M, cell_name, (-W, -0.06, 0.0, W, -0.05, height), skip=('+y', 'bottom', 'top', '-x', '+x'))
    box(M, tint('screen_teal'), (W - 0.1, -0.065, height - 0.08, W - 0.04, -0.06, height - 0.03), skip=('+y',))
    return M


def wall_print(width=0.3, height=0.42, cell_name='calendar_0', backing='pack_white', lod='lod0'):
    """A paper print on the wall: the shop calendar, an advertisement poster, a tin sign. Origin: its centre on the wall
    face, facing -y. Mounted (paper: tears, falls)."""
    M = Mesh(); W, Hh = width / 2, height / 2
    label_box(M, cell_name, (-W, -0.004, -Hh, W, 0.0, Hh), skip=('+y', 'bottom', 'top', '-x', '+x'))
    return M


def rate_board(width=0.9, height=0.45, cell_name='board_kirana', lod='lod0'):
    """The handwritten rate board (chalk on a slate in a wooden frame): Gujarati item, English, price. Origin: centre on
    the wall, facing -y. Mounted."""
    M = Mesh(); W, Hh = width / 2, height / 2
    box(M, wood('sheesham_walnut', 0.1), (-W - 0.03, -0.025, -Hh - 0.03, W + 0.03, 0.0, Hh + 0.03), skip=('+y',))
    label_box(M, cell_name, (-W, -0.028, -Hh, W, -0.025, Hh), skip=('+y', 'bottom', 'top', '-x', '+x'))
    return M


def kettle_chai(r=0.075, height=0.24, lod='lod0'):
    """The aluminium chai kettle: a pot-bellied body, a domed lid with a black knob, a long spout rising from the base
    and a black handle loop on the far side. Movable; rings when hit."""
    M = Mesh(); s = 10 if _lo(lod) else 6; al = tint('alu', 0.1); bk = tint('black_rubber')
    lathe(M, al, (0, 0, 0), [(r * 0.75, 0.0), (r, 0.03), (r * 1.02, 0.09), (r * 0.85, 0.14), (r * 0.55, 0.165)], sides=s)
    lathe(M, al, (0, 0, 0.165), [(r * 0.58, 0.0), (r * 0.45, 0.025), (r * 0.15, 0.04)], sides=s)
    cyl(M, bk, 0, 0, 0.2, 0.22, 0.015, sides=6)
    # spout: four segments rising forward (+x) from low on the body
    pts = [(r * 0.9, 0.03), (r + 0.03, 0.07), (r + 0.06, 0.11), (r + 0.085, 0.15)]
    for (xa, za), (xb, zb) in zip(pts, pts[1:]):
        t = 0.012 if _lo(lod) else 0.016
        box(M, al, (min(xa, xb) - 0.005, -t, za, max(xa, xb) + 0.005, t, zb + 0.008), skip=())
    if _lo(lod):    # handle: a C loop on -x
        for (xa, za, xb, zb) in ((-r * 0.95, 0.05, -r - 0.04, 0.065), (-r - 0.05, 0.05, -r - 0.035, 0.15), (-r * 0.8, 0.14, -r - 0.05, 0.155)):
            box(M, bk, (min(xa, xb), -0.008, za, max(xa, xb), 0.008, zb), skip=())
    return M


def tea_glass(r=0.03, height=0.085, full=True, lod='lod0'):
    """A cutting-chai glass: thick faceted, tapered, the tea two-thirds up with a paler froth. Movable, breakable
    (shatters: glass fragments)."""
    M = Mesh(); s = 8 if _lo(lod) else 5
    if full:
        lathe(M, tint('tea_brown'), (0, 0, 0.006), [(r * 0.78, 0.0), (r * 0.9, height * 0.62)], sides=s)
        cyl(M, tint('sack_white'), 0, 0, height * 0.62, height * 0.63, r * 0.9, sides=s)
        lathe(M, tint('glass_clear'), (0, 0, height * 0.63), [(r * 0.9, 0.0), (r, height * 0.37)], sides=s)
    else:
        lathe(M, tint('glass_clear'), (0, 0, 0), [(r * 0.8, 0.0), (r, height)], sides=s)
    cyl(M, tint('glass_clear'), 0, 0, 0.0, 0.006, r * 0.8, sides=s)
    return M


def glass_carrier(width=0.26, depth=0.18, height=0.18, lod='lod0'):
    """The wire carrier with six cutting-chai glasses (the delivery boy carries it down the lane). Movable; each glass is
    its own part and breaks on its own."""
    M = Mesh(); W, D = width / 2, depth / 2
    dk = tint('steel_dark')
    box(M, dk, (-W, -D, 0, W, D, 0.008))
    box(M, dk, (-0.006, -0.006, 0.0, 0.006, 0.006, height), skip=())
    box(M, dk, (-0.05, -0.006, height - 0.012, 0.05, 0.006, height), skip=())
    if _lo(lod):
        for y in (-D + 0.004, D - 0.008):
            box(M, dk, (-W, y, 0.05, W, y + 0.004, 0.058), skip=())
    for i in range(3):
        for j in range(2):
            x = (-W + 0.045 + i * 0.085); y = -D + 0.045 + j * 0.09
            if abs(x) < 0.03:
                x = 0.045 if x >= 0 else -0.045
            g = tea_glass(lod=lod)
            k0 = len(M.v)
            M.v += [(vx + x, vy + y, vz + 0.008) for vx, vy, vz in g.v]
            for f, mi, uv in zip(g.f, g.m, g.uv):
                M.face([k0 + a for a in f], g.slots[mi], uv)
    return M


def tapeli(r=0.1, height=0.1, lod='lod0'):
    """The chai tapeli: a straight-sided aluminium saucepan with a long flat handle, chai boiling in it. Movable."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    lathe(M, tint('alu', 0.15), (0, 0, 0), [(r * 0.95, 0.0), (r, 0.01), (r, height)], sides=s)
    cyl(M, tint('tea_brown'), 0, 0, height - 0.03, height - 0.025, r * 0.98, sides=s)
    box(M, tint('alu', 0.1), (r - 0.005, -0.012, height - 0.02, r + 0.2, 0.012, height - 0.008), skip=())
    return M


def strainer(r=0.055, lod='lod0'):
    """The chai strainer (channi): a steel ring with mesh and a long handle, resting across a glass. Movable."""
    M = Mesh(); s = 8 if _lo(lod) else 5
    lathe(M, tint('steel'), (0, 0, 0), [(r * 0.2, 0.0), (r * 0.8, 0.03), (r, 0.04)], sides=s)
    box(M, tint('steel'), (r - 0.003, -0.006, 0.035, r + 0.16, 0.006, 0.042), skip=())
    return M


def kulhad_stack(r=0.035, count=8, lod='lod0'):
    """A stack of unglazed clay kulhads (single-use cups): a ridged terracotta column. Movable, breakable (crumbles)."""
    M = Mesh(); s = 6 if _lo(lod) else 5
    prof = []
    for k in range(count):
        prof += [(r * 0.8, k * 0.02), (r, k * 0.02 + 0.018)]
    prof.append((r * 0.95, count * 0.02 + 0.05))
    lathe(M, tint('terracotta'), (0, 0, 0), prof if _lo(lod) else [(r * 0.85, 0.0), (r, count * 0.02 + 0.05)], sides=s)
    return M


def payment_tile(width=0.12, depth=0.1, height=0.16, lod='lod0'):
    """2300 Sound-Pay tile on the counter: a small slanted standee. A customer taps it; it chimes the amount aloud (the
    hearing-first street). Movable, breakable (screen)."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('steel_dark'), (-W, -D, 0, W, D, 0.02))
    i = len(M.v); d = tint('black_rubber')
    M.v += [(-W, -D + 0.02, 0.02), (W, -D + 0.02, 0.02), (W, D - 0.01, height), (-W, D - 0.01, height)]
    M.face([i, i + 1, i + 2, i + 3], d, [(0, 0), (1, 0), (1, 1), (0, 1)])
    i = len(M.v); t = tint('screen_teal')
    M.v += [(-W + 0.02, -D + 0.035, 0.04), (W - 0.02, -D + 0.035, 0.04), (W - 0.02, D - 0.02, height - 0.025), (-W + 0.02, D - 0.02, height - 0.025)]
    M.v[-4:] = [(x, y - 0.002, z + 0.002) for x, y, z in M.v[-4:]]
    M.face([i, i + 1, i + 2, i + 3], t, [(0, 0), (1, 0), (1, 1), (0, 1)])
    return M


def mcb_box(width=0.3, height=0.35, lod='lod0'):
    """The shop's distribution board: a grey steel box with a hinged cover and a meter window, and a cable drop up to
    the conduit. Mounted, origin at its centre on the wall, facing -y."""
    M = Mesh(); W, Hh = width / 2, height / 2
    box(M, tint('almirah_grey'), (-W, -0.09, -Hh, W, 0.0, Hh), skip=('+y',))
    box(M, tint('black_rubber'), (-W + 0.05, -0.092, Hh - 0.12, W - 0.05, -0.09, Hh - 0.05), skip=('+y',))
    box(M, tint('plastic_white'), (-0.015, -0.03, Hh, 0.015, 0.0, Hh + 0.6), skip=('+y', 'bottom'))
    return M


FREEZER_FLOOR = 0.42                           # the open chest's inside floor (tubs stand on it)


def freezer_chest(width=0.9, depth=0.6, height=0.85, brand='sign_blue', lod='lod0', lid=True, stock=True):
    """An ice-cream freezer chest with a sliding glass top: white body, brand band, tubs and cones visible through the
    lid. Heavy movable. 2026-12-12: lid=False leaves the top open (the cabinet kit hangs a lift-up glass lid) and
    stock=False leaves out the baked tubs (shop_shelves puts real ones in), with a white liner inside."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('enamel_white'), (-W, -D, 0.06, W, D, height - 0.02), skip=() if lid else ('top',))
    box(M, tint('black_rubber'), (-W + 0.02, -D + 0.02, 0.0, W - 0.02, D - 0.02, 0.06), skip=('bottom',))
    box(M, tint(brand), (-W - 0.002, -D - 0.002, height - 0.2, W + 0.002, D + 0.002, height - 0.12), skip=('bottom', 'top'))
    if not lid:                                    # an open chest: inward-facing liner walls, a floor and the top rim
        lm, a, t, fz = tint('enamel_white'), 0.03, height - 0.02, FREEZER_FLOOR
        def quad(*q):
            i = len(M.v); M.v += list(q); M.face([i, i + 1, i + 2, i + 3], lm, [(0, 0), (1, 0), (1, 1), (0, 1)])
        x0, x1, y0, y1 = -W + a, W - a, -D + a, D - a
        quad((x0, y0, fz), (x1, y0, fz), (x1, y1, fz), (x0, y1, fz))                       # floor, up
        quad((x0, y0, fz), (x0, y0, t), (x1, y0, t), (x1, y0, fz))                         # front liner, faces +y
        quad((x1, y1, fz), (x1, y1, t), (x0, y1, t), (x0, y1, fz))                         # back, faces -y
        quad((x0, y1, fz), (x0, y1, t), (x0, y0, t), (x0, y0, fz))                         # left, faces +x
        quad((x1, y0, fz), (x1, y0, t), (x1, y1, t), (x1, y1, fz))                         # right, faces -x
    if _lo(lod) and stock:
        rng = random.Random(9)
        for k in range(8):
            x = -W + 0.1 + (k % 4) * 0.2; y = -D + 0.15 + (k // 4) * 0.25
            cyl(M, tint(rng.choice(['pack_purple', 'pack_yellow', 'jar_red', 'pack_white'])), x, y, height - 0.12, height - 0.03, 0.06, sides=6)
    i = len(M.v); g = tint('glass_clear')
    if lid:
      M.v += [(-W + 0.03, -D + 0.03, height), (W - 0.03, -D + 0.03, height), (W - 0.03, D - 0.03, height), (-W + 0.03, D - 0.03, height)]
      M.face([i, i + 1, i + 2, i + 3], g, [(0, 0), (1, 0), (1, 1), (0, 1)])
    for b in ((-W, -D, height - 0.02, W, -D + 0.03, height), (-W, D - 0.03, height - 0.02, W, D, height),
              (-W, -D, height - 0.02, -W + 0.03, D, height), (W - 0.03, -D, height - 0.02, W, D, height)):
        box(M, tint('steel'), b)
    return M


def counter_glass_alu(width=2.0, depth=0.6, height=0.95, variant=0, cats=('snack', 'care'), lod='lod0'):
    """A newer shop's counter: anodised aluminium frame, three glass display bays with packs inside, a granite top,
    and the billing slab. Static (glass front cracks)."""
    M = Mesh(); W, D = width / 2, depth / 2; rng = random.Random(8000 + variant)
    al = tint('steel'); g = tint('glass_clear')
    box(M, tint('plastic_white'), (-W, -D + 0.05, 0, W, D, 0.12))
    for k in range(4):
        x = -W + k * width / 3
        box(M, al, (x - 0.015 if k else x, -D, 0, (x + 0.015) if k < 3 else x, D, height - 0.04), skip=('bottom',))
    _stock_row(M, rng, -W + 0.04, W - 0.04, -D + 0.08, D - 0.05, 0.12, 0.3, lod, cats[0], 0.95, 1.0)
    _stock_row(M, rng, -W + 0.04, W - 0.04, -D + 0.08, D - 0.05, 0.5, 0.3, lod, cats[1], 0.95, 1.0)
    i = len(M.v)
    M.v += [(-W, -D + 0.002, 0.12), (W, -D + 0.002, 0.12), (W, -D + 0.002, height - 0.04), (-W, -D + 0.002, height - 0.04)]
    M.face([i, i + 1, i + 2, i + 3], g, [(0, 0), (1, 0), (1, 1), (0, 1)])
    box(M, tint('granite_black'), (-W - 0.02, -D - 0.02, height - 0.04, W + 0.02, D, height))
    return M


def table_round(r=0.3, height=0.72, colour='plastic_white', lod='lod0'):
    """A small round plastic table for a newer stall. Movable."""
    M = Mesh(); s = 10 if _lo(lod) else 6; c = tint(colour)
    cyl(M, c, 0, 0, height - 0.03, height, r, sides=s)
    lathe(M, c, (0, 0, 0), [(0.18, 0.0), (0.05, 0.08), (0.04, height - 0.03)], sides=6)
    return M


def sachet_strips(width=1.6, strips=8, length=0.7, variant=0, lod='lod0'):
    """Hanging sachet strips (shampoo, chips, pan masala) clipped to a wire along the shop front: the kirana tell.
    Flexible class (sway only). Origin at the wire's centre, strips hang down (-z)."""
    M = Mesh(); rng = random.Random(2000 + variant)
    box(M, tint('steel_dark'), (-width / 2, -0.004, -0.008, width / 2, 0.004, 0.0), skip=())
    n = strips if _lo(lod) else max(3, strips // 2)
    for k in range(n):
        x = -width / 2 + (k + 0.5) * width / n
        L = length * rng.uniform(0.6, 1.0); w = rng.choice([0.07, 0.09, 0.11]) * (1 if _lo(lod) else 1.4)
        col = tint(rng.choice(PACK_TINTS))
        i = len(M.v)
        M.v += [(x - w / 2, 0, -0.01), (x + w / 2, 0, -0.01), (x + w / 2, 0.0, -L), (x - w / 2, 0.0, -L)]
        M.face([i, i + 1, i + 2, i + 3], col, [(0, 0), (1, 0), (1, L * 4), (0, L * 4)])
        M.face([i + 3, i + 2, i + 1, i], col, [(0, 0), (1, 0), (1, L * 4), (0, L * 4)])
    return M


def visi_cooler(width=0.6, depth=0.6, height=1.85, brand='sign_red', variant=0, lod='lod0', door=True, stock=True):
    """Glass-door drinks cooler (the brand-painted visi-cooler every kirana has): coloured body, header panel, a glass
    door showing four rows of bottles (grouped), a 2300 status strip (power and cold-chain chime). Heavy movable."""
    M = Mesh(); W, D = width / 2, depth / 2; rng = random.Random(3000 + variant)
    body = tint(brand, 0.1)
    if door:
        box(M, body, (-W, -D + 0.04, 0, W, D, height))
    else:
        # v5d: the door is its own leaf (cabinet_kit); the cabinet is open panels so the bottles show behind the glass
        liner = tint('sign_white', 0.05)
        box(M, body, (-W, D - 0.02, 0, W, D, height))
        box(M, body, (-W, -D + 0.04, 0, -W + 0.02, D - 0.02, height)); box(M, body, (W - 0.02, -D + 0.04, 0, W, D - 0.02, height))
        box(M, body, (-W + 0.02, -D + 0.04, 0, W - 0.02, D - 0.02, 0.14)); box(M, body, (-W + 0.02, -D + 0.04, height - 0.32, W - 0.02, D - 0.02, height))
        box(M, liner, (-W + 0.02, D - 0.023, 0.14, W - 0.02, D - 0.02, height - 0.32), skip=('+y', 'bottom', 'top', '-x', '+x'))
        for r in range(4):
            box(M, tint('steel_dark'), (-W + 0.02, -D + 0.06, 0.19 + r * 0.36, W - 0.02, D - 0.02, 0.2 + r * 0.36))
    box(M, tint('black_rubber'), (-W, -D + 0.02, 0, W, -D + 0.04, 0.12), skip=('bottom',))
    box(M, body, (-W, -D, height - 0.3, W, -D + 0.04, height), skip=('bottom',))                  # header
    box(M, tint('sign_white'), (-W + 0.06, -D - 0.002, height - 0.25, W - 0.06, -D, height - 0.06), skip=('bottom', 'top', '+y', '-x', '+x'))
    box(M, tint('screen_teal'), (-W + 0.05, -D - 0.003, 0.14, -W + 0.2, -D, 0.16), skip=('bottom', 'top', '+y', '-x', '+x'))
    # bottles seen through the door: rows of short cylinders (near) or coloured slabs (far); stock=False: none (v5d,
    # shop_shelves puts every bottle in as its own sellable unit)
    for r in (range(4) if stock else ()):
        z = 0.2 + r * 0.36
        if _lo(lod):
            for j in range(5):
                c = tint(rng.choice(['bottle_cola', 'bottle_cola', 'jar_green', 'pack_orange', 'sign_white']))
                cyl(M, c, -W + 0.09 + j * 0.105, -D + 0.12, z, z + 0.26, 0.035, sides=5, top=True)
        else:
            box(M, tint('bottle_cola'), (-W + 0.05, -D + 0.08, z, W - 0.05, -D + 0.16, z + 0.26), skip=('bottom', '+y'))
    if not door:
        return M
    # glass door: one quad, frame
    gl = tint('glass_clear')
    i = len(M.v)
    M.v += [(-W + 0.03, -D + 0.035, 0.14), (W - 0.03, -D + 0.035, 0.14), (W - 0.03, -D + 0.035, height - 0.32), (-W + 0.03, -D + 0.035, height - 0.32)]
    M.face([i, i + 1, i + 2, i + 3], gl, [(0, 0), (1, 0), (1, 1), (0, 1)])
    box(M, tint('steel_dark'), (W - 0.07, -D + 0.0, 0.8, W - 0.05, -D + 0.035, 1.2), skip=('bottom', '+y'))      # handle
    return M


def sack_open(width=0.5, depth=0.45, height=0.6, grain='rice', sack='sack_white', variant=0, lod='lod0'):
    """An open grain sack with its top rolled down and a steel scoop: rice, dal, wheat or sugar sold loose by weight.
    Movable (heavy), spills its grain when cut (contents)."""
    M = Mesh(); rng = random.Random(4000 + variant)
    hi = _lo(lod)
    block(M, tint(sack, 0.15), (0, 0, 0), (width - 0.04, depth - 0.04, height - 0.08), r=0.12, seg=2 if hi else 1, vseg=2 if hi else 1,
          puff=0.03 if hi else 0.0, sag=0.0)
    # rolled lip
    lathe(M, tint(sack, 0.15), (0, 0, height - 0.1), [(width / 2 - 0.02, 0.0), (width / 2, 0.04), (width / 2 - 0.04, 0.08)], sides=8 if hi else 6)
    # the grain heap, slightly domed
    lathe(M, tint(grain), (0, 0, height - 0.08), [(width / 2 - 0.05, 0.0), (width / 4, 0.05), (0.0, 0.07)], sides=8 if hi else 5)
    if hi:   # scoop stuck in the heap
        box(M, tint('steel'), (0.04, -0.06, height - 0.04, 0.16, 0.04, height + 0.0), skip=())
        box(M, tint('steel'), (0.15, -0.015, height - 0.02, 0.2, 0.015, height + 0.1), skip=('bottom',))
    return M


def jar_barni(r=0.085, height=0.24, lid='jar_red', content='pack_yellow', lod='lod0'):
    """A counter-top plastic barni (wide clear jar, coloured screw lid) with sweets, biscuits or namkeen inside: the
    contents read through the clear body (Workbench has no transparency, so the body is the contents with a clear
    base, shoulder and rim). Movable, breakable (lid comes off, contents spill)."""
    M = Mesh(); s = 8 if _lo(lod) else 6
    gl = tint('glass_clear')
    lathe(M, gl, (0, 0, 0), [(r * 0.85, 0.0), (r, 0.02), (r, 0.035)], sides=s)
    lathe(M, tint(content), (0, 0, 0.035), [(r, 0.0), (r, height * 0.62)], sides=s)
    lathe(M, gl, (0, 0, 0.035 + height * 0.62), [(r, 0.0), (r, height - 0.085 - height * 0.62 + 0.035), (r * 0.78, height - 0.075 - height * 0.62 + 0.035)], sides=s)
    cyl(M, tint(lid), 0, 0, height - 0.04, height, r * 0.8, sides=s)
    return M


def scale_digital(width=0.32, depth=0.3, height=0.12, lod='lod0'):
    """Counter weighing scale with a steel pan and a 2300 voice-readout: the weight is spoken (hearing-first) and a
    teal strip shows it. Movable, breakable (screen)."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('plastic_white'), (-W, -D, 0, W, D, 0.07))
    box(M, tint('steel'), (-W + 0.02, -D + 0.02, 0.07, W - 0.02, D - 0.06, 0.085))
    box(M, tint('plastic_white'), (-W, D - 0.06, 0.07, W, D, height))
    box(M, tint('screen_teal'), (-W + 0.05, D - 0.062, 0.08, W - 0.05, D - 0.06, height - 0.012), skip=('bottom', 'top', '+y', '-x', '+x'))
    if _lo(lod):
        cyl(M, tint('brass'), W - 0.04, D - 0.03, height, height + 0.01, 0.018, sides=6)    # speaker grille
    return M


def cash_tray(width=0.35, depth=0.25, height=0.1, lod='lod0'):
    """The galla: a small wooden cash box with a slanted lid, a ledger on top. Movable."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, wood('sheesham_walnut', 0.2), (-W, -D, 0, W, D, height))
    box(M, tint('pack_red'), (-W + 0.04, -D + 0.03, height, W - 0.06, D - 0.03, height + 0.025))          # ledger
    return M


def crate_bottles(width=0.45, depth=0.32, height=0.3, colour='plastic_red', lod='lod0'):
    """Plastic bottle crate (stackable) with bottle tops showing. Movable; stacks are separate crates."""
    M = Mesh(); W, D = width / 2, depth / 2
    c = tint(colour)
    for b in ((-W, -D, 0, W, -D + 0.012, height), (-W, D - 0.012, 0, W, D, height), (-W, -D, 0, -W + 0.012, D, height), (W - 0.012, -D, 0, W, D, height)):
        box(M, c, b, skip=('bottom',))
    box(M, c, (-W, -D, 0, W, D, 0.015))
    if _lo(lod):
        for i in range(4):
            for j in range(3):
                cyl(M, tint('bottle_cola'), -W + 0.06 + i * 0.11, -D + 0.06 + j * 0.1, 0.015, height - 0.02, 0.03, sides=5)
    else:
        box(M, tint('bottle_cola'), (-W + 0.02, -D + 0.02, 0.015, W - 0.02, D - 0.02, height - 0.02))
    return M


def sound_beacon(width=0.16, height=0.22, lod='lod0'):
    """2300, hearing-first: the shop's audio beacon. A small brass horn grille by the shutter plays the trade's sound mark
    (bell for a kirana, kettle and glass clink for chai) so the blind-by-sound street can find it. Mounted on the wall
    face, origin at its centre, facing -y."""
    M = Mesh()
    box(M, tint('steel_dark'), (-width / 2, -0.05, -height / 2, width / 2, 0.0, height / 2), skip=('+y',))
    box(M, tint('brass'), (-0.05, -0.056, -0.05, 0.05, -0.05, 0.05), skip=('+y',))
    box(M, tint('screen_teal'), (-0.04, -0.056, height / 2 - 0.04, 0.04, -0.05, height / 2 - 0.025), skip=('+y',))
    return M


def tube_light(length=1.2, lod='lod0'):
    """The 4-ft LED batten on the wall above head height. Mounted: origin on the wall face at its centre, facing -y."""
    M = Mesh()
    box(M, tint('plastic_white'), (-length / 2, -0.04, -0.025, length / 2, 0.0, 0.025), skip=('+y',))
    box(M, tint('tube_white'), (-length / 2 + 0.03, -0.045, -0.015, length / 2 - 0.03, -0.04, 0.015), skip=('+y',))
    return M


def chai_prep_counter(width=1.6, depth=0.6, height=0.85, body='paint_blue', variant=0, wear=0.15, lod='lod0'):
    """The chaiwala's preparation counter: a painted masonry bench with a kota top, a two-burner stove set in it,
    a 2300 induction ring (quiet, solar-fed) beside it, a cylinder recess and a water bucket below, tea and sugar
    dabbas and a strainer on a hook at the back. Pots, kettle, jars and glasses are separate movable items."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint(body, wear), (-W, -D, 0, W, D, height - 0.04))
    box(M, tint('kota_stone', wear), (-W - 0.02, -D - 0.02, height - 0.04, W + 0.02, D, height))
    # stove: two rings in a black frame (left), induction plate (right of centre)
    box(M, tint('black_rubber'), (-W + 0.08, -0.18, height, -W + 0.68, 0.18, height + 0.06))
    for x in (-W + 0.23, -W + 0.53):
        cyl(M, tint('steel_dark'), x, 0.0, height + 0.06, height + 0.08, 0.07, sides=6)
    box(M, tint('granite_black'), (-0.05, -0.16, height, 0.27, 0.16, height + 0.015))
    box(M, tint('screen_teal'), (0.18, -0.16, height + 0.015, 0.25, -0.15, height + 0.02), skip=('bottom', '+y'))
    if _lo(lod):
        # tea and sugar dabbas at the back, a strainer on a hook, a cloth
        for k, c in enumerate(('steel', 'steel', 'alu')):
            cyl(M, tint(c), W - 0.12 - k * 0.13, D - 0.1, height, height + 0.14 - k * 0.02, 0.055, sides=8)
        box(M, tint('steel'), (W - 0.5, D - 0.03, height + 0.05, W - 0.48, D - 0.01, height + 0.2), skip=('bottom',))
        lathe(M, tint('steel'), (W - 0.49, D - 0.06, height + 0.1), [(0.0, 0.0), (0.04, 0.03), (0.045, 0.04)], sides=8)
        box(M, tint('cloth_cream'), (W - 0.36, -D, height - 0.3, W - 0.2, -D + 0.01, height - 0.02), skip=('bottom', '+y'))
        # recess below: a cylinder and a bucket
        box(M, tint('steel_dark'), (-W + 0.1, -D - 0.001, 0.08, -W + 0.6, -D, height - 0.15), skip=('bottom', 'top', '+y', '-x', '+x'))
        cyl(M, tint('plastic_red'), -W + 0.35, -D + 0.17, 0.0, 0.62, 0.15, sides=8)    # LPG cylinder, inside the recess
        cyl(M, tint('plastic_blue'), W - 0.3, -D + 0.18, 0.0, 0.3, 0.14, sides=8)
    return M


def patila(r=0.2, height=0.26, lod='lod0'):
    """The big aluminium patila (15 litres) the chai boils in, with tea-brown milk at the brim. Movable; spills."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    lathe(M, tint('alu', 0.15), (0, 0, 0), [(r * 0.92, 0.0), (r, 0.03), (r, height - 0.01), (r + 0.012, height)], sides=s)
    cyl(M, tint('tea_brown'), 0, 0, height - 0.05, height - 0.04, r * 0.97, sides=s)
    return M


def milk_can(r=0.13, height=0.45, lod='lod0'):
    """Aluminium milk can (the dairy delivery can) with a lid. Movable, heavy when full."""
    M = Mesh(); s = 8 if _lo(lod) else 6
    lathe(M, tint('alu', 0.2), (0, 0, 0), [(r, 0.0), (r, height * 0.6), (r * 0.55, height * 0.78), (r * 0.5, height - 0.04)], sides=s)
    cyl(M, tint('alu', 0.2), 0, 0, height - 0.05, height, r * 0.58, sides=s)
    return M


def stool_plastic(width=0.32, depth=0.32, height=0.42, colour='plastic_red', lod='lod0'):
    """The moulded plastic stool (red, blue or white) every stall stacks out front. Movable, light."""
    M = Mesh(); W, D = width / 2, depth / 2; c = tint(colour)
    s = 8 if _lo(lod) else 4
    lathe(M, c, (0, 0, 0), [(W, 0.0), (W * 0.82, height - 0.04), (W * 0.9, height - 0.03)], sides=s)
    cyl(M, c, 0, 0, height - 0.03, height, W * 0.9, sides=s)
    return M


def matka_stand(width=0.45, depth=0.45, height=0.85, lod='lod0'):
    """Drinking-water matka (red clay pot) on a steel ring stand with a steel tumbler on the lid. Static stand,
    breakable pot."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    for x in (-0.15, 0.13):
        box(M, tint('steel_dark'), (x, -0.15, 0, x + 0.02, 0.15, 0.42), skip=('bottom',))
    lathe(M, tint('plastic_red', 0.1), (0, 0, 0.42), [(0.06, 0.0), (0.18, 0.1), (0.2, 0.2), (0.12, 0.33), (0.08, 0.36)], sides=s)
    cyl(M, tint('steel'), 0, 0, 0.78, 0.8, 0.09, sides=s)
    cyl(M, tint('steel'), 0.02, 0.0, 0.8, 0.85, 0.03, sides=6)
    return M


ITEMS = dict(kirana_rack=kirana_rack, sachet_strips=sachet_strips, visi_cooler=visi_cooler, sack_open=sack_open, jar_barni=jar_barni,
             scale_digital=scale_digital, cash_tray=cash_tray, crate_bottles=crate_bottles, sound_beacon=sound_beacon, tube_light=tube_light,
             sign_board_shop=sign_board_shop, chai_prep_counter=chai_prep_counter, patila=patila, kettle_chai=kettle_chai,
             milk_can=milk_can, glass_carrier=glass_carrier, stool_plastic=stool_plastic, matka_stand=matka_stand,
             wall_shelf_stock=wall_shelf_stock, rate_board=rate_board, wall_print=wall_print, tea_glass=tea_glass, tapeli=tapeli,
             strainer=strainer, kulhad_stack=kulhad_stack, payment_tile=payment_tile, mcb_box=mcb_box, freezer_chest=freezer_chest,
             counter_glass_alu=counter_glass_alu, table_round=table_round)
# blocking boxes (w, d, h); mounted items: h is their own height, the box is centred on the mount point in z
BOX = dict(kirana_rack=(1.8, 0.46, 2.4), sachet_strips=(1.6, 0.01, 0.72), visi_cooler=(0.6, 0.61, 1.85), sack_open=(0.5, 0.5, 0.7),
           jar_barni=(0.2, 0.2, 0.28), scale_digital=(0.32, 0.3, 0.13), cash_tray=(0.35, 0.25, 0.13), crate_bottles=(0.45, 0.32, 0.3),
           sound_beacon=(0.16, 0.12, 0.22), tube_light=(1.2, 0.1, 0.05), sign_board_shop=(3.04, 0.14, 0.64),
           chai_prep_counter=(1.68, 0.66, 1.05), patila=(0.43, 0.43, 0.26), kettle_chai=(0.36, 0.16, 0.24), milk_can=(0.26, 0.26, 0.45),
           glass_carrier=(0.26, 0.18, 0.18), stool_plastic=(0.32, 0.32, 0.42), matka_stand=(0.45, 0.45, 0.85),
           wall_shelf_stock=(1.2, 0.52, 0.5), rate_board=(0.96, 0.06, 0.51), wall_print=(0.3, 0.01, 0.42), tea_glass=(0.06, 0.06, 0.085),
           tapeli=(0.6, 0.2, 0.1), strainer=(0.44, 0.11, 0.042), kulhad_stack=(0.07, 0.07, 0.21), payment_tile=(0.12, 0.1, 0.16),
           mcb_box=(0.3, 0.19, 1.0), freezer_chest=(0.91, 0.61, 0.85), counter_glass_alu=(2.04, 0.64, 0.95), table_round=(0.6, 0.6, 0.72))
BUDGET = dict(kirana_rack=2600, sachet_strips=40, visi_cooler=500, sack_open=200, jar_barni=110, scale_digital=60, cash_tray=24,
              crate_bottles=300, sound_beacon=60, tube_light=24, sign_board_shop=40, chai_prep_counter=500, patila=90, kettle_chai=220,
              milk_can=80, glass_carrier=560, stool_plastic=60, matka_stand=150, wall_shelf_stock=500, rate_board=24, wall_print=4,
              tea_glass=80, tapeli=80, strainer=50, kulhad_stack=200, payment_tile=24, mcb_box=36, freezer_chest=200, counter_glass_alu=1200,
              table_round=60)
MOUNT_Z = {'sign_board_shop': 'bottom', 'wall_shelf_stock': 'top', 'rate_board': 'centre', 'wall_print': 'centre', 'mcb_box': 'centre', 'sachet_strips': 'top',
           'sound_beacon': 'centre', 'tube_light': 'centre'}


def _ph(cls, material, mass, hp=40, threshold=2.0, hit_scale=0.6, v_safe=2.0, fall_scale=0.5, stages=(), grabbable=False, **kw):
    """One props.json entry in the bungalow physics prototype's schema (PropSpec.cs PropSpecEntry; keys exact)."""
    d = dict(cls=cls, material=material, mass=mass, hp=hp, threshold=threshold, hit_scale=hit_scale, v_safe=v_safe,
             fall_scale=fall_scale, stages=[dict(at=a, effect=e) for a, e in stages], grabbable=grabbable)
    d.update(kw)
    return d


# physics metadata (PHYSICS_INTERIORS_PROPOSAL.md sections 2 and 10; schema agreed with the bungalow session 2026-12-08).
# Static: built-in fixtures, not exported as props. com is filled from the mesh at export (Blender coordinates).
GLASS = (0.6, 'scuff'), (0.0, 'shatter')
PHYS = {
    'kirana_rack': _ph('static', 'sheesham', 60, restock='grouped stock: written off and restocked whole on the delivery day'),
    'counter_glass_alu': _ph('static', 'steel', 70, stages=[(0.5, 'crack_texture')]),
    'shop_counter_a': _ph('static', 'sheesham', 80, stages=[(0.5, 'crack_texture')]),
    'chai_prep_counter': _ph('static', 'masonry', 400),
    'wall_shelf_stock': _ph('mounted', 'sheesham', 8, mount=dict(break_impulse=60, keep_parts=False), restock='grouped stock'),
    'sachet_strips': _ph('flexible', 'plastic', 0.5, restock='per strip'),
    'visi_cooler': _ph('heavy', 'steel', 70, hp=150, threshold=10, stages=[(0.6, 'scuff'), (0.3, 'crack_texture')], function='cooling: working, faulty, dead'),
    'freezer_chest': _ph('heavy', 'steel', 55, hp=150, threshold=10, stages=[(0.6, 'scuff'), (0.3, 'crack_texture')]),
    'sack_open': _ph('heavy', 'fabric', 25, hp=60, stages=[(0.4, 'tear'), (0.0, 'spill')], contents='grain', spill_tilt_deg=35, restock='per sack'),
    'jar_barni': _ph('movable', 'plastic', 1.2, hp=25, stages=[(0.5, 'scuff'), (0.0, 'spill')], grabbable=True, contents='sweets', spill_tilt_deg=70, restock='per jar'),
    'scale_digital': _ph('movable', 'electronics', 3, hp=30, stages=[(0.5, 'screen'), (0.0, 'screen')], grabbable=True, screen=True),
    'payment_tile': _ph('movable', 'electronics', 0.4, hp=15, stages=[(0.4, 'screen')], grabbable=True, screen=True),
    'cash_tray': _ph('movable', 'sheesham', 2.5, grabbable=True, contents='coins and notes (owned by the shop ledger)'),
    'crate_bottles': _ph('movable', 'plastic', 9, stages=[(0.3, 'spill')], contents='bottles (glass)', restock='per crate'),
    'sound_beacon': _ph('mounted', 'brass', 1, mount=dict(break_impulse=20, keep_parts=False), stages=[(0.4, 'screen')]),
    'tube_light': _ph('mounted', 'plastic', 0.6, hp=10, mount=dict(break_impulse=8, keep_parts=False), stages=GLASS),
    'mcb_box': _ph('mounted', 'steel', 6, mount=dict(break_impulse=120, keep_parts=True)),
    'sign_board_shop': _ph('mounted', 'painted_wood', 18, hp=80, mount=dict(break_impulse=150, keep_parts=True), stages=[(0.5, 'scuff'), (0.2, 'unmount')]),
    'wall_print': _ph('mounted', 'paper', 0.05, hp=5, mount=dict(break_impulse=1, keep_parts=False), stages=[(0.5, 'tear')]),
    'rate_board': _ph('mounted', 'painted_wood', 3, hp=30, mount=dict(break_impulse=25, keep_parts=False)),
    'patila': _ph('movable', 'aluminium', 6, hp=200, threshold=8, grabbable=True, contents='hot chai', spill_tilt_deg=30),
    'tapeli': _ph('movable', 'aluminium', 1.2, hp=200, threshold=8, grabbable=True, contents='hot chai', spill_tilt_deg=40),
    'kettle_chai': _ph('movable', 'aluminium', 1.5, hp=200, threshold=8, grabbable=True, contents='chai', spill_tilt_deg=60),
    'strainer': _ph('movable', 'steel', 0.1, hp=100, grabbable=True),
    'milk_can': _ph('heavy', 'aluminium', 12, hp=250, grabbable=False, contents='milk', spill_tilt_deg=50),
    'glass_carrier': _ph('movable', 'glass', 1.4, hp=20, stages=GLASS, grabbable=True, contents='six tea glasses'),
    'tea_glass': _ph('movable', 'glass', 0.12, hp=8, threshold=1.2, stages=GLASS, grabbable=True, contents='chai', spill_tilt_deg=60),
    'kulhad_stack': _ph('movable', 'terracotta', 1.0, hp=10, stages=[(0.0, 'shatter')], grabbable=True),
    'stool_plastic': _ph('movable', 'plastic', 1.2, hp=40, grabbable=True),
    'table_round': _ph('movable', 'plastic', 3, hp=40),
    'matka_stand': _ph('static', 'steel', 4, contents='clay pot (terracotta) and water'),
    'gaddi_bolster': _ph('heavy', 'fabric', 30),
    'bench_steel': _ph('heavy', 'steel', 14, hp=200),
    'shop_shelf_bay': _ph('static', 'sheesham', 45),
}

for _k, _f in ITEMS.items():
    S.ITEMS.setdefault(_k, _f); IL.ITEMS.setdefault(_k, _f)
S.BOX.update(BOX); S.BUDGET.update(BUDGET)


# ====================================================================== the eight other trades (2026-12-09)
CATS.update({
    'pharma': ('small', ['ph_para', 'ph_cough', 'ph_ors', 'ph_bandage', 'ph_vit', 'ph_balm', 'ph_eye', 'ph_ear']),
    'pharma_bottle': ('bottle', ['ph_cough', 'ph_ors', 'ph_eye']),
    'stationery': ('packet', ['st_note_long', 'st_note_small', 'st_pens', 'st_pencils', 'st_geometry', 'st_glue']),
    'paint': ('tin', ['hw_paint_red', 'hw_paint_white', 'hw_adhesive']),
    'hardware': ('small', ['hw_nails', 'hw_adhesive', 'hw_bulb', 'hw_nails']),
    'electronics': ('small', ['el_phone', 'el_charger', 'el_hearplus', 'el_cable', 'el_soundmod']),
    'sweets_box': ('carton', ['bisc_mohan', 'rusk_khari', 'snack_chevdo', 'snack_gathiya']),
})
CATS.update({                                   # v5 (his brief: no grocery copy-paste outside the kirana): each trade's own cartons
    'el_bulk': ('carton', ['el_phone', 'el_charger', 'el_soundmod', 'el_hearplus']),
    'el_misc': ('small', ['el_cable', 'cell_ura', 'cell_ura2', 'el_charger']),
    'ph_bulk': ('carton', ['ph_para', 'ph_ors', 'ph_bandage', 'ph_vit']),
    'st_bulk': ('carton', ['st_note_long', 'st_note_small', 'st_pens', 'st_geometry']),
    'hw_bulk': ('carton', ['hw_nails', 'hw_bulb', 'hw_adhesive', 'hw_paint_white']),
})
PLANS.update({
    'pharmacy': ['ph_bulk', 'pharma', 'pharma', 'pharma_bottle', 'pharma', 'care'],
    'stationery': ['st_bulk', 'stationery', 'stationery', 'stationery', 'stationery', 'stationery'],
    'hardware': ['hw_bulk', 'hardware', 'hardware', 'paint', 'hardware', 'paint'],
    'electronics': ['el_bulk', 'electronics', 'electronics', 'electronics', 'el_misc', 'electronics'],
    'farsan': ['bulk', 'sweets_box', 'snack', 'snack', 'sweets_box', 'snack'],
})
CLOTHS = ['cloth_saffron', 'cloth_pink', 'cloth_teal', 'cloth_cream', 'jar_red', 'jar_blue', 'pack_purple', 'jar_green', 'pack_yellow']


def cloth_rack(width=1.8, depth=0.4, height=2.4, finish='sheesham_teak', shelves=6, variant=0, fill=0.92, wear=0.2, lod='lod0'):
    """The cloth merchant's wall rack: open pigeonholes floor to ceiling, packed with folded bolts and saree packs in
    many colours, a few pulled half out. Grouped stock (static)."""
    M = Mesh(); W, D = width / 2, depth / 2; rng = random.Random(1500 + variant)
    wd = wood(finish, wear)
    for x in (-W, W - 0.025, -0.0125):
        box(M, wd, (x, -D, 0, x + 0.025, D, height), skip=('bottom',))
    box(M, wd, (-W, D - 0.012, 0, W, D, height), skip=('bottom', '+y'))
    zs = [0.06 + k * (height - 0.12) / shelves for k in range(shelves + 1)]
    for z in zs:
        box(M, wd, (-W + 0.025, -D, z - 0.02, W - 0.025, D - 0.012, z), skip=('bottom',) if z > 0.1 else ())
    for a, b in zip(zs[:-1], zs[1:]):
        for x0, x1 in ((-W + 0.03, -0.02), (0.02, W - 0.03)):
            x = x0
            while x < x1 - 0.12:
                w = rng.uniform(0.16, 0.3); w = min(w, x1 - x)
                if rng.random() < fill:
                    n = rng.randint(2, 5) if _lo(lod) else 1
                    hh = min(b - a - 0.05, rng.uniform(0.18, 0.32)); out = 0.05 if rng.random() < 0.15 else 0.0
                    for k in range(n):
                        z0 = a + k * hh / n
                        box(M, tint(rng.choice(CLOTHS), 0.1), (x + 0.005, -D + 0.02 - out, z0, x + w - 0.005, D - 0.02, z0 + hh / n - 0.004),
                            skip=('bottom', '+y'))
                x += w + 0.01
    return M


def garment_rail(width=1.5, depth=0.5, height=1.7, variant=0, kind='kurta', lod='lod0'):
    """A chrome rail on two T-legs with garments on hangers (kurtas, shirts, blouses): each hanging piece a thin panel.
    Heavy movable; garments are cloth (flexible sway later)."""
    M = Mesh(); W, D = width / 2, depth / 2; rng = random.Random(1600 + variant)
    st = tint('steel')
    for x in (-W + 0.02, W - 0.04):
        box(M, st, (x, -0.015, 0.03, x + 0.02, 0.015, height), skip=('bottom',))
        box(M, st, (x - 0.02, -D, 0.0, x + 0.04, D, 0.03))
    box(M, st, (-W, -0.01, height - 0.02, W, 0.01, height))
    n = 14 if _lo(lod) else 6
    for k in range(n):
        x = -W + 0.1 + k * (width - 0.2) / max(1, n - 1)
        L = rng.uniform(0.7, 1.05) if kind == 'kurta' else rng.uniform(0.55, 0.75)
        ww = rng.uniform(0.38, 0.46) / 2
        box(M, tint(rng.choice(CLOTHS), 0.05), (x - 0.012, -ww, height - 0.07 - L, x + 0.012, ww, height - 0.07), skip=('bottom',))
    return M


def pegboard_tools(width=1.2, height=1.0, variant=0, lod='lod0'):
    """A perforated hardboard on the wall with hand tools hung on hooks: spanners, a hammer, saws, pliers, a coil of
    wire, tape rolls. Mounted, origin at its centre on the wall, facing -y. The tools are grouped (static display)."""
    M = Mesh(); W, Hh = width / 2, height / 2; rng = random.Random(1700 + variant)
    box(M, tint('plaster_shelf'), (-W, -0.012, -Hh, W, 0.0, Hh), skip=('+y',))
    st, dk, rd = tint('steel'), tint('steel_dark'), tint('plastic_red')
    for r in range(3):
        for c in range(5 if _lo(lod) else 3):
            x = -W + 0.12 + c * (width - 0.24) / (4 if _lo(lod) else 2); z = Hh - 0.18 - r * 0.32
            k = rng.choice(['spanner', 'hammer', 'saw', 'pliers', 'coil', 'tape'])
            if k == 'spanner':
                box(M, st, (x - 0.012, -0.03, z - 0.12, x + 0.012, -0.018, z + 0.08), skip=('+y',))
            elif k == 'hammer':
                box(M, wood('sheesham_honey'), (x - 0.012, -0.03, z - 0.14, x + 0.012, -0.018, z + 0.06), skip=('+y',))
                box(M, dk, (x - 0.05, -0.035, z + 0.04, x + 0.05, -0.018, z + 0.08), skip=('+y',))
            elif k == 'saw':
                box(M, st, (x - 0.1, -0.02, z - 0.03, x + 0.1, -0.016, z + 0.06), skip=('+y',))
                box(M, rd, (x + 0.1, -0.03, z - 0.03, x + 0.14, -0.016, z + 0.07), skip=('+y',))
            elif k == 'pliers':
                box(M, rd, (x - 0.02, -0.03, z - 0.12, x + 0.02, -0.018, z), skip=('+y',))
                box(M, st, (x - 0.015, -0.03, z, x + 0.015, -0.018, z + 0.06), skip=('+y',))
            elif k == 'coil':
                lathe(M, tint('jar_red' if rng.random() < 0.5 else 'pack_yellow'), (x, -0.05, z), [(0.07, 0.0), (0.07, 0.03)], sides=8)
                for j in range(len(M.v) - 16, len(M.v)):
                    vx, vy, vz = M.v[j]; M.v[j] = (vx, -0.05 + (vz - z) * -0.0 - (vz - z), z + (vy + 0.05))
            else:
                cyl(M, tint('black_rubber'), x, -0.05, z - 0.03, z + 0.02, 0.045, sides=6)
    return M


def hardware_bins(width=1.0, depth=0.45, height=1.0, variant=0, lod='lod0'):
    """A stepped steel stand of open bins: nails, screws, bolts, washers, hinges sold loose by weight. Static."""
    M = Mesh(); W, D = width / 2, depth / 2; rng = random.Random(1800 + variant)
    dk = tint('steel_dark')
    for k in range(3):
        y0 = -D + k * depth / 3; z0 = height * (k + 1) / 3 - 0.18
        box(M, dk, (-W, y0, 0, W, y0 + depth / 3, z0))
        for j in range(4):
            x0 = -W + j * width / 4 + 0.015
            box(M, tint(rng.choice(['steel', 'steel', 'brass', 'steel_dark']), 0.2), (x0, y0 + 0.02, z0, x0 + width / 4 - 0.03, y0 + depth / 3 - 0.02, z0 + 0.1),
                skip=('bottom',))
            if _lo(lod):
                box(M, dk, (x0 - 0.01, y0, z0, x0, y0 + depth / 3, z0 + 0.14), skip=('bottom',))
    return M


def pipe_bundle(length=2.2, count=7, lod='lod0'):
    """PVC and GI pipes leaning against the wall in a bundle tied with twine. Heavy movable (a bundle; pipes scatter
    when the twine is cut). Origin at the foot of the bundle; it leans back toward +y."""
    M = Mesh(); rng = random.Random(19)
    n = count if _lo(lod) else 3
    for k in range(n):
        x = -0.12 + k * 0.24 / max(1, n - 1); r = rng.choice([0.02, 0.025, 0.03])
        c = tint(rng.choice(['plastic_white', 'plastic_white', 'steel', 'plastic_blue']))
        i0 = len(M.v)
        lathe(M, c, (x, 0, 0), [(r, 0.0), (r, length - rng.uniform(0, 0.3))], sides=6 if _lo(lod) else 4)
        for j in range(i0, len(M.v)):
            vx, vy, vz = M.v[j]; M.v[j] = (vx, vy + vz * 0.12, vz * 0.993)
    return M


def _merge(M, H):
    """Append mesh H's vertices and faces to M (same materials)."""
    o = len(M.v); M.v += H.v
    for f, m, uv in zip(H.f, H.m, H.uv):
        M.face([o + i for i in f], H.slots[m], uv)


SWEETS = {  # (tint, shape) -> (name of a 250 g box, price in credits)
    ('pack_yellow', 'cube'): ('Kesar barfi', 160), ('pack_orange', 'ring'): ('Jalebi', 90), ('pack_yellow', 'ball'): ('Motichoor ladoo', 120),
    ('pack_white', 'cube'): ('Kaju katli', 250), ('sack_white', 'cube'): ('Mawa barfi', 150), ('cloth_pink', 'cube'): ('Rose barfi', 150),
    ('jar_green', 'cube'): ('Pista barfi', 220), ('tea_brown', 'ball'): ('Gulab jamun', 110)}


def sweets_trays(width=2.0, depth=0.68, variant=0, lod='lod0'):
    """The mithai display's trays and what is heaped on each: [(tray box, (tint, shape), [heap Mesh per 250 g box])].
    One seeded order, shared by the case's own baked heaps and the shop's sellable boxes (shop_shelves), so both agree."""
    W, D = width / 2, depth / 2; rng = random.Random(2100 + variant)
    SW = list(SWEETS)
    out = []
    for t, z in enumerate((0.35, 0.58, 0.8)):
        for j in range(5):
            x0 = -W + 0.06 + j * (width - 0.12) / 5; x1 = x0 + (width - 0.12) / 5 - 0.04
            y0 = -D + 0.12 + t * 0.12
            col, kind = rng.choice(SW)
            heaps = []
            for b in range(2):                               # front row and back row: one 250 g box each
                H = Mesh()
                if _lo(lod):
                    for a in range(4):
                        xx = x0 + 0.02 + a * (x1 - x0 - 0.04) / 4; yy = y0 + 0.03 + b * 0.12
                        if kind == 'ball':
                            cyl(H, tint(col), xx + 0.03, yy + 0.04, z + 0.02, z + 0.07, 0.025, sides=5)
                        else:
                            box(H, tint(col), (xx, yy, z + 0.02, xx + (x1 - x0 - 0.04) / 4 - 0.01, yy + 0.1, z + 0.045))
                else:
                    box(H, tint(col), (x0 + 0.01, y0 + 0.02 + b * 0.12, z + 0.02, x1 - 0.01, y0 + 0.14 + b * 0.12, z + 0.06))
                heaps.append(H)
            out.append(((x0, y0, z, x1, y0 + 0.28, z + 0.02), (col, kind), heaps))
    return out


def sweets_display(width=2.0, depth=0.68, height=1.05, variant=0, lod='lod0', stock=True):
    """The mithai display: a steel-framed glass case with three tiers of steel trays heaped with sweets (barfi,
    jalebi, ladoo, kaju katli, peda), a white top with a weighing scale area. Static (glass cracks). 2026-12-12 (his
    brief: the sweet mart sells mithai): stock=False leaves the trays bare; shop_shelves heaps them with sellable boxes
    from sweets_trays (same seed, same look)."""
    M = Mesh(); W, D = width / 2, depth / 2
    st = tint('steel'); g = tint('glass_clear')
    box(M, tint('enamel_white'), (-W, -D + 0.05, 0, W, D, 0.35))
    for tray, _, heaps in sweets_trays(width, depth, variant, lod):
        box(M, st, tray)
        if stock:
            for H in heaps:
                _merge(M, H)
    for k in range(3):
        x = -W + k * width / 2
        box(M, st, (x - 0.015 if k else x, -D, 0.35, (x + 0.015) if k < 2 else x, D, height - 0.03), skip=('bottom',))
    for q in (((-W, -D + 0.002, 0.35), (W, -D + 0.002, 0.35), (W, -D + 0.002, height - 0.03), (-W, -D + 0.002, height - 0.03)),
              ((-W, -D, height - 0.03), (W, -D, height - 0.03), (W, D, height - 0.03), (-W, D, height - 0.03))):
        i = len(M.v); M.v += list(q); M.face([i, i + 1, i + 2, i + 3], g, [(0, 0), (1, 0), (1, 1), (0, 1)])
    box(M, st, (-W, D - 0.06, height - 0.03, W, D, height))
    return M


def kadhai_big(r=0.32, height=0.16, lod='lod0'):
    """The halwai's big iron kadhai with oil and a long jhara (slotted ladle): sweets and farsan are fried in front of
    the customer. Heavy movable; hot oil spills."""
    M = Mesh(); s = 12 if _lo(lod) else 8
    lathe(M, tint('black_rubber'), (0, 0, 0), [(r * 0.3, 0.0), (r * 0.8, height * 0.6), (r, height)], sides=s)
    cyl(M, tint('pack_orange'), 0, 0, height * 0.7, height * 0.72, r * 0.86, sides=s)
    for x in (-r - 0.03, r):
        box(M, tint('black_rubber'), (x, -0.02, height - 0.03, x + 0.03, 0.02, height), skip=())
    box(M, tint('steel'), (0.05, -0.01, height, r + 0.18, 0.01, height + 0.015), skip=())
    return M


def repair_bench(width=1.6, depth=0.6, height=0.8, variant=0, lod='lod0'):
    """The phone and ear-link repair bench: a laminated table with a grey ESD mat, a soldering station, a magnifier
    lamp, a parts tray, opened handsets, and a 2300 diagnostic pad that plays a device's sound test. Static (the
    handsets on it are separate props)."""
    M = Mesh(); W, D = width / 2, depth / 2
    lam = tint('plaster_shelf'); dk = tint('steel_dark')
    box(M, lam, (-W, -D, height - 0.04, W, D, height))
    for x in (-W + 0.03, W - 0.07):
        for y in (-D + 0.03, D - 0.07):
            box(M, dk, (x, y, 0, x + 0.04, y + 0.04, height - 0.04), skip=('bottom', 'top'))
    box(M, tint('almirah_grey'), (-W + 0.1, -D + 0.05, height, W - 0.5, D - 0.05, height + 0.004))           # ESD mat
    box(M, tint('black_rubber'), (W - 0.45, D - 0.25, height, W - 0.25, D - 0.08, height + 0.1))           # soldering station
    box(M, tint('screen_teal'), (W - 0.43, D - 0.252, height + 0.05, W - 0.27, D - 0.25, height + 0.08), skip=('+y',))
    box(M, dk, (W - 0.2, D - 0.12, height, W - 0.17, D - 0.09, height + 0.45))                          # lamp arm
    lathe(M, tint('plastic_white'), (W - 0.3, D - 0.15, height + 0.38), [(0.0, 0.0), (0.08, 0.03), (0.09, 0.06)], sides=8)
    if _lo(lod):
        for k in range(6):
            box(M, tint(['jar_red', 'pack_yellow', 'jar_blue', 'pack_white', 'jar_green', 'steel'][k]),
                (-W + 0.12 + k * 0.05, D - 0.14, height + 0.004, -W + 0.16 + k * 0.05, D - 0.08, height + 0.03))
        box(M, tint('black_rubber'), (-0.2, -0.1, height + 0.004, 0.05, 0.1, height + 0.03))               # diagnostic pad
        box(M, tint('screen_teal'), (-0.18, -0.08, height + 0.03, 0.03, 0.08, height + 0.032))
    return M


def phone_handset(width=0.075, depth=0.155, height=0.01, open_case=False, lod='lod0'):
    """A phone (Vani Talk 5): a slab with a dark screen; open_case shows the board. Movable, breakable (screen)."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('black_rubber'), (-W, -D, 0, W, D, height))
    box(M, tint('pack_green' if open_case else 'steel_dark'), (-W + 0.004, -D + 0.008, height, W - 0.004, D - 0.008, height + 0.001), skip=('bottom',))
    return M


def sewing_table(width=1.1, depth=0.55, height=0.78, lod='lod0'):
    """The tailor's treadle-style sewing table (with a 2300 quiet motor): a wooden top, black iron legs and treadle,
    the machine head, a thread spool and a cloth piece under the needle. Heavy movable."""
    M = Mesh(); W, D = width / 2, depth / 2; bk = tint('black_rubber')
    box(M, wood('sheesham_honey', 0.2), (-W, -D, height - 0.035, W, D, height))
    for x in (-W + 0.05, W - 0.09):
        box(M, bk, (x, -D + 0.05, 0, x + 0.04, D - 0.05, height - 0.035), skip=('bottom', 'top'))
    box(M, bk, (-W + 0.1, -D + 0.08, 0.08, W - 0.1, -D + 0.3, 0.1))                                     # treadle
    box(M, bk, (-0.3, -0.06, height, 0.18, 0.08, height + 0.08))                                         # machine bed
    box(M, bk, (0.08, -0.06, height + 0.08, 0.18, 0.08, height + 0.3))                                   # pillar
    box(M, bk, (-0.28, -0.05, height + 0.24, 0.18, 0.07, height + 0.33))                                 # arm
    box(M, tint('steel'), (-0.28, -0.02, height + 0.12, -0.26, 0.0, height + 0.24))                     # needle bar
    if _lo(lod):
        cyl(M, tint('jar_red'), 0.12, 0.02, height + 0.33, height + 0.38, 0.015, sides=6)
        box(M, tint('cloth_teal'), (-W + 0.05, -D + 0.05, height, -0.1, D - 0.1, height + 0.006))
        box(M, tint('screen_teal'), (0.17, -0.062, height + 0.12, 0.181, -0.04, height + 0.16), skip=())
    return M


def dress_form(height=1.6, lod='lod0'):
    """A tailor's dress form on a tripod wearing a half-stitched blouse. Movable."""
    M = Mesh(); s = 8 if _lo(lod) else 6
    for a in (0, 2.1, 4.2):
        x, y = 0.22 * math.cos(a), 0.22 * math.sin(a)
        box(M, tint('steel_dark'), (min(0, x) - 0.01, min(0, y) - 0.01, 0, max(0, x) + 0.01, max(0, y) + 0.01, 0.03))
    cyl(M, tint('steel_dark'), 0, 0, 0.0, height - 0.65, 0.012, sides=4)
    lathe(M, tint('sack_white'), (0, 0, height - 0.65), [(0.13, 0.0), (0.16, 0.18), (0.13, 0.32), (0.17, 0.48), (0.08, 0.6), (0.03, 0.65)], sides=s)
    lathe(M, tint('cloth_pink'), (0, 0, height - 0.37), [(0.137, 0.0), (0.177, 0.2), (0.09, 0.32)], sides=s)
    return M


def photocopier(width=0.65, depth=0.6, height=1.05, lod='lod0'):
    """The print-copy machine (2300: it reads a page aloud as it copies): a grey body, a lid, paper trays, a teal
    panel. Heavy movable."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, tint('almirah_grey'), (-W, -D, 0.08, W, D, height - 0.08))
    box(M, tint('black_rubber'), (-W + 0.02, -D + 0.02, 0.0, W - 0.02, D - 0.02, 0.08), skip=('bottom',))
    box(M, tint('plastic_white'), (-W, -D, height - 0.08, W, D, height))
    box(M, tint('screen_teal'), (W - 0.25, -D - 0.002, height - 0.2, W - 0.05, -D, height - 0.12), skip=('+y',))
    if _lo(lod):
        for z in (0.25, 0.45):
            box(M, tint('plastic_white'), (-W + 0.05, -D - 0.02, z, W - 0.05, -D, z + 0.12), skip=('+y',))
        box(M, tint('pack_white'), (-W - 0.2, -0.15, height - 0.35, -W, 0.15, height - 0.3))            # output tray with paper
    return M


def shutter_curtain(width=3.0, height=2.7, padlock=True, wear=0.3, lod='lod0'):
    """A rolling shutter pulled down and locked (a closed shop): corrugated steel slats in the opening plane, a bottom
    rail with a padlock. Static; blocks the opening while down. Origin at the opening centre on the floor, facing -y."""
    M = Mesh(); W = width / 2; st = tint('steel', wear)
    n = 24 if _lo(lod) else 6
    for k in range(n):
        z0 = k * height / n
        i = len(M.v)
        M.v += [(-W, -0.02, z0), (W, -0.02, z0), (W, -0.04, z0 + height / n * 0.5), (-W, -0.04, z0 + height / n * 0.5),
                (-W, -0.02, z0 + height / n), (W, -0.02, z0 + height / n)]
        M.face([i, i + 1, i + 2, i + 3], st, [(0, z0), (width, z0), (width, z0 + 0.05), (0, z0 + 0.05)])
        M.face([i + 3, i + 2, i + 5, i + 4], st, [(0, z0 + 0.05), (width, z0 + 0.05), (width, z0 + 0.1), (0, z0 + 0.1)])
    box(M, tint('steel_dark'), (-W, -0.06, 0.0, W, -0.0, 0.06))
    if padlock:
        for x in (-W + 0.3, W - 0.3):
            box(M, tint('brass'), (x - 0.03, -0.1, 0.0, x + 0.03, -0.06, 0.07))
    return M


ITEMS2 = dict(cloth_rack=cloth_rack, garment_rail=garment_rail, pegboard_tools=pegboard_tools, hardware_bins=hardware_bins,
              pipe_bundle=pipe_bundle, sweets_display=sweets_display, kadhai_big=kadhai_big, repair_bench=repair_bench,
              phone_handset=phone_handset, sewing_table=sewing_table, dress_form=dress_form, photocopier=photocopier,
              shutter_curtain=shutter_curtain)
ITEMS.update(ITEMS2)
BOX.update(cloth_rack=(1.8, 0.46, 2.4), garment_rail=(1.5, 0.5, 1.7), pegboard_tools=(1.26, 0.18, 1.0), hardware_bins=(1.0, 0.45, 1.0),
           pipe_bundle=(0.3, 0.6, 2.2), sweets_display=(2.0, 0.68, 1.05), kadhai_big=(1.0, 0.66, 0.18), repair_bench=(1.6, 0.6, 1.3),
           phone_handset=(0.075, 0.155, 0.012), sewing_table=(1.1, 0.55, 1.17), dress_form=(0.5, 0.45, 1.6), photocopier=(1.05, 0.64, 1.05),
           shutter_curtain=(3.0, 0.2, 2.7))
BUDGET.update(cloth_rack=2400, garment_rail=260, pegboard_tools=300, hardware_bins=300, pipe_bundle=180, sweets_display=1700, kadhai_big=120,
              repair_bench=260, phone_handset=24, sewing_table=200, dress_form=160, photocopier=110, shutter_curtain=320)
MOUNT_Z.update(pegboard_tools='centre')
PHYS.update({
    'cloth_rack': _ph('static', 'sheesham', 60, restock='grouped stock'),
    'garment_rail': _ph('heavy', 'steel', 18, contents='garments (cloth)', restock='per rail'),
    'pegboard_tools': _ph('mounted', 'painted_wood', 10, mount=dict(break_impulse=80, keep_parts=False), restock='grouped stock'),
    'hardware_bins': _ph('static', 'steel', 60, contents='loose nails and screws spill', restock='grouped stock'),
    'pipe_bundle': _ph('heavy', 'plastic', 25, stages=[(0.3, 'spill')], contents='pipes scatter', restock='per bundle'),
    'sweets_display': _ph('static', 'steel', 90, stages=[(0.5, 'crack_texture')], restock='grouped stock (daily)'),
    'kadhai_big': _ph('heavy', 'steel', 22, hp=300, threshold=12, contents='hot oil', spill_tilt_deg=20),
    'repair_bench': _ph('static', 'painted_wood', 35),
    'phone_handset': _ph('movable', 'electronics', 0.2, hp=10, stages=[(0.5, 'screen'), (0.0, 'screen')], grabbable=True, screen=True),
    'sewing_table': _ph('heavy', 'steel', 40, hp=200),
    'dress_form': _ph('movable', 'fabric', 6, hp=40, grabbable=False),
    'photocopier': _ph('heavy', 'electronics', 45, hp=120, stages=[(0.5, 'screen')], screen=True),
    'shutter_curtain': _ph('static', 'steel', 60),
    'fridge_single': _ph('heavy', 'steel', 45, hp=150, threshold=10, stages=[(0.6, 'scuff')]),
    'almirah_steel': _ph('heavy', 'steel', 55, hp=200, threshold=10, stages=[(0.6, 'scuff')]),
    'store_rack_steel': _ph('static', 'steel', 30, restock='grouped stock'),
})
for _k, _f in ITEMS2.items():
    S.ITEMS.setdefault(_k, _f); IL.ITEMS.setdefault(_k, _f)
S.BOX.update(BOX); S.BUDGET.update(BUDGET)


import interior_library_home  # noqa: E402,F401  household props register themselves here (2026-12-09)
import interior_library_outdoor  # noqa: E402,F401  v6 street and yard items (2026-12-12)
