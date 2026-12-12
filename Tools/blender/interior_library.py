"""Kesar interior library: procedural, configurable furniture (BuildingApproval/INTERIOR_LIBRARY_PROPOSAL.md).

Importable from any bpy script (the bungalow generator uses it with --interior-lib), and runnable on its own to build the
library file, its renders and its stats:

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/interior_library.py -- BuildingApproval/InteriorLibrary_v1

Conventions (BuildingApproval/CONVENTIONS.md, "Interior library"):
- origin at the floor, centre of the footprint; width along x, depth along y, back toward +y; metres;
- each item is one mesh with a few material slots; materials are per palette (wood finish, fabric colour, wear) and share
  grayscale detail textures (weave, grain, stitch, print), tinted on the material, so one texture set serves every household;
- detail level: 'lod0' (close) or 'lod1' (beyond about 6 m), from the same parameters.
No external data: every shape and texture is generated here.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np

TEX = 512                         # every detail texture is 512 x 512, grayscale
_IMG, _MAT = {}, {}

# ---------------------------------------------------------------------- palettes
WOODS = {   # sheesham finishes common in Indian homes (base colour, linear-ish sRGB 0-1)
    'sheesham_honey': (0.55, 0.33, 0.16), 'sheesham_teak': (0.40, 0.22, 0.10), 'sheesham_walnut': (0.27, 0.15, 0.08),
    'mango_natural': (0.66, 0.49, 0.30), 'painted_white': (0.86, 0.84, 0.80),
}
FABRICS = {
    'cotton_mustard': (0.78, 0.56, 0.18), 'cotton_maroon': (0.48, 0.12, 0.14), 'cotton_indigo': (0.18, 0.24, 0.42),
    'cotton_beige': (0.80, 0.72, 0.58), 'cotton_green': (0.30, 0.42, 0.28), 'cotton_grey': (0.52, 0.52, 0.50),
}
FLAT = {   # untextured parts
    'steel': (0.62, 0.63, 0.64), 'brass': (0.72, 0.55, 0.22), 'ceramic': (0.92, 0.92, 0.9), 'mirror': (0.7, 0.78, 0.82),
    'screen': (0.06, 0.07, 0.08), 'black': (0.1, 0.1, 0.1), 'plastic_white': (0.88, 0.88, 0.86), 'plastic_green': (0.22, 0.45, 0.3),
    'plastic_red': (0.62, 0.14, 0.12), 'leaf': (0.24, 0.42, 0.18), 'leaf_dark': (0.16, 0.3, 0.12), 'terracotta': (0.66, 0.34, 0.2),
    'plaster_white': (0.9, 0.88, 0.82), 'plaster_ochre': (0.84, 0.64, 0.36), 'jute': (0.7, 0.58, 0.38), 'switch_white': (0.94, 0.94, 0.92),
    'blade_white': (0.9, 0.9, 0.88), 'red_kumkum': (0.72, 0.1, 0.1), 'marigold': (0.95, 0.6, 0.1), 'paper': (0.9, 0.86, 0.76),
    'blue_dhurrie': (0.24, 0.32, 0.55), 'red_dhurrie': (0.62, 0.2, 0.16), 'curtain_cream': (0.86, 0.8, 0.66),
    'curtain_green': (0.42, 0.52, 0.38), 'curtain_rust': (0.66, 0.36, 0.22), 'enamel_white': (0.9, 0.9, 0.88),
}
PAINTS = {   # interior wall and ceiling paints (v6), the palette's second half
    'ceiling_offwhite': (0.95, 0.94, 0.91), 'warm_ivory': (0.93, 0.88, 0.78), 'muted_teal': (0.47, 0.62, 0.61),
    'sage': (0.64, 0.71, 0.59), 'champagne': (0.91, 0.85, 0.72), 'soft_peach': (0.95, 0.79, 0.67), 'cream': (0.95, 0.91, 0.82),
    'dusty_blue': (0.58, 0.67, 0.76), 'warm_white': (0.95, 0.93, 0.88), 'pistachio': (0.77, 0.84, 0.64),
    'light_aqua': (0.73, 0.87, 0.87), 'stone': (0.78, 0.75, 0.68), 'petrol': (0.36, 0.50, 0.54), 'petrol_pale': (0.82, 0.87, 0.87),
    'terracotta_soft': (0.85, 0.63, 0.52), 'beige': (0.90, 0.83, 0.71), 'sandstone': (0.86, 0.74, 0.58),
    'light_cream': (0.94, 0.91, 0.84), 'brass_trim': (0.74, 0.58, 0.28),
    'kesar_saffron': (0.87, 0.55, 0.19), 'police_indigo': (0.16, 0.2, 0.36),     # civic identity (Crime-Data Station)
}
PRINTS = {  # bedsheets: block-print ground and motif
    'jaipuri_red': ((0.90, 0.86, 0.78), (0.62, 0.16, 0.14)), 'jaipuri_indigo': ((0.88, 0.88, 0.86), (0.20, 0.26, 0.48)),
    'plain_white': ((0.92, 0.92, 0.90), (0.80, 0.80, 0.78)),
}


# ---------------------------------------------------------------------- textures (grayscale, generated)
def _noise(n, scale, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((n // scale + 2, n // scale + 2))
    ys, xs = np.mgrid[0:n, 0:n] / scale
    x0, y0 = xs.astype(int), ys.astype(int)
    fx, fy = xs - x0, ys - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = g[y0, x0], g[y0, x0 + 1]
    c, d = g[y0 + 1, x0], g[y0 + 1, x0 + 1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def _noise2(n, sx, sy, seed):
    """Anisotropic value noise: cells sx wide (along u) and sy tall."""
    rng = np.random.default_rng(seed)
    g = rng.random((n // sy + 2, n // sx + 2))
    ys, xs = np.mgrid[0:n, 0:n].astype(float)
    xs /= sx; ys /= sy
    x0, y0 = xs.astype(int), ys.astype(int)
    fx, fy = xs - x0, ys - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    return (g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx) * (1 - fy) + (g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx) * fy


def _fbm(n, seed, scales=(64, 32, 16, 8)):
    out = sum(_noise(n, s, seed + i) / (i + 1) for i, s in enumerate(scales))
    return (out - out.min()) / (out.max() - out.min() + 1e-9)


def detail_textures():
    """The library's grayscale masters (0-1 arrays, tileable enough at this scale)."""
    n = TEX
    y, x = np.mgrid[0:n, 0:n] / n
    t = {}
    # woven cotton: warp and weft threads, slubs, soft
    weave = 0.5 + 0.25 * np.sign(np.sin(x * n * math.pi / 2)) * np.sign(np.sin(y * n * math.pi / 2))
    t['weave'] = np.clip(0.72 + 0.12 * (weave - 0.5) + 0.16 * (_fbm(n, 3, (16, 8, 4)) - 0.5), 0, 1)
    # wood grain along u: long straight fibres, gentle waviness, sparse darker latewood lines
    warp = _fbm(n, 7, (256, 128)) * 1.1
    rings = 0.5 + 0.5 * np.sin((y * 26 + warp) * math.pi)
    fibre = _noise2(n, 128, 3, 11)
    grain = 0.64 + 0.16 * rings ** 4 + 0.12 * (fibre - 0.5) - 0.06 * _noise2(n, 256, 24, 12)
    t['grain'] = np.clip(grain, 0, 1)
    # stitched seam strip: piping cord with stitch dashes along u
    cord = 0.55 + 0.25 * np.cos((y - 0.5) * math.pi * 2.2) ** 2
    dash = ((x * 48) % 1 < 0.55) & (np.abs(y - 0.18) < 0.05)
    t['stitch'] = np.where(dash, 0.95, cord * (0.9 + 0.1 * _noise(n, 8, 5)))
    # block print (bedsheet): a buti motif grid, border bands
    cell = ((x * 8) % 1 - 0.5) ** 2 + ((y * 8) % 1 - 0.5) ** 2
    petal = np.abs(np.sin(np.arctan2((y * 8) % 1 - 0.5, (x * 8) % 1 - 0.5) * 4))
    motif = (cell < 0.035 + 0.02 * petal) & (cell > 0.006)
    print_mask = motif.astype(float) * (0.85 + 0.15 * _noise(n, 6, 21))      # 1 = motif colour
    t['print'] = np.clip(print_mask, 0, 1)
    # quilted mattress ticking: diamond quilting lines
    d1 = np.abs(((x + y) * 6) % 1 - 0.5); d2 = np.abs(((x - y) * 6) % 1 - 0.5)
    t['quilt'] = np.clip(0.8 - 0.35 * np.exp(-((0.5 - np.minimum(d1, d2)) * 14) ** 2) + 0.08 * (_fbm(n, 4, (16, 8)) - 0.5), 0, 1)
    # dhurrie (cotton rug): bands and a border, woven texture
    band = (np.floor(y * 10) % 2) * 0.35 + (np.abs(y - 0.5) > 0.42) * 0.5 + (np.abs(x - 0.5) > 0.44) * 0.3
    t['dhurrie'] = np.clip(0.35 + 0.5 * np.clip(band, 0, 1) + 0.12 * (t['weave'] - 0.7), 0, 1)
    # rope weave (charpai), diagonal over-under
    t['rope'] = np.clip(0.45 + 0.4 * (np.sin((x + y) * 60) > 0) * (np.sin((x - y) * 60) > -0.2) + 0.1 * _noise(n, 4, 31), 0, 1)
    # book spines: random widths and shades, a few gold title bands
    cols = np.cumsum(np.random.default_rng(41).uniform(0.012, 0.04, 80)); idx = np.searchsorted(cols % 1.0 if False else cols, x * cols[-1] * 0.999)
    shade = np.random.default_rng(42).uniform(0.25, 0.95, 81)[np.clip(idx, 0, 80)]
    gap = (np.abs(np.diff(np.concatenate([idx[:, :1], idx], 1), axis=1)) > 0)      # thin dark line between books
    t['spines'] = np.clip(shade * (1 - 0.5 * gap) * (0.92 + 0.08 * (np.abs(y - 0.85) > 0.03)), 0, 1)
    # modular switch plate: 2 rows of rockers and a socket
    sw = np.ones((n, n)) * 0.92
    for i in range(4):
        sw[(np.abs(y - 0.3) < 0.12) & (np.abs(x - (0.14 + 0.24 * i)) < 0.08)] = 0.75
    sw[(np.abs(y - 0.72) < 0.14) & (np.abs(x - 0.5) < 0.2)] = 0.8
    for dx in (-0.06, 0.06):
        sw[((x - 0.5 - dx) ** 2 + (y - 0.72) ** 2) < 0.0006] = 0.2
    t['switch'] = sw
    # terracotta / clay: mottled
    t['clay'] = np.clip(0.75 + 0.2 * (_fbm(n, 51, (64, 16, 4)) - 0.5), 0, 1)
    t['wear_fine'] = _fbm(n, 18, (32, 16, 8))
    # geometric lattice (2300 accent): thin offset diamonds and a stepped jali line, low contrast
    gx, gy = (x * 4) % 1, (y * 4) % 1
    dia = np.abs(np.abs(gx - 0.5) + np.abs(gy - 0.5) - 0.35) < 0.018
    step = (np.abs(gy - 0.5) < 0.012) & (((x * 16) % 1) < 0.5)
    t['lattice'] = np.clip(0.9 - 0.2 * (dia | step) + 0.04 * (_noise(n, 8, 61) - 0.5), 0, 1)
    # wear mask: dull patches where hands and bodies rub
    t['wear'] = _fbm(n, 17, (128, 64, 32))
    return t


