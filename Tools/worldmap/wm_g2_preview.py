#!/usr/bin/env python3
"""G2 previews: images of the 3 x 3 Kesar tiles' generated terrain, no GPU.

Reads the dumps the Studio suite writes (FPSKitBatch.VerifyWorldGenG2 -> Build/WorldGen/g2/g2-grid.json,
g2-visibility.json, g2-report.json) and writes PNGs and an index.html into the same folder:

  A height map         B slope map (26 deg cap, closest places marked)   C river/bank sections
  D ghat sections      E tile boundaries + seam results                   F places closest to 26 deg
  G Qila/Spire visibility from street observers                          H 3 x 3 overview
  I before/after: G1 (flat 140 m pads) vs G2 (8 m terrain)

Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_g2_preview.py [Build/WorldGen/g2]
"""
import json, math, os, sys
from PIL import Image, ImageDraw

D = sys.argv[1] if len(sys.argv) > 1 else "Build/WorldGen/g2"
g = json.load(open(os.path.join(D, "g2-grid.json")))
rep = json.load(open(os.path.join(D, "g2-report.json")))
vis = json.load(open(os.path.join(D, "g2-visibility.json")))["observers"] if os.path.exists(os.path.join(D, "g2-visibility.json")) else []
N, step, x0, z0 = g["n"], g["step"], g["x0"], g["z0"]
H = [g["h"][j * N:(j + 1) * N] for j in range(N)]
W = [g["water"][j * N:(j + 1) * N] for j in range(N)]
S = 8                      # pixels per 8 m sample
SIZE = (N - 1) * S + 1
hmin = min(min(r) for r in H); hmax = max(max(r) for r in H)


def px(x, z):              # world -> image (north up)
    return ((x - x0) / step * S, SIZE - 1 - (z - z0) / step * S)


def lerp(a, b, t): return tuple(int(a[k] + (b[k] - a[k]) * t) for k in range(3))


def ramp(t):
    stops = [(0, (40, 70, 60)), (.25, (110, 130, 90)), (.5, (180, 170, 120)), (.75, (200, 150, 100)), (1, (240, 235, 225))]
    t = max(0, min(1, t))
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        if t <= b: return lerp(ca, cb, (t - a) / (b - a))
    return stops[-1][1]


def h_at(x, z):
    fi, fj = (x - x0) / step, (z - z0) / step
    i, j = max(0, min(N - 2, int(fi))), max(0, min(N - 2, int(fj)))
    tx, tz = fi - i, fj - j
    return (H[j][i] * (1 - tx) * (1 - tz) + H[j][i + 1] * tx * (1 - tz) + H[j + 1][i] * (1 - tx) * tz + H[j + 1][i + 1] * tx * tz)


def slope(i, j):
    a, b, c, d = H[j][i], H[j][i + 1], H[j + 1][i], H[j + 1][i + 1]
    s1 = math.degrees(math.atan(math.hypot((b - a) / step, (c - a) / step)))
    s2 = math.degrees(math.atan(math.hypot((d - c) / step, (d - b) / step)))
    return max(s1, s2)


def base_image(fn):
    im = Image.new("RGB", (SIZE, SIZE))
    p = im.load()
    for y in range(SIZE):
        z = z0 + (SIZE - 1 - y) / S * step
        for x in range(SIZE):
            p[x, y] = fn(x0 + x / S * step, z)
    return im


def shade(x, z, h):
    e = h_at(x + 4, z) - h_at(x - 4, z); n = h_at(x, z + 4) - h_at(x, z - 4)
    return max(0.55, min(1.15, 1 - 0.08 * e + 0.08 * n))


def water_at(x, z):
    fi, fj = int(round((x - x0) / step)), int(round((z - z0) / step))
    fi, fj = max(0, min(N - 1, fi)), max(0, min(N - 1, fj))
    return W[fj][fi]


def height_col(x, z):
    h = h_at(x, z); w = water_at(x, z)
    if w > -9000 and h < w: return (50, 100, 125)
    c = ramp((h - hmin) / max(1e-6, hmax - hmin)); s = shade(x, z, h)
    return tuple(min(255, int(v * s)) for v in c)


