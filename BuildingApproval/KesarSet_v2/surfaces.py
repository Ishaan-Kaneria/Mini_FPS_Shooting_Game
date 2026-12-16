"""Makes the set's one list of 1024 pictures (Surfaces/<nn>_<name>.png). Grey ones take their colour from the mesh, so every
building can have its own walls, bands and cloth at no extra memory. Sources: Codex's pictures only; run once, or after a source changes."""
import bpy, sys, numpy as np
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); from common import *
N = 1024; nr = np.random.default_rng(5); FD = HERE.parent / 'KesarBuildingSet_v1'; SP = P1 / 'SurfacePack_01/Textures'; IN = P1 / 'Interiors/Textures'; LB = HERE / 'Library'
fin = {p.name.split('_')[0]: p for p in FD.glob('Finishes_v*/*.png')}; fin.update({k: HERE.parent / f'KesarFinishes_v1/{k}_BaseColor.png' for k in ('MonsoonLotus', 'IvoryTerrazzo')})
def px(path, n=N):
    im = bpy.data.images.load(str(path)); im.scale(n, n); a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(n, n, 4)
def grey(a, gain=1.0, level=.90):
    g = a[..., :3].mean(-1, keepdims=True); g = 1 + (g / g.mean() - 1) * gain; a = np.ones_like(a); a[..., :3] = g * level; return a
def soft(cells, tall=1.0):
    f = np.fft.fft2(nr.standard_normal((N, N))); kx, ky = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N); g = np.real(np.fft.ifft2(f * np.exp(-(np.hypot(kx, ky * tall) / cells) ** 2))); return np.clip(.5 + (g - g.mean()) / g.std() * .22, 0, 1)[..., None]
def stamp(a, deck, x, y, size, k=1.0):
    d = px(SP / (deck + '.png')); st = N // size; d = d[::st, ::st]; h, w = d.shape[:2]; ix = np.ix_((np.arange(h) + y) % N, (np.arange(w) + x) % N); al = d[..., 3:] * k; q = a[ix]; q[..., :3] = q[..., :3] * (1 - al) + d[..., :3] * al; a[ix] = q
lime = px(IN / 'Lime.png'); R = {}
R['White'] = np.ones((N, N, 4), np.float32); R['Paint'] = grey(lime, 1, .93)
w = grey(lime, 1.5, .90); w[..., :3] *= 1 + (soft(5) - .5) * .12; st = np.clip(soft(34, 9) * 1.5 - .55, 0, 1) * np.clip(soft(4) * 1.5 - .2, 0, 1); w[..., :3] *= (1 - .24 * st) * (1 + (nr.random((N, N, 1)) - .5) * .05); R['Wall'] = w
b = grey(px(SP / '07_Roof_Terracotta.png'), 1.3, .84); b[..., :3] *= 1 + (soft(6) - .5) * .35
for d, x, y, s, k in (('06_Crack_Crazing', 0, 520, 512, 1), ('04_Crack_Hairline', 480, 40, 512, 1), ('05_Crack_Stepped', 560, 540, 512, .8), ('04_Crack_Hairline', 60, 0, 512, 1)): stamp(b, d, x, y, s, k)
R['Band'] = b; R['BandRust'] = px(P1 / 'Refine/Textures/Band_Red.png'); R['Tile'] = grey(px(IN / 'Glaze.png'), 1, .93); kota = bpy.path.abspath('//')
R['Kota'] = px(next(P1.rglob('KotaEven.png'))); R['Wood'] = grey(px(IN / 'Teak.png'), 1.0, .78); R['Weave'] = grey(px(LB / 'T_LIB_fabric_cotton_grey_w0.png'), 1.6, .88)
wn = grey(lime, .5, .90); chip = np.clip((soft(60) * soft(9) - .40) * 12, 0, 1); wn[..., :3] *= (1 + (soft(7) - .5) * .18) * (1 - .22 * chip); R['Worn'] = wn
blk = px(P1 / 'Refine/Textures/Stone_Black.png'); R['Stone'] = grey(blk, .8, .62); R['Yard'] = grey(px(P1 / 'Refine/Textures/Yard_Concrete.png'), 1, .88); R['Road'] = px(P1 / 'Refine/Textures/Road_Asphalt.png')
R['Terracotta'] = px(SP / '07_Roof_Terracotta.png'); R['Limewash'] = px(SP / '08_Roof_Limewash.png'); R['Brick'] = px(fin['PorchBrick'])
for k in SLICES:
    if k in fin: R[k] = px(fin[k])
for k, f in (('DhurrieBlue', 'dhurrie_blue_dhurrie_w0'), ('DhurrieRed', 'dhurrie_red_dhurrie_w0'), ('PrintRed', 'print_jaipuri_red_w0'), ('PrintIndigo', 'print_jaipuri_indigo_w0'), ('PrintPlain', 'print_plain_white_w0'), ('Quilt', 'quilt_ticking_w0'), ('Rope', 'rope_jute_w0'), ('LatticeCream', 'lattice_light_cream_w0'), ('LatticeSand', 'lattice_sandstone_w0'), ('Spines', 'spines_mixed')): R[k] = px(LB / f'T_LIB_{f}.png')
R['Stitch'] = grey(px(LB / 'T_LIB_stitch_cotton_grey_w0.png'), .8, .80)
assert set(R) == set(SLICES), set(SLICES) ^ set(R)
for i, k in enumerate(SLICES):
    a = np.clip(R[k], 0, 1); a[..., 3] = 1; im = bpy.data.images.new(k, N, N); im.pixels.foreach_set(a.astype(np.float32).ravel()); im.filepath_raw = str(HERE / f'Surfaces/{i:02d}_{k}.png'); im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
print('SURFACES', len(SLICES))
