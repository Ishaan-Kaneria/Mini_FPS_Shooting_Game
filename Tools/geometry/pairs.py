#!/usr/bin/env python3
"""Before and after side by side, from two tours taken with the same camera list (Tools/geometry/views.py).
   python3 Tools/geometry/pairs.py BEFORE_FOLDER AFTER_FOLDER OUT_FOLDER
   Writes one JPG per view, sheets of six, and for views numbered in steps (move_00, flicker_00, walk_000 and on): a moving comparison (GIF) each."""
import re, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageChops, ImageStat
a, b, o = map(Path, sys.argv[1:4]); o.mkdir(parents=True, exist_ok=True); W, H = 800, 450
try: font = ImageFont.truetype("DejaVuSans-Bold.ttf", 20)
except OSError: font = ImageFont.load_default()
def pair(n, size=(W, H)):
    s = Image.new("RGB", (size[0] * 2 + 6, size[1]), "white")
    for k, (d, t) in enumerate(((a, "BEFORE"), (b, "AFTER"))):
        s.paste(Image.open(d / n).convert("RGB").resize(size, Image.LANCZOS), (k * (size[0] + 6), 0)); g = ImageDraw.Draw(s); x = k * (size[0] + 6) + 10; g.rectangle((x - 4, size[1] - 34, x + 330, size[1] - 6), fill="black"); g.text((x, size[1] - 32), f"{t}  {Path(n).stem[:24]}", fill="white", font=font)
    return s
names = sorted(p.name for p in a.glob("*.png") if (b / p.name).exists()); steps = {}; [steps.setdefault(m[1], []).append(n) for n in names if (m := re.match(r"([a-z]+)_\d+\.png$", n)) and m[1] in ("move", "flicker", "walk")]; still = [n for n in names if not any(n in v for v in steps.values())]
for n in still: pair(n).save(o / (Path(n).stem + ".jpg"), quality=88)
for k in range(0, len(still), 6):
    s = Image.new("RGB", (W * 2 + 6, (H // 2 + 6) * 6 // 2 * 2), "white"); s = Image.new("RGB", (1618, 3 * 236), "white")
    for q, n in enumerate(still[k:k + 6]): s.paste(pair(n, (400, 225)), (q % 2 * 812, q // 2 * 236))
    s.save(o / f"sheet_{k // 6 + 1:02}.jpg", quality=90)
for k, v in steps.items():
    f = [pair(n, (640, 360)) for n in v]; back = f[-2:0:-1] if k != "walk" else []; f[0].save(o / f"moving_{k}.gif", save_all=True, append_images=f[1:] + back, duration=120, loop=0)
print(len(still), "pairs,", ", ".join(f"{len(v)} steps of {k}" for k, v in steps.items()) or "no steps", "->", o)