def _spines_mixed():
    """v7: one book-spine texture for every shelf: books in mixed cloth colours (the five rows used five materials)."""
    if 'LIB_spines_mixed' in _MAT:
        return _MAT['LIB_spines_mixed']
    t = _dt(); n = TEX
    x = np.mgrid[0:n, 0:n][1] / n
    cols = np.cumsum(np.random.default_rng(41).uniform(0.03, 0.07, 30)); idx = np.searchsorted(cols, x * cols[-1] * 0.999)
    pal = np.array([FABRICS[k] for k in ('cotton_maroon', 'cotton_indigo', 'cotton_green', 'cotton_beige', 'cotton_mustard', 'cotton_grey')])
    pal = pal * 0.65 + np.array(FABRICS['cotton_beige']) * 0.35          # muted cloth bindings, not a rainbow
    rng = np.random.default_rng(43)
    choice = rng.choice(len(pal), 31, p=[0.22, 0.2, 0.14, 0.2, 0.1, 0.14])[np.clip(idx, 0, 30)]
    shade = rng.uniform(0.85, 1.05, 31)[np.clip(idx, 0, 30)][..., None]
    gap = (np.abs(np.diff(np.concatenate([idx[:, :1], idx], 1), axis=1)) > 0)[..., None]
    rgb = pal[choice] * shade * (1 - 0.45 * gap) * (0.9 + 0.1 * t['weave'][..., None])
    m = bpy.data.materials.new('LIB_spines_mixed'); m.diffuse_color = (0.5, 0.4, 0.35, 1); m.use_nodes = True
    nt = m.node_tree; tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = _img('T_LIB_spines_mixed', rgb)
    nt.links.new(tex.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color']); nt.nodes.active = tex
    m['lib_master'] = 'spines'; _MAT['LIB_spines_mixed'] = m
    return m


STITCH_ROWS = list(FABRICS) if 'FABRICS' in globals() else []


def _stitch_atlas():
    """v7: every piping colour in one texture, one horizontal band per cotton colour."""
    if 'LIB_stitch_atlas' in _MAT:
        return _MAT['LIB_stitch_atlas']
    t = _dt(); n = TEX; rows = list(FABRICS)
    g = t['stitch']
    out = np.zeros((n, n, 3))
    band = n // len(rows)
    for i, k in enumerate(rows):
        base = np.array(FABRICS[k])
        sub = g[::len(rows), :][:band]                     # the whole strip, squeezed into this colour's band
        rgb = np.where(sub[..., None] > 0.92, np.array([0.92, 0.9, 0.84]) * 0.9, base * 0.75 * (0.6 + 0.5 * sub[..., None]))
        out[i * band:(i + 1) * band] = rgb[:band]
    m = bpy.data.materials.new('LIB_stitch_atlas'); m.diffuse_color = (0.6, 0.5, 0.4, 1); m.use_nodes = True
    nt = m.node_tree; tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = _img('T_LIB_stitch_atlas', out)
    nt.links.new(tex.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color']); nt.nodes.active = tex
    m['lib_master'] = 'stitch'; _MAT['LIB_stitch_atlas'] = m
    return m


def _stitch_proxy(key):
    """A stand-in that Mesh.build swaps for the stitch atlas, remapping the strip's v into this colour's band."""
    name = f'LIB_stitchproxy_{key}'
    if name not in _MAT:
        m = bpy.data.materials.new(name); m['lib_stitch_row'] = list(FABRICS).index(key); _MAT[name] = m
    return _MAT[name]


def _img(name, rgb):
    """rgb: (n, n, 3) array 0-1 -> a packed Blender image."""
    if name in _IMG:
        return _IMG[name]
    im = bpy.data.images.new(name, TEX, TEX, alpha=False)
    px = np.ones((TEX, TEX, 4), dtype=np.float32)
    px[..., :3] = np.clip(rgb, 0, 1)
    im.pixels.foreach_set(px.ravel())
    im.pack()
    _IMG[name] = im
    return im


_DT = {}


def _dt():
    if not _DT:
        _DT.update(detail_textures())
    return _DT


def material(kind, key, wear=0.0):
    """kind: wood | fabric | stitch | print | quilt | metal. The preview image is the grayscale master tinted by the palette
    (Workbench shows images, not node maths); in Unity the same master is tinted on the material."""
    wear = 0.0 if wear < 0.12 else (0.3 if wear < 0.45 else 0.6)     # three wear levels: new, lived-in, worn (fewer materials)
    if MERGE:
        if kind in ('wood', 'fabric'):
            wear = 0.3                                     # v7: one lived-in wear level per house for wood and cotton
        if kind == 'spines':
            return _spines_mixed()
        if kind == 'stitch':
            return _stitch_proxy(key)
    name = f'LIB_{kind}_{key}_w{int(wear * 10)}'
    if name in _MAT:
        return _MAT[name]
    t = _dt()
    # wear: small soft patches (hand-rubbed edges, faded seats), never large blotches
    wearm = (np.clip((t['wear_fine'] - (1 - wear * 0.5)) * 5, 0, 1) * 0.5)[..., None] if wear > 0 else np.zeros((TEX, TEX, 1))
    if kind == 'wood':
        base = np.array(WOODS[key]); g = t['grain'][..., None]
        rgb = base * (0.55 + 0.75 * g)
        rgb = rgb * (1 + 0.12 * wearm) + 0.02 * wearm                     # rubbed spots show lighter wood
        diffuse = base
    elif kind in ('fabric', 'stitch'):
        base = np.array(FABRICS[key]); g = t['weave' if kind == 'fabric' else 'stitch'][..., None]
        rgb = base * (0.55 + 0.6 * g)
        if kind == 'stitch':
            rgb = np.where(g > 0.92, np.array([0.92, 0.9, 0.84]) * 0.9, base * 0.75 * (0.6 + 0.5 * g))
        rgb = rgb * (1 - 0.12 * wearm) + 0.05 * wearm                     # faded, slightly grey
        diffuse = base
    elif kind == 'print':
        ground, motif = (np.array(c) for c in PRINTS[key]); m = t['print'][..., None]
        rgb = (ground * (1 - m) + motif * m) * (0.92 + 0.1 * t['weave'][..., None])
        diffuse = ground
    elif kind in ('dhurrie', 'rope', 'spines', 'switch', 'clay', 'lattice'):
        base = np.array(FLAT.get(key) or PAINTS.get(key) or FABRICS.get(key, (0.8, 0.8, 0.8))); g = t[kind][..., None]
        if kind == 'lattice':
            rgb = base * (0.25 + 0.8 * g)
        else:
            rgb = base * (0.45 + 0.7 * g) if kind != 'switch' else np.broadcast_to(g, (TEX, TEX, 1)) * base
        diffuse = base
    elif kind == 'flat':
        base = np.array(FLAT[key]); rgb = None; diffuse = base
    elif kind == 'quilt':
        base = np.array((0.88, 0.86, 0.82)); rgb = base * (0.6 + 0.45 * t['quilt'][..., None]); diffuse = base
    else:
        base = np.array((0.55, 0.56, 0.58)); rgb = np.broadcast_to(base, (TEX, TEX, 3)); diffuse = base
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*diffuse, 1)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF')
    if rgb is None:                       # flat-coloured parts (ceramic, steel, plastic, glass, leaves): no texture
        bsdf.inputs['Base Color'].default_value = (*diffuse, 1)
        bsdf.inputs['Roughness'].default_value = 0.3 if key in ('steel', 'brass', 'mirror', 'screen', 'ceramic') else 0.7
        m['lib_master'] = ''; m['lib_tint'] = list(diffuse); _MAT[name] = m
        return m
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = _img(f'T_{name}', rgb)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.55 if kind == 'wood' else 0.9
    nt.nodes.active = tex
    m['lib_master'] = {'wood': 'grain', 'fabric': 'weave', 'stitch': 'stitch', 'print': 'print', 'quilt': 'quilt'}.get(kind, '')
    m['lib_tint'] = list(diffuse)
    _MAT[name] = m
    return m


# ---------------------------------------------------------------------- geometry
class Mesh:
    """Collects vertices, faces, per-face material slot and per-loop UVs."""

    def __init__(self):
        self.v, self.f, self.m, self.uv = [], [], [], []
        self.slots = []

    def slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def face(self, idx, mat, uvs):
        self.f.append(idx); self.m.append(self.slot(mat)); self.uv.append(uvs)

    def tris(self):
        return sum(len(f) - 2 for f in self.f)

    def build(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        slots, remap, uvs = [], {}, list(self.uv)
        def near_flat(s):
            return MERGE and s.name.startswith('LIB_set_') and s.name[8:].rsplit('_w', 1)[0] in NEAR_FLAT_SET
        for i, s in enumerate(self.slots):          # flat colours fold into the shared palette material
            if s.get('lib_flat_key') or near_flat(s):
                t = palette_material()
            elif s.get('lib_stitch_row') is not None:
                t = _stitch_atlas()
            else:
                t = s
            if t not in slots:
                slots.append(t)
            remap[i] = slots.index(t)
        nrows = len(FABRICS)
        for k, mi in enumerate(self.m):
            sm = self.slots[mi]
            key = sm.get('lib_flat_key')
            if key:
                uvs[k] = [palette_uv(key)] * len(self.f[k])
            elif near_flat(sm):
                uvs[k] = [palette_colour_uv(list(sm['lib_tint']))] * len(self.f[k])
            elif sm.get('lib_stitch_row') is not None:
                r = sm['lib_stitch_row']
                uvs[k] = [(u, (r + min(max(v, 0.02), 0.98)) / nrows) for u, v in uvs[k]]
        for s in slots:
            me.materials.append(s)
        me.polygons.foreach_set('material_index', [remap[i] for i in self.m])
        uvl = me.uv_layers.new(name='UVMap')
        flat = [c for f in uvs for uv in f for c in uv]
        uvl.data.foreach_set('uv', flat)
        me.validate(); me.update()
        for p in me.polygons:
            p.use_smooth = True
        return me


def _rrect(hx, hy, r, seg):
    """Rounded rectangle ring (counter-clockwise from +x side), seg segments per corner (0 = sharp corner)."""
    r = max(0.0, min(r, hx - 1e-4, hy - 1e-4))
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        if seg == 0:
            pts.append((cx + r * math.cos(math.radians(a0 + 45)) * math.sqrt(2), cy + r * math.sin(math.radians(a0 + 45)) * math.sqrt(2)))
            continue
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def block(M, mat, c, size, r=0.02, seg=2, vseg=2, puff=0.0, sag=0.0, wrinkle=0.0, taper=1.0, uv_axis='x',
          seam_mat=None, cap_bottom=False, seed=0, rot=None, flat_bottom=False):
    """A rounded block: footprint rounded rectangle (corner radius r), edges rounded vertically with vseg rows,
    top raised by puff at its centre (a cushion) or lowered by sag, sides rippled by wrinkle (fabric folds), the bottom
    ring scaled by taper (legs). seam_mat: the row where the top meets the sides becomes a stitched piping strip.
    UVs are world-scaled (1 m = 1 texture) so weave and grain stay the same size on every piece."""
    cx, cy, cz = c; sx, sy, sz = size
    hx, hy = sx / 2, sy / 2
    rv = min(r, sz / 2 - 1e-4)
    rows = []          # (inset, z)
    if vseg == 0:                                   # a plain box (small square parts): 8 side triangles and a 4-triangle top
        rows = [(0.0, 0.0), (0.0, sz)]
    elif flat_bottom:                                 # sits on something: no rounded underside nobody sees
        rows.append((0.0, 0.0)); rows.append((0.0, rv))
    else:
        for i in range(vseg + 1):                   # bottom arc
            a = math.radians(-90 + 90 * i / max(vseg, 1))
            rows.append((rv - rv * math.cos(a), rv + rv * math.sin(a)))
    if vseg > 0:
        for i in range(vseg + 1):                   # top arc
            a = math.radians(90 * i / max(vseg, 1))
            rows.append((rv - rv * math.cos(a), sz - rv + rv * math.sin(a)))
    rng = np.random.default_rng(seed)
    phase = rng.random(4) * 6.28
    base = len(M.v)
    ring0 = _rrect(hx, hy, r, seg)
    N = len(ring0)
    per = [0.0]
    for a, b in zip(ring0, ring0[1:] + ring0[:1]):
        per.append(per[-1] + math.dist(a, b))
    nrow = len(rows)
    for k, (inset, z) in enumerate(rows):
        t = z / sz
        scale = taper + (1 - taper) * t
        ring = _rrect(max(hx * scale - inset, 1e-3), max(hy * scale - inset, 1e-3), max(r - inset, 0.0), seg)
        for j, (x, y) in enumerate(ring):
            wob = 0.0
            if wrinkle and 0.15 < t < 0.98:
                s = per[j]
                wob = wrinkle * (math.sin(s * 23 + phase[0]) * 0.6 + math.sin(s * 41 + phase[1]) * 0.4) * math.sin(math.pi * t)
            nx, ny = (x / max(abs(x), 1e-6) if abs(x) > hx * 0.6 else 0), (y / max(abs(y), 1e-6) if abs(y) > hy * 0.6 else 0)
            M.v.append((cx + x + nx * wob, cy + y + ny * wob, cz + z))
    # caps: top with an inner raised ring and a centre vertex (puff / sag); bottom flat
    top0 = base + (nrow - 1) * N
    ring_in = _rrect(max(hx - rv, 1e-3) * 0.55, max(hy - rv, 1e-3) * 0.55, max(r - rv, 0) * 0.55, seg)
    lift = puff * 0.75 - sag * 0.9
    for (x, y) in ring_in:
        M.v.append((cx + x, cy + y, cz + sz + lift))
    inner0 = len(M.v) - N
    M.v.append((cx, cy, cz + sz + puff - sag)); ctr = len(M.v) - 1

    def uv_of(i):
        x, y, z = M.v[i]
        if uv_axis == 'x':
            return (x - cx + y * 0.0, z + (y - cy))
        if uv_axis == 'y':
            return (y - cy, z + (x - cx))
        return (z, x + y)
    for k in range(nrow - 1):
        seam = seam_mat is not None and vseg > 0 and k == nrow - 2 - (vseg // 2 if vseg > 1 else 0)
        for j in range(N):
            a, b = base + k * N + j, base + k * N + (j + 1) % N
            c2, d = base + (k + 1) * N + (j + 1) % N, base + (k + 1) * N + j
            if seam:
                u0, u1 = per[j] * 2, per[j + 1] * 2
                M.face([a, b, c2, d], seam_mat, [(u0, 0.0), (u1, 0.0), (u1, 1.0), (u0, 1.0)])
            else:
                M.face([a, b, c2, d], mat, [uv_of(a), uv_of(b), uv_of(c2), uv_of(d)])
    for j in range(N):
        a, b = top0 + j, top0 + (j + 1) % N
        if not (puff or sag):              # hard parts: a plain fan, no cushion ring
            M.face([a, b, ctr], mat, [((M.v[i][0] - cx), (M.v[i][1] - cy)) for i in (a, b, ctr)])
            continue
        c2, d = inner0 + (j + 1) % N, inner0 + j
        M.face([a, b, c2, d], mat, [((M.v[i][0] - cx), (M.v[i][1] - cy)) for i in (a, b, c2, d)])
        M.face([d, c2, ctr], mat, [((M.v[i][0] - cx), (M.v[i][1] - cy)) for i in (d, c2, ctr)])
    if cap_bottom:
        M.v.append((cx, cy, cz)); bc = len(M.v) - 1
        for j in range(N):
            a, b = base + j, base + (j + 1) % N
            M.face([b, a, bc], mat, [(0, 0), (0.1, 0), (0.05, 0.1)])
    if rot is not None:
        ang, pivot = rot
        ca, sa = math.cos(ang), math.sin(ang)
        for i in range(base, len(M.v)):      # rotate about x through the pivot (backrests lean back)
            x, y, z = M.v[i]
            y0, z0 = y - pivot[1], z - pivot[2]
            M.v[i] = (x, pivot[1] + y0 * ca - z0 * sa, pivot[2] + y0 * sa + z0 * ca)


def lathe(M, mat, c, prof, sides=8):
    """Turned leg: prof = [(radius, z)...] from the bottom; UV along the grain (z)."""
    cx, cy, cz = c
    base = len(M.v)
    for r, z in prof:
        for s in range(sides):
            a = 2 * math.pi * s / sides
            M.v.append((cx + r * math.cos(a), cy + r * math.sin(a), cz + z))
    for k in range(len(prof) - 1):
        for s in range(sides):
            a, b = base + k * sides + s, base + k * sides + (s + 1) % sides
            c2, d = base + (k + 1) * sides + (s + 1) % sides, base + (k + 1) * sides + s
            M.face([a, b, c2, d], mat, [(prof[k][1], s / sides * 0.2), (prof[k][1], (s + 1) / sides * 0.2),
                                        (prof[k + 1][1], (s + 1) / sides * 0.2), (prof[k + 1][1], s / sides * 0.2)])


def drape(M, mat, x0, x1, y0, y1, ztop, hang, folds=0.02, nx=10, ny=12, sides=('x0', 'x1', 'y0'), r=0.06, seed=1):
    """A sheet over a mattress: a grid on top that rounds over the edges and hangs down on the given sides with folds
    that grow toward the hem. UV in metres (block-print repeats every 1 m)."""
    rng = np.random.default_rng(seed); ph = rng.random(6) * 6.28
    xs = [x0 - (hang if 'x0' in sides else 0)] + list(np.linspace(x0, x1, nx)) + [x1 + (hang if 'x1' in sides else 0)]
    ys = [y0 - (hang if 'y0' in sides else 0)] + list(np.linspace(y0, y1, ny)) + [y1 + (hang if 'y1' in sides else 0)]
    base = len(M.v); W = len(xs)
    for j, y in enumerate(ys):
        for i, x in enumerate(xs):
            outx = (i == 0 and 'x0' in sides) or (i == W - 1 and 'x1' in sides)
            outy = (j == 0 and 'y0' in sides) or (j == len(ys) - 1 and 'y1' in sides)
            px, py, pz = x, y, ztop + 0.004 * math.sin(x * 9 + ph[0]) * math.sin(y * 7 + ph[1])
            if outx or outy:
                ex = (x0 - r * 0.3 if i == 0 else x1 + r * 0.3) if outx else min(max(x, x0), x1)
                ey = (y0 - r * 0.3 if j == 0 else y1 + r * 0.3) if outy else min(max(y, y0), y1)
                fold = folds * (math.sin((x + y) * 17 + ph[2]) + 0.5 * math.sin((x - y) * 29 + ph[3]))
                px, py, pz = ex + (fold if outy else 0) * 0 + (fold * (1 if outx else 0)), ey + (fold if outy else 0), ztop - hang
            M.v.append((px, py, pz))
    for j in range(len(ys) - 1):
        for i in range(W - 1):
            a = base + j * W + i
            q = [a, a + 1, a + W + 1, a + W]
            M.face(q, mat, [(M.v[k][0] + (M.v[k][2] if (i == 0 or i == W - 2) else 0),
                            M.v[k][1] + (M.v[k][2] if j == 0 else 0)) for k in q])


# ---------------------------------------------------------------------- items
# Detail profiles. Cushions are rounded all round; hard parts get one chamfer row and a plain top; LOD1 halves both.
def _cush(lod):
    return dict(seg=2, vseg=1) if lod == 'lod0' else dict(seg=1, vseg=1)


def _hard(lod):
    return dict(seg=1, vseg=1, flat_bottom=True) if lod == 'lod0' else dict(seg=0, vseg=1, flat_bottom=True)


def _sq(lod=None):
    return dict(seg=0, vseg=0, flat_bottom=True)


def _lod(lod):                       # kept for callers in other modules
    return _cush(lod)


MERGE = False                         # v7 material merge (set by the generator with --v7); older versions rebuild unchanged
NEAR_FLAT_SET = ('steel', 'steel_dark', 'almirah_grey', 'almirah_maroon', 'enamel_white', 'enamel_cream', 'ceramic',
                 'tile_white', 'plaster_shelf')          # building-set tints that are 92-97 % flat colour
EXTRA_COLOURS = {}
PALETTE_KEYS = None
PAL_GRID = 16                         # 16 x 16 swatches of 32 px in a 512 image


def palette_keys():
    global PALETTE_KEYS
    if PALETTE_KEYS is None:
        PALETTE_KEYS = list(FLAT) + [k for k in PAINTS if k not in FLAT]
    return PALETTE_KEYS


def palette_colour_uv(rgb):
    """A colour that is not in FLAT or PAINTS (a near-flat tint from another module): added to the palette on demand."""
    key = 'c_%.3f_%.3f_%.3f' % tuple(rgb[:3])
    if key not in palette_keys():
        EXTRA_COLOURS[key] = tuple(rgb[:3]); PALETTE_KEYS.append(key)
        if 'LIB_palette' in _MAT:                         # repaint that swatch in the existing atlas
            im = _MAT['LIB_palette'].node_tree.nodes.active.image
            n = im.size[0]; cell = n // PAL_GRID; i = PALETTE_KEYS.index(key)
            px = np.array(im.pixels[:], np.float32).reshape(n, n, 4)
            x0, y0 = (i % PAL_GRID) * cell, (i // PAL_GRID) * cell
            px[y0:y0 + cell, x0:x0 + cell, :3] = rgb[:3]
            im.pixels.foreach_set(px.ravel()); im.pack()
    return palette_uv(key)


def palette_uv(key):
    i = palette_keys().index(key)
    return ((i % PAL_GRID + 0.5) / PAL_GRID, (i // PAL_GRID + 0.5) / PAL_GRID)


def palette_material():
    """Every flat colour and every paint shares this one material: a 512 atlas of 32 px swatches, point-sampled. Faces
    point their UVs at a swatch centre, so one material (one draw call per merged mesh) serves them all."""
    if 'LIB_palette' in _MAT:
        return _MAT['LIB_palette']
    n = 512; cell = n // PAL_GRID
    px = np.ones((n, n, 4), np.float32)
    for i, k in enumerate(palette_keys()):
        c = FLAT.get(k) or PAINTS.get(k) or EXTRA_COLOURS[k]
        x0, y0 = (i % PAL_GRID) * cell, (i // PAL_GRID) * cell
        px[y0:y0 + cell, x0:x0 + cell, :3] = c
    im = bpy.data.images.new('T_LIB_palette', n, n, alpha=False); im.pixels.foreach_set(px.ravel()); im.pack()
    m = bpy.data.materials.new('LIB_palette'); m.diffuse_color = (0.8, 0.8, 0.8, 1); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes['Principled BSDF']
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = im; tex.interpolation = 'Closest'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color']); bsdf.inputs['Roughness'].default_value = 0.6
    nt.nodes.active = tex
    m['lib_master'] = 'palette'; _MAT['LIB_palette'] = m
    return m


def fl(key):
    m = material('flat', key)
    m['lib_flat_key'] = key
    return m


def xform(M, start, fn):
    """Apply fn(x, y, z) -> (x, y, z) to every vertex added since start."""
    for i in range(start, len(M.v)):
        M.v[i] = fn(*M.v[i])


def rot_z(M, start, ang, pivot=(0.0, 0.0)):
    ca, sa = math.cos(ang), math.sin(ang)
    px, py = pivot
    xform(M, start, lambda x, y, z: (px + (x - px) * ca - (y - py) * sa, py + (x - px) * sa + (y - py) * ca, z))


def uvscale(M, fstart, su, sv):
    for k in range(fstart, len(M.uv)):
        M.uv[k] = [(u * su, v * sv) for u, v in M.uv[k]]


def quad(M, mat, p0, p1, p2, p3, uv=((0, 0), (1, 0), (1, 1), (0, 1))):
    """One textured quad (counter-clockwise seen from its front)."""
    base = len(M.v)
    M.v += [p0, p1, p2, p3]
    M.face([base, base + 1, base + 2, base + 3], mat, list(uv))


def disc(M, mat, c, r, sides=10, facing='-y'):
    """A flat disc (clock face, plate, lid). facing: -y (on a wall, seen from the room) or +z (lying flat)."""
    cx, cy, cz = c
    base = len(M.v)
    M.v.append(c)
    for i in range(sides):
        a = 2 * math.pi * i / sides
        if facing == '+z':
            M.v.append((cx + r * math.cos(a), cy + r * math.sin(a), cz))
        else:
            M.v.append((cx + r * math.cos(a), cy, cz + r * math.sin(a)))
    for i in range(sides):
        a, b = base + 1 + i, base + 1 + (i + 1) % sides
        uvs = [(0.5, 0.5), (0.5 + 0.5 * math.cos(2 * math.pi * i / sides), 0.5 + 0.5 * math.sin(2 * math.pi * i / sides)),
               (0.5 + 0.5 * math.cos(2 * math.pi * (i + 1) / sides), 0.5 + 0.5 * math.sin(2 * math.pi * (i + 1) / sides))]
        M.face([base, a, b] if facing == '+z' else [base, b, a], mat, uvs)


def leaves(M, c, r, h, n=3, seed=0, mat=None):
    """A low clump of foliage: n squashed octahedra, 8 triangles each."""
    rng = np.random.default_rng(seed)
    mat = mat or fl('leaf')
    for k in range(n):
        ang = rng.uniform(0, 6.28); dist = r * rng.uniform(0.0, 0.55)
        ox, oy = dist * math.cos(ang), dist * math.sin(ang)
        rr = r * rng.uniform(0.35, 0.6); hh = h * rng.uniform(0.35, 0.6)
        cx, cy, cz = c[0] + ox, c[1] + oy, c[2] + rng.uniform(0.15, 0.75) * h
        base = len(M.v)
        a0 = rng.uniform(0, 1.57)
        M.v += [(cx, cy, cz + hh * 0.5), (cx, cy, cz - hh * 0.35)] + \
               [(cx + rr * math.cos(a0 + i * 1.5708), cy + rr * math.sin(a0 + i * 1.5708), cz + rng.uniform(-0.04, 0.04)) for i in range(4)]
        for i in range(4):
            a, b = base + 2 + i, base + 2 + (i + 1) % 4
            M.face([a, b, base], mat if k % 2 == 0 else fl('leaf_dark'), [(0, 0), (1, 0), (0.5, 1)])
            M.face([b, a, base + 1], mat, [(0, 0), (1, 0), (0.5, 1)])


def sofa(width=2.0, depth=0.85, height=0.82, seat_h=0.44, seats=3, wood='sheesham_honey', fabric='cotton_mustard', wear=0.2,
         style='wooden_frame', lod='lod0'):
    """Sofa (seats 3) or matching armchair (seats 1). style 'wooden_frame': exposed sheesham arms, rails and turned legs
    with loose cotton cushions (the common Indian 3+1+1 set); 'upholstered': fabric arms and body on short wooden feet."""
    M = Mesh(); C, Hd = _cush(lod), _hard(lod); hi = lod == 'lod0'
    Wd, Fb = material('wood', wood, wear), material('fabric', fabric, wear)
    St = material('stitch', fabric, wear) if hi else None
    hx, hy = width / 2, depth / 2
    arm_w = 0.09 if style == 'wooden_frame' else 0.16
    if style == 'wooden_frame':
        for sx in (-1, 1):
            ax = sx * (hx - arm_w / 2)
            block(M, Wd, (ax, 0, 0.56), (arm_w, depth, 0.05), r=0.02, uv_axis='y', **Hd)                    # arm rest
            for sy in (-1, 1):
                lathe(M, Wd, (ax, sy * (hy - 0.05), 0), [(0.022, 0), (0.031, 0.08), (0.025, 0.3), (0.028, 0.56)],
                      sides=5 if hi else 4)
            block(M, Wd, (ax, 0, 0.3), (0.035, depth - 0.12, 0.04), r=0.01, uv_axis='y', **_sq())             # side stretcher
        block(M, Wd, (0, -hy + 0.05, 0.25), (width - 2 * arm_w, 0.05, 0.1), r=0.01, **_sq())                  # front rail
        block(M, Wd, (0, hy - 0.06, 0.25), (width - 2 * arm_w, 0.05, height - 0.27), r=0.01, **_sq())         # back panel
        block(M, Wd, (0, hy - 0.06, height - 0.04), (width, 0.08, 0.05), r=0.02, **Hd)                      # top rail
        block(M, Wd, (0, -0.02, seat_h - 0.2), (width - 2 * arm_w, depth - 0.1, 0.06), r=0.01, **_sq())       # seat deck
    else:
        for sx in (-1, 1):
            block(M, Fb, (sx * (hx - arm_w / 2), 0, 0.1), (arm_w, depth, 0.52), r=0.06, puff=0.01, wrinkle=0.004,
                  seam_mat=St, seed=sx + 5, flat_bottom=True, **{k: v for k, v in C.items()})
            for sy in (-1, 1):
                block(M, Wd, (sx * (hx - 0.07), sy * (hy - 0.07), 0), (0.05, 0.05, 0.1), r=0.01, taper=0.8, uv_axis='z', **_sq())
        block(M, Fb, (0, 0.03, 0.1), (width - 2 * arm_w, depth - 0.06, 0.24), r=0.03, flat_bottom=True, **{k: v for k, v in Hd.items() if k != 'flat_bottom'})
        block(M, Fb, (0, hy - 0.1, 0.34), (width - 2 * arm_w, 0.2, height - 0.34), r=0.06, puff=0.01, seam_mat=St, flat_bottom=True, **C)
    inner = width - 2 * arm_w - 0.02
    cw = inner / seats
    cush_d = depth - 0.2
    for i in range(seats):
        x = -inner / 2 + cw * (i + 0.5)
        block(M, Fb, (x, -hy + 0.02 + cush_d / 2, seat_h - 0.14), (cw - 0.01, cush_d, 0.14), r=0.045, puff=0.02,
              sag=0.012 + 0.03 * wear, wrinkle=0.004 + 0.006 * wear, seam_mat=St, seed=i, flat_bottom=True, **C)   # seat cushion
        block(M, Fb, (x, hy - 0.17, seat_h), (cw - 0.02, 0.14, height - seat_h - 0.04), r=0.05, puff=0.035,
              wrinkle=0.003 + 0.006 * wear, seam_mat=St, seed=10 + i,
              rot=(math.radians(-10), (x, hy - 0.17, seat_h)), **_hard(lod))                                  # back cushion
    return M


def armchair(width=0.8, depth=0.8, height=0.82, **kw):
    """The single seat of the same set (3+1+1): same frame, one cushion pair."""
    return sofa(width=width, depth=depth, height=height, seats=1, **kw)


def bed(width=1.6, length=2.0, height=0.55, wood='sheesham_teak', sheet='jaipuri_red', fabric='cotton_maroon', wear=0.15,
        storage=True, bolster=False, lod='lod0'):
    """Indian box-storage double bed (sheesham): drawer fronts, panelled headboard, quilted mattress, a block-printed sheet
    hanging at the sides and foot, two pillows leaning on the headboard, a folded razai at the foot (bolster optional)."""
    M = Mesh(); C, Hd = _cush(lod), _hard(lod); hi = lod == 'lod0'
    Wd, Fb = material('wood', wood, wear), material('fabric', fabric, wear)
    Pr, Qt = material('print', sheet), material('quilt', 'ticking')
    hx, hy = width / 2, length / 2
    box_h = 0.3 if storage else 0.12
    block(M, Wd, (0, -0.04, 0.0 if storage else 0.18), (width, length - 0.08, box_h), r=0.02, uv_axis='x', **Hd)
    if not storage:
        for sx in (-1, 1):
            for sy in (-1, 1):
                block(M, Wd, (sx * (hx - 0.05), sy * (hy - 0.1), 0), (0.07, 0.07, 0.2), r=0.01, uv_axis='z', **_sq())
    if storage and hi:      # drawer fronts on the sides, a little proud of the box
        for sx in (-1, 1):
            for k in (-1, 1):
                block(M, Wd, (sx * (hx + 0.006), k * 0.42 - 0.04, 0.07), (0.012, 0.72, 0.17), r=0.006, uv_axis='y', **_sq())
    block(M, Wd, (0, hy - 0.04, 0), (width + 0.04, 0.06, 1.0), r=0.02, uv_axis='x', **Hd)                    # headboard
    block(M, Wd, (0, hy - 0.04, 0.98), (width + 0.1, 0.09, 0.07), r=0.035, uv_axis='x', **Hd)                 # crown rail
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx + 0.01), hy - 0.04, 0), (0.09, 0.09, 1.08), r=0.025, uv_axis='z', **_sq())    # posts
    block(M, Fb, (0, hy - 0.08, 0.62), (width - 0.36, 0.03, 0.3), r=0.015, puff=0.01, **_hard(lod))          # padded panel
    mt = box_h + (0.18 if not storage else 0.0)
    block(M, Qt, (0, -0.06, mt), (width - 0.06, length - 0.2, 0.18), r=0.05, puff=0.008, flat_bottom=True, **C)
    drape(M, Pr, -hx + 0.03, hx - 0.03, -hy + 0.04, hy - 0.16, mt + 0.18 + 0.003, hang=0.2 if hi else 0.18,
          folds=0.02 + 0.02 * wear, nx=6 if hi else 3, ny=6 if hi else 3, sides=('x0', 'x1', 'y0'))
    top = mt + 0.18
    for sx in (-1, 1):   # pillows stand at the head, leaning back on the headboard
        block(M, Pr if hi else Fb, (sx * width * 0.235, hy - 0.26, top), (width * 0.42, 0.14, 0.34), r=0.06, puff=0.04,
              wrinkle=0.006, seed=20 + sx, rot=(math.radians(-22), (0, hy - 0.26, top)), **_hard(lod))
    if bolster and hi:
        lathe(M, Fb, (0, 0, 0), [(0.001, 0), (0.1, 0.01), (0.11, 0.05), (0.11, 0.85), (0.1, 0.89), (0.001, 0.9)], sides=8)
        _rotate_last_lathe(M, 6 * 8, (0, hy - 0.55, top + 0.105), width * 0.8)
    block(M, Fb, (0, -hy + 0.4, top), (width - 0.2, 0.46, 0.08), r=0.035, puff=0.012, wrinkle=0.008 + 0.01 * wear,
          seed=31, seam_mat=material('stitch', fabric, wear) if hi else None, **_hard(lod))                   # folded razai
    return M


def _rotate_last_lathe(M, count, centre, length):
    """Lay the last lathe (built along z from 0 to 0.9) along x, centred, scaled to length."""
    cx, cy, cz = centre
    s = length / 0.9
    for i in range(len(M.v) - count, len(M.v)):
        x, y, z = M.v[i]
        M.v[i] = (cx + (z - 0.45) * s, cy + y, cz + x)


def dining_table(width=1.8, depth=0.9, height=0.75, wood='sheesham_honey', wear=0.1, lod='lod0'):
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, height - 0.04), (width, depth, 0.04), r=0.03, uv_axis='x', **(dict(seg=2, vseg=1) if hi else Hd))  # top
    block(M, Wd, (0, 0, height - 0.13), (width - 0.16, depth - 0.16, 0.09), r=0.01, uv_axis='x', **_sq())   # apron
    for sx in (-1, 1):
        for sy in (-1, 1):
            if hi:
                lathe(M, Wd, (sx * (hx - 0.1), sy * (hy - 0.1), 0),
                      [(0.026, 0), (0.035, 0.05), (0.027, 0.2), (0.038, 0.4), (0.03, 0.55), (0.036, height - 0.13)], sides=6)
            else:
                block(M, Wd, (sx * (hx - 0.1), sy * (hy - 0.1), 0), (0.06, 0.06, height - 0.13), r=0.01, taper=0.75, uv_axis='z', **_sq())
    return M


def dining_chair(width=0.45, depth=0.47, height=0.92, seat_h=0.46, wood='sheesham_honey', fabric='cotton_beige', wear=0.1,
                 lod='lod0'):
    """Sheesham dining chair: tapered square legs, a padded cotton seat, three slats and a rounded top rail, leaning 6 degrees."""
    M = Mesh(); hi = lod == 'lod0'; Q = _sq()
    Wd, Fb = material('wood', wood, wear), material('fabric', fabric, wear)
    hx, hy = width / 2, depth / 2
    tilt = (math.radians(-6), (0, hy - 0.03, seat_h))
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx - 0.025), -hy + 0.03, 0), (0.04, 0.04, seat_h - 0.03), r=0.006, taper=0.75, uv_axis='z', **Q)
        block(M, Wd, (sx * (hx - 0.025), hy - 0.03, 0), (0.04, 0.045, height), r=0.006, uv_axis='z', rot=tilt, **Q)
    block(M, Wd, (0, 0, seat_h - 0.07), (width - 0.02, depth - 0.02, 0.05), r=0.006, **Q)                      # seat frame
    block(M, Fb, (0, -0.01, seat_h - 0.025), (width - 0.04, depth - 0.06, 0.05), r=0.025, puff=0.012,
          sag=0.004 + 0.01 * wear, seam_mat=material('stitch', fabric, wear) if hi else None, **_hard(lod))
    block(M, Wd, (0, hy - 0.03, height - 0.1), (width - 0.02, 0.035, 0.08), r=0.015, uv_axis='x', rot=tilt, **_hard(lod))
    if hi:
        for k in (-1, 0, 1):
            block(M, Wd, (k * 0.1, hy - 0.03, seat_h + 0.07), (0.035, 0.018, height - seat_h - 0.17), r=0.004, uv_axis='z', rot=tilt, **Q)
    else:
        block(M, Wd, (0, hy - 0.03, seat_h + 0.07), (width - 0.12, 0.018, height - seat_h - 0.17), r=0.0, rot=tilt, **Q)
    block(M, Wd, (0, hy - 0.03, seat_h + 0.04), (width - 0.02, 0.03, 0.035), r=0.006, rot=tilt, **Q)
    return M


