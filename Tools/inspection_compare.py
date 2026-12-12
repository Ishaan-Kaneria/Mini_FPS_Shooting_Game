"""Before/after sheets and clip strips for the Kesar inspection checks (Tools/inspection_checks.json).
    python3 -I Tools/inspection_compare.py <before dir> <after dir> <out dir>
Writes <out>/compare_<id>.jpg (before left, after right) for every still, <out>/clip_<id>.webp (animated, 15 fps) and
<out>/strip_<id>.jpg (six frames) for every clip of the after run, and <out>/index.html linking them all."""
import sys, glob, os
from pathlib import Path
from PIL import Image, ImageDraw
B, A, O = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]); O.mkdir(parents=True, exist_ok=True)
W, H = 800, 450
rows = []
for a in sorted(A.glob('*.jpg')):
    cid = a.stem
    S = Image.new('RGB', (W * 2, H + 30), (20, 20, 22)); d = ImageDraw.Draw(S)
    b = B / a.name
    if b.is_file(): S.paste(Image.open(b).resize((W, H)), (0, 30))
    S.paste(Image.open(a).resize((W, H)), (W, 30))
    d.text((10, 8), f'{cid}   BEFORE (v3)', fill=(240, 200, 80)); d.text((W + 10, 8), 'AFTER (v4)', fill=(120, 220, 120))
    S.save(O / f'compare_{cid}.jpg', quality=85)
    rows.append(f'<h3>{cid}</h3><img src="compare_{cid}.jpg" width="1600">')
    fr = sorted((A / cid).glob('f*.jpg')) if (A / cid).is_dir() else []
    if fr:
        ims = [Image.open(f).resize((640, 360)) for f in fr[::2]]
        ims[0].save(O / f'clip_{cid}.webp', save_all=True, append_images=ims[1:], duration=67, loop=0, quality=70)
        pick = [fr[int(i * (len(fr) - 1) / 5)] for i in range(6)]
        St = Image.new('RGB', (640 * 3, 360 * 2))
        for i, f in enumerate(pick): St.paste(Image.open(f).resize((640, 360)), ((i % 3) * 640, (i // 3) * 360))
        St.save(O / f'strip_{cid}.jpg', quality=82)
        rows.append(f'<p>clip: <img src="clip_{cid}.webp" width="640"> <img src="strip_{cid}.jpg" width="960"></p>')
(O / 'index.html').write_text('<html><body style="background:#111;color:#eee;font-family:sans-serif">' + '\n'.join(rows) + '</body></html>')
print(len(rows), 'items ->', O)
