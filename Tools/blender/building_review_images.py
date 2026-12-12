"""Review sheets from a building-set type's renders (system Python + PIL, no Blender):

    python3 -I Tools/blender/building_review_images.py BuildingApproval/KesarBuildingSet_v1/D_ShopHouse

- RENDERS/Labelled_Plan_<LEVEL>.jpg: the top-down Workbench plans with room names, sizes, scale bar and north arrow.
- RENDERS/Wireframe_Overview.png: every edge of the counted model, isometric.
- RENDERS/Sheet_Exterior.jpg, Sheet_Cutaways.jpg, Sheet_Eye_Level.jpg, Sheet_Collision_and_Routes.jpg: contact sheets.
The building set's copy of house_review_images.py (the bungalow session's), for any number of levels.
"""
import json, math, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1])
L = json.loads((root / 'PLANS' / 'layout.json').read_text())
R = root / 'RENDERS'
cams = json.loads((R / 'cameras.json').read_text())
lv = {l['id']: l for l in L['levels']}
INK = (35, 60, 61)
NAME = L['name']


def font(n, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', n)


def band(W, title, sub):
    b = Image.new('RGB', (W, 70), (250, 248, 242)); d = ImageDraw.Draw(b)
    d.text((18, 10), title, font=font(21, True), fill=INK)
    d.text((18, 42), sub, font=font(13), fill=(107, 97, 80))
    return b, d


def label_plan(cam, lid):
    c = cams[cam]
    im = Image.open(R / f'{cam}.jpg').convert('RGB')
    W, H = im.size
    k = max(W, H) / c['ortho']
    cx, cy = c['loc'][0], c['loc'][1]
    P = lambda x, y: (W / 2 + (x - cx) * k, H / 2 - (y - cy) * k)
    d = ImageDraw.Draw(im, 'RGBA')
    for r in lv[lid]['rooms']:
        if not r.get('label') or r['kind'] in ('street', 'void'):
            continue
        x0, y0, x1, y1 = r['rect']
        w, h = x1 - x0, y1 - y0
        if w < 1.1 or h < 0.9:
            continue
        px, py = P(*(r.get('label_at') or ((x0 + x1) / 2, (y0 + y1) / 2)))
        name = r['label'].split(' (')[0]
        dims = f'{w:.1f} x {h:.1f} m'
        f1, f2 = font(13, True), font(11)
        tw = max(d.textlength(name, font=f1), d.textlength(dims, font=f2))
        d.rounded_rectangle((px - tw / 2 - 5, py - 17, px + tw / 2 + 5, py + 17), 4, fill=(255, 255, 255, 205))
        d.text((px, py - 7), name, font=f1, fill=INK, anchor='mm')
        d.text((px, py + 8), dims, font=f2, fill=(90, 80, 64), anchor='mm')
    z = lv[lid].get('z', 0)
    b, bd = band(W, f'{NAME}: {lid.upper()} (+{z:.2f} m)', 'Workbench render, flat colours (not final materials). Street at the bottom; doors drawn open.')
    n = 3
    x0 = W - 70 - n * k
    for i in range(n):
        bd.rectangle((x0 + i * k, 22, x0 + (i + 1) * k, 32), fill=INK if i % 2 == 0 else (250, 248, 242), outline=INK)
    bd.text((x0, 36), '0', font=font(11), fill=INK); bd.text((x0 + n * k, 36), f'{n} m', font=font(11), fill=INK, anchor='ra')
    ax = W - 28
    bd.polygon([(ax, 10), (ax - 9, 36), (ax, 30), (ax + 9, 36)], fill=INK); bd.text((ax, 40), 'N', font=font(12, True), fill=INK, anchor='ma')
    s = Image.new('RGB', (W, H + 70), 'white'); s.paste(b, (0, 0)); s.paste(im, (0, 70))
    s.save(R / f'Labelled_{cam}.jpg', quality=88)


for lid in lv:
    if f'Plan_{lid.upper()}' in cams:
        label_plan(f'Plan_{lid.upper()}', lid)


def sheet(names, out, title, cols=3, w=760):
    names = [n for n in names if (R / f'{n}.jpg').exists()]
    ims = []
    for n in names:
        i = Image.open(R / f'{n}.jpg').convert('RGB')
        i = i.resize((w, int(i.size[1] * w / i.size[0])))
        d = ImageDraw.Draw(i, 'RGBA'); t = n.replace('_', ' ')
        d.rectangle((0, 0, d.textlength(t, font=font(15, True)) + 16, 26), fill=(255, 255, 255, 215))
        d.text((8, 4), t, font=font(15, True), fill=INK)
        ims.append(i)
    h = max(i.size[1] for i in ims); rows = (len(ims) + cols - 1) // cols
    s = Image.new('RGB', (cols * w, rows * h + 70), 'white')
    b, _ = band(cols * w, f'{NAME}: {title}', 'Kesar Building Set, Phase 2 checkpoint 2. Workbench flat colours; no textures.')
    s.paste(b, (0, 0))
    for k, i in enumerate(ims):
        s.paste(i, ((k % cols) * w, 70 + (k // cols) * h))
    s.save(R / out, quality=86)


allc = list(cams)
sheet([n for n in allc if n.startswith(('Iso_With', 'Iso_Rear_With', 'Elev_', 'Eye_'))], 'Sheet_Exterior.jpg', 'exterior')
sheet([n for n in allc if n.startswith('Iso_Cutaway')], 'Sheet_Cutaways.jpg', 'furnished cutaways (each floor, front and rear)')
sheet([n for n in allc if n.startswith('Int_')], 'Sheet_Eye_Level.jpg', 'eye-level interiors (1.48 m eye height)')
sheet([n for n in allc if n.startswith(('Collision_', 'Routes_', 'QA_'))], 'Sheet_Collision_and_Routes.jpg',
      'collision preview (blue walls, orange barriers, green doors, yellow floors, amber stairs), routes, back-face QA')

edges = json.loads((R / 'edges.json').read_text())
az, el = math.radians(-38), math.radians(32)


def proj(p):
    x, y, z = p
    u = x * math.cos(az) - y * math.sin(az)
    w = x * math.sin(az) + y * math.cos(az)
    return u, z * math.cos(el) + w * math.sin(el)


pts = [proj(p) for e in edges for p in e]
us, vs = [p[0] for p in pts], [p[1] for p in pts]
W, H = 1600, 1300
s = min((W - 80) / (max(us) - min(us)), (H - 140) / (max(vs) - min(vs)))
ou, ov = min(us), max(vs)
im = Image.new('RGB', (W * 2, H * 2), (250, 248, 242)); d = ImageDraw.Draw(im)
for a, b in edges:
    (ua, va), (ub, vb) = proj(a), proj(b)
    d.line(((40 + (ua - ou) * s) * 2, (100 + (ov - va) * s) * 2, (40 + (ub - ou) * s) * 2, (100 + (ov - vb) * s) * 2), fill=(52, 84, 96), width=1)
im = im.resize((W, H), Image.Resampling.LANCZOS); d = ImageDraw.Draw(im)
st = json.loads((root / 'REPORTS' / 'model_stats.json').read_text())
d.text((30, 20), f'{NAME}: wireframe (furnished, every counted edge)', font=font(22, True), fill=INK)
d.text((30, 54), f"{st['total']['triangles']:,} triangles, {st['total']['vertices']:,} vertices, {st['total']['objects']} objects. "
                 'Ground, neighbours and the scale car are not counted or drawn.', font=font(14), fill=(107, 97, 80))
im.save(R / 'Wireframe_Overview.png', optimize=True)
print('ok', root.name, len(edges), 'edges')