def grid_lines(dr, every, col, width=1):
    for k in range(0, 769, every):
        a, b = px(x0 + k, z0), px(x0 + k, z0 + 768); dr.line([a, b], fill=col, width=width)
        a, b = px(x0, z0 + k), px(x0 + 768, z0 + k); dr.line([a, b], fill=col, width=width)


def streets(dr, col=(255, 255, 255)):
    s = g["streets"]; k = 0
    while k < len(s):
        n = int(s[k]); pts = s[k + 1:k + 1 + 2 * n]; k += 1 + 2 * n
        dr.line([px(pts[2 * q], pts[2 * q + 1]) for q in range(n)], fill=col, width=2)


def ghats(dr, col=(255, 210, 90)):
    G = g["ghats"]
    for k in range(0, len(G), 6):
        gx0, gx1, gz0, gz1 = G[k:k + 4]
        a, b = px(gx0, gz1), px(gx1, gz0); dr.rectangle([a, b], outline=col, width=2)


def legend(dr, lines, y=6):
    for t in lines:
        dr.rectangle([4, y - 2, 8 + 7 * len(t), y + 12], fill=(0, 0, 0)); dr.text((6, y), t, fill=(255, 255, 255)); y += 16


out = []


def save(im, name, title, note):
    p = os.path.join(D, name); im.save(p); out.append((name, title, note)); print("wrote", p)


# A height
im = base_image(height_col); dr = ImageDraw.Draw(im); streets(dr, (250, 250, 250)); ghats(dr); grid_lines(dr, 256, (0, 0, 0))
legend(dr, [f"A height map, 8 m samples, {hmin:.1f}-{hmax:.1f} m", "white: streets  yellow: ghats  black: tile edges"])
save(im, "g2_A_height.png", "A. Height map", f"8 m terrain of the 3 x 3 tiles; {hmin:.1f} to {hmax:.1f} m; hillshade from the north-west.")

# B slope
tops = [(float(g["slopeTop"][k]), g["slopeTopXZ"][2 * k], g["slopeTopXZ"][2 * k + 1]) for k in range(len(g["slopeTop"]))]


def slope_col(x, z):
    i, j = max(0, min(N - 2, int((x - x0) / step))), max(0, min(N - 2, int((z - z0) / step)))
    s = slope(i, j)
    if water_at(x, z) > -9000 and h_at(x, z) < water_at(x, z): return (40, 60, 90)
    if s > 26: return (255, 0, 255)
    if s > 20: return lerp((230, 120, 30), (220, 30, 30), (s - 20) / 6)
    if s > 10: return lerp((230, 210, 80), (230, 120, 30), (s - 10) / 10)
    return lerp((70, 140, 70), (230, 210, 80), s / 10)


im = base_image(slope_col); dr = ImageDraw.Draw(im); grid_lines(dr, 256, (0, 0, 0))
for k, (s, x, z) in enumerate(tops[:10]):
    a = px(x, z); dr.ellipse([a[0] - 9, a[1] - 9, a[0] + 9, a[1] + 9], outline=(0, 0, 0), width=3); dr.text((a[0] + 10, a[1] - 6), f"{k + 1}: {s:.1f}", fill=(0, 0, 0))
legend(dr, ["B slope per 8 m triangle: green <10, yellow 10-20, red 20-26, magenta >26", f"max {tops[0][0]:.2f} deg; circles: the 10 closest to 26"])
save(im, "g2_B_slope.png", "B. Slope map", f"Max {tops[0][0]:.2f} degrees. Magenta would mean over the 26 degree cap.")

# C/D sections (profile charts)