def study_chair(width=0.45, depth=0.45, height=0.95, seat_h=0.47, fabric='cotton_grey', lod='lod0'):
    """Office swivel chair for the study: five-star base on castors, gas column, padded seat, mesh-look back."""
    M = Mesh(); hi = lod == 'lod0'
    Bk, St, Fb = fl('black'), fl('steel'), material('fabric', fabric, 0.1)
    reach = min(width, depth) / 2 - 0.01
    for k in range(5):
        s0 = len(M.v)
        block(M, Bk, (reach / 2, 0, 0.04), (reach, 0.035, 0.03), r=0.006, **_sq())
        if hi:
            block(M, Bk, (reach - 0.02, 0, 0), (0.04, 0.03, 0.04), r=0.012, **_sq())                     # castor
        rot_z(M, s0, 2 * math.pi * k / 5)
    lathe(M, St, (0, 0, 0.06), [(0.025, 0), (0.025, seat_h - 0.12), (0.06, seat_h - 0.08)], sides=6)
    block(M, Bk, (0, 0, seat_h - 0.08), (0.2, 0.2, 0.03), r=0.01, **_sq())
    block(M, Fb, (0, -0.01, seat_h - 0.06), (width - 0.02, depth - 0.04, 0.07), r=0.035, puff=0.012, flat_bottom=True, **_cush(lod))
    block(M, Bk, (0, depth / 2 - 0.05, seat_h - 0.02), (0.05, 0.03, 0.2), r=0.008, **_sq())                    # spine
    block(M, Fb, (0, depth / 2 - 0.04, seat_h + 0.14), (width - 0.04, 0.04, height - seat_h - 0.14), r=0.04, puff=0.006,
          flat_bottom=True, rot=(math.radians(-8), (0, depth / 2 - 0.04, seat_h)), **_cush(lod))
    return M


