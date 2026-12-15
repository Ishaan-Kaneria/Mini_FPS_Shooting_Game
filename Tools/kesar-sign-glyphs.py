#!/usr/bin/env python3
"""The letters on Kesar's plot signs: one small sheet (white on clear) and where each letter is in it. The scene builder writes
every sign of a tile as one mesh from this, so signs cost one draw a tile and are hidden by walls like anything else."""
import json, os
from PIL import Image, ImageDraw, ImageFont
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
font = ImageFont.truetype(os.path.join(root, "Assets/UI/Fonts/Barlow-SemiBold.ttf"), 60)
chars = [chr(c) for c in range(32, 127)] + list("–—·’éā")
W = 1024; x = y = 4; row = 78; asc, desc = font.getmetrics(); img = Image.new("RGBA", (W, 512), (255, 255, 255, 0)); out = []
mask = Image.new("L", img.size, 0); d = ImageDraw.Draw(mask)
for c in chars:
    l, t, r, b = d.textbbox((0, 0), c, font=font); w, h = max(0, r - l), max(0, b - t)
    if x + w + 8 > W: x = 4; y += row
    d.text((x - l, y - t), c, font=font, fill=255)
    out.append(dict(c=ord(c), x=x - 1, y=img.size[1] - (y + h) - 1, w=w + 2, h=h + 2, ox=l - 1, oy=asc - b - 1, adv=font.getlength(c))); x += w + 8
assert y + row <= img.size[1], "sheet too small"
img.putalpha(mask); img.save(os.path.join(root, "Assets/UI/Kesar/SignGlyphs.png"))
json.dump(dict(size=60, width=W, height=img.size[1], glyphs=out), open(os.path.join(root, "Assets/UI/Kesar/SignGlyphs.json"), "w"))
print(len(out), "glyphs")