def profile(samples, title, marks, fname, label):
    Wd, Hd, m = 900, 320, 50
    xs = [s[0] for s in samples]; ys = [s[1] for s in samples] + [mk[1] for mk in marks if mk[1] is not None]
    lo, hi = min(ys) - 2, max(ys) + 2
    im = Image.new("RGB", (Wd, Hd), (250, 250, 248)); dr = ImageDraw.Draw(im)
    def P(d, h): return (m + (d - xs[0]) / (xs[-1] - xs[0]) * (Wd - 2 * m), Hd - m - (h - lo) / (hi - lo) * (Hd - 2 * m))
    for k in range(int(lo), int(hi) + 1, 2):
        dr.line([P(xs[0], k), P(xs[-1], k)], fill=(225, 225, 225)); dr.text((4, P(xs[0], k)[1] - 6), f"{k}", fill=(120, 120, 120))
    wl = [s for s in samples if s[2] is not None]
    for s in wl:
        if s[2] > s[1]: dr.line([P(s[0], s[1]), P(s[0], s[2])], fill=(140, 190, 220), width=3)
    dr.line([P(s[0], s[1]) for s in samples], fill=(90, 70, 40), width=3)
    for name, h, d in marks:
        if h is not None: a = P(d, h); dr.ellipse([a[0] - 4, a[1] - 4, a[0] + 4, a[1] + 4], fill=(200, 40, 40)); dr.text((a[0] + 6, a[1] - 14), name, fill=(150, 20, 20))
    dr.text((m, 8), title, fill=(0, 0, 0)); dr.text((m, Hd - 22), "distance (m) west -> east; ground brown, water blue; 1 grid line = 2 m", fill=(80, 80, 80))
    im.save(os.path.join(D, fname)); out.append((fname, label, title))


for zc in (z0 + 128, z0 + 384, z0 + 640):
    smp = []
    for k in range(0, 769, 2):
        x = x0 + k; w = water_at(x, zc); smp.append((k, h_at(x, zc), w if w > -9000 else None))
    profile(smp, f"River and bank section at z = {zc:.0f} (west-east across the 3 x 3)", [], f"g2_C_section_z{int(zc)}.png", f"C. River/bank section z {zc:.0f}")