def coffee_table(width=1.0, depth=0.55, height=0.4, wood='sheesham_honey', wear=0.15, lod='lod0'):
    """Sheesham centre table: rounded top, a lower shelf for newspapers, square tapered legs; a brass bowl on top."""
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, height - 0.035), (width, depth, 0.035), r=0.03, uv_axis='x', **Hd)
    block(M, Wd, (0, 0, 0.08), (width - 0.12, depth - 0.1, 0.02), r=0.01, uv_axis='x', **_sq())
    for sx in (-1, 1):
        for sy in (-1, 1):
            block(M, Wd, (sx * (hx - 0.06), sy * (hy - 0.05), 0), (0.045, 0.045, height - 0.035), r=0.006, taper=0.75, uv_axis='z', **_sq())
    if hi:
        lathe(M, fl('brass'), (0.18, 0.02, height), [(0.03, 0), (0.09, 0.03), (0.11, 0.06)], sides=8)
        block(M, fl('paper'), (-0.22, -0.03, 0.1), (0.3, 0.22, 0.03), r=0.0, **_sq())                       # newspapers
    return M


def tv_wall(width=1.2, height=0.7, lod='lod0'):
    """A slim wall-mounted television: bezel, dark screen, a small set-top box and remote on a floating shelf below."""
    M = Mesh()
    block(M, fl('black'), (0, -0.0, 0), (width, 0.035, height), r=0.01, **_sq())
    quad(M, fl('screen'), (-width / 2 + 0.02, -0.0181, 0.02), (width / 2 - 0.02, -0.0181, 0.02),
         (width / 2 - 0.02, -0.0181, height - 0.02), (-width / 2 + 0.02, -0.0181, height - 0.02))
    return M


