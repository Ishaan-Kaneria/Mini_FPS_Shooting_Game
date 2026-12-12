"""Kesar interior library, the building set's share (kitchen and appliances, shop and stock, storage, bath, utility).

The building-set companion of the bungalow session's interior_library.py (which it imports read-only for the shared
grayscale masters, materials, Mesh, block and lathe; that file is not edited here). Conventions:
BuildingApproval/CONVENTIONS.md "Interior library": pivot at the floor centre of the footprint, width along x, back
toward +y, metres; the mesh stays inside the item's blocking box (BOX below, the checker's `type` size); LOD0 and LOD1
from the same parameters; colour by tinting the shared masters, never new textures.

Pilot (approved 2026-12-08): kitchen_platform_a, gas_stove_2b, fridge_single, almirah_steel, shop_counter_a,
shop_shelf_bay, stock_block_tins, stock_block_packets, stock_block_cloth, wc_western.

Stand-alone (library pilot file, close-up renders, stats and QA):

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/interior_library_set.py -- BuildingApproval/InteriorLibrary_v1/SET_PILOT
"""
import math
import sys
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library as IL                      # shared masters and primitives (read-only use)
from interior_library import Mesh, block, lathe

TEX = IL.TEX
_MAT = {}

# ---------------------------------------------------------------------- the set's palette (tints on the shared masters)
TINTS = {
    'steel': ((0.62, 0.64, 0.66), 'wear', 0.05),          # stainless: faint brushed mottling
    'steel_dark': ((0.30, 0.32, 0.34), 'wear', 0.06),
    'almirah_grey': ((0.50, 0.55, 0.55), 'wear', 0.08),   # the Godrej grey-green
    'almirah_maroon': ((0.42, 0.13, 0.12), 'wear', 0.08),
    'enamel_white': ((0.86, 0.86, 0.84), 'wear', 0.05),
    'enamel_cream': ((0.85, 0.80, 0.68), 'wear', 0.06),
    'ceramic': ((0.92, 0.92, 0.90), 'wear', 0.03),
    'granite_black': ((0.12, 0.12, 0.13), 'grain', 0.35),  # speckle from the grain master
    'kota_stone': ((0.52, 0.56, 0.48), 'grain', 0.25),
    'tile_white': ((0.88, 0.88, 0.86), 'weave', 0.06),
    'plaster_shelf': ((0.80, 0.77, 0.70), 'wear', 0.10),
    'tin_red': ((0.62, 0.16, 0.12), 'print', 0.30), 'tin_yellow': ((0.80, 0.62, 0.15), 'print', 0.30),
    'pack_blue': ((0.20, 0.32, 0.55), 'print', 0.35), 'pack_green': ((0.26, 0.48, 0.24), 'print', 0.35),
    'pack_orange': ((0.85, 0.45, 0.12), 'print', 0.35),
    'cloth_saffron': ((0.88, 0.50, 0.12), 'weave', 0.30), 'cloth_pink': ((0.78, 0.30, 0.45), 'weave', 0.30),
    'cloth_teal': ((0.14, 0.45, 0.45), 'weave', 0.30), 'cloth_cream': ((0.88, 0.82, 0.66), 'weave', 0.30),
    'black_rubber': ((0.06, 0.06, 0.06), 'wear', 0.02),
}


def tint(key, wear=0.0):
    """A tinted material on one of the shared grayscale masters (Workbench preview bakes the tint into an image;
    in Unity the same master is tinted on the material)."""
    name = f'LIB_set_{key}_w{int(wear * 10)}'
    if name in _MAT:
        return _MAT[name]
    base, master, amount = TINTS[key]
    t = IL._dt()
    g = t[master][..., None]
    base = np.array(base)
    rgb = base * (1 - amount + amount * 2 * g)
    if wear > 0:
        metal = key.startswith(('steel', 'alu', 'brass'))       # metal wears as faint scuffs, not blotches (his review)
        wm = (t['wear'] > 1 - wear * (0.25 if metal else 0.6))[..., None]
        rgb = np.where(wm, rgb * (0.94 if metal else 0.82) + (0.02 if metal else 0.05), rgb)
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*base, 1)
    m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes.get('Principled BSDF')
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = IL._img(f'T_{name}', rgb)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.35 if key.startswith(('steel', 'enamel', 'ceramic', 'granite')) else 0.8
    if key.startswith(('steel', 'alu', 'brass')):
        bsdf.inputs['Metallic'].default_value = 0.8
    nt.nodes.active = tex
    m['lib_master'] = master; m['lib_tint'] = list(base)
    _MAT[name] = m
    return m


def wood(key, wear=0.0):
    return IL.material('wood', key, wear)


def box(M, mat, b, skip=('bottom',)):
    """A plain box (x0, y0, z0, x1, y1, z1), world-scaled UVs, 10-12 triangles."""
    x0, y0, z0, x1, y1, z1 = b
    i = len(M.v)
    M.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    F = {'bottom': ([0, 3, 2, 1], 'xy'), 'top': ([4, 5, 6, 7], 'xy'), '-y': ([0, 1, 5, 4], 'xz'), '+y': ([2, 3, 7, 6], 'xz'),
         '-x': ([3, 0, 4, 7], 'yz'), '+x': ([1, 2, 6, 5], 'yz')}
    for k, (q, ax) in F.items():
        if k in skip:
            continue
        idx = [i + a for a in q]
        uv = [((M.v[j][0], M.v[j][1]) if ax == 'xy' else (M.v[j][0], M.v[j][2]) if ax == 'xz' else (M.v[j][1], M.v[j][2])) for j in idx]
        M.face(idx, mat, uv)