G = g["ghats"]
for k in range(0, len(G), 6):
    gx0, gx1, gz0, gz1, edge, wl = G[k:k + 6]; zc = (gz0 + gz1) / 2; name = g["ghatNames"][k // 6]
    smp = []
    for d in range(-40, 61):
        x = gx0 + d; w = water_at(x, zc); smp.append((d, h_at(x, zc), w if w > -9000 else None))
    drop = h_at(gx0, zc) - h_at(edge, zc)
    profile(smp, f"{name}: ramp {gx0:.0f} -> {edge:.0f}, drop {drop:.2f} m over {edge - gx0:.0f} m = {math.degrees(math.atan(drop / (edge - gx0))):.1f} deg; water {wl:.2f} m",
            [("ramp top", h_at(gx0, zc), 0), ("bottom", h_at(edge, zc), edge - gx0)], f"g2_D_ghat_{k // 6 + 1}.png", f"D. Ghat section: {name}")

# E tile boundaries + seams
im = base_image(height_col); dr = ImageDraw.Draw(im); grid_lines(dr, 128, (90, 90, 90)); grid_lines(dr, 256, (255, 255, 0), 3)
seamres = [r for r in rep["results"] if "seam" in r["name"].lower() or "boundar" in r["name"].lower()]
legend(dr, ["E tile edges (yellow, 256 m) and cell edges (grey, 128 m)"] + [("PASS " if r["pass"] else "FAIL ") + r["name"][:70] for r in seamres] +
       [f"{r['detail'][:90]}" for r in seamres[:1]])
for t in range(3):
    for u in range(3):
        a = px(x0 + t * 256 + 8, z0 + u * 256 + 248); dr.text(a, f"T {31 + t:03d} {52 + u:03d}", fill=(0, 0, 0))
save(im, "g2_E_tiles_seams.png", "E. Tile boundaries and seams", "; ".join(f"{'PASS' if r['pass'] else 'FAIL'} {r['name']}: {r['detail']}" for r in seamres))

# F closest to 26 deg: zoomed crops
crops = []
for k, (s, x, z) in enumerate(tops[:6]):
    a = px(x, z); box = [int(a[0]) - 80, int(a[1]) - 80, int(a[0]) + 80, int(a[1]) + 80]
    crops.append((s, x, z, box))
sl = base_image(slope_col)
F = Image.new("RGB", (6 * 170, 200), (255, 255, 255)); fd = ImageDraw.Draw(F)
for k, (s, x, z, box) in enumerate(crops):
    F.paste(sl.crop(box), (k * 170, 0)); fd.text((k * 170 + 4, 166), f"{k + 1}. {s:.2f} deg", fill=(0, 0, 0)); fd.text((k * 170 + 4, 182), f"({x:.0f}, {z:.0f})", fill=(0, 0, 0))
save(F, "g2_F_closest_to_26.png", "F. Places closest to 26 degrees", "; ".join(f"{s:.2f} deg at ({x:.0f}, {z:.0f})" for s, x, z, _ in crops))

# G visibility
im = base_image(height_col); dr = ImageDraw.Draw(im); grid_lines(dr, 256, (0, 0, 0))
for o in vis:
    a = px(o["x"], o["z"]); col = (0, 200, 0) if o["fort"] and o["spire"] else (255, 160, 0) if (o["fort"] or o["spire"]) else (220, 0, 0)
    dr.ellipse([a[0] - 4, a[1] - 4, a[0] + 4, a[1] + 4], fill=col)
nf = sum(o["fort"] for o in vis); ns = sum(o["spire"] for o in vis)
legend(dr, ["G landmark visibility (terrain only, eye 1.7 m)", f"green both, orange one, red neither; Qila {nf}/{len(vis)}, Spire {ns}/{len(vis)}"])
save(im, "g2_G_visibility.png", "G. Qila and Spire visibility", f"Qila seen from {nf} of {len(vis)} observers, Spire from {ns}. Terrain only; buildings (G3) can block lines later.")

# H overview
im = base_image(height_col); dr = ImageDraw.Draw(im); streets(dr); ghats(dr); grid_lines(dr, 256, (0, 0, 0), 2)
r = g["river"]; dr.line([px(r[2 * k], r[2 * k + 1]) for k in range(len(r) // 2)], fill=(30, 60, 200), width=2)
legend(dr, ["H 3 x 3 overview: terrain, streets, ghats, river centreline (blue)", "768 m; north up"])
save(im, "g2_H_overview.png", "H. 3 x 3 overview", "Terrain, streets, ghats and the Vara centreline.")

# I before/after
flat = g["flatG1"]
def g1col(x, z):
    w = water_at(x, z)
    return (50, 100, 125) if w > -9000 and h_at(x, z) < w else ramp((flat - hmin) / max(1e-6, hmax - hmin))
b = base_image(g1col); a = base_image(height_col)
I = Image.new("RGB", (SIZE * 2 + 10, SIZE), (255, 255, 255)); I.paste(b, (0, 0)); I.paste(a, (SIZE + 10, 0)); di = ImageDraw.Draw(I)
legend(di, [f"I before: G1 tiles, flat pads at {flat:.0f} m (river as a hole)"]); di.rectangle([SIZE + 14, 4, SIZE + 400, 20], fill=(0, 0, 0)); di.text((SIZE + 16, 6), "after: G2 8 m terrain, banks, ghats", fill=(255, 255, 255))
save(I, "g2_I_before_after.png", "I. Before / after", f"G1 used one flat datum ({flat:.0f} m); G2 follows M4's ground ({hmin:.1f}-{hmax:.1f} m) with the river bed, banks and ghats.")

# index
with open(os.path.join(D, "index.html"), "w") as f:
    f.write("<!doctype html><meta charset=utf-8><title>G2 previews</title><body style='font-family:sans-serif;max-width:1700px'>")
    f.write(f"<h1>G2 terrain previews</h1><p>{rep['passed']} checks passed, {rep['failed']} failed ({rep['utc']}, {rep['machine']}).</p>")
    for name, title, note in out:
        f.write(f"<h2>{title}</h2><p>{note}</p><a href='{name}'><img src='{name}' style='max-width:100%'></a>")
print("index:", os.path.abspath(os.path.join(D, "index.html")))