def tv_unit(width=1.5, depth=0.4, height=0.45, wood='sheesham_walnut', wear=0.1, lod='lod0'):
    """Low TV console: two drawers and an open shelf, round knobs, a set-top box, speakers and a small brass diya."""
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, 0.06), (width, depth, height - 0.06), r=0.015, uv_axis='x', **Hd)
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx - 0.06), 0, 0), (0.06, depth - 0.06, 0.06), r=0.006, **_sq())
    if hi:
        for k in (-1, 1):
            block(M, Wd, (k * width * 0.25, -hy - 0.006, 0.12), (width * 0.46, 0.012, 0.13), r=0.004, **_sq())   # drawer
            lathe(M, fl('brass'), (k * width * 0.25, -hy - 0.02, 0.185), [(0.012, 0), (0.016, 0.01), (0.001, 0.02)], sides=6)
            _lay_y(M, 3 * 6, (k * width * 0.25, -hy - 0.006, 0.185))
        block(M, fl('black'), (-0.35, 0.02, height), (0.28, 0.2, 0.05), r=0.006, **_sq())                    # set-top box
        for sx in (-1, 1):
            block(M, fl('black'), (sx * (hx - 0.12), 0.05, height), (0.1, 0.1, 0.22), r=0.01, **_sq())       # speakers
    return M


def _lay_y(M, count, c):
    """Turn the last lathe (built along z) so its axis points to -y, about point c (knobs on a front face)."""
    cx, cy, cz = c
    for i in range(len(M.v) - count, len(M.v)):
        x, y, z = M.v[i]
        dz = z - cz
        M.v[i] = (x, cy - dz, cz + (y - cy))


def rug(width=2.4, depth=1.8, colour='red_dhurrie', lod='lod0'):
    """Cotton dhurrie: banded weave with a border, a thin edge so it sits on the floor, never z-fighting."""
    M = Mesh()
    hx, hy = width / 2, depth / 2
    f0 = len(M.uv)
    quad(M, material('dhurrie', colour), (-hx, -hy, 0.008), (hx, -hy, 0.008), (hx, hy, 0.008), (-hx, hy, 0.008))
    return M


def nightstand(width=0.45, depth=0.4, height=0.5, wood='sheesham_teak', wear=0.15, lamp=True, lod='lod0'):
    """Bedside table: a drawer with a knob, an open niche, a table lamp with a cloth shade and a steel water glass."""
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, 0.04), (width - 0.02, depth - 0.02, height - 0.06), r=0.01, uv_axis='x', **_sq())
    block(M, Wd, (0, 0, height - 0.03), (width, depth, 0.03), r=0.012, uv_axis='x', **Hd)
    if hi:
        block(M, Wd, (0, -hy, height - 0.18), (width - 0.06, 0.012, 0.12), r=0.004, **_sq())
        lathe(M, fl('brass'), (0, -hy - 0.01, height - 0.12), [(0.01, 0), (0.014, 0.008), (0.001, 0.016)], sides=6)
        _lay_y(M, 3 * 6, (0, -hy, height - 0.12))
    if lamp:
        lathe(M, fl('brass'), (0.07, 0.05, height), [(0.06, 0), (0.015, 0.03), (0.012, 0.22)], sides=6)
        lathe(M, material('fabric', 'cotton_beige', 0.0), (0.07, 0.05, height + 0.2), [(0.1, 0), (0.07, 0.16)], sides=8 if hi else 5)
    if hi:
        lathe(M, fl('steel'), (-0.12, -0.05, height), [(0.03, 0), (0.035, 0.1)], sides=6)
    return M