def cyl(M, mat, cx, cy, z0, z1, r, sides=8, top=True):
    lathe(M, mat, (cx, cy, z0), [(r, 0.0), (r, z1 - z0)], sides=sides)
    if top:
        i = len(M.v)
        for s in range(sides):
            a = 2 * math.pi * s / sides
            M.v.append((cx + r * math.cos(a), cy + r * math.sin(a), z1))
        M.face(list(range(i, i + sides)), mat, [(M.v[k][0], M.v[k][1]) for k in range(i, i + sides)])


def _lo(lod):
    return lod == 'lod0'


# ---------------------------------------------------------------------- items
def kitchen_platform_a(width=2.4, depth=0.6, height=0.9, top='granite_black', body='tile_white', sink_at=0.35, sink=True, splash=False, shelves=2,
                       wear=0.15, lod='lod0'):
    """The Indian kitchen platform: a masonry counter with a stone top, open shelf recesses under it (pots, cylinder),
    a steel sink set in the top, a tiled splash strip on the back wall. sink_at: sink centre as a fraction of width."""
    M = Mesh(); W, D = width / 2, depth / 2
    tz = 0.03
    stone, tile, shelf, steel = tint(top, wear), tint(body, wear), tint('plaster_shelf', wear), tint('steel')
    bay = (width - 0.1 * (shelves + 1)) / max(shelves, 1)
    # body: piers and a back, with the recesses open to the front
    for k in range(shelves + 1):
        x = -W + k * (bay + 0.1)
        box(M, tile, (x, -D + 0.02, 0, x + 0.1, D, height - tz))
    box(M, shelf, (-W, D - 0.04, 0, W, D, height - tz), skip=('bottom', '-x', '+x'))
    for k in range(shelves):
        x = -W + 0.1 + k * (bay + 0.1)
        box(M, shelf, (x, -D + 0.04, 0.0, x + bay, D - 0.04, 0.06))               # recess floor
        if _lo(lod):
            box(M, shelf, (x, -D + 0.08, 0.40, x + bay, D - 0.04, 0.44))          # mid shelf
    # top slab with a rounded front edge, the sink set into it
    block(M, stone, (0, 0, height - tz), (width, depth, tz), r=0.012, seg=1, vseg=1)
    sx = -W + sink_at * width
    if splash:                                                                     # wall tiles: usually the building's finish
        box(M, tile, (-W, D - 0.02, height, W, D, height + 0.6), skip=('bottom',))
    if not sink:
        return M
    box(M, steel, (sx - 0.25, -D + 0.12, height - 0.005, sx + 0.25, D - 0.1, height + 0.004), skip=('bottom',))
    if _lo(lod):
        box(M, tint('steel_dark'), (sx - 0.21, -D + 0.16, height + 0.004, sx + 0.21, D - 0.14, height + 0.005), skip=('bottom', '-x', '+x', '-y', '+y'))
        lathe(M, steel, (sx, D - 0.06, height), [(0.012, 0.0), (0.012, 0.22), (0.008, 0.25)], sides=6)    # tap
    return M


def gas_stove_2b(width=0.7, depth=0.4, height=0.1, wear=0.2, lod='lod0'):
    """Two-burner steel gas stove on the platform (sits on top: its own z in the layout). Pan supports reach the box top."""
    M = Mesh(); W, D = width / 2, depth / 2
    steel, dark = tint('steel', wear), tint('steel_dark', wear)
    hb = height - 0.035
    box(M, steel, (-W, -D, 0, W, D, hb))
    for x in (-W * 0.5, W * 0.5):
        cyl(M, dark, x, 0.02, hb, hb + 0.012, 0.08, sides=6)
        if _lo(lod):
            for a in range(3):                                                     # three pan-support fingers
                ang = math.pi / 2 + a * 2 * math.pi / 3
                px, py = x + 0.07 * math.cos(ang), 0.02 + 0.07 * math.sin(ang)
                box(M, dark, (px - 0.008, py - 0.008, hb, px + 0.008, py + 0.008, height))
    if _lo(lod):
        for x in (-W * 0.5, W * 0.5):
            box(M, dark, (x - 0.02, -D - 0.0, 0.025, x + 0.02, -D + 0.0001, 0.055), skip=('bottom', '+y', '-x', '+x', 'top'))   # knob plate
    return M


def fridge_single(width=0.6, depth=0.65, height=1.5, finish='enamel_white', wear=0.15, lod='lod0'):
    M = Mesh(); W, D = width / 2, depth / 2
    body, dark = tint(finish, wear), tint('black_rubber')
    block(M, body, (0, 0.01, 0.05), (width, depth - 0.02, height - 0.05), r=0.03, seg=2 if _lo(lod) else 1, vseg=1)
    box(M, dark, (-W + 0.03, -D + 0.04, 0, W - 0.03, D - 0.06, 0.05))              # plinth
    zf = height * 0.78
    box(M, dark, (-W + 0.01, -D + 0.005, zf - 0.006, W - 0.01, -D + 0.012, zf + 0.006), skip=('bottom', '+y'))   # door gap
    hx = W - 0.06
    box(M, tint('steel'), (hx - 0.015, -D - 0.0, zf - 0.35, hx + 0.015, -D + 0.012, zf - 0.05), skip=('+y',))     # handle
    if _lo(lod):
        box(M, tint('steel'), (hx - 0.015, -D, zf + 0.05, hx + 0.015, -D + 0.012, zf + 0.2), skip=('+y',))
    return M


