"""Review images made from a house model's renders (system Python + PIL, no Blender):

    python3 Tools/blender/house_review_images.py BuildingApproval/KesarBungalow_v1

- RENDERS/Labelled_<Plan>.png: the top-down Workbench plans with room names, dimensions, a scale bar and north arrow,
  placed with the camera data the generator wrote (RENDERS/cameras.json) and the room list in PLANS/layout.json.
- RENDERS/Wireframe_Overview.png: every edge of the visible model (RENDERS/edges.json) in an isometric view.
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


def font(n, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', n)


def label_plan(cam, levels, title, out):
    c = cams[cam]
    im = Image.open(R / f'{cam}.jpg').convert('RGB')
    W, H = im.size
    k = max(W, H) / c['ortho']
    cx, cy = c['loc'][0], c['loc'][1]
    P = lambda x, y: (W / 2 + (x - cx) * k, H / 2 - (y - cy) * k)
    d = ImageDraw.Draw(im, 'RGBA')
    for lid in levels:
        for r in lv[lid]['rooms']:
            if not r.get('label') or r['kind'] in ('street', 'void'):
                continue
            x0, y0, x1, y1 = r['rect']
            w, h = x1 - x0, y1 - y0
            if w < 1.2 or h < 0.9:
                continue
            ax, ay = r.get('label_at') or ((x0 + x1) / 2, (y0 + y1) / 2)
            px, py = P(ax, ay)
            name = r['label'].split(' (')[0]
            dims = f'{w:.1f} x {h:.1f} m'
            f1, f2 = font(15, True), font(12)
            tw = max(d.textlength(name, font=f1), d.textlength(dims, font=f2))
            d.rounded_rectangle((px - tw / 2 - 6, py - 19, px + tw / 2 + 6, py + 19), 4, fill=(255, 255, 255, 200))
            d.text((px, py - 8), name, font=f1, fill=INK, anchor='mm')
            d.text((px, py + 9), dims, font=f2, fill=(90, 80, 64), anchor='mm')
    # title band, scale bar, north arrow
    band = Image.new('RGB', (W, 70), (250, 248, 242)); bd = ImageDraw.Draw(band)
    bd.text((18, 12), title, font=font(22, True), fill=INK)
    bd.text((18, 44), 'Workbench render of the Blender model, flat colours (not final materials). Street at the bottom.', font=font(13), fill=(107, 97, 80))
    n = 3 if W < 1400 else 5
    x0 = W - 70 - n * k
    for i in range(n):
        bd.rectangle((x0 + i * k, 22, x0 + (i + 1) * k, 32), fill=INK if i % 2 == 0 else (250, 248, 242), outline=INK)
    bd.text((x0, 38), '0', font=font(12), fill=INK); bd.text((x0 + n * k, 38), f'{n} m', font=font(12), fill=INK, anchor='ra')
    ax = W - 30
    bd.polygon([(ax, 10), (ax - 9, 36), (ax, 30), (ax + 9, 36)], fill=INK); bd.text((ax, 40), 'N', font=font(13, True), fill=INK, anchor='ma')
    sheet = Image.new('RGB', (W, H + 70), 'white'); sheet.paste(band, (0, 0)); sheet.paste(im, (0, 70))
    sheet.save(R / out, quality=90)


label_plan('Plan_GF', ['gf'], 'Kesar Bungalow v1: ground floor (+0.45 m)', 'Labelled_Plan_GF.jpg')
label_plan('Plan_FF', ['ff'], 'Kesar Bungalow v1: first floor (+3.45 m)', 'Labelled_Plan_FF.jpg')
label_plan('Plan_Roof', ['roof'], 'Kesar Bungalow v1: roof (+6.45 m), solar canopy shown', 'Labelled_Plan_Roof.jpg')
label_plan('Top_Site', ['site'], 'Kesar Bungalow v1: site from above', 'Labelled_Top_Site.jpg')

# wireframe: isometric projection of every edge
edges = json.loads((R / 'edges.json').read_text())
az, el = math.radians(-38), math.radians(32)


def proj(p):
    x, y, z = p
    u = x * math.cos(az) - y * math.sin(az)
    w = x * math.sin(az) + y * math.cos(az)
    v = z * math.cos(el) + w * math.sin(el)
    return u, v


pts = [proj(p) for e in edges for p in e]
us, vs = [p[0] for p in pts], [p[1] for p in pts]
W, H = 1800, 1300
s = min((W - 80) / (max(us) - min(us)), (H - 140) / (max(vs) - min(vs)))
ou, ov = min(us), max(vs)
im = Image.new('RGB', (W * 2, H * 2), (250, 248, 242)); d = ImageDraw.Draw(im)
for a, b in edges:
    (ua, va), (ub, vb) = proj(a), proj(b)
    d.line(((40 + (ua - ou) * s) * 2, (100 + (ov - va) * s) * 2, (40 + (ub - ou) * s) * 2, (100 + (ov - vb) * s) * 2), fill=(52, 84, 96), width=1)
im = im.resize((W, H), Image.Resampling.LANCZOS); d = ImageDraw.Draw(im)
st = json.loads((root / 'REPORTS' / 'model_stats.json').read_text())
d.text((30, 20), 'Kesar Bungalow v1: wireframe overview (furnished, every edge of the counted model)', font=font(24, True), fill=INK)
d.text((30, 56), f"{st['total']['triangles']:,} triangles, {st['total']['vertices']:,} vertices, {st['total']['objects']} objects. "
                 'Ground, street and the scale car are not counted or drawn.', font=font(15), fill=(107, 97, 80))
im.save(R / 'Wireframe_Overview.png', optimize=True)
print('ok', len(edges), 'edges')