def dresser(width=1.0, depth=0.45, height=0.8, wood='sheesham_teak', wear=0.15, lod='lod0'):
    """Dressing table: drawers either side, a tall mirror with a wooden frame, a stool tucked in, bottles and a comb box."""
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx - 0.17), 0, 0), (0.34, depth, height - 0.03), r=0.01, uv_axis='x', **_sq())
        if hi:
            for k in range(3):
                block(M, Wd, (sx * (hx - 0.17), -hy - 0.005, 0.06 + k * 0.24), (0.3, 0.01, 0.2), r=0.004, **_sq())
    block(M, Wd, (0, 0, height - 0.03), (width, depth, 0.03), r=0.012, uv_axis='x', **Hd)
    block(M, Wd, (0, hy - 0.04, height), (0.62, 0.04, 0.9), r=0.02, uv_axis='z', **Hd)                       # mirror frame
    quad(M, fl('mirror'), (-0.27, hy - 0.061, height + 0.05), (0.27, hy - 0.061, height + 0.05),
         (0.27, hy - 0.061, height + 0.85), (-0.27, hy - 0.061, height + 0.85))
    block(M, material('fabric', 'cotton_maroon', 0.1), (0, -0.02, 0), (0.36, 0.3, 0.42), r=0.03, puff=0.01, **_cush(lod))  # stool
    if hi:
        for k, (x, r, h) in enumerate(((0.3, 0.025, 0.14), (0.36, 0.02, 0.1), (-0.3, 0.03, 0.08))):
            lathe(M, fl('ceramic' if k == 2 else 'brass'), (x, 0.08, height), [(r, 0), (r, h * 0.7), (r * 0.4, h)], sides=6)
    return M


def desk(width=1.2, depth=0.6, height=0.75, wood='mango_natural', wear=0.2, lod='lod0'):
    """Study table: a drawer pedestal on one side, a panel leg on the other, a laptop, a stack of books and a lamp."""
    M = Mesh(); Hd = _hard(lod); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, height - 0.03), (width, depth, 0.03), r=0.012, uv_axis='x', **Hd)
    block(M, Wd, (hx - 0.2, 0, 0), (0.4, depth - 0.04, height - 0.03), r=0.008, uv_axis='x', **_sq())
    block(M, Wd, (-hx + 0.02, 0, 0), (0.03, depth - 0.04, height - 0.03), r=0.004, uv_axis='y', **_sq())
    block(M, Wd, (0, hy - 0.04, 0.3), (width - 0.06, 0.015, height - 0.33), r=0.0, **_sq())                    # modesty panel
    if hi:
        for k in range(3):
            block(M, Wd, (hx - 0.2, -hy + 0.015, 0.06 + k * 0.22), (0.36, 0.01, 0.18), r=0.003, **_sq())
        block(M, fl('black'), (-0.1, -0.05, height), (0.34, 0.24, 0.015), r=0.005, **_sq())                     # laptop
        block(M, fl('black'), (-0.1, 0.07, height + 0.01), (0.34, 0.01, 0.22), r=0.004,
              rot=(math.radians(-15), (0, 0.07, height + 0.01)), **_sq())
        f0 = len(M.uv)
        block(M, material('spines', 'cotton_maroon'), (0.38, 0.12, height), (0.22, 0.16, 0.12), r=0.0, uv_axis='y', **_sq())
        uvscale(M, f0, 3.0, 4.0)
        lathe(M, fl('black'), (0.45, 0.2, height), [(0.06, 0), (0.06, 0.015), (0.01, 0.02), (0.01, 0.35)], sides=6)
        lathe(M, fl('plastic_white'), (0.45, 0.12, height + 0.3), [(0.02, 0), (0.06, 0.08)], sides=8)
    return M


def bookshelf(width=1.0, depth=0.35, height=1.8, wood='mango_natural', wear=0.2, lod='lod0'):
    """Open wooden bookshelf, five shelves of books (a spine texture on one block per row), files, a framed photo."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx - 0.012), 0, 0), (0.025, depth, height), r=0.004, uv_axis='z', **_sq())
    block(M, Wd, (0, hy - 0.006, 0), (width - 0.04, 0.012, height), r=0.0, uv_axis='x', **_sq())                # back
    shelves = 5
    for k in range(shelves + 1):
        z = 0.06 + k * (height - 0.08) / shelves
        block(M, Wd, (0, 0, z - 0.02), (width - 0.04, depth - 0.01, 0.02), r=0.003, uv_axis='x', **_sq())
        if k < shelves:
            rng = np.random.default_rng(60 + k)
            fill = rng.uniform(0.55, 0.9)
            h = rng.uniform(0.2, 0.27)
            f0 = len(M.uv)
            block(M, material('spines', ['cotton_maroon', 'cotton_indigo', 'cotton_green', 'cotton_beige', 'cotton_mustard'][k]),
                  (-hx + 0.03 + (width - 0.06) * fill / 2, -0.02, z), ((width - 0.06) * fill, depth - 0.1, h), r=0.0,
                  uv_axis='x', **_sq())
            uvscale(M, f0, 1.6 + k * 0.3, 1.0 / h)
            if hi and k in (1, 3):     # a leaning book and a box file in the gap
                s0 = len(M.v)
                block(M, material('fabric', 'cotton_indigo'), (0, 0, z), (0.03, depth - 0.12, h * 0.95), r=0.0, **_sq())
                xform(M, s0, lambda x, y, zz, z0=z, xs=-hx + 0.03 + (width - 0.06) * fill + 0.08:
                      (xs + (x) * math.cos(0.35) + (zz - z0) * math.sin(0.35), y, z0 + (zz - z0) * math.cos(0.35) - x * math.sin(0.35)))
    return M


def floor_cushion(width=0.6, depth=0.6, height=0.18, fabric='cotton_maroon', wear=0.2, lod='lod0'):
    """Gaddi floor cushion with piping and a slight sag."""
    M = Mesh()
    block(M, material('fabric', fabric, wear), (0, 0, 0), (width - 0.04, depth - 0.04, height), r=0.05, puff=0.02,
          sag=0.01 + 0.02 * wear, wrinkle=0.006, seam_mat=material('stitch', fabric, wear) if lod == 'lod0' else None,
          flat_bottom=True, **_cush(lod))
    return M


def pooja_shelf(width=0.6, depth=0.25, height=0.6, wood='sheesham_teak', lod='lod0'):
    """Wall mandir: a wooden shrine with pillars and a stepped shikhara top, a brass diya, a bell, a small idol, flowers."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, 0.1)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, 0), (width, depth, 0.04), r=0.01, uv_axis='x', **_sq())
    block(M, Wd, (0, hy - 0.01, 0.04), (width - 0.04, 0.02, height * 0.62), r=0.0, uv_axis='x', **_sq())
    for sx in (-1, 1):
        lathe(M, Wd, (sx * (hx - 0.05), 0, 0.04), [(0.022, 0), (0.016, 0.06), (0.018, height * 0.55), (0.025, height * 0.62)], sides=6)
    for k, (w, d, z) in enumerate(((width, depth, height * 0.66), (width * 0.75, depth * 0.8, height * 0.72))):
        block(M, Wd, (0, 0, z - 0.04), (w, d, 0.05), r=0.006, uv_axis='x', **_sq())
    s0 = len(M.v)                                     # stepped shikhara: a four-sided spire with a brass kalash finial
    lathe(M, Wd, (0, 0, height * 0.73), [(width * 0.3, 0), (width * 0.22, 0.07), (width * 0.12, 0.17), (0.012, 0.25)], sides=4)
    rot_z(M, s0, math.pi / 4)
    lathe(M, fl('brass'), (0, 0, height * 0.73 + 0.24), [(0.012, 0), (0.025, 0.03), (0.001, 0.06)], sides=6)
    if hi:
        lathe(M, fl('brass'), (0, 0.0, 0.04), [(0.04, 0), (0.05, 0.03), (0.025, 0.08), (0.01, 0.14)], sides=8)      # idol / kalash
        lathe(M, fl('brass'), (-0.16, -0.06, 0.04), [(0.03, 0), (0.035, 0.015), (0.005, 0.02)], sides=8)            # diya
        lathe(M, fl('brass'), (0.17, -0.05, 0.04), [(0.025, 0), (0.02, 0.05), (0.004, 0.09)], sides=6)              # bell
        leaves(M, (0.08, -0.07, 0.04), 0.05, 0.04, n=2, seed=7, mat=fl('marigold'))
    return M


def plastic_chair(width=0.45, depth=0.45, height=0.85, seat_h=0.44, colour='plastic_white', lod='lod0'):
    """The moulded plastic chair found on every Indian terrace and balcony: splayed legs, a curved slotted back, armrests."""
    M = Mesh(); P = fl(colour)
    hx, hy = width / 2, depth / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            s0 = len(M.v)
            block(M, P, (0, 0, 0), (0.045, 0.045, seat_h), r=0.01, taper=1.2, **_sq())
            xform(M, s0, lambda x, y, z, sx=sx, sy=sy: (sx * (hx - 0.06) + x + sx * 0.05 * (1 - z / seat_h),
                                                        sy * (hy - 0.06) + y + sy * 0.05 * (1 - z / seat_h), z))
    block(M, P, (0, -0.01, seat_h - 0.03), (width, depth - 0.02, 0.035), r=0.04, sag=0.012, **_hard(lod))
    block(M, P, (0, hy - 0.04, seat_h), (width - 0.02, 0.035, height - seat_h), r=0.05, puff=0.0,
          rot=(math.radians(-12), (0, hy - 0.04, seat_h)), **_hard(lod))
    for sx in (-1, 1):
        block(M, P, (sx * (hx - 0.02), 0.0, seat_h + 0.18), (0.04, depth - 0.08, 0.03), r=0.012, **_sq())         # arm
        block(M, P, (sx * (hx - 0.02), -hy + 0.08, seat_h), (0.035, 0.035, 0.18), r=0.01, **_sq())
    return M


def garden_table(width=0.6, depth=0.6, height=0.7, colour='plastic_white', lod='lod0'):
    """Small round terrace table (moulded top on a steel pedestal) with a steel tea tumbler and a newspaper."""
    M = Mesh(); hi = lod == 'lod0'
    r = min(width, depth) / 2
    lathe(M, fl(colour), (0, 0, height - 0.03), [(r - 0.01, 0), (r, 0.015), (r - 0.01, 0.03)], sides=14 if hi else 8)
    disc(M, fl(colour), (0, 0, height), r - 0.01, sides=14 if hi else 8, facing='+z')
    lathe(M, fl('steel'), (0, 0, 0), [(r * 0.6, 0), (0.03, 0.03), (0.025, height - 0.03)], sides=8 if hi else 5)
    if hi:
        lathe(M, fl('steel'), (0.12, 0.05, height), [(0.025, 0), (0.03, 0.08)], sides=8)
    return M