def almirah_steel(width=0.9, depth=0.5, height=1.8, finish='almirah_grey', wear=0.2, lod='lod0'):
    """The steel almirah (Godrej type): two doors, a key plate, a top cornice, short legs."""
    M = Mesh(); W, D = width / 2, depth / 2
    body, steel, dark = tint(finish, wear), tint('steel', wear), tint('steel_dark')
    for x in (-W + 0.04, W - 0.04):
        box(M, dark, (x - 0.025, -D + 0.04, 0, x + 0.025, -D + 0.09, 0.08))
        box(M, dark, (x - 0.025, D - 0.09, 0, x + 0.025, D - 0.04, 0.08))
    f = -D + 0.015                                                                     # door face (details stand proud of it)
    block(M, body, (0, 0.0075, 0.08), (width, depth - 0.015, height - 0.12), r=0.015, seg=1, vseg=1)
    box(M, body, (-W, -D, height - 0.04, W, D, height))                               # cornice
    box(M, dark, (-0.004, f - 0.004, 0.14, 0.004, f + 0.002, height - 0.1), skip=('+y',))     # the doors' meeting line
    box(M, steel, (0.02, -D, 0.95, 0.05, f, 1.2), skip=('+y',))                        # handle
    if _lo(lod):
        box(M, steel, (0.08, f - 0.006, 1.02, 0.14, f, 1.12), skip=('+y',))            # key plate
        for x0, x1 in ((-W + 0.06, -0.06), (0.06, W - 0.06)):                          # pressed door panels
            box(M, body, (x0, f - 0.006, 0.25, x1, f, height - 0.3), skip=('+y',))
    return M


def shop_counter_a(width=2.0, depth=0.6, height=0.95, finish='sheesham_teak', top='kota_stone', wear=0.25, glass=True, lod='lod0'):
    """Shop counter: wooden carcass, a kota-stone top, a glass display face toward the customer (-y)."""
    M = Mesh(); W, D = width / 2, depth / 2
    wd, stone = wood(finish, wear), tint(top, wear)
    box(M, wd, (-W, -D + 0.02, 0, W, D - 0.02, height - 0.04))
    block(M, stone, (0, 0, height - 0.04), (width, depth, 0.04), r=0.01, seg=1, vseg=1)
    if glass:
        g = IL.material('wood', finish, 0)          # frame strips in the same wood
        gl = bpy.data.materials.get('LIB_set_glass') or bpy.data.materials.new('LIB_set_glass')
        gl.diffuse_color = (0.62, 0.76, 0.80, 0.4)
        box(M, gl, (-W + 0.08, -D + 0.005, 0.2, W - 0.08, -D + 0.02, height - 0.12), skip=('bottom', '+y', '-x', '+x', 'top'))
        if _lo(lod):
            n = max(2, round(width / 0.6))
            for k in range(n + 1):
                x = -W + 0.08 + k * (width - 0.16) / n
                box(M, g, (x - 0.015, -D, 0.18, x + 0.015, -D + 0.02, height - 0.1), skip=('+y',))
    box(M, wd, (-W, -D, 0, W, -D + 0.02, 0.1), skip=('+y',))                          # plinth rail
    return M


def shop_shelf_bay(width=1.8, depth=0.45, height=2.2, finish='sheesham_honey', shelves=5, wear=0.25, lod='lod0'):
    """An empty wall shelving bay; stock blocks stand on its shelves (z = SHELF_Z)."""
    M = Mesh(); W, D = width / 2, depth / 2
    wd = wood(finish, wear)
    box(M, wd, (-W, D - 0.02, 0, W, D, height), skip=('bottom',))
    for x in (-W, W - 0.03):
        box(M, wd, (x, -D, 0, x + 0.03, D - 0.02, height))
    for z in shelf_z(height, shelves):
        box(M, wd, (-W + 0.03, -D, z - 0.025, W - 0.03, D - 0.02, z), skip=('-x', '+x') if _lo(lod) else ('-x', '+x', 'bottom'))
    box(M, wd, (-W + 0.03, -D, 0, W - 0.03, -D + 0.02, 0.08), skip=('bottom', '+y'))
    return M


def shelf_z(height=2.2, shelves=5):
    return [0.08 + k * (height - 0.12) / (shelves - 1) for k in range(shelves)]


def _row(M, width, depth, items, gap, make):
    x = -width / 2 + gap
    k = 0
    while x < width / 2 - gap:
        w = items[k % len(items)][0]
        if x + w > width / 2 - gap:
            break
        make(M, x, w, k)
        x += w + gap; k += 1


