#!/usr/bin/env python3
"""Atmosphere_v1 paint-over: four looks (morning, dusty afternoon, sunset, night) from three Kesar tour captures.

CONCEPT ONLY. NOT engine output. Nothing here is read by the game.

What it does, per spot:
  1. Crops the developer overlay off the capture (top 64 px, bottom 32 px).
  2. Builds an APPROXIMATE distance per pixel. The tour saved no depth buffer, so distance comes from a hand-made
     model of the shot: camera 1.65 m above flat ground, 68 deg vertical lens (FPSKitKesarMain.cs:137), pitch 0,
     facade planes parallel to the street at a guessed side offset, sky found by colour, the hill and landmark
     silhouettes found by their flat unlit colours. depth_<spot>.png shows the result with the band lines.
  3. For each look: regrades the lit picture, replaces the sky (warm horizon = haze colour, ochre-grey zenith,
     soft perspective clouds), then applies distance haze with FIXED near bands (clear to 30 m), sun in-scatter,
     desaturation with distance, ground dust, and a cap on the silhouettes so landmarks stay readable.
  4. Night: relights the capture as albedo under a dim moon ambient plus street lamps placed per the Streetlights_v1
     spacing table (emissive head, glow card, light pool), then a dark haze.

Rerun (a few seconds per image):
    python3 -m pip install --target /tmp/pylib numpy      # only if numpy is missing
    PYTHONPATH=/tmp/pylib python3 ConceptApproval/Atmosphere_v1/paint_over.py
Needs: Python 3, Pillow, numpy. Reads Build/Kesar/tour-2/*.png; writes images/ and index.html next to this file.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(ROOT, "Build", "Kesar", "tour-2")
OUT = os.path.join(HERE, "images")
OUT_W = 1200                       # saved width (keeps the Git LFS weight modest)

# --- camera (from FPSKitKesarMain.cs:137 and the tour .json files) ---
FULL_W, FULL_H = 1600, 900
CROP_TOP, CROP_BOTTOM = 64, 32     # removes the dev stats box and the "Development Build" mark
VFOV = 68.0
EYE = 1.65
F = (FULL_H / 2) / math.tan(math.radians(VFOV / 2))   # focal length in pixels (667)
CX = FULL_W / 2
CY = FULL_H / 2 - CROP_TOP         # horizon row in the cropped picture (pitch ~0 in all three spots)

# --- the shared distance-haze curve (dusty afternoon, visibility edge 156 m = WORLD-009 r3 radius) ---
# Fixed near band: 0 % to 30 m on every look and tier. Only the far end moves with the look's visibility edge.
CLEAR_M = 30.0
HAZE_KEYS = [(0, 0.0), (30, 0.0), (40, 0.05), (55, 0.12), (80, 0.27), (100, 0.40), (120, 0.56),
             (140, 0.74), (156, 0.88), (200, 0.96), (400, 0.985), (2000, 0.99)]

# --- spots: hand-fitted shot models (guesses checked by eye against the capture; see depth_*.png) ---
SPOTS = {
    "long_street": dict(
        title="Long street (arterial, Kesar_T_033_053)",
        left_wall_m=22.0, right_wall_m=None, end_m=None, near_boxes=[],
        lamps="arterial"),
    "bazaar": dict(
        title="Bazaar (Patel Kirana row, Kesar_T_032_053)",
        left_wall_m=9.0, right_wall_m=9.0, end_m=300.0, near_boxes=[],
        lamps="bazaar"),
    "old_stepwell_plot": dict(
        title="Old stepwell plot (public space, edge of town)",
        left_wall_m=None, right_wall_m=None, end_m=None, town_m=130.0,   # town edge assumed at 130 m
        near_boxes=[(680, 400 - CROP_TOP, 920, 545 - CROP_TOP, 7.0)],   # the sign board and its posts
        lamps="park"),
}

# --- the four looks. Colours are sRGB 0-255. Sun az: degrees clockwise from north (the camera looks north). ---
LOOKS = {
    "morning": dict(
        label="Morning (08:30)", edge_m=220, sil_cap=0.55,
        haze=(214, 200, 178), sun_tint=(255, 226, 180), sun_az=110, sun_el=18, lobe=0.45,
        zenith=(176, 178, 172), cloud_lit=(250, 244, 232), cloud_shade=(178, 172, 164), cloud_cover=0.45,
        shadow_tint=(0.93, 0.96, 1.02), high_tint=(1.05, 1.01, 0.94), exposure=1.04, sat=0.95, ground_dust=0.06),
    "afternoon": dict(
        label="Dusty afternoon (15:30)", edge_m=156, sil_cap=0.70,
        haze=(206, 182, 146), sun_tint=(255, 214, 150), sun_az=248, sun_el=37, lobe=0.40,
        zenith=(170, 160, 140), cloud_lit=(242, 228, 204), cloud_shade=(170, 152, 128), cloud_cover=0.45,
        shadow_tint=(0.96, 0.95, 0.96), high_tint=(1.05, 0.99, 0.88), exposure=1.02, sat=0.90, ground_dust=0.12),
    "sunset": dict(
        label="Sunset (18:10)", edge_m=150, sil_cap=0.66,
        haze=(214, 148, 96), sun_tint=(255, 170, 90), sun_az=290, sun_el=3, lobe=0.75,
        zenith=(98, 92, 112), cloud_lit=(242, 150, 96), cloud_shade=(112, 88, 104), cloud_cover=0.40,
        shadow_tint=(0.60, 0.56, 0.70), high_tint=(1.10, 0.78, 0.54), exposure=0.86, sat=0.92, ground_dust=0.10),
    "night": dict(
        label="Night (22:00)", edge_m=120, sil_cap=0.62,
        haze=(34, 36, 46), sun_tint=(150, 96, 52), sun_az=0, sun_el=-30, lobe=0.0,   # warm city glow low down
        zenith=(16, 20, 32), cloud_lit=(58, 50, 52), cloud_shade=(26, 28, 38), cloud_cover=0.30,
        shadow_tint=(1, 1, 1), high_tint=(1, 1, 1), exposure=1.0, sat=1.0, ground_dust=0.06,
        moon_az=28, moon_el=34, ambient=(0.022, 0.027, 0.046)),
}

# Lamp heads (kelvin approximations in sRGB). See Streetlights_v1 for the per-class table.
LAMP_COL = {"sodium": (255, 147, 44), "warm": (255, 169, 87), "neutral": (255, 209, 163)}   # 2,200 / 2,700 / 4,000 K


def srgb(c):
    return np.array(c, np.float32) / 255.0


def hexc(c):
    return "#%02X%02X%02X" % tuple(int(round(v)) for v in c)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def value_noise(u, v, seed, octaves=5):
    """Smooth fractal value noise (0..1) sampled at float arrays u, v. Deterministic."""
    rng = np.random.RandomState(seed)
    out = np.zeros_like(u, np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        n = 64
        grid = rng.rand(n, n).astype(np.float32)
        uu, vv = u * (2 ** o), v * (2 ** o)
        x0, y0 = np.floor(uu).astype(np.int64), np.floor(vv).astype(np.int64)
        fx, fy = uu - x0, vv - y0
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        g = lambda xi, yi: grid[yi % n, xi % n]
        a = g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx
        b = g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx
        out += amp * (a * (1 - fy) + b * fy)
        tot += amp
        amp *= 0.5
    return out / tot


def sky_elevation(dx, dy):
    return np.degrees(np.arctan2(-dy, np.sqrt(dx ** 2 + F ** 2)))


def sky_reference(elev):
    """The capture's skybox colour as a function of elevation (all three spots share the skybox). Fitted on the open
    sky of long_street and old_stepwell_plot (rows above the hills)."""
    samples, cols = [], []
    for name, x0, x1, y1 in (("long_street", 1150, 1590, 340), ("old_stepwell_plot", 0, 1600, 290)):
        a = np.asarray(Image.open(os.path.join(SRC, name + ".png")).convert("RGB"), np.float32)
        ys, xs = np.mgrid[CROP_TOP:y1:4, x0:x1:8]
        e = sky_elevation(xs - CX, ys - CROP_TOP - CY)
        samples.append(e.ravel()); cols.append(a[ys, xs].reshape(-1, 3))
    e, c = np.concatenate(samples), np.concatenate(cols)
    coef = [np.polyfit(e, c[:, k], 4) for k in range(3)]
    return np.stack([np.polyval(coef[k], elev) for k in range(3)], -1)


def build_model(name, spot, img):
    """Returns per-pixel: z (m along view), dist (m), cls, world X/Y/Z. Classes: 0 sky, 1 floor, 2 left wall,
    3 right wall, 4 far silhouette, 5 near object, 6 town/end."""
    H, W, _ = img.shape
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    dx, dy = xs - CX, ys - CY                       # dy > 0 below the horizon
    BIG = 1e6
    z = np.full((H, W), BIG, np.float32)
    cls = np.zeros((H, W), np.int8)

    # sky by colour (rows above the horizon only)
    ref = sky_reference(sky_elevation(dx, dy))
    dist_sky = np.sqrt(((img - ref) ** 2).sum(-1))
    sky = (dist_sky < 9.0) & (ys < CY - 2)
    sky = np.asarray(Image.fromarray(sky.astype(np.uint8) * 255).filter(ImageFilter.MinFilter(3))
                     .filter(ImageFilter.MaxFilter(3)), np.float32) > 127          # drop specks
    # flat-coloured silhouettes (hills (151,137,120), landmark tower (150,145,137))
    sil = np.zeros_like(sky)
    for c in [(151, 137, 120), (150, 145, 137), (150, 147, 137), (148, 147, 143)]:
        sil |= np.sqrt(((img - np.array(c, np.float32)) ** 2).sum(-1)) < 8.0
    sil &= (ys < CY + 4) & ~sky

    zf = np.where(dy > 0.5, F * EYE / np.maximum(dy, 0.5), BIG)
    z = np.minimum(z, zf)
    cls[:] = 1
    if spot.get("left_wall_m"):
        zl = np.where(dx < -0.5, F * spot["left_wall_m"] / np.maximum(-dx, 0.5), BIG)
        m = zl < z
        z = np.where(m, zl, z); cls[m] = 2
    if spot.get("right_wall_m"):
        zr = np.where(dx > 0.5, F * spot["right_wall_m"] / np.maximum(dx, 0.5), BIG)
        m = zr < z
        z = np.where(m, zr, z); cls[m] = 3
    if spot.get("end_m"):
        m = z > spot["end_m"]
        z[m] = spot["end_m"]; cls[m & (ys < CY)] = 6
    # above the horizon and not hit by a facade plane: the town edge (coloured) or the far shell
    open_up = (ys < CY) & (z >= BIG * 0.5)
    if spot.get("town_m"):
        z[open_up] = spot["town_m"]; cls[open_up] = 6
    else:
        z[open_up] = 900.0; cls[open_up] = 4
    z[sil] = np.maximum(z[sil], 900.0); cls[sil] = 4
    for (x0, y0, x1, y1, d) in spot.get("near_boxes", []):
        box = np.zeros_like(sky); box[y0:y1, x0:x1] = True
        r, g, b = img[..., 0], img[..., 1], img[..., 2]
        thing = ((r > 140) & (g > 95) & (r - b > 90)) | ((r + g + b) < 210)    # yellow board, dark text and posts
        m = box & thing
        z[m] = d; cls[m] = 5
    z[sky] = 5000.0; cls[sky] = 0
    z = np.minimum(z, 5000.0)
    dist = z * np.sqrt(1 + (dx ** 2 + dy ** 2) / F ** 2)
    X = dx * z / F
    Y = EYE - dy * z / F
    return dict(z=z, dist=dist, cls=cls, X=X, Y=Y, Z=z, dx=dx, dy=dy, sky=sky)


def haze_amount(dist, edge):
    """The look's haze curve: the shared keys with the part beyond 30 m stretched to the look's visibility edge."""
    d = np.where(dist > CLEAR_M, CLEAR_M + (dist - CLEAR_M) * (156.0 - CLEAR_M) / (edge - CLEAR_M), dist)
    ks = np.array([k for k, _ in HAZE_KEYS], np.float32)
    vs = np.array([v for _, v in HAZE_KEYS], np.float32)
    return np.interp(d, ks, vs).astype(np.float32)


def ray_dirs(dx, dy):
    v = np.stack([dx, -dy, np.full_like(dx, F)], -1)
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def dir_from(az, el):
    a, e = math.radians(az), math.radians(el)
    return np.array([math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)], np.float32)


def haze_colour(look, rd):
    """Haze colour along each view ray: base dust plus a forward-scatter lobe toward the sun (Henyey-Greenstein)."""
    base = srgb(look["haze"])
    if look["lobe"] <= 0:
        # night: warm city glow scattered low in the dust, cool above
        low = np.clip(1 - np.abs(rd[..., 1]) * 6, 0, 1)[..., None]
        return base + low * srgb(look["sun_tint"]) * 0.22
    g = 0.62
    cos = rd @ dir_from(look["sun_az"], look["sun_el"])
    hg = (1 - g * g) / np.power(1 + g * g - 2 * g * cos, 1.5)
    hg = (hg / ((1 - g * g) / (1 - g) ** 3))[..., None]            # 1 toward the sun
    back = (1 - np.clip(cos, 0, 1))[..., None] * 0.06               # a touch greyer away from the sun
    return np.clip(base * (1 - back) + look["lobe"] * hg * (srgb(look["sun_tint"]) - base * 0.6), 0, 1)


def make_sky(look, m, rd):
    elev = np.degrees(np.arcsin(np.clip(rd[..., 1], -1, 1)))
    hz = haze_colour(look, rd)
    s = (smoothstep(0, 48, elev) ** 0.8)[..., None]                 # dust reaches ~45 deg up, no blue zenith
    sky = hz * (1 - s) + srgb(look["zenith"]) * s
    # soft perspective clouds on a layer 1.5 km up, streaked by the wind
    up = np.maximum(rd[..., 1], 0.02)
    pu, pv = rd[..., 0] / up * 1500.0, rd[..., 2] / up * 1500.0
    n = value_noise(pu / 2600.0, pv / 900.0, seed=7)
    cover = look["cloud_cover"]
    a = smoothstep(1 - cover - 0.05, 1 - cover + 0.30, n) * smoothstep(3, 16, elev)    # dust hides low clouds
    shade = value_noise(pu / 1300.0 + 3.1, pv / 450.0 + 1.7, seed=11)[..., None]
    cc = srgb(look["cloud_lit"]) * shade + srgb(look["cloud_shade"]) * (1 - shade)
    sky = sky * (1 - 0.85 * a[..., None]) + cc * 0.85 * a[..., None]
    if "moon_az" in look:
        md = dir_from(look["moon_az"], look["moon_el"])
        ang = np.degrees(np.arccos(np.clip(rd @ md, -1, 1)))
        sky = sky + (np.clip(1 - ang / 1.1, 0, 1) ** 0.5)[..., None] * srgb((150, 150, 140))   # dim, dust-dulled disc
        sky = sky + (np.exp(-(ang / 7.0) ** 2) * 0.10)[..., None] * srgb((150, 160, 180))
    return np.clip(sky, 0, 1)


def grade_day(img, look):
    c = img * look["exposure"]
    lum = (c * np.array([0.2126, 0.7152, 0.0722], np.float32)).sum(-1, keepdims=True)
    t = smoothstep(0.15, 0.85, lum)
    gain = np.array(look["shadow_tint"], np.float32) * (1 - t) + np.array(look["high_tint"], np.float32) * t
    c = c * gain
    lum = (c * np.array([0.2126, 0.7152, 0.0722], np.float32)).sum(-1, keepdims=True)
    return np.clip(lum + (c - lum) * look["sat"], 0, 1)


def lamp_list(kind):
    """Lamp heads in camera space (X right, Y up from the ground, Z forward), with the Streetlights_v1 numbers."""
    L = []
    if kind == "arterial":        # 9 m poles, both sides staggered, 30 m a side, LED neutral 4,000 K on main roads
        for z in range(8, 260, 30):
            L.append(dict(p=(-10.0, 9.0, z), arm=(-11.8, z), col="neutral", I=420, R=16, pole=True))
        for z in range(23, 260, 30):
            L.append(dict(p=(4.0, 9.0, z), arm=(5.8, z), col="neutral", I=420, R=16, pole=True))
    elif kind == "bazaar":        # wall brackets at 4.75 m on the slot edge, 25 m a side, alternating, sodium-warm
        for i, z in enumerate(range(7, 300, 12)):
            side = -1 if i % 2 == 0 else 1
            L.append(dict(p=(side * 8.1, 4.75, z), arm=(side * 9.0, z), col="sodium", I=160, R=9, pole=False))
    elif kind == "park":          # 4.5 m park posts along the path, warm 2,700 K; the town edge far away
        L.append(dict(p=(5.5, 4.5, 6.5), arm=(5.5, 6.5), col="warm", I=140, R=9, pole=True))
        for x in range(-100, 101, 25):                       # the plot's far path, posts 25 m apart
            L.append(dict(p=(float(x), 4.5, 45.0), arm=(float(x), 45.0), col="warm", I=140, R=9, pole=True))
        for x in np.linspace(-200, 220, 14):                 # the town edge: heads only, seen through the dust
            L.append(dict(p=(float(x), 6.0, 130.0), arm=(float(x), 130.0), col="sodium", I=0, R=0, pole=False))
    return L


def project(p):
    X, Y, Z = p
    return CX + F * X / Z, CY - F * (Y - EYE) / Z


def night(img, m, look, spot):
    H, W, _ = img.shape
    alb = np.power(img, 2.2)                                         # the capture as albedo (it includes day light)
    alb = alb * 0.85
    cls = m["cls"]
    normal = np.zeros((H, W, 3), np.float32)
    normal[cls == 1] = (0, 1, 0)
    normal[cls == 2] = (1, 0, 0)
    normal[cls == 3] = (-1, 0, 0)
    normal[(cls == 5) | (cls == 6)] = (0, 0, -1)
    P = np.stack([m["X"], m["Y"], m["Z"]], -1)
    light = np.broadcast_to(np.array(look["ambient"], np.float32), (H, W, 3)).copy()
    light[cls == 1] += np.array([0.010, 0.012, 0.020], np.float32)   # moon on the ground
    lamps = lamp_list(spot["lamps"])
    for L in lamps:
        if L["I"] <= 0:
            continue
        lp = np.array(L["p"], np.float32)
        v = lp - P
        r2 = (v ** 2).sum(-1)
        r = np.sqrt(r2)
        lam = np.clip((v * normal).sum(-1) / np.maximum(r, 1e-3), 0, 1)
        lam = np.where((normal ** 2).sum(-1) > 0, lam, 0)
        win = np.clip(1 - (r / L["R"]) ** 4, 0, 1) ** 2               # pooled: the light ends at its radius
        win = win * np.clip(v[..., 1] / np.maximum(r, 1e-3), 0, 1) ** 0.6   # shielded head: light goes down only
        e = (L["I"] / 4 / math.pi) / (r2 + 1.0) * win * lam * 2.5
        light += e[..., None] * srgb(LAMP_COL[L["col"]])
    lit = alb * light * 2.5
    out = 1 - np.exp(-lit * 1.6)                                     # simple filmic shoulder
    return np.power(np.clip(out, 0, 1), 1 / 2.2), lamps


def draw_lamps(c, m, lamps, haze_edge, emissive_scale=1.0):
    """Poles, emissive heads and glow cards, depth-tested against the shot model. Drawn after the haze."""
    H, W, _ = c.shape
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    for L in lamps:
        X, Y, Z = L["p"]
        hx, hy = project(L["p"])
        col = srgb(LAMP_COL[L["col"]])
        dist = math.sqrt(X * X + (Y - EYE) ** 2 + Z * Z)
        trans = 1 - float(haze_amount(np.array([dist], np.float32), haze_edge)[0]) * 0.75
        if L.get("pole"):
            bx, by = project((L["arm"][0], 0.0, L["arm"][1]))
            ax_, ay_ = project((L["arm"][0], Y, L["arm"][1]))
            wpx = max(1.0, 0.16 * F / Z)
            for (x0, y0, x1, y1) in [(bx, by, ax_, ay_), (ax_, ay_, hx, hy)]:
                seg = np.array([x1 - x0, y1 - y0], np.float32)
                ln = max(float(np.hypot(*seg)), 1e-3)
                t = np.clip(((xs - x0) * seg[0] + (ys - y0) * seg[1]) / ln ** 2, 0, 1)
                d = np.hypot(xs - (x0 + t * seg[0]), ys - (y0 + t * seg[1]))
                cov = np.clip(wpx / 2 + 0.5 - d, 0, 1) * (m["z"] > Z - 0.5)
                c[:] = c * (1 - cov[..., None]) + srgb((20, 20, 24)) * cov[..., None] * trans
        # emissive head
        hr = max(1.2, 0.18 * F / Z)
        d = np.hypot((xs - hx) / 1.8, ys - hy)
        head = np.clip(hr - d + 0.5, 0, 1) * (m["z"] > Z - 1.0)
        c[:] = c + head[..., None] * (col * 1.2 - c) * emissive_scale
        # glow card: tight core plus a wide soft halo in the dust; world-sized, so it shrinks with distance
        core = np.exp(-(np.hypot(xs - hx, ys - hy) / max(2.0, 0.35 * F / Z)) ** 2)
        halo = np.exp(-(np.hypot(xs - hx, ys - hy) / max(5.0, 1.6 * F / Z)) ** 2)
        g = (0.55 * core + 0.22 * halo) * trans * emissive_scale
        c[:] = c + g[..., None] * col
    return np.clip(c, 0, 1)


def depth_preview(m, path):
    d = m["dist"]
    t = np.clip(np.log1p(d) / np.log1p(400.0), 0, 1)
    rgb = np.stack([0.15 + 0.85 * t, 0.25 + 0.55 * (1 - np.abs(t - 0.5) * 2), 1 - 0.9 * t], -1)
    rgb[m["cls"] == 0] = (0.08, 0.08, 0.10)
    rgb[m["cls"] == 4] = (0.55, 0.30, 0.65)
    for edge in (30, 80, 156):
        band = np.abs(d - edge) < edge * 0.012
        rgb[band & (m["cls"] != 0)] = (1, 1, 1)
    im = Image.fromarray((rgb * 255).astype(np.uint8))
    im.resize((800, int(800 * im.height / im.width)), Image.LANCZOS).save(path)


def save(arr, path):
    im = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8))
    im.resize((OUT_W, int(OUT_W * im.height / im.width)), Image.LANCZOS).save(path, optimize=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    if "--index-only" in sys.argv:                      # rewrite index.html without repainting the pictures
        write_index({k: v["title"] for k, v in SPOTS.items()})
        return 0
    report = {}
    for name, spot in SPOTS.items():
        raw = Image.open(os.path.join(SRC, name + ".png")).convert("RGB")
        raw = raw.crop((0, CROP_TOP, FULL_W, FULL_H - CROP_BOTTOM))
        img8 = np.asarray(raw, np.float32)
        m = build_model(name, spot, img8)
        img = img8 / 255.0
        save(img, os.path.join(OUT, f"{name}_original.png"))
        depth_preview(m, os.path.join(OUT, f"{name}_depth.png"))
        rd = ray_dirs(m["dx"], m["dy"])
        skym = np.asarray(Image.fromarray((m["sky"] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)),
                          np.float32)[..., None] / 255.0
        for lk, look in LOOKS.items():
            if lk == "night":
                base, lamps = night(img, m, look, spot)
            else:
                base, lamps = grade_day(img, look), []
            dist = m["dist"]
            a = haze_amount(dist, look["edge_m"])
            # ground dust: a little more haze in the first few metres above the ground, from the clear band on
            gd = look["ground_dust"] * np.exp(-np.clip(m["Y"], 0, None) / 6.0) * smoothstep(CLEAR_M, 80, dist)
            wob = 0.85 + 0.3 * value_noise(m["X"] / 40.0 + 9, m["Z"] / 40.0, seed=3)      # uneven dust
            a = np.clip(a * wob + gd, 0, 0.99)
            a = np.where(m["cls"] == 4, np.minimum(a, look["sil_cap"]), a)          # landmarks stay readable
            desat = (0.65 * np.clip((dist - CLEAR_M) / (look["edge_m"] - CLEAR_M), 0, 1) ** 1.2)[..., None]
            lum = (base * np.array([0.2126, 0.7152, 0.0722], np.float32)).sum(-1, keepdims=True)
            c = base * (1 - desat) + lum * desat
            hz = haze_colour(look, rd)
            c = c * (1 - a[..., None]) + hz * a[..., None]
            sky = make_sky(look, m, rd)
            c = c * (1 - skym) + sky * skym
            if lamps:
                c = draw_lamps(c, m, lamps, look["edge_m"])
            save(c, os.path.join(OUT, f"{name}_{lk}.png"))
            print("wrote", name, lk, flush=True)
        report[name] = spot["title"]
    write_index(report)


def write_index(spots):
    rows = []
    for name, title in spots.items():
        cells = [f'<figure><img src="images/{name}_original.png" alt="{name} original"><figcaption>Original capture '
                 f'(tour-2, High, 2026-12-17)</figcaption></figure>']
        for lk, look in LOOKS.items():
            cells.append(f'<figure><img src="images/{name}_{lk}.png" alt="{name} {lk}"><figcaption>{look["label"]}'
                         f'</figcaption></figure>')
        cells.append(f'<figure><img src="images/{name}_depth.png" alt="{name} distance model"><figcaption>Assumed '
                     f'distance (white lines: 30, 80, 156 m; purple: silhouettes; black: sky)</figcaption></figure>')
        rows.append(f'<section><h2>{title}</h2><div class="grid">{"".join(cells)}</div></section>')

    def pct_at(d, edge):
        return f"{float(haze_amount(np.array([d], np.float32), edge)[0]) * 100:.0f} %"

    band_rows = "".join(
        f"<tr><td>{look['label']}</td><td>{look['edge_m']} m</td>"
        + "".join(f"<td>{pct_at(d, look['edge_m'])}</td>" for d in (30, 50, 80, 120, 156))
        + f"<td>{int(look['sil_cap'] * 100)} %</td></tr>" for look in LOOKS.values())
    col_rows = "".join(
        f"<tr><td>{look['label']}</td>"
        + "".join(f'<td><span class="sw" style="background:{hexc(look[k])}"></span>{hexc(look[k])}</td>'
                  for k in ("haze", "sun_tint", "zenith", "cloud_lit", "cloud_shade"))
        + f"<td>{look['sun_az']} / {look['sun_el']}</td></tr>" for look in LOOKS.values())
    lamp_rows = "".join(f'<tr><td>{k}</td><td><span class="sw" style="background:{hexc(v)}"></span>{hexc(v)}</td></tr>'
                        for k, v in LAMP_COL.items())
    html = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>Kesar atmosphere concept v1 (paint-over)</title>
<style>
body{{font:15px/1.5 system-ui,sans-serif;margin:0;background:#1b1a18;color:#e8e2d6}}
main{{max-width:1900px;margin:0 auto;padding:24px}}
h1{{font-size:24px;margin:0 0 4px}} h2{{font-size:18px;margin:28px 0 10px;color:#f0b040}}
.warn{{background:#3a2a12;border-left:4px solid #f0b040;padding:10px 14px;margin:12px 0}}
.grid{{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}}
figure{{margin:0}} img{{width:100%;display:block;border-radius:3px}}
figcaption{{font-size:13px;color:#b8b0a2;padding:4px 0}}
table{{border-collapse:collapse;margin:8px 0 16px;font-size:14px}}
td,th{{border:1px solid #444038;padding:4px 10px;text-align:left}} th{{background:#2a2824}}
.sw{{display:inline-block;width:14px;height:14px;border:1px solid #0006;vertical-align:-2px;margin-right:6px}}
code{{background:#2a2824;padding:1px 4px;border-radius:3px}}
</style></head><body><main>
<h1>Kesar atmosphere, concept v1: four looks from three spots</h1>
<div class="warn"><b>Concept only, NOT approved, not integrated.</b> These are <b>paint-overs</b> of existing game
captures (<code>Build/Kesar/tour-2</code>, 2026-12-17), made with a small Python script
(<code>paint_over.py</code>, Pillow + numpy). They are <b>not engine output</b>. The tour saved no depth buffer, so
distance is a hand-fitted model of each shot (camera 1.65 m, 68 deg lens, facade planes, sky and silhouettes found by
colour; see the "assumed distance" picture per spot). Lighting is not recomputed by day; the night relights the
capture as if it were albedo. Treat colours and band shapes as the proposal, not the exact pixels.<br>
Known limits of the paint-over: the daytime sun shadows of the capture stay in every look (the night and sunset keep
the afternoon shadow shapes); facades are flat planes, so balconies get one distance per column; the stepwell town edge
is assumed at 130 m (on Low/Medium the real game culls ordinary buildings past the radius); no dust puffs, no lit
windows, no people or cars. Rerun: <code>python3 paint_over.py</code> (about 5 s a picture).</div>

<h2>Haze bands used (fixed near band; only the far end moves with the look)</h2>
<p>Clear 0-30 m on every look. Warm haze from 30 m, rising smoothly (no kink, no circular edge); desaturation grows
from 30 m to the visibility edge (65 % at the edge); a little extra ground dust in the lowest metres beyond 30 m;
far silhouettes (hills, Vara Spire tower) are capped so they always read. Values below are the curve itself;
the pictures add a slow +/-15 % dust variation and the ground dust on top.</p>
<table><tr><th>Look</th><th>Visibility edge</th><th>Haze at 30 m</th><th>50 m</th><th>80 m</th><th>120 m</th>
<th>156 m</th><th>Silhouette cap</th></tr>{band_rows}</table>
<p>Shared curve (dusty afternoon, edge 156 m = WORLD-009 r3 radius): {", ".join(f"{k} m {int(v*100)} %" for k, v in HAZE_KEYS)}.
For another edge the part beyond 30 m is stretched by (156 - 30) / (edge - 30).</p>

<h2>Colours used</h2>
<table><tr><th>Look</th><th>Haze (horizon)</th><th>Sun / scatter tint</th><th>Sky zenith</th><th>Cloud lit</th>
<th>Cloud shade</th><th>Sun az / el (deg)</th></tr>{col_rows}</table>
<p>The sky horizon colour is the haze colour along the same ray (with the sun lobe), so the ground meets the sky with no
line. Zenith is ochre-grey by day, never the current clear blue (0.56, 0.70, 0.86) = #8FB3DB. Sky haze reaches about
45 deg up (the current pass stops at 14.5 deg). The cameras face north, so the morning and sunset suns are just off the
frame (east and west); their glow shows as warm in-scatter on that side.</p>
<table><tr><th>Night lamp colour</th><th>sRGB</th></tr>{lamp_rows}</table>
<p>Night lamps follow <code>../Streetlights_v1</code>: main road 9 m poles, both sides staggered, 30 m a side, neutral LED;
bazaar 4.75 m wall brackets on the slot edge, about 25 m a side, alternating, sodium-warm; park 4.5 m posts, warm. Each lamp
= emissive head + glow card (core and dust halo, drawn after the haze, dimmed by it) + a light pool that ends at its
radius (no light beyond). Shop interiors and windows stay dark here: lit windows are step C3 and need a per-type proposal.</p>

{"".join(rows)}

<h2>What the engine pass would need to change (from Docs/direction/audit/ATMOSPHERE_CLOCK_LIGHTS.md)</h2>
<ol>
<li><b>Fixed near bands in metres.</b> Today the bands scale with the tier radius (<code>AtmosphericVisibility.cs:44,
176-178</code>), so haze starts at 40 / 51 / 64 m on Low / Medium / High and Medium shows 0 % at 50 m. Start at 30 m on
every tier; only the complete-haze end follows the radius; values from <code>WorldSettings.json</code>.</li>
<li><b>Sun in-scatter.</b> One <code>dot(view, sun)</code> lobe in the same pass, so dust brightens and warms toward the
sun and greys away from it (today one flat colour that matches sunlit plaster).</li>
<li><b>Sky from the same palette.</b> Remove the blue zenith in <code>DustySky</code>; let sky haze reach about 45 deg
(today zero from 14.5 deg, <code>RadialAtmosphere.shader:48-49</code>); horizon = haze colour at every hour. Add a soft
cloud layer (not in the game today).</li>
<li><b>Height density and ground dust</b> that are visible inside 60 m (today ground dust is about zero there), keeping
the 20 m building height haze as a separate term.</li>
<li><b>Desaturation with distance</b> and a check that the Neutral tonemap and colour adjustments really run in the
player (audit step A0: post passes may be stripped); saturation +4 / contrast +6 work against the haze.</li>
<li><b>Silhouette cap.</b> Landmarks and mountains drawn after the haze already; give them a haze amount capped per
look instead of none, so they sit in the dust but stay readable.</li>
<li><b>Palette keyframes</b> per hour and weather (haze, zenith, horizon, sun, ambient, density) read from the world
clock (audit section 6, step B2).</li>
<li><b>Night:</b> streetlights (Streetlights_v1), emissive heads with a shader global for on/off, glow cards (no bloom),
pooled real lights 0 / 12 / 24 by tier, and road and ground shaders that accept additional lights
(<code>KesarRoad.shader</code>, <code>KesarGround.shader</code>).</li>
<li><b>Local dust puffs</b> (0.3-1.5 m, pooled, wind) instead of the 1 cm specks, and less near haze indoors
(<code>KesarWorld.Indoor</code>). Not shown in these stills.</li>
</ol>
<p>Then one laptop capture of the real pass, at a time Ishaan picks (audit way C).</p>
</main></body></html>
"""
    with open(os.path.join(HERE, "index.html"), "w") as f:
        f.write(html)
    print("wrote index.html")


if __name__ == "__main__":
    sys.exit(main())