def jhula(width=1.4, depth=0.6, seat_h=0.5, chain_len=2.0, wood='sheesham_teak', fabric='cotton_maroon', lod='lod0'):
    """Hanging swing (jhula): a carved plank seat with a low backrest and arm rails, a cotton gaddi, brass-finish chains
    to the ceiling hooks."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, 0.2)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, seat_h - 0.05), (width, depth, 0.05), r=0.02, uv_axis='x', **_hard(lod))
    block(M, Wd, (0, hy - 0.03, seat_h), (width, 0.04, 0.28), r=0.015, uv_axis='x', **_hard(lod))
    for sx in (-1, 1):
        block(M, Wd, (sx * (hx - 0.02), 0, seat_h), (0.04, depth, 0.2), r=0.012, uv_axis='y', **_sq())
    block(M, material('fabric', fabric, 0.2), (0, -0.02, seat_h), (width - 0.1, depth - 0.1, 0.06), r=0.03, puff=0.01,
          **_hard(lod))
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (hx - 0.05), sy * (hy - 0.05)
            lathe(M, fl('brass'), (x, y, seat_h - 0.05), [(0.008, 0), (0.008, chain_len)], sides=4)
    return M


def planter(width=0.5, depth=0.5, height=0.6, kind='terracotta', plant='money_plant', lod='lod0'):
    """Planter: terracotta pot with a rim, or a glazed pot; foliage clumps (money plant, areca palm, marigold)."""
    M = Mesh(); hi = lod == 'lod0'
    r = min(width, depth) / 2 - 0.02
    potm = material('clay', 'terracotta') if kind == 'terracotta' else fl('ceramic')
    ph = min(height * 0.5, 0.35)
    lathe(M, potm, (0, 0, 0), [(r * 0.7, 0), (r * 0.95, ph * 0.85), (r, ph), (r * 0.9, ph)], sides=8 if hi else 6)
    disc(M, fl('black'), (0, 0, ph - 0.03), r * 0.9, sides=8 if hi else 6, facing='+z')
    leaves(M, (0, 0, ph - 0.05), r * 1.2, height - ph, n=3 if hi else 2, seed=sum(map(ord, plant)) % 100)
    return M


def tulsi(width=0.6, depth=0.6, height=0.9, colour='plaster_ochre', lod='lod0'):
    """Tulsi vrindavan: a square plastered pedestal with a niche for the diya, a stepped crown, the tulsi bush on top."""
    M = Mesh(); hi = lod == 'lod0'
    P = fl(colour)
    block(M, P, (0, 0, 0), (width - 0.04, depth - 0.04, 0.08), r=0.01, **_sq())
    block(M, P, (0, 0, 0.08), (width - 0.12, depth - 0.12, height * 0.55), r=0.01, **_sq())
    block(M, P, (0, 0, 0.08 + height * 0.55), (width - 0.04, depth - 0.04, 0.06), r=0.01, **_sq())
    if hi:
        quad(M, fl('red_kumkum'), (-0.08, -(depth - 0.12) / 2 - 0.002, 0.2), (0.08, -(depth - 0.12) / 2 - 0.002, 0.2),
             (0.08, -(depth - 0.12) / 2 - 0.002, 0.36), (-0.08, -(depth - 0.12) / 2 - 0.002, 0.36))
        lathe(M, fl('brass'), (0, -(depth - 0.12) / 2 - 0.03, 0.08), [(0.03, 0), (0.035, 0.015), (0.005, 0.02)], sides=6)
    leaves(M, (0, 0, 0.1 + height * 0.55), 0.22, height * 0.38, n=7 if hi else 3, seed=5)
    return M


def charpai(width=0.9, length=1.9, height=0.45, wood='mango_natural', lod='lod0'):
    """Charpai: four turned legs, a wooden frame, a woven jute-rope bed that sags a little, a folded dhurrie at the foot."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, 0.4)
    hx, hy = width / 2, length / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            lathe(M, Wd, (sx * (hx - 0.04), sy * (hy - 0.04), 0),
                  [(0.035, 0), (0.045, 0.1), (0.035, 0.25), (0.04, height)], sides=4)
        block(M, Wd, (sx * (hx - 0.04), 0, height - 0.08), (0.05, length - 0.04, 0.06), r=0.01, uv_axis='y', **_sq())
    for sy in (-1, 1):
        block(M, Wd, (0, sy * (hy - 0.04), height - 0.08), (width - 0.04, 0.05, 0.06), r=0.01, uv_axis='x', **_sq())
    rope = material('rope', 'jute')
    zs = height - 0.05
    nx, ny = 3, 4
    base = len(M.v)
    for j in range(ny + 1):
        for i in range(nx + 1):
            u, v = i / nx, j / ny
            sag = 0.04 * math.sin(math.pi * u) * math.sin(math.pi * v)
            M.v.append((-hx + 0.06 + u * (width - 0.12), -hy + 0.06 + v * (length - 0.12), zs - sag))
    for j in range(ny):
        for i in range(nx):
            a = base + j * (nx + 1) + i
            q = [a, a + 1, a + nx + 2, a + nx + 1]
            M.face(q, rope, [(M.v[k][0] * 2, M.v[k][1] * 2) for k in q])
    if hi:
        block(M, material('dhurrie', 'blue_dhurrie'), (0, -hy + 0.3, zs - 0.01), (width - 0.16, 0.36, 0.06), r=0.02, puff=0.01,
              **_hard(lod))
    return M