def stock_block_tins(width=1.7, depth=0.38, height=0.38, wear=0.0, lod='lod0'):
    """A shelf's worth of tins and jars (kirana): a front row of hexagonal tins in two colours; the rows behind read as
    one printed block (only the front row is ever seen in a shop)."""
    M = Mesh()
    cols = ['tin_red', 'tin_yellow']
    box(M, tint('pack_orange'), (-width / 2 + 0.02, -depth / 2 + 0.14, 0, width / 2 - 0.02, depth / 2 - 0.02, 0.24), skip=('bottom', '+y'))
    if _lo(lod):
        x = -width / 2 + 0.07; k = 0
        while x < width / 2 - 0.06:
            cyl(M, tint(cols[(k // 3) % 2]), x, -depth / 2 + 0.07, 0, (0.22, 0.28, 0.18)[k % 3], 0.06, sides=6)
            x += 0.135; k += 1
    else:
        box(M, tint('tin_red'), (-width / 2 + 0.02, -depth / 2 + 0.01, 0, width / 2 - 0.02, -depth / 2 + 0.13, 0.22), skip=('bottom',))
    return M


def stock_block_packets(width=1.7, depth=0.38, height=0.38, wear=0.0, lod='lod0'):
    """Boxes and packets (grocery, pharmacy, hardware): upright boxes in coloured runs."""
    M = Mesh()
    cols = ['pack_blue', 'pack_green', 'pack_orange', 'tin_yellow']
    x = -width / 2 + 0.02; k = 0
    while x < width / 2 - 0.12:
        w = (0.14, 0.2, 0.1, 0.16)[k % 4]; h = (0.3, 0.22, 0.34, 0.26)[k % 4]
        d = depth - 0.06 if _lo(lod) else depth - 0.04
        box(M, tint(cols[(k // 2) % 4]), (x, -depth / 2 + 0.02, 0, x + w, -depth / 2 + 0.02 + d, min(h, height)))
        x += w + 0.01; k += 1
    return M


def stock_block_cloth(width=1.7, depth=0.38, height=0.38, wear=0.0, open_back=True, lod='lod0'):
    """Folded cloth and saris in stacks (cloth shop, tailor): stacks of slabs in runs of colour, a slight step between."""
    M = Mesh()
    cols = ['cloth_saffron', 'cloth_pink', 'cloth_teal', 'cloth_cream']
    x = -width / 2 + 0.03; k = 0
    n = 4 if _lo(lod) else 1
    while x < width / 2 - 0.3:
        th = min(height, 0.32) / n
        for j in range(n):
            inset = 0.01 * (j % 2)
            box(M, tint(cols[(k + j) % 4]), (x + inset, -depth / 2 + 0.03 + inset, j * th, x + 0.3 - inset, depth / 2 - 0.03, (j + 1) * th - 0.003),
                skip=('bottom', '+y') if open_back else ('bottom',))
        x += 0.34; k += 1
    return M


def wc_western(width=0.4, depth=0.65, height=0.8, finish='ceramic', wear=0.05, lod='lod0'):
    """Western WC: a pedestal bowl and a cistern against the wall (+y)."""
    M = Mesh(); W, D = width / 2, depth / 2
    c = tint(finish, wear)
    sides = 10 if _lo(lod) else 6
    lathe(M, c, (0, -0.06, 0), [(0.11, 0.0), (0.12, 0.2), (0.17, 0.33), (0.18, 0.4)], sides=sides)          # pedestal and bowl
    lathe(M, tint('steel_dark'), (0, -0.06, 0.4), [(0.16, 0.0), (0.16, 0.012)], sides=sides)                # seat ring top
    box(M, c, (-W + 0.02, D - 0.2, 0.0, W - 0.02, D - 0.02, 0.42))                                         # back pedestal block
    block(M, c, (0, D - 0.11, 0.42), (width, 0.18, height - 0.42), r=0.02, seg=1, vseg=1)                  # cistern
    cyl(M, tint('ceramic', 0.2), 0, -0.06, 0.3, 0.31, 0.13, sides=sides)                                       # water in the bowl
    if _lo(lod):
        box(M, tint('steel'), (-0.03, D - 0.12, height, 0.03, D - 0.08, height + 0.0001), skip=('bottom', '-x', '+x', '-y', '+y'))
    return M


def chai_stove_bench(width=1.4, depth=0.6, height=0.9, finish='steel', wear=0.35, lod='lod0'):
    """The chaiwala's bench: a steel-clad counter with a one-burner stove, a dented kettle and a pan, glasses in a wire
    rack and a biscuit jar. Customers stand on the -y side."""
    M = Mesh(); W, D = width / 2, depth / 2
    body, dark, glassm = tint(finish, wear), tint('steel_dark', wear), tint('ceramic', 0.1)
    box(M, body, (-W, -D, 0, W, D, height - 0.03))
    box(M, tint('kota_stone', wear), (-W, -D, height - 0.03, W, D, height))
    cyl(M, dark, W - 0.3, 0.05, height, height + 0.08, 0.12, sides=6)                   # burner
    lathe(M, body, (W - 0.3, 0.05, height + 0.08), [(0.10, 0.0), (0.11, 0.09), (0.0, 0.1)], sides=8 if _lo(lod) else 6)   # pan
    if _lo(lod):
        lathe(M, body, (W - 0.75, 0.1, height), [(0.08, 0.0), (0.09, 0.12), (0.05, 0.18), (0.0, 0.2)], sides=8)   # kettle
        for k in range(5):                                                               # glasses in a row
            cyl(M, glassm, -W + 0.12 + k * 0.08, -D + 0.12, height, height + 0.09, 0.03, sides=6)
        cyl(M, tint('pack_orange'), -W + 0.62, 0.12, height, height + 0.25, 0.09, sides=8)   # biscuit jar
    return M


def bench_steel(width=1.5, depth=0.45, height=0.45, finish='steel', wear=0.3, lod='lod0'):
    """A steel customer bench (chai stall, waiting room): a slatted seat on two folded leg frames."""
    M = Mesh(); W, D = width / 2, depth / 2
    st, dark = tint(finish, wear), tint('steel_dark', wear)
    for x in (-W + 0.1, W - 0.14):
        box(M, dark, (x, -D + 0.03, 0, x + 0.04, D - 0.03, height - 0.04), skip=('bottom', 'top'))
    n = 4 if _lo(lod) else 1
    for k in range(n):
        y0 = -D + k * depth / n
        box(M, st, (-W, y0 + 0.01, height - 0.04, W, y0 + depth / n - 0.01, height))
    return M


def gaddi_bolster(width=2.0, depth=0.9, height=0.35, sheet='ceramic', bolster='cloth_saffron', wear=0.2, lod='lod0'):
    """The shopkeeper's gaddi: a low wooden platform with a white mattress sheet and a round takiya along the back."""
    M = Mesh(); W, D = width / 2, depth / 2
    box(M, wood('sheesham_teak', wear), (-W, -D, 0, W, D, 0.2))
    block(M, tint(sheet, wear), (0, 0, 0.2), (width - 0.04, depth - 0.04, 0.12), r=0.03, seg=1, vseg=1, puff=0.01 if _lo(lod) else 0.0)
    # bolster: a lathe cylinder lying along x at the back (built upright, then turned)
    i0 = len(M.v)
    lathe(M, tint(bolster, wear), (0, 0, 0), [(0.0, 0.0), (0.09, 0.02), (0.1, 0.1), (0.1, width - 0.4), (0.09, width - 0.32), (0.0, width - 0.3)],
          sides=8 if _lo(lod) else 6)
    for j in range(i0, len(M.v)):
        x, y, z = M.v[j]
        M.v[j] = (z - (width - 0.3) / 2, D - 0.13 + y, 0.32 + x - 0.0)
    return M


# ---------------------------------------------------------------------- transferred from the bungalow session (2026-12-08)
# CONVENTIONS.md "Ownership transfer": basin_mirror_a, shower_set_a, store_rack_steel, washing_machine_front,
# wash_sink_chokdi, utensils_kitchen_a. Copied unchanged (same parameters, pivots and boxes) so the bungalow v7 renders the
# same; refinements come after the bungalow session's comparison render. Registered with a plain assignment below.
from interior_library import fl, material, quad, disc, xform, _hard, _sq, _cush, _lay_y   # shared helpers (read-only use)


def basin_mirror(width=0.5, depth=0.4, height=0.85, lod='lod0'):
    """Pedestal washbasin with a pillar tap, a mirror cabinet above it, soap and a toothbrush tumbler on the shelf."""
    M = Mesh(); hi = lod == 'lod0'
    Cr = fl('ceramic')
    hx, hy = width / 2, depth / 2
    lathe(M, Cr, (0, hy - 0.15, 0), [(0.09, 0), (0.07, 0.15), (0.06, height - 0.18), (0.09, height - 0.12)], sides=8 if hi else 5)
    block(M, Cr, (0, 0.0, height - 0.16), (width, depth, 0.16), r=0.06, sag=0.06, **_hard(lod))
    lathe(M, fl('steel'), (0, hy - 0.06, height), [(0.02, 0), (0.015, 0.12), (0.012, 0.14)], sides=6)
    block(M, fl('steel'), (0, hy - 0.1, height + 0.11), (0.02, 0.1, 0.02), r=0.005, **_sq())
    block(M, material('wood', 'painted_white', 0.1), (0, hy - 0.06, height + 0.35), (width + 0.05, 0.12, 0.6), r=0.01, **_sq())
    quad(M, fl('mirror'), (-width / 2, hy - 0.121, height + 0.4), (width / 2, hy - 0.121, height + 0.4),
         (width / 2, hy - 0.121, height + 0.9), (-width / 2, hy - 0.121, height + 0.9))
    block(M, fl('ceramic'), (0, hy - 0.08, height + 0.3), (width + 0.05, 0.12, 0.02), r=0.004, **_sq())          # glass shelf
    if hi:
        lathe(M, fl('plastic_green'), (0.17, hy - 0.08, height + 0.32), [(0.03, 0), (0.035, 0.1)], sides=6)
    return M


def shower_set(width=0.9, depth=0.9, lod='lod0'):
    """Bathroom wet corner: wall mixer, a riser rail and shower head, a geyser, and the bucket and mug on the floor."""
    M = Mesh(); hi = lod == 'lod0'
    St = fl('steel')
    hx, hy = width / 2, depth / 2
    wx = hx - 0.03                                    # the +x wall
    block(M, St, (wx, 0, 1.0), (0.04, 0.16, 0.08), r=0.01, **_sq())                                           # mixer
    lathe(M, St, (wx - 0.01, 0.12, 1.0), [(0.012, 0), (0.012, 1.0)], sides=4)                                 # riser
    lathe(M, St, (wx - 0.12, 0.12, 2.0), [(0.07, 0), (0.08, 0.02), (0.02, 0.05)], sides=8)                    # head
    block(M, fl('enamel_white'), (wx - 0.12, -hy + 0.3, 1.7), (0.22, 0.4, 0.45), r=0.06, **_cush(lod))          # geyser
    lathe(M, fl('plastic_red'), (wx - 0.3, -0.1, 0), [(0.13, 0), (0.15, 0.3), (0.16, 0.32), (0.15, 0.33)], sides=10 if hi else 6)
    if hi:
        lathe(M, fl('plastic_green'), (wx - 0.55, 0.05, 0), [(0.06, 0), (0.07, 0.12)], sides=8)               # mug
    return M


def store_rack_steel(width=1.0, depth=0.4, height=2.0, lod='lod0'):
    """Slotted-angle steel store rack: four posts, five shelves, steel dabbas, sacks of rice and atta, a tin trunk."""
    M = Mesh(); hi = lod == 'lod0'
    St = fl('steel')
    hx, hy = width / 2, depth / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            block(M, St, (sx * (hx - 0.02), sy * (hy - 0.02), 0), (0.035, 0.035, height), r=0.0, **_sq())
    for k in range(5):
        z = 0.1 + k * (height - 0.15) / 4
        block(M, St, (0, 0, z), (width, depth, 0.015), r=0.0, **_sq())
        if hi and k == 0:
            rng = np.random.default_rng(80 + k)
            x = -hx + 0.08
            while x < hx - 0.1:
                rr = rng.uniform(0.05, 0.08); hh = rng.uniform(0.12, 0.3)
                if k == 0:
                    block(M, fl('jute'), (x + 0.12, 0, z + 0.015), (0.24, depth - 0.08, 0.3), r=0.06, puff=0.03, seg=1, vseg=0)
                    x += 0.28
                else:
                    lathe(M, St, (x + rr, 0, z + 0.015), [(rr, 0), (rr * 0.95, hh)], sides=4)
                    x += 2 * rr + 0.05
    return M


def washing_machine_front(width=0.6, depth=0.6, height=0.85, lod='lod0'):
    """Front-loading washing machine: body, control panel, a round door with a chrome ring, a detergent drawer."""
    M = Mesh(); hi = lod == 'lod0'
    hx, hy = width / 2, depth / 2
    block(M, fl('enamel_white'), (0, 0, 0.02), (width - 0.02, depth - 0.02, height - 0.02), r=0.02, **_hard(lod))
    lathe(M, fl('steel'), (0, -hy + 0.01, 0.38), [(0.2, 0), (0.21, 0.02), (0.17, 0.035)], sides=12 if hi else 8)
    _lay_y(M, 3 * (12 if hi else 8), (0, -hy + 0.01, 0.38))
    disc(M, fl('screen'), (0, -hy - 0.026, 0.38), 0.17, sides=12 if hi else 8)
    if hi:
        block(M, fl('plastic_white'), (-0.18, -hy - 0.004, height - 0.1), (0.18, 0.008, 0.07), r=0.003, **_sq())
        block(M, fl('black'), (0.12, -hy - 0.004, height - 0.1), (0.2, 0.008, 0.06), r=0.003, **_sq())
    return M


def wash_sink_chokdi(width=0.6, depth=0.5, height=0.85, lod='lod0'):
    """Chokdi: a low tiled washing platform with a raised rim, a wall tap high enough for a bucket, a scrubbing stone."""
    M = Mesh(); hi = lod == 'lod0'
    hx, hy = width / 2, depth / 2
    Ti = fl('ceramic')
    block(M, Ti, (0, 0, 0), (width, depth, 0.04), r=0.01, **_sq())
    for sx in (-1, 1):
        block(M, Ti, (sx * (hx - 0.03), 0, 0.04), (0.06, depth, 0.12), r=0.01, **_sq())
    for sy in (-1, 1):
        block(M, Ti, (0, sy * (hy - 0.03), 0.04), (width - 0.12, 0.06, 0.12), r=0.01, **_sq())
    lathe(M, fl('steel'), (0, hy - 0.02, height - 0.25), [(0.015, 0), (0.015, 0.12)], sides=5)
    if hi:
        lathe(M, fl('plastic_green'), (0.05, -0.02, 0.04), [(0.12, 0), (0.14, 0.26)], sides=8)
    return M


def utensils_kitchen_a(width=0.9, depth=0.5, lod='lod0'):
    """On the platform: a row of steel dabbas, a pressure cooker, a kadhai, a tawa leaning on the wall, a steel plate rack."""
    M = Mesh(); St = fl('steel'); hi = lod == 'lod0'
    hx, hy = width / 2, depth / 2
    for k in range(4 if hi else 2):
        lathe(M, St, (-hx + 0.08 + k * 0.13, hy - 0.08, 0), [(0.055, 0), (0.055, 0.16), (0.05, 0.17)], sides=8)
    lathe(M, St, (0.1, 0.0, 0), [(0.1, 0), (0.11, 0.18), (0.09, 0.2), (0.03, 0.24)], sides=8)                # pressure cooker
    block(M, fl('black'), (0.1 + 0.18, 0.0, 0.19), (0.2, 0.03, 0.025), r=0.008, **_sq())
    if hi:
        lathe(M, fl('black'), (0.31, -0.1, 0), [(0.06, 0), (0.12, 0.06), (0.13, 0.075)], sides=10)          # kadhai (inside the 0.9 m width)
        s0 = len(M.v)
        disc(M, fl('black'), (0, 0, 0), 0.13, sides=10, facing='-y')
        xform(M, s0, lambda x, y, z: (x + 0.3, hy - 0.02 + z * 0.0, 0.14 + z))   # tawa: was 0.38, overhung the platform edge
        for k in range(5):                                                                     # plate rack
            disc(M, St, (-0.32 + k * 0.025, hy - 0.2, 0.13), 0.12, sides=8, facing='-y')
            s0 = len(M.v) - 9
            xform(M, s0, lambda x, y, z, cx=-0.32 + k * 0.025: (cx + (y - (hy - 0.2)), hy - 0.2 + (x - cx), z))
    return M




ITEMS = {'kitchen_platform_a': kitchen_platform_a, 'gas_stove_2b': gas_stove_2b, 'fridge_single': fridge_single,
         'almirah_steel': almirah_steel, 'shop_counter_a': shop_counter_a, 'shop_shelf_bay': shop_shelf_bay,
         'stock_block_tins': stock_block_tins, 'stock_block_packets': stock_block_packets, 'stock_block_cloth': stock_block_cloth,
         'wc_western': wc_western, 'chai_stove_bench': chai_stove_bench, 'bench_steel': bench_steel,
         'gaddi_bolster': gaddi_bolster}
# blocking boxes (x, y, h) at the default parameters: the checker's `type` sizes; the mesh must stay inside
# kitchen_platform_a: the tap rises 0.25 above the 0.9 top (its footprint is exact; collision stays the counter's 0.9)
BOX = {'kitchen_platform_a': (2.4, 0.6, 1.2), 'gas_stove_2b': (0.7, 0.4, 0.1), 'fridge_single': (0.6, 0.65, 1.5),
       'almirah_steel': (0.9, 0.5, 1.8), 'shop_counter_a': (2.0, 0.6, 1.2), 'shop_shelf_bay': (1.8, 0.45, 2.2),
       'stock_block_tins': (1.7, 0.38, 0.38), 'stock_block_packets': (1.7, 0.38, 0.38), 'stock_block_cloth': (1.7, 0.38, 0.38),
       'wc_western': (0.4, 0.65, 0.8), 'chai_stove_bench': (1.4, 0.6, 1.2), 'bench_steel': (1.5, 0.45, 0.45),
       'gaddi_bolster': (2.0, 0.9, 0.45)}
BUDGET = {'kitchen_platform_a': 400, 'gas_stove_2b': 150, 'fridge_single': 200, 'almirah_steel': 200, 'shop_counter_a': 300,
          'shop_shelf_bay': 150, 'stock_block_tins': 300, 'stock_block_packets': 150, 'stock_block_cloth': 300, 'wc_western': 200,
          'chai_stove_bench': 250, 'bench_steel': 80, 'gaddi_bolster': 200}


def make(item, name=None, **params):
    M = ITEMS[item](**params)
    me = M.build(name or f'LIB_{item}_{params.get("lod", "lod0")}')
    clean(me)
    me['lib_item'] = item; me['lib_params'] = str(params)
    return me, sum(len(p.vertices) - 2 for p in me.polygons)


def clean(me):
    """Weld coincident vertices, dissolve zero-area faces (rounded corners of radius 0 collapse to a point) and delete
    duplicate faces (coplanar overlaps of touching parts)."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    seen, dup = set(), []
    for f in bm.faces:
        k = tuple(sorted(v.index for v in f.verts))
        if k in seen:
            dup.append(f)
        seen.add(k)
    if dup:
        bmesh.ops.delete(bm, geom=dup, context='FACES_ONLY')
    zero = [f for f in bm.faces if f.calc_area() < 1e-8]
    if zero:
        bmesh.ops.delete(bm, geom=zero, context='FACES_ONLY')
    bm.to_mesh(me); bm.free(); me.update()


def extent(me):
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    return (min(xs), min(ys), min(zs), max(xs), max(ys), max(zs))


# ---------------------------------------------------------------------- stand-alone: pilot file, renders, stats, QA
if __name__ == '__main__' and '--' in sys.argv:
    import json, mathutils
    root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    for d in ('MODEL', 'RENDERS', 'REPORTS'):
        (root / d).mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    S = bpy.context.scene
    VARIANTS = [
        ('kitchen_platform_a', 'Platform_A_granite_tile', {}),
        ('kitchen_platform_a', 'Platform_B_kota_worn', dict(top='kota_stone', body='plaster_shelf', wear=0.6)),
        ('gas_stove_2b', 'Stove_A', {}),
        ('fridge_single', 'Fridge_A_white', {}), ('fridge_single', 'Fridge_B_cream_worn', dict(finish='enamel_cream', wear=0.5)),
        ('almirah_steel', 'Almirah_A_grey', {}), ('almirah_steel', 'Almirah_B_maroon_worn', dict(finish='almirah_maroon', wear=0.6)),
        ('shop_counter_a', 'Counter_A_teak_glass', {}), ('shop_counter_a', 'Counter_B_honey_plain', dict(finish='sheesham_honey', glass=False, wear=0.5)),
        ('shop_shelf_bay', 'Shelf_A_honey', {}),
        ('stock_block_tins', 'Stock_tins', {}), ('stock_block_packets', 'Stock_packets', {}), ('stock_block_cloth', 'Stock_cloth', {}),
        ('wc_western', 'WC_A', {}),
    ]
    stats, qa = {}, {}
    coll = bpy.data.collections.new('Interior_Library_Set'); S.collection.children.link(coll)
    x = 0.0
    for item, name, p in VARIANTS:
        row = {}
        for lod, dy in (('lod0', 0.0), ('lod1', 3.0)):
            me, tris = make(item, f'{name}_{lod}', lod=lod, **p)
            o = bpy.data.objects.new(f'{name}_{lod}', me); coll.objects.link(o)
            o.location = (x, dy, 0); o['lib_item'] = item
            if lod == 'lod0':
                o.asset_mark()
            row[lod] = tris
            e = extent(me); bx, by, bh = BOX[item]
            inside = e[0] >= -bx / 2 - 1e-3 and e[3] <= bx / 2 + 1e-3 and e[1] >= -by / 2 - 1e-3 and e[4] <= by / 2 + 1e-3 and e[2] >= -1e-3 and e[5] <= bh + 1e-3
            qa[f'{name}_{lod}'] = dict(inside_box=inside, extent=[round(v, 3) for v in e], floor=abs(e[2]) < 1e-3)
        row['materials'] = len(me.materials); row['budget_lod0'] = BUDGET[item]; row['within_budget'] = row['lod0'] <= BUDGET[item]
        stats[name] = row
        x += BOX[item][0] + 0.6
    # the kirana shelf as placed: one bay with stock on four shelves
    bay, _ = make('shop_shelf_bay', 'Kirana_bay_lod0')
    o = bpy.data.objects.new('Kirana_bay_assembled', bay); coll.objects.link(o); o.location = (x + 1.0, 0, 0)
    tot = stats['Shelf_A_honey']['lod0']
    for z, it in zip(shelf_z()[:4], ('stock_block_tins', 'stock_block_packets', 'stock_block_cloth', 'stock_block_packets')):
        me, t = make(it, f'Kirana_{it}_{z:.2f}')
        so = bpy.data.objects.new(f'Kirana_{it}_{z:.2f}', me); coll.objects.link(so); so.location = (x + 1.0, -0.02, z); tot += t
    stats['Shop_bay_assembled (bay + 4 stock)'] = dict(lod0=tot)
    stats['_set'] = dict(materials=len([m for m in bpy.data.materials if m.name.startswith('LIB_')]),
                         textures='the 6 shared 512 grayscale masters (no new texture files)')
    # renders (Workbench, the library's look)
    S.render.engine = 'BLENDER_WORKBENCH'
    sh = S.display.shading; sh.light = 'STUDIO'; sh.studio_light = 'outdoor.sl'; sh.color_type = 'TEXTURE'
    sh.show_cavity = True; sh.show_shadows = False; sh.show_specular_highlight = False
    S.render.resolution_x, S.render.resolution_y = 1000, 760
    S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 88
    floor = bpy.data.meshes.new('floor'); floor.from_pydata([(-2, -4, 0), (x + 4, -4, 0), (x + 4, 6, 0), (-2, 6, 0)], [], [(0, 1, 2, 3)])
    fo = bpy.data.objects.new('Floor', floor); S.collection.objects.link(fo)
    fm = bpy.data.materials.new('floor'); fm.diffuse_color = (0.78, 0.74, 0.68, 1); floor.materials.append(fm)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam; cam.data.lens = 50
    groups = {}
    for o in coll.objects:
        key = o.name[:-5] if o.name.endswith(('_lod0', '_lod1')) else ('Kirana' if o.name.startswith('Kirana') else o.name)
        groups.setdefault(key, []).append(o)
    for key, objs in groups.items():
        show = [o for o in objs if not o.name.endswith('_lod1')]
        for o2 in coll.objects:
            o2.hide_render = o2 not in show
        bb = [o.matrix_world @ mathutils.Vector(c) for o in show for c in o.bound_box]
        lo = mathutils.Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
        hi = mathutils.Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
        ctr = (lo + hi) / 2; size = max((hi - lo).length, 0.6)
        cam.location = ctr + mathutils.Vector((-0.7, -1.3, 0.6)) * size * 1.15
        cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        S.render.filepath = str(root / 'RENDERS' / f'{key}.jpg'); bpy.ops.render.render(write_still=True)
        l1 = [o for o in objs if o.name.endswith('_lod1')]
        if l1:
            for o2 in coll.objects:
                o2.hide_render = o2 not in l1
            for o in l1:
                o.location.y -= 3.0
            S.render.filepath = str(root / 'RENDERS' / f'{key}_LOD1.jpg'); bpy.ops.render.render(write_still=True)
            for o in l1:
                o.location.y += 3.0
    for o2 in coll.objects:
        o2.hide_render = False
    (root / 'REPORTS' / 'set_pilot_stats.json').write_text(json.dumps(dict(stats=stats, qa=qa), indent=1))
    bpy.ops.wm.save_as_mainfile(filepath=str(root / 'MODEL' / 'InteriorLibrary_SetPilot.blend'), compress=True)
    print('PILOT', json.dumps(stats))
    print('QA_FAIL', [k for k, v in qa.items() if not (v['inside_box'] and v['floor'])])


# registered into the shared library, so IL.make('<id>', ...) builds the set's items too (ids never collide: see BOX)
for _k, _f in ITEMS.items():
    IL.ITEMS.setdefault(_k, _f)
# the six transferred items take over the shared ids (plain assignment, as agreed with the bungalow session)
TRANSFERRED = {'basin_mirror_a': basin_mirror, 'shower_set_a': shower_set, 'store_rack_steel': store_rack_steel,
               'washing_machine_front': washing_machine_front, 'wash_sink_chokdi': wash_sink_chokdi, 'utensils_kitchen_a': utensils_kitchen_a}
for _k, _f in TRANSFERRED.items():
    ITEMS[_k] = _f
    IL.ITEMS[_k] = _f
BOX.update({'basin_mirror_a': (0.55, 0.4, 1.8), 'shower_set_a': (0.9, 0.9, 2.15), 'store_rack_steel': (1.0, 0.4, 2.0),
            'washing_machine_front': (0.6, 0.66, 0.85), 'wash_sink_chokdi': (0.6, 0.5, 0.85), 'utensils_kitchen_a': (0.9, 0.5, 0.3)})   # tawa and kadhai pulled inside the width (2026-12-08, agreed with the bungalow session)
BUDGET.update({'basin_mirror_a': 300, 'shower_set_a': 300, 'store_rack_steel': 400, 'washing_machine_front': 300,
               'wash_sink_chokdi': 200, 'utensils_kitchen_a': 400})
