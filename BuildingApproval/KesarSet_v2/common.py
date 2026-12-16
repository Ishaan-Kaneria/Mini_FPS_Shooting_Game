"""Shared by every script of the set (2026-12-16): the surface list, how a surface is named, how names are grouped by type.
A material's NAME says everything the game needs, so nothing is looked up anywhere else:
  C_<rrggbb>_<metal%>_<shine%>        a plain colour
  T_<slice>_<rrggbb>_<shine%>         a tiling picture times a colour
  A_<atlas>_<rrggbb>_<shine%>         a picture sheet with its own uvs (Building 1's objects, the shops' packs and signs)
  Set_Glass, Decal_<kind>"""
import re, bpy
from pathlib import Path
from mathutils import Vector, Matrix
HERE = Path(__file__).resolve().parent; ROOT = HERE.parent.parent; P1 = HERE.parent / 'PatelKirana_01_Review'
SLICES = ['White', 'Paint', 'Wall', 'Band', 'BandRust', 'Tile', 'Kota', 'Wood', 'Weave', 'Worn', 'Stone', 'Yard', 'Road', 'Terracotta', 'Limewash', 'Brick',
          'LoomWall', 'OxideFloor', 'StepwellWall', 'CeladonCementFloor', 'GraphiteMosaicFloor', 'HoneyParquetFloor', 'IndigoIkatWall', 'NeemSilhouetteWall', 'PeacockArcWall', 'SaffronRibbonWall', 'TravertineFloor',
          'BathJade', 'BathPearl', 'LaundryStripe', 'WashroomFloor', 'MonsoonLotus', 'IvoryTerrazzo', 'DhurrieBlue', 'DhurrieRed', 'PrintRed', 'PrintIndigo', 'PrintPlain', 'Quilt', 'Rope', 'LatticeCream', 'LatticeSand', 'Spines', 'Stitch']
PITCH = dict(Paint=1.6, Wall=1.6, Band=2.0, BandRust=2.0, Tile=.9, Kota=2.0, Wood=1.2, Weave=.8, Worn=1.1, Stone=.9, Yard=2.2, Road=2.0, Terracotta=2.4, Limewash=2.4, Brick=1.0, White=1.0)
ATLAS = {'Patel_Objects': P1 / 'Interiors/Textures', 'Patel_Heritage': None, 'Patel_Goods': None, 'ShopAtlas': HERE / 'Library/ShopAtlas_v2.png'}
DECALS = {'RustRunoff': '01_Rust_Runoff', 'RustFlaking': '02_Rust_Flaking', 'RustFreckles': '03_Rust_Freckles', 'CrackHairline': '04_Crack_Hairline', 'CrackStepped': '05_Crack_Stepped',
          'CrackCrazing': '06_Crack_Crazing', 'DampLeak': '09_Moisture_Leak', 'DampRising': '10_Moisture_RisingDamp'}
NOT = ('00', '14b', '14c', '15', '16_C')                                     # review furniture, never part of the house
def srgb(c): c = max(0, min(1, c)); return 12.92 * c if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055
def hexc(c): return ''.join('%02x' % max(0, min(255, round(v * 255))) for v in c[:3])
def C(rgb, metal=0, shine=.3): return f'C_{hexc(rgb)}_{round(metal * 100):02d}_{round(shine * 100):02d}'
def T(slice_, rgb=(1, 1, 1), shine=.08): assert slice_ in SLICES, slice_; return f'T_{slice_}_{hexc(rgb)}_{round(shine * 100):02d}'
def A(atlas, rgb=(1, 1, 1), shine=.4): return f'A_{atlas}_{hexc(rgb)}_{round(shine * 100):02d}'
def key(n):
    """The type of a thing: GF_wc_western_04, Door_cab_SF_almirah_steel_02_L and their likes without storey and number."""
    n = re.sub(r'\.\d+$', '', n); n = re.sub(r'(^|_)(GF|FF|SF|TF|RF|ST|SITE)(?=_)', '', n); return re.sub(r'_\d+(?=_|$)', '', n).strip('_')
def mat(name):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; m.use_fake_user = False; p = name.split('_')
    if name[0] in 'CTA' and p[0] in ('C', 'T', 'A'):
        h = p[1] if p[0] == 'C' else p[-2]; m.diffuse_color = tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)) + (1,)
    elif name == 'Set_Glass': m.diffuse_color = (.8, .89, .93, .25)
    return m
def put(me, poly, name):
    m = mat(name); i = me.materials.find(name)
    if i < 0: me.materials.append(m); i = len(me.materials) - 1
    poly.material_index = i
def drop_unused(me):
    used = {p.material_index for p in me.polygons}
    for i in reversed(range(len(me.materials))):
        if i not in used: me.materials.pop(index=i)
def metre_uv(me, p, mw, pitch, off=(0, 0)):
    n = mw.to_3x3() @ p.normal; ax = max(range(3), key=lambda i: abs(n[i])); uv = me.uv_layers.active.data
    for i in p.loop_indices:
        q = mw @ me.vertices[me.loops[i].vertex_index].co; u = (q.y, q.z) if ax == 0 else (q.x, q.z) if ax == 1 else (q.x, q.y); uv[i].uv = ((u[0] + off[0]) / pitch, (u[1] + off[1]) / pitch)
def box_of(me, M=Matrix()):
    P = [M @ v.co for v in me.vertices]; return Vector([min(p[i] for p in P) for i in range(3)]), Vector([max(p[i] for p in P) for i in range(3)])