def shoe_cabinet(width=0.8, depth=0.35, height=0.9, wood='painted_white', wear=0.3, lod='lod0'):
    """Shoe rack cabinet by the door: two louvred doors (grooves), a top for keys, chappals and shoes on the floor beside."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, wear)
    hx, hy = width / 2, depth / 2
    block(M, Wd, (0, 0, 0.05), (width, depth, height - 0.05), r=0.012, uv_axis='x', **_hard(lod))
    block(M, Wd, (0, 0, 0), (width - 0.06, depth - 0.06, 0.05), r=0.0, **_sq())
    if hi:
        for sx in (-1, 1):
            block(M, Wd, (sx * width * 0.25, -hy - 0.006, 0.1), (width * 0.47, 0.012, height - 0.2), r=0.004, **_sq())
            for k in range(6):
                block(M, fl('black'), (sx * width * 0.25, -hy - 0.0125, 0.16 + k * 0.1), (width * 0.4, 0.002, 0.008), r=0.0, **_sq())
        for k, x in enumerate((-0.25, -0.05, 0.2)):                    # chappals in front of it
            block(M, fl('black' if k != 1 else 'red_kumkum'), (x, -hy - 0.2, 0), (0.1, 0.26, 0.025), r=0.03, **_sq())
    return M


def ceiling_fan(span=1.2, drop=0.45, lod='lod0'):
    """Three-blade ceiling fan (the white 1200 mm sweep): canopy, downrod, motor housing, blades. Origin at the ceiling."""
    M = Mesh(); W = fl('blade_white'); hi = lod == 'lod0'
    lathe(M, W, (0, 0, -drop + 0.05), [(0.012, 0), (0.012, drop - 0.1)], sides=4)                            # downrod
    lathe(M, W, (0, 0, -drop - 0.05), [(0.05, 0), (0.12, 0.03), (0.11, 0.08), (0.02, 0.1)], sides=6)
    for k in range(3):
        a = 2 * math.pi * k / 3
        s0 = len(M.v)
        quad(M, W, (0.1, -0.05, -drop - 0.02), (span / 2, -0.06, -drop - 0.03), (span / 2, 0.06, -drop - 0.03), (0.1, 0.05, -drop - 0.02))
        M.f[-1] = M.f[-1][::-1]                         # faces down: seen from the room
        rot_z(M, s0, a)
    return M


def curtain_pair(width=1.2, height=1.5, colour='curtain_cream', open_frac=0.35, lod='lod0'):
    """A pair of pleated cotton curtains on a steel rod, drawn to the sides. Width = the window opening; pleats stand off
    the wall by 0.1 m. Origin: centre of the opening at sill level on the room side of the wall."""
    M = Mesh(); hi = lod == 'lod0'
    Fb = fl(colour)
    lathe(M, fl('steel'), (0, 0, 0), [(0.01, 0), (0.01, width + 0.4)], sides=4)
    _rotate_last_lathe_any(M, 2 * 4, (0, -0.08, height + 0.25), width + 0.4)
    panel = width * open_frac
    folds = 3 if hi else 2
    for sx in (-1, 1):
        x0 = sx * (width / 2 + 0.18)
        base = len(M.v)
        for i in range(folds * 2 + 1):
            t = i / (folds * 2)
            x = x0 - sx * panel * t
            y = -0.06 - (0.05 if i % 2 else 0.0)
            M.v.append((x, y, height + 0.24)); M.v.append((x + sx * 0.03 * (i % 2), y - 0.02 * (i % 2), -0.1))
        for i in range(folds * 2):
            a, b = base + 2 * i, base + 2 * (i + 1)
            q = [a + 1, b + 1, b, a] if sx > 0 else [b + 1, a + 1, a, b]
            M.face(q, Fb, [(0, 0), (1, 0), (1, 1), (0, 1)])
    return M


def _rotate_last_lathe_any(M, count, centre, length):
    """Lay the last lathe (built along z from 0 to length) along x, centred on centre."""
    cx, cy, cz = centre
    for i in range(len(M.v) - count, len(M.v)):
        x, y, z = M.v[i]
        M.v[i] = (cx + z - length / 2, cy + y, cz + x)


def switch_board(width=0.2, height=0.12, modules=8, lod='lod0'):
    """Modular switch plate on the wall (rockers and a 6 A socket). Origin: centre of the plate on the wall face, facing -y."""
    M = Mesh()
    slab(M, fl('switch_white'), (-width / 2, -0.012, -height / 2, width / 2, 0.0, height / 2), skip=('+y', '-y'))
    quad(M, material('switch', 'switch_white'), (-width / 2 + 0.008, -0.0125, -height / 2 + 0.008),
         (width / 2 - 0.008, -0.0125, -height / 2 + 0.008), (width / 2 - 0.008, -0.0125, height / 2 - 0.008),
         (-width / 2 + 0.008, -0.0125, height / 2 - 0.008))
    return M


def wall_clock(r=0.15, lod='lod0'):
    """Round wall clock: wooden rim, cream face, hands. Origin: centre on the wall face, facing -y."""
    M = Mesh()
    lathe(M, material('wood', 'sheesham_walnut', 0.0), (0, 0, 0), [(r, 0), (r, 0.03)], sides=12)
    _lay_y(M, 2 * 12, (0, 0, 0))
    disc(M, fl('paper'), (0, -0.031, 0), r - 0.01, sides=12)
    block(M, fl('black'), (0, -0.034, 0), (0.008, 0.002, r * 0.7), r=0.0, **_sq())
    s0 = len(M.v)
    block(M, fl('black'), (0, -0.035, 0), (0.008, 0.002, r * 0.5), r=0.0, **_sq())
    xform(M, s0, lambda x, y, z: (z * math.sin(2.1) + x * math.cos(2.1), y, z * math.cos(2.1) - x * math.sin(2.1)))
    return M


def photo_frame(width=0.45, height=0.35, sheet='jaipuri_indigo', lod='lod0'):
    """Framed photo or print on the wall (family photo, a temple print). Origin: centre on the wall face, facing -y."""
    M = Mesh()
    block(M, material('wood', 'sheesham_walnut', 0.0), (0, -0.012, -height / 2), (width, 0.025, height), r=0.004, **_sq())
    quad(M, material('print', sheet), (-width / 2 + 0.035, -0.0255, -height / 2 + 0.035), (width / 2 - 0.035, -0.0255, -height / 2 + 0.035),
         (width / 2 - 0.035, -0.0255, height / 2 - 0.035), (-width / 2 + 0.035, -0.0255, height / 2 - 0.035), uv=((0, 0), (0.3, 0), (0.3, 0.25), (0, 0.25)))
    return M


def slab(M, mat, b, skip=('-z',)):
    """A plain box (x0, y0, z0, x1, y1, z1) without the faces named in skip: 2 triangles per face, world-scaled UVs."""
    x0, y0, z0, x1, y1, z1 = b
    F = {'-z': [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)], '+z': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
         '-y': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], '+y': [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
         '-x': [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], '+x': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]}
    for k, pts in F.items():
        if k in skip:
            continue
        uv = [((p[0] + p[1]) if k in ('-x', '+x', '-y', '+y') else p[0], p[2] if k not in ('-z', '+z') else p[1]) for p in pts]
        quad(M, mat, *pts, uv=uv)


def door_leaf(width=0.9, height=2.08, main=False, wood='sheesham_teak', wear=0.15, lod='lod0'):
    """Panelled door leaf in the generator's leaf frame: hinge at the origin, the leaf along +x, centred on y, from the
    floor up. Raised panels on both faces, a lever handle on each face (and a brass sankal latch on the main door)."""
    M = Mesh(); hi = lod == 'lod0'
    Wd = material('wood', wood, wear); Br = fl('brass' if main else 'steel')
    t = 0.035
    f0 = len(M.uv)
    slab(M, Wd, (0.01, -t / 2, 0, width - 0.01, t / 2, height), skip=('-z',))
    if hi:
        rows = ((0.14, 0.88), (1.06, height - 0.14)) if width > 0.5 else ((0.14, height - 0.14),)
        for sy in (-1, 1):
            y0, y1 = (t / 2, t / 2 + 0.008) if sy > 0 else (-t / 2 - 0.008, -t / 2)
            for z0, z1 in rows:
                slab(M, Wd, (0.11, y0, z0, width - 0.11, y1, z1), skip=('-y',) if sy > 0 else ('+y',))
            ly0, ly1 = (t / 2, t / 2 + 0.06) if sy > 0 else (-t / 2 - 0.06, -t / 2)
            slab(M, Br, (width - 0.2, ly0 + (0.04 if sy > 0 else 0), 0.97, width - 0.07, ly1 - (0 if sy > 0 else 0.04), 0.995),
                 skip=('-y',) if sy > 0 else ('+y',))                                                      # lever
            slab(M, Br, (width - 0.1, ly0, 0.95, width - 0.075, ly1, 1.015), skip=('-y', '-z') if sy > 0 else ('+y', '-z'))
        if main:
            slab(M, Br, (width - 0.25, -t / 2 - 0.015, 1.74, width - 0.06, -t / 2, 1.77), skip=('+y',))      # sankal
    for k in range(f0, len(M.uv)):                       # grain runs up a door, not across it
        M.uv[k] = [(v, u) for u, v in M.uv[k]]
    return M


# basin_mirror_a, shower_set_a, store_rack_steel, washing_machine_front, wash_sink_chokdi, utensils_kitchen_a moved to the
# building-set session (interior_library_set.py, 2026-12-08, Ishaan's final decision; verified pixel-identical in the v7 bungalow).
ITEMS = {'door_leaf_panel': door_leaf, 'sofa_3seat': sofa, 'armchair_set': armchair, 'bed_double': bed, 'dining_table_6': dining_table,
         'dining_chair': dining_chair, 'study_chair': study_chair, 'coffee_table': coffee_table, 'tv_wall': tv_wall,
         'tv_unit': tv_unit, 'rug_dhurrie': rug, 'nightstand': nightstand, 'dresser_mirror': dresser, 'study_desk': desk,
         'bookshelf_open': bookshelf, 'floor_cushion': floor_cushion, 'pooja_mandir_wall': pooja_shelf,
         'chair_plastic_moulded': plastic_chair, 'table_garden_round': garden_table, 'jhula': jhula, 'planter_pot': planter,
         'tulsi_vrindavan': tulsi, 'charpai': charpai, 'shoe_cabinet': shoe_cabinet, 
           
           'ceiling_fan': ceiling_fan,
         'curtain_pair': curtain_pair, 'switch_board': switch_board, 'wall_clock': wall_clock, 'photo_frame': photo_frame}


def make(item, name=None, **params):
    """Build one library item as a bpy mesh. Returns (mesh, triangle count)."""
    M = ITEMS[item](**params)
    me = M.build(name or f'LIB_{item}_{params.get("lod", "lod0")}')
    bm = bmesh.new(); bm.from_mesh(me)              # weld collapsed corners, drop zero-area faces and duplicates
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bm.to_mesh(me); bm.free(); me.update()
    for p in me.polygons:
        p.use_smooth = True
    me['lib_item'] = item
    me['lib_params'] = str(params)
    return me, sum(len(p.vertices) - 2 for p in me.polygons)


# ---------------------------------------------------------------------- stand-alone: library file, renders, stats
if __name__ == '__main__' and '--' in sys.argv:
    import json
    root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
    for d in ('MODEL', 'RENDERS', 'REPORTS', 'TEXTURES'):
        (root / d).mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    S = bpy.context.scene
    VARIANTS = [
        ('sofa_3seat', 'Sofa_A_honey_mustard', dict(wood='sheesham_honey', fabric='cotton_mustard', wear=0.2)),
        ('sofa_3seat', 'Sofa_B_walnut_indigo_worn', dict(wood='sheesham_walnut', fabric='cotton_indigo', wear=0.7)),
        ('sofa_3seat', 'Sofa_C_upholstered_grey', dict(style='upholstered', fabric='cotton_grey', wood='sheesham_teak', wear=0.1)),
        ('bed_double', 'Bed_A_teak_jaipuri', dict(wood='sheesham_teak', sheet='jaipuri_red', fabric='cotton_maroon', wear=0.15)),
        ('bed_double', 'Bed_B_mango_indigo_legs', dict(wood='mango_natural', sheet='jaipuri_indigo', fabric='cotton_indigo', storage=False, wear=0.5)),
        ('dining_table_6', 'Table_A_honey', dict(wood='sheesham_honey')),
        ('dining_chair', 'Chair_A_honey_beige', dict(wood='sheesham_honey', fabric='cotton_beige')),
        ('dining_table_6', 'Table_B_walnut', dict(wood='sheesham_walnut', wear=0.5)),
        ('dining_chair', 'Chair_B_walnut_maroon', dict(wood='sheesham_walnut', fabric='cotton_maroon', wear=0.5)),
    ] + [(k, k, {}) for k in ITEMS if k not in ('sofa_3seat', 'bed_double', 'dining_table_6', 'dining_chair')]
    stats = {}
    coll = bpy.data.collections.new('Interior_Library'); S.collection.children.link(coll)
    x = 0.0
    for item, name, p in VARIANTS:
        row = {}
        for lod, dy in (('lod0', 0.0), ('lod1', 3.2)):
            me, tris = make(item, f'{name}_{lod}', lod=lod, **p)
            o = bpy.data.objects.new(f'{name}_{lod}', me); coll.objects.link(o)
            o.location = (x, dy, 0)
            o['lib_item'] = item
            if lod == 'lod0':
                o.asset_mark()
            row[lod] = tris
        row['materials'] = len(me.materials)
        stats[name] = row
        x += {'sofa_3seat': 2.6, 'bed_double': 2.2, 'dining_table_6': 2.3, 'curtain_pair': 2.2, 'charpai': 1.4, 'rug_dhurrie': 2.8, 'jhula': 1.9}.get(item, 1.4)
    # dining set = table + 6 chairs
    stats['Dining_set_A (table + 6 chairs)'] = {k: stats['Table_A_honey'][k] + 6 * stats['Chair_A_honey_beige'][k] for k in ('lod0', 'lod1')}
    # grayscale masters for Unity (tinted on the material there)
    t = detail_textures()
    for k in ('weave', 'grain', 'stitch', 'print', 'quilt', 'wear'):
        im = bpy.data.images.new(f'M_{k}', TEX, TEX, alpha=False)
        px = np.ones((TEX, TEX, 4), np.float32); px[..., :3] = t[k][..., None]
        im.pixels.foreach_set(px.ravel()); im.filepath_raw = str(root / 'TEXTURES' / f'{k}.png'); im.file_format = 'PNG'; im.save()
    mats = {m.name for m in bpy.data.materials if m.name.startswith('LIB_')}
    stats['_library'] = dict(materials=len(mats), master_textures=6, texture_size=TEX,
                             texture_memory_note='6 grayscale masters 512x512: R8 uncompressed 1.5 MB, ASTC 6x6 about 0.45 MB '
                                                 'all together; tints are material colours (no extra textures per palette)')
    # renders: Workbench, the bungalow's look (studio light, texture colours)
    S.render.engine = 'BLENDER_WORKBENCH'
    sh = S.display.shading; sh.light = 'STUDIO'; sh.studio_light = 'outdoor.sl'; sh.color_type = 'TEXTURE'
    sh.show_cavity = True; sh.show_shadows = False; sh.show_specular_highlight = False
    S.view_settings.exposure = 0.55 if hasattr(S.view_settings, 'exposure') else 0
    S.render.resolution_x, S.render.resolution_y = 1400, 900
    S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 90
    floor = bpy.data.meshes.new('floor'); floor.from_pydata([(-2, -3, 0), (x + 1, -3, 0), (x + 1, 7, 0), (-2, 7, 0)], [], [(0, 1, 2, 3)])
    fo = bpy.data.objects.new('Floor', floor); S.collection.objects.link(fo)
    fm = bpy.data.materials.new('floor'); fm.diffuse_color = (0.78, 0.74, 0.68, 1); floor.materials.append(fm)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam
    cam.data.lens = 50
    import mathutils
    shots = []
    for o in coll.objects:
        if not o.name.endswith('lod0'):
            continue
        bb = [o.matrix_world @ mathutils.Vector(c) for c in o.bound_box]
        ctr = sum(bb, mathutils.Vector()) / 8
        size = max((bb[6] - bb[0]).length, 0.8)
        cam.location = ctr + mathutils.Vector((-0.75, -1.25, 0.55)) * size * 1.1
        cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        for o2 in coll.objects:
            o2.hide_render = o2.name[:-5] != o.name[:-5]
        S.render.filepath = str(root / 'RENDERS' / f'{o.name[:-5]}.jpg'); bpy.ops.render.render(write_still=True)
        shots.append(S.render.filepath)
        # LOD comparison
        o1 = bpy.data.objects[o.name[:-5] + '_lod1']; o1.hide_render = False; o.hide_render = True
        o1.location.y -= 3.2
        S.render.filepath = str(root / 'RENDERS' / f'{o.name[:-5]}_LOD1.jpg'); bpy.ops.render.render(write_still=True)
        o1.location.y += 3.2; o.hide_render = False
    for o2 in coll.objects:
        o2.hide_render = False
    (root / 'REPORTS' / 'library_stats.json').write_text(json.dumps(stats, indent=1))
    bpy.ops.wm.save_as_mainfile(filepath=str(root / 'MODEL' / 'InteriorLibrary.blend'), compress=True)
    print('LIBRARY', json.dumps(stats))
