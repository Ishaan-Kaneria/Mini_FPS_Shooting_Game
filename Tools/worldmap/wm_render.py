"""M4 map renders (A-D), all drawn from Build/WorldPlan/derived/world_resolved.json and the derived rasters.

A  world_map.png            cartographic map of the 25 x 25 km Vara Basin
B  kesar_plan.png           Kesar master plan (ring road, districts, roads, rail, places)
C  neighbourhood_plan.png   first playable 768 x 768 m: slots with stable ids, streets, crossings, routes, grid
D  *_satellite.png          satellite-style previews at the three scales, from the same data

One coordinate system everywhere: basin metres, x east, z north (Docs/WORLD_ARCHITECTURE.md "Grid").
Outside the neighbourhood, buildings in the Kesar satellite view are illustrative massing (deterministic, never on
roads, water or reserved land); only the neighbourhood shows real slots (WORLD-002).
"""
import json
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

import wm_common as C

DERIVED = C.OUT / "derived"
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_S = "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf"

_fonts = {}


def font(size, bold=False, serif=False):
    key = (int(size), bold, serif)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(FONT_S if serif else (FONT_B if bold else FONT), int(size))
    return _fonts[key]


# ---------------------------------------------------------------- palettes
CARTO = {
    "sea": (156, 195, 217), "fresh_water": (127, 178, 209), "beach": (239, 226, 185), "desert": (236, 219, 177),
    "dunes": (233, 207, 152), "salt": (243, 240, 231), "scrub": (216, 210, 160), "steppe": (210, 214, 165),
    "farmland": (200, 217, 157), "pine_forest": (143, 176, 138), "woodland": (166, 196, 142), "wetland": (169, 201, 179),
    "rock": (196, 186, 170), "snow": (244, 246, 248), "urban": (218, 206, 194), "meadow": (191, 216, 160),
    "salt_pans": (236, 232, 222), "beach_resort": (240, 223, 192),
}
SAT = {
    "sea": (30, 74, 99), "fresh_water": (40, 84, 96), "beach": (214, 197, 158), "desert": (196, 164, 116),
    "dunes": (210, 176, 120), "salt": (226, 222, 208), "scrub": (160, 146, 102), "steppe": (150, 146, 104),
    "farmland": (118, 132, 72), "pine_forest": (46, 72, 50), "woodland": (72, 96, 56), "wetland": (78, 104, 78),
    "rock": (132, 122, 110), "snow": (236, 239, 242), "urban": (172, 152, 124), "meadow": (112, 130, 76),
    "salt_pans": (214, 212, 200), "beach_resort": (212, 196, 160),
}
ROAD_STYLE = {  # cartographic: casing, fill, nominal width px at the world scale
    "expressway": ((120, 60, 20), (240, 140, 60), 5.0), "highway": ((130, 70, 30), (248, 178, 90), 4.0),
    "arterial": ((120, 100, 70), (252, 214, 140), 3.2), "regional": ((120, 110, 90), (255, 236, 180), 2.8),
    "collector": ((120, 115, 105), (255, 250, 235), 2.2), "mountain": ((110, 90, 70), (236, 206, 160), 2.2),
    "restricted": ((90, 80, 80), (200, 180, 180), 2.0), "street": ((130, 125, 118), (255, 255, 255), 1.6),
    "lane": ((140, 135, 128), (255, 255, 255), 1.3),
}
COUNTRY_TINT = {"country.sura": (217, 160, 91), "country.veyra": (110, 150, 200), "country.namar": (120, 170, 120)}
USE_COL = {
    "mixed": (226, 168, 120), "residential": (236, 205, 160), "civic": (176, 160, 210), "commercial": (230, 140, 120),
    "park": (160, 205, 140), "transport": (190, 190, 190), "industrial": (175, 150, 190), "utility": (150, 190, 220),
    "reserve": (235, 235, 225),
}
KIND_COL = {  # neighbourhood slots
    "shop-house": (228, 140, 96), "arcade": (214, 112, 86), "house": (236, 200, 150), "row-houses": (226, 186, 130),
    "pol-house": (204, 150, 104), "chawl": (190, 170, 140), "bungalow": (244, 214, 170), "police station": (110, 120, 200),
    "ghat": (150, 190, 210), "stepwell": (120, 170, 200), "shrine": (240, 180, 80), "playground": (150, 200, 120),
    "school": (170, 150, 220), "ruin": (160, 150, 140), "parking": (190, 190, 190), "utility": (140, 190, 220),
    "development": (230, 230, 220), "infill": (236, 226, 200),
}


# ---------------------------------------------------------------- data
class Data:
    def __init__(self):
        self.R = json.loads((DERIVED / "world_resolved.json").read_text())
        self.h = np.load(DERIVED / "height_32m.npy").astype(np.float64)
        self.water = np.load(DERIVED / "water_32m.npy").astype(np.float64)
        self.biome = np.load(DERIVED / "biome_32m.npy")
        self.country = np.load(DERIVED / "country_32m.npy")
        self.walk = np.load(DERIVED / "walk_1m.npy")
        g = self.R["meta"]["grid"]
        self.origin = g["origin_m"]
        self.step = float(self.R["meta"]["terrain_sample_m"])
        self.n = self.h.shape[0]
        self.biome_names = self.R["biome128"]["names"]
        self.cfg = C.load("config.json")

    def sample(self, arr, X, Z, nearest=False):
        fx = (X - self.origin) / self.step
        fz = (Z - self.origin) / self.step
        if nearest:
            i = np.clip(np.rint(fx).astype(int), 0, self.n - 1)
            j = np.clip(np.rint(fz).astype(int), 0, self.n - 1)
            return arr[j, i]
        fx = np.clip(fx, 0, self.n - 1.001)
        fz = np.clip(fz, 0, self.n - 1.001)
        i = np.floor(fx).astype(int)
        j = np.floor(fz).astype(int)
        tx = fx - i
        tz = fz - j
        a = arr[j, i]
        b = arr[j, i + 1]
        c = arr[j + 1, i]
        d = arr[j + 1, i + 1]
        return (a * (1 - tx) + b * tx) * (1 - tz) + (c * (1 - tx) + d * tx) * tz


# ---------------------------------------------------------------- view
class View:
    """Maps basin metres to pixels. ss = supersampling factor (drawn big, shrunk at save for anti-aliasing)."""

    def __init__(self, x0, z0, x1, z1, px_w, ss=2, margin=(0, 0, 0, 0)):
        self.x0, self.z0, self.x1, self.z1 = x0, z0, x1, z1
        self.ss = ss
        self.mpp = (x1 - x0) / px_w  # metres per output pixel
        self.w = int(round(px_w))
        self.hgt = int(round((z1 - z0) / self.mpp))
        self.ml, self.mt, self.mr, self.mb = margin
        self.W = (self.w + self.ml + self.mr) * ss
        self.H = (self.hgt + self.mt + self.mb) * ss

    def px(self, x, z):
        return ((self.ml + (x - self.x0) / self.mpp) * self.ss, (self.mt + (self.z1 - z) / self.mpp) * self.ss)

    def pts(self, pts):
        return [self.px(p[0], p[1]) for p in pts]

    def grid(self):
        """World coordinates of every output pixel centre of the map area (for raster colouring)."""
        xs = self.x0 + (np.arange(self.w) + 0.5) * self.mpp
        zs = self.z1 - (np.arange(self.hgt) + 0.5) * self.mpp
        return np.meshgrid(xs, zs)

    def m(self, metres):
        return metres / self.mpp * self.ss


def new_canvas(v, bg=(250, 248, 243)):
    img = Image.new("RGB", (v.W, v.H), bg)
    return img, ImageDraw.Draw(img, "RGBA")


def paste_raster(img, v, arr_rgb):
    """Place an output-resolution RGB raster (h x w x 3) into the map area of a supersampled canvas."""
    im = Image.fromarray(np.clip(arr_rgb, 0, 255).astype(np.uint8)).resize((v.w * v.ss, v.hgt * v.ss), Image.BILINEAR)
    img.paste(im, (v.ml * v.ss, v.mt * v.ss))


def clear_margins(d, v, bg):
    """Wipe everything drawn outside the map frame (vectors are not clipped while drawing)."""
    W, H, ss = v.W, v.H, v.ss
    x0, y0 = v.ml * ss, v.mt * ss
    x1, y1 = (v.ml + v.w) * ss, (v.mt + v.hgt) * ss
    for box in ((0, 0, W, y0), (0, y1, W, H), (0, 0, x0, H), (x1, 0, W, H)):
        if box[2] > box[0] and box[3] > box[1]:
            d.rectangle([box[0], box[1], box[2] - 1, box[3] - 1], fill=bg)


def label_point(poly, others):
    """A label spot well inside poly and outside the other polygons (coarse pole of inaccessibility)."""
    P = np.asarray(poly, dtype=float)
    xs = np.linspace(P[:, 0].min(), P[:, 0].max(), 41)
    zs = np.linspace(P[:, 1].min(), P[:, 1].max(), 41)
    best, at = -1.0, (P[:, 0].mean(), P[:, 1].mean())
    edges = list(zip(P, np.roll(P, -1, axis=0)))
    for x in xs:
        for z in zs:
            if not C.point_in_polygon((x, z), P.tolist()) or any(C.point_in_polygon((x, z), o) for o in others):
                continue
            dmin = min(C.point_seg_dist((x, z), a, b)[0] for a, b in edges)
            if dmin > best:
                best, at = dmin, (x, z)
    return at


def finish(img, v, path):
    out = img.resize((img.width // v.ss, img.height // v.ss), Image.LANCZOS)
    out.save(path, optimize=True)
    return out


def hillshade(D, X, Z, exaggerate=1.0, az=315, alt=45):
    e = 4.0 * D.mpp_hint if hasattr(D, "mpp_hint") else 16.0
    hx = (D.sample(D.h, X + e, Z) - D.sample(D.h, X - e, Z)) / (2 * e) * exaggerate
    hz = (D.sample(D.h, X, Z + e) - D.sample(D.h, X, Z - e)) / (2 * e) * exaggerate
    a = math.radians(az)
    al = math.radians(alt)
    # light direction (towards the light): azimuth clockwise from north, x east, z north, y up
    lx, ly, lz = math.sin(a) * math.cos(al), math.sin(al), math.cos(a) * math.cos(al)
    nl = (-hx * lx - hz * lz + ly) / np.sqrt(hx * hx + hz * hz + 1)
    return np.clip(nl, 0, 1)


def biome_rgb(D, X, Z, pal):
    """Biome colours blended between the four nearest 32 m samples, at slightly jittered positions, so cover edges
    are soft and irregular instead of a 32 m staircase."""
    lut = np.array([pal.get(n, (200, 200, 200)) for n in D.biome_names], dtype=np.float64)
    jx = X + 28 * C.value_noise(X, Z, 160, 21) + 10 * C.value_noise(X, Z, 45, 22)
    jz = Z + 28 * C.value_noise(X, Z, 160, 23) + 10 * C.value_noise(X, Z, 45, 24)
    fx = np.clip((jx - D.origin) / D.step, 0, D.n - 1.001)
    fz = np.clip((jz - D.origin) / D.step, 0, D.n - 1.001)
    i = np.floor(fx).astype(int)
    j = np.floor(fz).astype(int)
    tx = (fx - i)[..., None]
    tz = (fz - j)[..., None]
    a = lut[D.biome[j, i]]
    b = lut[D.biome[j, i + 1]]
    c = lut[D.biome[j + 1, i]]
    d = lut[D.biome[j + 1, i + 1]]
    return (a * (1 - tx) + b * tx) * (1 - tz) + (c * (1 - tx) + d * tx) * tz


def line(d, v, pts, fill, width, joint="curve"):
    if len(pts) >= 2:
        d.line(v.pts(pts), fill=fill, width=max(1, int(round(width))), joint=joint)


def dashed(d, v, pts, fill, width, dash, gap):
    P = np.asarray(v.pts(pts))
    if len(P) < 2:
        return
    seg = np.linalg.norm(np.diff(P, axis=0), axis=1)
    arc = np.concatenate([[0], np.cumsum(seg)])
    s = 0.0
    while s < arc[-1]:
        e = min(s + dash, arc[-1])
        a = [np.interp(s, arc, P[:, 0]), np.interp(s, arc, P[:, 1])]
        b = [np.interp(e, arc, P[:, 0]), np.interp(e, arc, P[:, 1])]
        inner = [tuple(P[k]) for k in range(len(P)) if s < arc[k] < e]
        d.line([tuple(a)] + inner + [tuple(b)], fill=fill, width=max(1, int(round(width))))
        s = e + gap


def text(d, xy, s, size, fill=(30, 30, 30), halo=(255, 255, 255), bold=False, serif=False, anchor="mm", hw=None):
    f = font(size, bold, serif)
    d.text(xy, s, font=f, fill=fill, anchor=anchor, stroke_width=hw if hw is not None else max(1, int(size / 7)),
           stroke_fill=halo)


def sub_polyline(pts, a, b):
    """Points of a polyline between the points nearest to a and b (for structure spans)."""
    P = np.asarray(pts)
    ia = int(np.argmin(np.hypot(P[:, 0] - a[0], P[:, 1] - a[1])))
    ib = int(np.argmin(np.hypot(P[:, 0] - b[0], P[:, 1] - b[1])))
    if ia > ib:
        ia, ib = ib, ia
    return P[ia:ib + 1].tolist()


def scale_bar(d, v, x, y, metres, ss, label=None, dark=False):
    L = metres / v.mpp * ss
    col = (240, 240, 240) if dark else (30, 30, 30)
    halo = (20, 20, 20) if dark else (255, 255, 255)
    for k in range(4):
        d.rectangle([x + L * k / 4, y, x + L * (k + 1) / 4, y + 6 * ss], fill=col if k % 2 == 0 else halo, outline=col)
    text(d, (x, y + 16 * ss), "0", 11 * ss, fill=col, halo=halo)
    lab = label or (f"{metres / 1000:g} km" if metres >= 1000 else f"{metres:g} m")
    text(d, (x + L, y + 16 * ss), lab, 11 * ss, fill=col, halo=halo)


def north_arrow(d, x, y, ss, dark=False):
    col = (240, 240, 240) if dark else (30, 30, 30)
    d.polygon([(x, y - 22 * ss), (x - 9 * ss, y + 8 * ss), (x, y + 2 * ss), (x + 9 * ss, y + 8 * ss)], fill=col)
    text(d, (x, y - 34 * ss), "N", 14 * ss, fill=col, halo=(20, 20, 20) if dark else (255, 255, 255), bold=True)


def legend(d, x, y, items, ss, size=12, title=None, width=300):
    """items: (kind, colour, label) where kind is box, line, dash, dot, hatch or head."""
    if title:
        text(d, (x, y), title, (size + 3) * ss, bold=True, anchor="lm", hw=0)
        y += (size + 12) * ss
    for kind, col, lab in items:
        if kind == "head":
            y += 4 * ss
            text(d, (x, y), lab, (size + 1) * ss, bold=True, anchor="lm", hw=0)
            y += (size + 8) * ss
            continue
        if kind == "box":
            d.rectangle([x, y - 6 * ss, x + 22 * ss, y + 6 * ss], fill=col, outline=(80, 80, 80))
        elif kind == "hatch":
            d.rectangle([x, y - 6 * ss, x + 22 * ss, y + 6 * ss], fill=(245, 240, 225), outline=col, width=2 * ss)
            for k in range(0, 22, 5):
                d.line([(x + k * ss, y + 6 * ss), (x + (k + 6) * ss, y - 6 * ss)], fill=col, width=ss)
        elif kind == "line":
            d.line([(x, y), (x + 22 * ss, y)], fill=col, width=4 * ss)
        elif kind == "dash":
            for k in range(0, 22, 8):
                d.line([(x + k * ss, y), (x + (k + 5) * ss, y)], fill=col, width=3 * ss)
        elif kind == "dot":
            d.ellipse([x + 5 * ss, y - 6 * ss, x + 17 * ss, y + 6 * ss], fill=col, outline=(40, 40, 40))
        text(d, (x + 30 * ss, y), lab, size * ss, anchor="lm", hw=0)
        y += (size + 9) * ss
    return y


# ---------------------------------------------------------------- A. world map
def render_world(D, path, sat=False, px=2400, bare=False):
    R = D.R
    half = R["meta"]["grid"]["playable_half_m"]
    ss = 2
    margin = (0, 0, 0, 0) if bare else ((0, 70, 0, 0) if sat else (60, 90, 430, 70))
    v = View(-half, -half, half, half, px, ss, margin)
    D.mpp_hint = v.mpp
    img, d = new_canvas(v, (20, 22, 26) if sat else (250, 248, 243))
    X, Z = v.grid()
    shade = hillshade(D, X, Z, exaggerate=2.0 if not sat else 1.6)
    water = D.sample(np.nan_to_num(D.water, nan=-999), X, Z, nearest=True) > -900
    hgt = D.sample(D.h, X, Z)
    if sat:
        rgb = biome_rgb(D, X, Z, SAT)
        tex = C.value_noise(X, Z, 260, 7) * 0.06 + C.value_noise(X, Z, 70, 8) * 0.04
        rgb = rgb * (1 + tex[..., None])
        rgb = rgb * (0.45 + 0.75 * shade[..., None])
        depth = np.clip(-(hgt), 0, 40) / 40
        sea_col = np.array([60, 126, 140]) * (1 - depth[..., None]) + np.array([22, 58, 84]) * depth[..., None]
        fw = np.array(SAT["fresh_water"], dtype=float)
        rgb = np.where(water[..., None], np.where((hgt < 0.5)[..., None], sea_col, fw), rgb)
    else:
        rgb = biome_rgb(D, X, Z, CARTO)
        cty = D.sample(D.country, X, Z, nearest=True)
        for k, key in enumerate(R["country128"]["keys"], start=1):
            tint = np.array(COUNTRY_TINT.get(key, (200, 200, 200)), dtype=float)
            rgb = np.where((cty == k)[..., None], rgb * 0.88 + tint * 0.12, rgb)
        rgb = rgb * (0.62 + 0.5 * shade[..., None])
        rgb = np.where(water[..., None], np.array(CARTO["sea"], dtype=float), rgb)
        # contours every 100 m
        band = np.floor(hgt / 100)
        edge = (np.abs(np.diff(band, axis=1, prepend=band[:, :1])) + np.abs(np.diff(band, axis=0, prepend=band[:1, :]))) > 0
        rgb = np.where((edge & ~water)[..., None], rgb * 0.85, rgb)
    paste_raster(img, v, rgb)
    d = ImageDraw.Draw(img, "RGBA")

    # region grid (1,024 m) with ids on the frame
    if not sat:
        reg = R["meta"]["grid"]["region_m"]
        o = D.origin
        for k in range(0, 26):
            c = o + k * reg
            if -half <= c <= half:
                d.line([v.px(c, -half), v.px(c, half)], fill=(60, 60, 60, 40), width=ss)
                d.line([v.px(-half, c), v.px(half, c)], fill=(60, 60, 60, 40), width=ss)
            if k < 25 and k % 2 == 0:
                cx = o + (k + 0.5) * reg
                if -half < cx < half:
                    text(d, (v.px(cx, half)[0], v.px(cx, half)[1] - 10 * ss), f"{k:02d}", 9 * ss, fill=(90, 90, 90), hw=0)
                    text(d, (v.px(-half, cx)[0] - 14 * ss, v.px(-half, cx)[1]), f"{k:02d}", 9 * ss, fill=(90, 90, 90), hw=0)

    # rivers and lakes
    for rv in R["rivers"]:
        hw = np.asarray(rv["half_widths"])
        P = rv["points"]
        for i in range(0, len(P) - 1, 1):
            wpx = max(1.2 * ss, v.m(2 * hw[i]) * (1 if sat else 1.0), (1.0 + 2.0 * i / len(P)) * ss)
            d.line([v.px(*P[i]), v.px(*P[i + 1])], fill=(60, 110, 140) if sat else (70, 140, 190), width=int(wpx))
    for lk in R["lakes"]:
        d.polygon(v.pts(lk["polygon"]), fill=(40, 84, 96) if sat else CARTO["fresh_water"], outline=None if sat else (70, 140, 190))
    for dm in R["dams"]:
        x, y = v.px(*dm["at"])
        L = v.m(dm["length_m"]) / 2 + 2 * ss
        d.line([(x - L, y), (x + L, y)], fill=(230, 230, 230) if sat else (60, 60, 60), width=4 * ss)
    for isl in R["islands"]:
        pass  # islands are already land in the rasters
    for rf in R["reefs"]:
        d.polygon(v.pts(rf["polygon"]), outline=(120, 200, 200) if sat else (40, 120, 140), fill=(70, 150, 160, 90) if sat else (120, 190, 200, 120))

    # country borders (land) and maritime boundaries
    if not sat:
        for b in R["borders"]:
            line(d, v, b["points"], (255, 255, 255, 200), 7 * ss)
            dashed(d, v, b["points"], (150, 40, 60), 2.6 * ss, 14 * ss, 7 * ss)
            if b.get("maritime"):
                dashed(d, v, b["maritime"], (150, 40, 60, 160), 1.6 * ss, 6 * ss, 6 * ss)

    # settlements: urban footprint
    for s in R["settlements"]:
        r = v.m(s["radius_m"])
        x, y = v.px(*s["centre"])
        if sat:
            d.ellipse([x - r, y - r, x + r, y + r], fill=(150, 140, 128, 120))
        else:
            d.ellipse([x - r, y - r, x + r, y + r], fill=(205, 170, 150, 120), outline=(150, 100, 80, 160), width=ss)

    # roads and railways
    roads = [r for r in R["roads"] if r["scope"] == "world" or r["class"] in ("expressway", "arterial")]
    order = ["lane", "street", "collector", "restricted", "mountain", "regional", "arterial", "highway", "expressway"]
    roads.sort(key=lambda r: order.index(r["class"]) if r["class"] in order else 0)
    for r in roads:
        cas, fil, wpx = ROAD_STYLE.get(r["class"], ROAD_STYLE["collector"])
        if sat:
            line(d, v, r["points"], (70, 70, 70), max(ss, wpx * 0.45 * ss))
        else:
            line(d, v, r["points"], cas, (wpx + 1.6) * ss)
    if not sat:
        for r in roads:
            cas, fil, wpx = ROAD_STYLE.get(r["class"], ROAD_STYLE["collector"])
            line(d, v, r["points"], fil, wpx * ss)
            for st in r.get("structures", []):
                seg = sub_polyline(r["points"], st["from"], st["to"])
                if st["kind"] == "tunnel":
                    line(d, v, seg, (250, 248, 243), (wpx + 1.6) * ss)
                    dashed(d, v, seg, cas, 1.2 * ss, 5 * ss, 4 * ss)
                elif st["kind"] == "viaduct":
                    line(d, v, seg, (60, 60, 60), (wpx + 3) * ss)
                    line(d, v, seg, fil, wpx * ss)
    for r in R["rails"]:
        if sat:
            line(d, v, r["points"], (100, 92, 84), 1.2 * ss)
            continue
        line(d, v, r["points"], (40, 40, 40), 3.4 * ss)
        dashed(d, v, r["points"], (255, 255, 255), 1.6 * ss, 8 * ss, 8 * ss)
        for st in r.get("structures", []):
            if st["kind"] == "tunnel":
                seg = sub_polyline(r["points"], st["from"], st["to"])
                line(d, v, seg, (250, 248, 243), 3.6 * ss)
                dashed(d, v, seg, (40, 40, 40), 1.2 * ss, 4 * ss, 4 * ss)
    # Kesar ring road
    ring = R["kesar"]["ring"]
    if not sat:
        for t in R["transit"]:
            dashed(d, v, t["points"], (40, 90, 160, 200), 1.6 * ss, 5 * ss, 4 * ss)

    # bridges, border posts, landmarks
    if not sat:
        for b in R["bridges"]:
            x, y = v.px(*b["at"])
            d.rectangle([x - 4 * ss, y - 4 * ss, x + 4 * ss, y + 4 * ss], fill=(255, 255, 255), outline=(30, 30, 30), width=ss)
        for xg in R["border_crossings"]:
            x, y = v.px(*xg["at"])
            d.polygon([(x, y - 7 * ss), (x + 7 * ss, y), (x, y + 7 * ss), (x - 7 * ss, y)], fill=(150, 40, 60), outline=(255, 255, 255))
        for lm in R["landmarks"]:
            x, y = v.px(*lm["at"])
            d.ellipse([x - 5 * ss, y - 5 * ss, x + 5 * ss, y + 5 * ss], fill=(255, 255, 255), outline=(90, 40, 120), width=2 * ss)
            d.ellipse([x - 2 * ss, y - 2 * ss, x + 2 * ss, y + 2 * ss], fill=(90, 40, 120))
            text(d, (x + 9 * ss, y), lm["name"], 10.5 * ss, fill=(80, 30, 110), anchor="lm", serif=True)
        for rl in R["relief"]:
            if rl.get("kind") == "ridge" and rl.get("points"):
                P = rl["points"]
                mid = P[len(P) // 2]
                text(d, v.px(*mid), rl["name"].upper(), 15 * ss, fill=(110, 90, 70), halo=(250, 248, 243), serif=True, hw=2 * ss)

    # settlement markers and labels
    if bare:
        img.convert("RGB").resize((img.width // ss, img.height // ss), Image.LANCZOS).save(path, quality=82)
        return
    for s in R["settlements"]:
        x, y = v.px(*s["centre"])
        rank = s["rank"]
        if rank == "capital":
            rr = 9 * ss
            d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=(255, 255, 255), outline=(20, 20, 20), width=3 * ss)
            d.ellipse([x - rr / 2.2, y - rr / 2.2, x + rr / 2.2, y + rr / 2.2], fill=(20, 20, 20))
            size = 22
        elif rank == "city":
            rr = 7 * ss
            d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=(20, 20, 20), outline=(255, 255, 255), width=2 * ss)
            size = 19
        else:
            rr = 4.5 * ss
            d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=(255, 255, 255), outline=(20, 20, 20), width=2 * ss)
            size = 13
        if s.get("start"):
            d.ellipse([x - 16 * ss, y - 16 * ss, x + 16 * ss, y + 16 * ss], outline=(210, 120, 20), width=3 * ss)
        col = (245, 245, 245) if sat else (20, 20, 20)
        halo = (20, 20, 20) if sat else (255, 255, 255)
        text(d, (x, y - rr - (size * 0.75) * ss), s["name"], size * ss, fill=col, halo=halo, bold=rank != "village")

    # country names and sea names
    if not sat:
        lab = {"country.sura": (-7200, -1500), "country.veyra": (7200, 8200), "country.namar": (6200, -5600)}
        for c in R["countries"]:
            if c["key"] in lab:
                text(d, v.px(*lab[c["key"]]), c["name"].upper(), 40 * ss, fill=(*COUNTRY_TINT[c["key"]], 255),
                     halo=(255, 255, 255), bold=True, hw=3 * ss)
        text(d, v.px(4600, -11200), "GULF OF MIRA", 24 * ss, fill=(40, 90, 130), halo=(156, 195, 217), serif=True, hw=2 * ss)
    else:
        text(d, v.px(4600, -11200), "Gulf of Mira", 20 * ss, fill=(200, 220, 230), halo=(20, 40, 60), serif=True)
        for rv in R["rivers"]:
            P = rv["points"]
            mid = P[int(len(P) * 0.6)]
            text(d, v.px(mid[0] + 500, mid[1]), rv["name"], 13 * ss, fill=(190, 215, 230), halo=(20, 40, 60), serif=True)

    # titles and frame
    clear_margins(d, v, (20, 22, 26) if sat else (250, 248, 243))
    if sat:
        text(d, (16 * ss, 26 * ss), "Vara Basin, year ~2300: satellite-style preview", 24 * ss, fill=(240, 240, 240),
             halo=(20, 22, 26), bold=True, anchor="lm")
        text(d, (16 * ss, 54 * ss), "25 x 25 km, 32 m terrain samples; drawn from WorldPlan/layers (M4 planning preview, not final art)",
             13 * ss, fill=(190, 190, 190), halo=(20, 22, 26), anchor="lm")
        scale_bar(d, v, (v.w - 5000 / v.mpp - 60) * ss, (v.mt + v.hgt - 40) * ss, 5000, ss, dark=True)
        north_arrow(d, (v.w - 40) * ss, (v.mt + 60) * ss, ss, dark=True)
    else:
        text(d, (v.ml * ss, 32 * ss), "Vara Basin: world map (M4 plan)", 30 * ss, bold=True, anchor="lm", hw=0)
        text(d, (v.ml * ss, 66 * ss), "Three countries, nine cities, nine villages; 25 x 25 km; basin metres, x east, z north; "
             "grid lines every 1,024 m region (ids on the frame)", 14 * ss, anchor="lm", hw=0, fill=(70, 70, 70))
        d.rectangle([v.ml * ss, v.mt * ss, (v.ml + v.w) * ss, (v.mt + v.hgt) * ss], outline=(40, 40, 40), width=2 * ss)
        scale_bar(d, v, (v.ml + 20) * ss, (v.mt + v.hgt + 22) * ss, 5000, ss)
        north_arrow(d, (v.ml + v.w - 30) * ss, (v.mt + 50) * ss, ss)
        lx = (v.ml + v.w + 30) * ss
        items = [("head", None, "Countries")]
        for c in R["countries"]:
            items.append(("box", COUNTRY_TINT[c["key"]], f"{c['name']} ({c['land_km2']:.0f} km2 land)"))
        items += [("dash", (150, 40, 60), "Land border"), ("dot", (150, 40, 60), "Border post (diamond)"),
                  ("head", None, "Settlements"), ("dot", (20, 20, 20), "Capital (ringed), city, village"),
                  ("dot", (210, 120, 20), "Kesar: start city (orange ring)"),
                  ("head", None, "Transport")]
        for cls in ("expressway", "highway", "arterial", "regional", "mountain", "restricted"):
            items.append(("line", ROAD_STYLE[cls][1], cls.capitalize()))
        items += [("line", (40, 40, 40), "Railway"), ("dash", (120, 110, 90), "Tunnel (dashed)"),
                  ("line", (60, 60, 60), "Viaduct (dark casing)"), ("box", (255, 255, 255), "Named bridge"),
                  ("dash", (40, 90, 160), "Ferry / cable car"),
                  ("head", None, "Land cover")]
        for b in ("desert", "dunes", "salt", "scrub", "steppe", "farmland", "pine_forest", "woodland", "wetland", "rock", "snow", "urban"):
            items.append(("box", CARTO[b], b.replace("_", " ").capitalize()))
        items += [("box", CARTO["sea"], "Sea, lakes, rivers"), ("dot", (90, 40, 120), "Landmark"),
                  ("line", (150, 150, 150), "Contours every 100 m")]
        legend(d, lx, (v.mt + 10) * ss, items, ss, size=13, title="Legend")
    finish(img, v, path)


# ---------------------------------------------------------------- B. Kesar plan
def kesar_bounds(R):
    c = R["kesar"]["ring"]["centre"]
    h = 3700
    return c[0] - h - 300, c[1] - h, c[0] + h + 900, c[1] + h


def draw_road_set(d, v, roads, carto=True, min_px=1.0):
    order = ["lane", "street", "collector", "restricted", "mountain", "regional", "arterial", "highway", "expressway"]
    roads = sorted(roads, key=lambda r: order.index(r["class"]) if r["class"] in order else 0)
    widths = {"expressway": 34, "highway": 26, "arterial": 22, "regional": 12, "collector": 14, "mountain": 9,
              "restricted": 9, "street": 10, "lane": 6}
    for pas in (0, 1):
        for r in roads:
            cas, fil, _ = ROAD_STYLE.get(r["class"], ROAD_STYLE["collector"])
            wm = max(v.m(widths.get(r["class"], 10)), min_px * v.ss)
            if pas == 0:
                line(d, v, r["points"], cas if carto else (52, 52, 54), wm + (2 * v.ss if carto else 0.6 * v.ss))
            elif carto:
                line(d, v, r["points"], fil, wm)
            else:
                line(d, v, r["points"], (88, 88, 90), wm * 0.82)
    if not carto:
        return
    for r in roads:
        cas, fil, _ = ROAD_STYLE.get(r["class"], ROAD_STYLE["collector"])
        wm = max(v.m(widths.get(r["class"], 10)), min_px * v.ss)
        for st in r.get("structures", []):
            seg = sub_polyline(r["points"], st["from"], st["to"])
            if st["kind"] == "tunnel":
                dashed(d, v, seg, cas, 1.4 * v.ss, 6 * v.ss, 5 * v.ss)
            elif st["kind"] in ("viaduct", "bridge"):
                line(d, v, seg, (50, 50, 50), wm + 4 * v.ss)
                line(d, v, seg, fil, wm)


def render_kesar(D, path):
    R = D.R
    K = R["kesar"]
    ss = 2
    x0, z0, x1, z1 = kesar_bounds(R)
    v = View(x0, z0, x1, z1, 2600, ss, (40, 90, 470, 70))
    D.mpp_hint = v.mpp
    img, d = new_canvas(v)
    X, Z = v.grid()
    shade = hillshade(D, X, Z, exaggerate=3.0)
    water = D.sample(np.nan_to_num(D.water, nan=-999), X, Z, nearest=True) > -900
    rgb = biome_rgb(D, X, Z, CARTO) * 0.7 + 255 * 0.3
    rgb = rgb * (0.72 + 0.36 * shade[..., None])
    hgt = D.sample(D.h, X, Z)
    band = np.floor(hgt / 10)
    edge = (np.abs(np.diff(band, axis=1, prepend=band[:, :1])) + np.abs(np.diff(band, axis=0, prepend=band[:1, :]))) > 0
    rgb = np.where((edge & ~water)[..., None], rgb * 0.9, rgb)
    rgb = np.where(water[..., None], np.array(CARTO["fresh_water"], dtype=float), rgb)
    paste_raster(img, v, rgb)
    d = ImageDraw.Draw(img, "RGBA")

    # districts
    for ds in K["districts"]:
        col = USE_COL.get(ds["use"], (220, 220, 220))
        P = v.pts(ds["polygon"])
        if ds["use"] == "reserve":
            d.polygon(P, fill=(250, 250, 240, 150), outline=(120, 120, 100))
            bx0 = min(p[0] for p in P)
            bx1 = max(p[0] for p in P)
            by0 = min(p[1] for p in P)
            by1 = max(p[1] for p in P)
            mask = Image.new("L", img.size, 0)
            ImageDraw.Draw(mask).polygon(P, fill=255)
            hatch = Image.new("RGBA", img.size, (0, 0, 0, 0))
            hd = ImageDraw.Draw(hatch)
            k = bx0 - (by1 - by0)
            while k < bx1:
                hd.line([(k, by1), (k + (by1 - by0), by0)], fill=(120, 120, 100, 150), width=ss)
                k += 14 * ss
            img.paste(hatch, (0, 0), Image.composite(hatch, Image.new("RGBA", img.size, (0, 0, 0, 0)), mask))
            d = ImageDraw.Draw(img, "RGBA")
        else:
            d.polygon(P, fill=(*col, 150), outline=(*[int(c * 0.6) for c in col], 255))
            d.line(P + [P[0]], fill=(*[int(c * 0.6) for c in col], 255), width=2 * ss)
    for rn in K["ruins"]:
        if rn["kind"] == "area":
            d.polygon(v.pts(rn["polygon"]), fill=(140, 120, 110, 120), outline=(90, 70, 60))
        else:
            dashed(d, v, rn["points"], (110, 80, 70), 5 * ss, 10 * ss, 8 * ss)

    # rivers + lakes over districts
    for rv in R["rivers"]:
        P = rv["points"]
        hw = rv["half_widths"]
        for i in range(len(P) - 1):
            d.line([v.px(*P[i]), v.px(*P[i + 1])], fill=(110, 165, 205), width=int(max(2 * ss, v.m(2 * hw[i]))))
    for lk in R["lakes"]:
        d.polygon(v.pts(lk["polygon"]), fill=(110, 165, 205))

    # roads (world + Kesar + neighbourhood streets), rail
    roads = list(R["roads"]) + [dict(s, structures=[]) for s in R["neighbourhood"]["streets"]]
    draw_road_set(d, v, roads, carto=True, min_px=1.2)
    for r in R["rails"]:
        line(d, v, r["points"], (40, 40, 40), 4 * ss)
        dashed(d, v, r["points"], (255, 255, 255), 2 * ss, 9 * ss, 9 * ss)
    # transit
    tcol = {"brt": (200, 40, 40), "bus": (40, 110, 200), "tram": (30, 150, 100), "ring bus": (150, 60, 170)}
    for t in K["transit"]:
        col = tcol.get(t["mode"], (40, 40, 160))
        for s in t.get("stops", []):
            x, y = v.px(*s)
            d.ellipse([x - 3.5 * ss, y - 3.5 * ss, x + 3.5 * ss, y + 3.5 * ss], fill=(255, 255, 255), outline=col, width=2 * ss)

    # bridges and grade separations
    for b in R["bridges"]:
        x, y = v.px(*b["at"])
        if x0 < b["at"][0] < x1 and z0 < b["at"][1] < z1:
            d.rectangle([x - 6 * ss, y - 6 * ss, x + 6 * ss, y + 6 * ss], fill=(255, 255, 255), outline=(20, 20, 20), width=2 * ss)
            text(d, (x + 10 * ss, y + 14 * ss), b["name"], 11 * ss, anchor="lm")
    gsym = {"flyover": "F", "underpass": "U", "interchange": "I"}
    for g in R["grade_separations"]:
        x, y = v.px(*g["at"])
        d.ellipse([x - 9 * ss, y - 9 * ss, x + 9 * ss, y + 9 * ss], fill=(40, 40, 40), outline=(255, 255, 255), width=2 * ss)
        text(d, (x, y), gsym.get(g["kind"], "G"), 10 * ss, fill=(255, 255, 255), halo=(40, 40, 40), bold=True, hw=0)
    for jn in K["ring"]["interchanges"]:
        x, y = v.px(*jn["at"])
        d.ellipse([x - 11 * ss, y - 11 * ss, x + 11 * ss, y + 11 * ss], outline=(120, 60, 20), width=3 * ss)
        text(d, (x, y + 22 * ss), jn["name"], 11 * ss, fill=(120, 60, 20), bold=True)

    # neighbourhood box with its tiles
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    d.rectangle([*v.px(ox, oz + S), *v.px(ox + S, oz)], outline=(210, 90, 0), width=4 * ss)
    for k in (1, 2):
        d.line([v.px(ox + 256 * k, oz), v.px(ox + 256 * k, oz + S)], fill=(210, 90, 0, 140), width=ss)
        d.line([v.px(ox, oz + 256 * k), v.px(ox + S, oz + 256 * k)], fill=(210, 90, 0, 140), width=ss)
    text(d, v.px(ox + S / 2, oz + S + 70), "FIRST PLAYABLE (768 m)", 14 * ss, fill=(190, 80, 0), bold=True)

    # places
    psym = {"hospital": "+", "school": "S", "playground": "P", "mall": "M", "temple": "T", "rail station": "R",
            "bus depot": "B", "park": "*", "solar yard": "E", "utility": "W"}
    for p in K["places"]:
        x, y = v.px(*p["at"])
        d.rectangle([x - 10 * ss, y - 10 * ss, x + 10 * ss, y + 10 * ss], fill=(255, 255, 255), outline=(20, 60, 120), width=2 * ss)
        text(d, (x, y), psym.get(p["kind"], "o"), 12 * ss, fill=(20, 60, 120), bold=True, hw=0)
        text(d, (x, y + 22 * ss), p["name"], 11 * ss, fill=(20, 50, 100))
    for s in N["slots"]:
        if s["kind"] in ("stepwell",) or s["key"] in ("slot.k.family-home",):
            x, y = v.px(*s["centre"])
            d.ellipse([x - 6 * ss, y - 6 * ss, x + 6 * ss, y + 6 * ss], fill=(210, 90, 0), outline=(255, 255, 255), width=2 * ss)
            home = "home" in s["key"]
            text(d, (x - 10 * ss, y) if home else (x + 10 * ss, y), "Family home" if home else "Old Stepwell", 12 * ss,
                 fill=(160, 60, 0), bold=True, anchor="rm" if home else "lm")

    # district labels
    for ds in K["districts"]:
        others = [o["polygon"] for o in K["districts"] if o is not ds]
        cx, cz = label_point(ds["polygon"], others)
        name = ds["name"].replace("Old Kesar: ", "").replace("Expansion reserve ", "Reserve ")
        words = name.split(" ")
        lines_, cur = [], ""
        for w_ in words:
            if len(cur) + len(w_) > 18 and cur:
                lines_.append(cur)
                cur = w_
            else:
                cur = (cur + " " + w_).strip()
        lines_.append(cur)
        x, y = v.px(cx, cz)
        for k, ln in enumerate(lines_):
            text(d, (x, y + (k - (len(lines_) - 1) / 2) * 16 * ss), ln, 13 * ss, fill=(50, 40, 30), bold=True)

    # titles, frame, legend
    clear_margins(d, v, (250, 248, 243))
    ring = K["ring"]
    text(d, (v.ml * ss, 32 * ss), "Kesar: master plan (M4)", 30 * ss, bold=True, anchor="lm", hw=0)
    text(d, (v.ml * ss, 66 * ss), f"Ring road {ring['diameter_m'] / 1000:.1f} km across (cap 6 km, provisional); old city west of the Vara, "
         "modern city east; contours every 10 m", 14 * ss, anchor="lm", hw=0, fill=(70, 70, 70))
    d.rectangle([v.ml * ss, v.mt * ss, (v.ml + v.w) * ss, (v.mt + v.hgt) * ss], outline=(40, 40, 40), width=2 * ss)
    scale_bar(d, v, (v.ml + 20) * ss, (v.mt + v.hgt + 22) * ss, 1000, ss)
    north_arrow(d, (v.ml + v.w - 30) * ss, (v.mt + 50) * ss, ss)
    lx = (v.ml + v.w + 30) * ss
    items = [("head", None, "Districts by use")]
    for u in ("mixed", "residential", "commercial", "civic", "park", "transport", "industrial", "utility"):
        items.append(("box", USE_COL[u], u.capitalize()))
    items += [("hatch", (120, 120, 100), "Future expansion reserve"), ("box", (140, 120, 110), "Ruin (area)"),
              ("dash", (110, 80, 70), "Abandoned flyover / dead metro viaduct"),
              ("head", None, "Roads")]
    for cls in ("expressway", "arterial", "collector", "lane"):
        items.append(("line", ROAD_STYLE[cls][1], {"expressway": "Ring road (expressway)"}.get(cls, cls.capitalize())))
    items += [("line", (40, 40, 40), "Railway"), ("dot", (40, 40, 40), "F flyover, U underpass, I interchange"),
              ("dot", (120, 60, 20), "Ring interchange"), ("box", (255, 255, 255), "Bridge over the Vara"),
              ("head", None, "Public transport stops")]
    for m_, col in tcol.items():
        items.append(("dot", col, m_.upper() if m_ == "brt" else m_.capitalize()))
    items += [("head", None, "Places"), ("box", (255, 255, 255), "+ hospital, S school, P playground, M mall,"),
              ("box", (255, 255, 255), "T temple, R rail station, B bus depot,"),
              ("box", (255, 255, 255), "* park, E solar yard, W water works"),
              ("dot", (210, 90, 0), "Family home and Old Stepwell"),
              ("box", (255, 230, 200), "First playable neighbourhood (orange)")]
    legend(d, lx, (v.mt + 10) * ss, items, ss, size=13, title="Legend")
    finish(img, v, path)


# ---------------------------------------------------------------- C. neighbourhood plan
def nbh_water(D, X, Z):
    """Water for the neighbourhood views: east of the plan's vector river edge inside the box (the edge the ghats
    are placed on), the 32 m raster outside it."""
    N = D.R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    E = np.asarray(N["water_edge"], dtype=float)
    E = E[np.argsort(E[:, 1])]
    edge_x = np.interp(Z, E[:, 1], E[:, 0])
    raster = D.sample(np.nan_to_num(D.water, nan=-999), X, Z, nearest=True) > -900
    inside = (X >= ox) & (X <= ox + S) & (Z >= oz) & (Z <= oz + S)
    return np.where(inside, X > edge_x, raster)


def render_neighbourhood(D, path):
    R = D.R
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    ss = 2
    pad = 24
    v = View(ox - pad, oz - pad, ox + S + pad, oz + S + pad, 3072 * (S + 2 * pad) / S, ss, (40, 100, 560, 80))
    D.mpp_hint = v.mpp
    img, d = new_canvas(v)
    X, Z = v.grid()
    water = nbh_water(D, X, Z)
    base = np.full(X.shape + (3,), (236, 230, 216), dtype=float)
    # walkable surfaces from the 1 m walk raster
    wi = np.clip(np.floor(X - ox).astype(int), 0, D.walk.shape[1] - 1)
    wj = np.clip(np.floor(Z - oz).astype(int), 0, D.walk.shape[0] - 1)
    inside = (X >= ox) & (X < ox + S) & (Z >= oz) & (Z < oz + S)
    walk = (D.walk[wj, wi] > 0) & inside
    base = np.where(walk[..., None], np.array([214, 208, 196], dtype=float), base)
    base = np.where(water[..., None], np.array([150, 196, 222], dtype=float), base)
    base = np.where(~inside[..., None], base * 0.92, base)
    paste_raster(img, v, base)
    d = ImageDraw.Draw(img, "RGBA")

    # open spaces, streets
    for os_ in N["open_spaces"]:
        d.polygon(v.pts(os_["polygon"]), fill=(226, 214, 186), outline=(160, 140, 110))
    for st in N["streets"]:
        d.polygon(v.pts(st["polygon"]), fill=(120, 120, 124) if st["class"] in ("arterial", "collector") else (150, 148, 146))
    for st in N["streets"]:
        line(d, v, st["points"], (255, 255, 255, 150), 0.25 * v.m(1), )
        dashed(d, v, st["points"], (250, 240, 200), 0.6 * ss, v.m(3), v.m(4))
    # crossings
    for cr in N["crossings"]:
        x, y = v.px(*cr["at"])
        st = next(s for s in N["streets"] if s["key"] == cr["street"])
        P = np.asarray(st["points"], dtype=float)
        k = int(np.argmin(np.hypot(P[:, 0] - cr["at"][0], P[:, 1] - cr["at"][1])))
        k2 = min(k + 1, len(P) - 1) if k < len(P) - 1 else k - 1
        dx, dz = P[k2] - P[k]
        L = math.hypot(dx, dz) or 1
        ux, uz = dx / L, dz / L
        half = st["width"] / 2
        for s_ in np.arange(-2, 2.01, 1.0):
            cx_, cz_ = cr["at"][0] + ux * s_, cr["at"][1] + uz * s_
            a = v.px(cx_ - uz * half, cz_ + ux * half)
            b = v.px(cx_ + uz * half, cz_ - ux * half)
            d.line([a, b], fill=(255, 255, 255, 230), width=int(v.m(0.5)))

    # slots
    for s in N["slots"]:
        P = v.pts(s["polygon"])
        col = KIND_COL.get(s["kind"], (200, 200, 200))
        if s.get("interior"):
            d.polygon(P, fill=(238, 228, 204), outline=(196, 160, 112))
        elif s.get("secured"):
            d.polygon(P, fill=(245, 238, 220), outline=(200, 110, 30))
            xs = [p[0] for p in P]
            ys = [p[1] for p in P]
            k = min(xs) - (max(ys) - min(ys))
            while k < max(xs):
                d.line([(max(k, min(xs)), max(ys) - max(0, min(xs) - k)), (min(k + (max(ys) - min(ys)), max(xs)), min(ys) + max(0, k + (max(ys) - min(ys)) - max(xs)))],
                       fill=(200, 110, 30, 110), width=ss)
                k += 10 * ss
            d.line(P + [P[0]], fill=(200, 110, 30), width=2 * ss)
        else:
            d.polygon(P, fill=col, outline=tuple(int(c * 0.55) for c in col))
        for e in s.get("entrances", [])[:3]:
            x, y = v.px(*e)
            d.ellipse([x - 2.2 * ss, y - 2.2 * ss, x + 2.2 * ss, y + 2.2 * ss], fill=(30, 30, 30))
        for acc in s.get("access", []):  # kept-clear access corridor [x0, z0, x1, z1]
            x0_, z0_, x1_, z1_ = acc
            d.rectangle([*v.px(min(x0_, x1_), max(z0_, z1_)), *v.px(max(x0_, x1_), min(z0_, z1_))],
                        fill=(214, 208, 196), outline=(200, 110, 30, 160), width=ss)

    # water edge, ghat promenade
    line(d, v, N["water_edge"], (60, 120, 170), 2 * ss)

    # grid: tiles (256 m) and cells (128 m) with ids
    for k in range(0, 7):
        c = k * 128
        wdt = 3 * ss if k % 2 == 0 else ss
        col = (40, 60, 160, 200) if k % 2 == 0 else (40, 60, 160, 110)
        d.line([v.px(ox + c, oz), v.px(ox + c, oz + S)], fill=col, width=wdt)
        d.line([v.px(ox, oz + c), v.px(ox + S, oz + c)], fill=col, width=wdt)
    for t in N["tiles"]:
        tx, tz = int(t[2:5]), int(t[6:9])
        x0t = D.origin + tx * 256
        z0t = D.origin + tz * 256
        x, y = v.px(x0t + 6, z0t + 256 - 6)
        text(d, (x, y), t, 15 * ss, fill=(30, 40, 140), bold=True, anchor="lt", halo=(255, 255, 255))
    for c in N["cells"]:
        cx, cz = int(c[2:5]), int(c[6:9])
        x, y = v.px(D.origin + cx * 128 + 124, D.origin + cz * 128 + 4)
        text(d, (x, y), c, 10 * ss, fill=(60, 70, 150), anchor="rb", halo=(255, 255, 255))

    # routes
    rcols = [(200, 30, 60), (30, 120, 60), (120, 40, 170), (20, 110, 170), (210, 120, 0), (90, 90, 90)]
    for k, rt in enumerate(N["routes"]):
        if rt.get("points"):
            col = rcols[k % len(rcols)]
            dashed(d, v, rt["points"], (*col, 230), 2.6 * ss, 10 * ss, 5 * ss)

    # labels: fixed and secured slots by name + id; lots by short id
    for s in N["slots"]:
        cx, cz = s["centre"]
        x, y = v.px(cx, cz)
        num = s["id"].split("-")[1].lstrip("0")
        if s.get("fixed") or (s.get("secured") and not s.get("interior")):
            continue
        P = np.asarray(s["polygon"])
        wpx = (P[:, 0].max() - P[:, 0].min()) / v.mpp
        hpx = (P[:, 1].max() - P[:, 1].min()) / v.mpp
        size = 8 if min(wpx, hpx) < 30 else 9
        text(d, (x, y), num, size * ss, fill=(40, 30, 20), halo=(255, 255, 255), hw=ss)
    for s in N["slots"]:
        if not (s.get("fixed") or s.get("secured")) or s.get("interior"):
            continue
        x, y = v.px(*s["centre"])
        label = s["name"]
        if s.get("secured"):
            label = N["placeholder_text"].replace("{name}", s["name"])
        text(d, (x, y - 8 * ss), label, 12 * ss, fill=(20, 20, 20), bold=True, halo=(255, 255, 255), hw=2 * ss)
        text(d, (x, y + 8 * ss), s["id"], 10 * ss, fill=(90, 40, 0), halo=(255, 255, 255), hw=2 * ss)
    for st in N["streets"]:
        P = np.asarray(st["points"])
        mid = P[len(P) // 2] if len(P) > 2 else (P[0] + P[-1]) / 2
        ang = math.degrees(math.atan2(P[-1][1] - P[0][1], P[-1][0] - P[0][0]))
        lab = st["name"]
        f = font(13 * ss, True)
        tw = int(d.textlength(lab, font=f)) + 16 * ss
        tim = Image.new("RGBA", (tw, 24 * ss), (0, 0, 0, 0))
        ImageDraw.Draw(tim).text((tw / 2, 12 * ss), lab, font=f, fill=(255, 255, 255), anchor="mm",
                                 stroke_width=2 * ss, stroke_fill=(60, 60, 60))
        if abs(ang) > 45:
            tim = tim.rotate(90 if ang > 0 else -90, expand=True)
        x, y = v.px(*mid)
        img.paste(tim, (int(x - tim.width / 2), int(y - tim.height / 2)), tim)
    d = ImageDraw.Draw(img, "RGBA")
    text(d, v.px(ox + S - 20, oz + S / 2), "VARA", 24 * ss, fill=(40, 90, 140), halo=(150, 196, 222), serif=True, bold=True)

    # titles and legend
    clear_margins(d, v, (250, 248, 243))
    text(d, (v.ml * ss, 34 * ss), f"{N['name']}: plan with stable slot ids (M4)", 30 * ss, bold=True, anchor="lm", hw=0)
    tiles = ", ".join(N["tiles"][:3]) + " ..."
    text(d, (v.ml * ss, 70 * ss), f"768 x 768 m = 3 x 3 streaming tiles (256 m, thick blue) = 6 x 6 generation cells (128 m, thin); "
         f"origin ({ox:.0f}, {oz:.0f}); {len(N['slots'])} slots; labels are slot ids (SLT-000xxx)",
         14 * ss, anchor="lm", hw=0, fill=(70, 70, 70))
    d.rectangle([v.ml * ss, v.mt * ss, (v.ml + v.w) * ss, (v.mt + v.hgt) * ss], outline=(40, 40, 40), width=2 * ss)
    scale_bar(d, v, (v.ml + 20) * ss, (v.mt + v.hgt + 26) * ss, 100, ss)
    north_arrow(d, (v.ml + v.w - 40) * ss, (v.mt + 60) * ss, ss)
    lx = (v.ml + v.w + 30) * ss
    items = [("head", None, "Slots (WORLD-002: a design in a slot)")]
    seen = []
    for s in N["slots"]:
        if not s.get("secured") and s["kind"] not in seen:
            seen.append(s["kind"])
    n_inf = sum(1 for s in N["slots"] if s.get("interior"))
    for k in seen:
        n = sum(1 for s in N["slots"] if s["kind"] == k and not s.get("secured"))
        items.append(("box", KIND_COL.get(k, (200, 200, 200)), f"{k} ({n})"))
    nsec = sum(1 for s in N["slots"] if s.get("secured") and not s.get("interior"))
    items += [("hatch", (200, 110, 30), f"Reserved, secured: '{{name}} - coming soon' ({nsec})"),
              ("box", (238, 228, 204), f"Block interior plot, reserved for infill ({n_inf})"),
              ("dot", (30, 30, 30), "Entrance (from the design's contract)"),
              ("head", None, "Movement"),
              ("box", (120, 120, 124), "Carriageway (arterial, collector)"), ("box", (150, 148, 146), "Street, lane, pol"),
              ("box", (214, 208, 196), "Walkable: sidewalk, plaza, promenade"),
              ("line", (255, 255, 255), "Crossing (zebra, every <= 150 m)"),
              ("head", None, "Checked walking routes (V18)")]
    for k, rt in enumerate(N["routes"]):
        items.append(("dash", rcols[k % len(rcols)], f"{rt['name']}: {rt.get('length_m', 0):.0f} m"))
    items += [("head", None, "Grid"), ("line", (40, 60, 160), "Tile 256 m (T_xxx_zzz)"),
              ("line", (40, 60, 160, 110), "Cell 128 m (C_xxx_zzz)")]
    y = legend(d, lx, (v.mt + 10) * ss, items, ss, size=13, title="Legend")
    fc = N["frontage_counts"]
    text(d, (lx, y + 14 * ss), "Lots per frontage:", 13 * ss, bold=True, anchor="lm", hw=0)
    y += 34 * ss
    for k, n in fc.items():
        text(d, (lx, y), f"{k}: {n}", 11 * ss, anchor="lm", hw=0, fill=(60, 60, 60))
        y += 16 * ss
    finish(img, v, path)


# ---------------------------------------------------------------- D. satellite previews
STYLE_MASS = {  # illustrative massing per district style: (min, max footprint m, gap m, roof colours, coverage)
    "old_dense": (7, 14, 1.5, [(176, 150, 128), (190, 168, 140), (160, 130, 110), (200, 186, 160)], 0.92),
    "old_mixed": (8, 16, 3, [(180, 160, 135), (196, 178, 150), (170, 150, 130)], 0.75),
    "tenements": (14, 26, 6, [(170, 165, 158), (186, 180, 170), (150, 146, 140)], 0.8),
    "mill": (10, 22, 5, [(150, 140, 130), (130, 122, 114), (170, 160, 148)], 0.55),
    "civic": (20, 45, 14, [(205, 200, 190), (180, 176, 170)], 0.55),
    "villas": (12, 20, 12, [(170, 90, 70), (190, 180, 170), (150, 80, 66)], 0.55),
    "towers": (24, 40, 18, [(120, 140, 160), (150, 165, 180), (190, 196, 200)], 0.7),
    "commercial": (40, 90, 20, [(200, 205, 210), (170, 176, 182)], 0.6),
    "societies": (16, 26, 14, [(215, 205, 190), (200, 190, 175), (225, 220, 210)], 0.7),
    "industrial": (40, 110, 18, [(165, 170, 175), (140, 150, 160), (190, 192, 194), (120, 128, 136)], 0.7),
    "transport": (30, 80, 30, [(180, 180, 180)], 0.35),
    "solar": None, "park": None, "reserve": None,
}


def massing(D, v, d, img, avoid_mask):
    """Deterministic illustrative buildings in each Kesar district (outside the real neighbourhood)."""
    R = D.R
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    rng = np.random.default_rng(230012)
    am = np.asarray(avoid_mask)
    for ds in R["kesar"]["districts"]:
        st = STYLE_MASS.get(ds["style"])
        P = np.asarray(ds["polygon"], dtype=float)
        if ds["style"] == "solar":
            xmin, zmin = P.min(axis=0)
            xmax, zmax = P.max(axis=0)
            z = zmin + 10
            while z < zmax - 10:
                x = xmin + 10
                while x < xmax - 10:
                    if C.point_in_polygon((x, z), P.tolist()):
                        d.rectangle([*v.px(x, z + 4), *v.px(x + 40, z)], fill=(36, 48, 78))
                    x += 44
                z += 9
            continue
        if ds["style"] == "park":
            for _ in range(int(ds["area_km2"] * 2500)):
                x = rng.uniform(P[:, 0].min(), P[:, 0].max())
                z = rng.uniform(P[:, 1].min(), P[:, 1].max())
                if C.point_in_polygon((x, z), P.tolist()):
                    r = rng.uniform(3, 7)
                    cx, cy = v.px(x, z)
                    if 0 <= int(cx) < am.shape[1] and 0 <= int(cy) < am.shape[0] and am[int(cy), int(cx)] == 0:
                        d.ellipse([cx - v.m(r), cy - v.m(r), cx + v.m(r), cy + v.m(r)], fill=(54, 80, 44))
            continue
        if st is None:
            continue
        lo, hi, gap, roofs, cover = st
        xmin, zmin = P.min(axis=0)
        xmax, zmax = P.max(axis=0)
        z = zmin
        while z < zmax:
            rowh = rng.uniform(lo, hi)
            x = xmin
            while x < xmax:
                w = rng.uniform(lo, hi)
                h = rowh * rng.uniform(0.7, 1.0)
                cx, cz = x + w / 2, z + h / 2
                if (rng.random() < cover and C.point_in_polygon((cx, cz), P.tolist())
                        and not (ox - 4 < cx < ox + S + 4 and oz - 4 < cz < oz + S + 4)):
                    px_, py_ = v.px(cx, cz)
                    ok = True
                    for (qx, qz) in ((x, z), (x + w, z), (x, z + h), (x + w, z + h), (cx, cz)):
                        a, b = v.px(qx, qz)
                        if not (0 <= int(a) < am.shape[1] and 0 <= int(b) < am.shape[0]) or am[int(b), int(a)]:
                            ok = False
                            break
                    if ok:
                        col = roofs[rng.integers(len(roofs))]
                        jit = rng.uniform(-10, 10)
                        col = tuple(int(np.clip(c + jit, 0, 255)) for c in col)
                        sh = v.m(min(6, 0.25 * w))
                        d.rectangle([*v.px(x + 1, z + h - 1), *v.px(x + w, z)], fill=(30, 28, 26, 110))
                        a = v.px(x, z + h)
                        b = v.px(x + w - 1, z + 1)
                        d.rectangle([a[0] - sh * 0.4, a[1] - sh * 0.4, b[0] - sh * 0.4, b[1] - sh * 0.4], fill=col,
                                    outline=tuple(int(c * 0.8) for c in col))
                x += w + gap
            z += rowh + gap


def render_sat_kesar(D, path, px=3072, bare=False):
    R = D.R
    ss = 1
    x0, z0, x1, z1 = kesar_bounds(R)
    v = View(x0, z0, x1, z1, px, ss, (0, 0, 0, 0) if bare else (0, 60, 0, 0))
    D.mpp_hint = v.mpp
    img, d = new_canvas(v, (20, 22, 26))
    X, Z = v.grid()
    shade = hillshade(D, X, Z, exaggerate=2.0)
    water = D.sample(np.nan_to_num(D.water, nan=-999), X, Z, nearest=True) > -900
    rgb = biome_rgb(D, X, Z, SAT)
    tex = C.value_noise(X, Z, 90, 3) * 0.07 + C.value_noise(X, Z, 25, 4) * 0.05 + C.value_noise(X, Z, 8, 5) * 0.03
    rgb = rgb * (1 + tex[..., None]) * (0.55 + 0.6 * shade[..., None])
    # farmland patchwork
    fb = D.biome_names.index("farmland")
    bi = D.sample(D.biome, X, Z, nearest=True)
    fx = np.floor((X + 37) / 140) + np.floor((Z + 11) / 95) * 7.31
    fv = (np.sin(fx * 12.9898) * 43758.5453) % 1.0
    patch = np.stack([118 + 40 * fv, 128 + 20 * fv, 70 + 30 * (1 - fv)], -1) * (0.6 + 0.5 * shade[..., None])
    rgb = np.where((bi == fb)[..., None], patch, rgb)
    rgb = np.where(water[..., None], np.array([46, 88, 96], dtype=float) * (1 + tex[..., None] * 0.5), rgb)
    paste_raster(img, v, rgb)
    d = ImageDraw.Draw(img, "RGBA")
    # ground of the urban districts (dusty, paved)
    for ds in R["kesar"]["districts"]:
        if ds["style"] in ("park", "reserve"):
            continue
        tone = (150, 140, 126, 120) if ds["era"] != "modern" else (140, 140, 138, 110)
        d.polygon(v.pts(ds["polygon"]), fill=tone)
    for rn in R["kesar"]["ruins"]:
        if rn["kind"] == "area":
            d.polygon(v.pts(rn["polygon"]), fill=(110, 100, 90, 140))
    # avoid mask (roads, water, neighbourhood, rail) for illustrative massing
    mask = Image.new("L", img.size, 0)
    md = ImageDraw.Draw(mask)
    roads = list(R["roads"]) + [dict(s, structures=[]) for s in R["neighbourhood"]["streets"]]
    widths = {"expressway": 40, "highway": 30, "arterial": 28, "regional": 16, "collector": 20, "mountain": 12,
              "restricted": 12, "street": 14, "lane": 10}
    for r in roads:
        md.line(v.pts(r["points"]), fill=255, width=max(2, int(v.m(widths.get(r["class"], 12)))))
    for r in R["rails"]:
        md.line(v.pts(r["points"]), fill=255, width=max(2, int(v.m(22))))
    wm = Image.fromarray((water * 255).astype(np.uint8)).resize((v.w * ss, v.hgt * ss))
    mask.paste(255, (v.ml * ss, v.mt * ss), wm)
    massing(D, v, d, img, mask)
    # rivers/lakes again on top (clean banks), roads, rails
    for lk in R["lakes"]:
        d.polygon(v.pts(lk["polygon"]), fill=(46, 88, 96))
    draw_road_set(d, v, roads, carto=False, min_px=1.0)
    for r in R["rails"]:
        line(d, v, r["points"], (96, 84, 72), max(2, v.m(8)))
        line(d, v, r["points"], (140, 130, 118), max(1, v.m(3)))
    for b in R["bridges"]:
        pass
    if bare:
        img.save(path, quality=82)
        return
    # the real neighbourhood (slots as roofs)
    draw_nbh_roofs(D, v, d, detail=False)
    text(d, (14, 24), "Kesar: satellite-style preview", 22, fill=(240, 240, 240), halo=(20, 22, 26), bold=True, anchor="lm")
    text(d, (14, 48), "Same data as the master plan. Buildings outside the orange box are illustrative massing (not slots); "
         "inside it they are the real slot footprints.", 12, fill=(190, 190, 190), halo=(20, 22, 26), anchor="lm")
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    d.rectangle([*v.px(ox, oz + 768), *v.px(ox + 768, oz)], outline=(230, 120, 20), width=2)
    scale_bar(d, v, (v.w - 1000 / v.mpp - 60), (v.mt + v.hgt - 36), 1000, 1, dark=True)
    north_arrow(d, v.w - 40, v.mt + 60, 1, dark=True)
    img.save(path, optimize=True)


def draw_nbh_roofs(D, v, d, detail=True):
    N = D.R["neighbourhood"]
    rng = np.random.default_rng(7)
    roof = {
        "shop-house": [(176, 120, 96), (190, 140, 110), (160, 110, 90), (205, 190, 170)],
        "arcade": [(170, 110, 90), (150, 100, 84)], "house": [(196, 170, 140), (210, 190, 160), (180, 150, 120)],
        "row-houses": [(186, 160, 130), (170, 140, 112)], "pol-house": [(160, 104, 80), (176, 120, 90), (150, 96, 76)],
        "chawl": [(150, 146, 138), (165, 160, 150)], "bungalow": [(180, 90, 70), (200, 190, 175)],
        "police station": [(200, 205, 210)],
    }
    for s in N["slots"]:
        P = s["polygon"]
        if s.get("interior"):
            d.polygon(v.pts(P), fill=(168, 150, 120) if detail else (160, 146, 122))
            if detail:
                d.line(v.pts(P + [P[0]]), fill=(140, 120, 96), width=1)
            continue
        if s.get("secured"):
            kind = s["kind"]
            fill = {"ghat": (176, 160, 130), "stepwell": (120, 110, 96), "playground": (120, 140, 80),
                    "parking": (110, 110, 110), "ruin": (110, 100, 90)}.get(kind, (168, 156, 136))
            d.polygon(v.pts(P), fill=fill, outline=(220, 140, 40) if detail else None)
            if kind == "stepwell" and detail:
                A = np.asarray(P)
                for k in range(1, 6):
                    t = k / 6
                    c = A.mean(axis=0)
                    Q = (c + (A - c) * (1 - t * 0.8)).tolist()
                    d.polygon(v.pts(Q), outline=(80, 70, 60))
            continue
        cols = roof.get(s["kind"], [(180, 170, 160)])
        col = cols[rng.integers(len(cols))]
        jit = rng.uniform(-12, 12)
        col = tuple(int(np.clip(c + jit, 0, 255)) for c in col)
        A = np.asarray(P, dtype=float)
        sh = 3.0 if detail else 2.0
        d.polygon(v.pts((A + [sh * 0.7, -sh * 0.7]).tolist()), fill=(28, 26, 24, 120))
        d.polygon(v.pts(P), fill=col, outline=tuple(int(c * 0.78) for c in col))
        if detail:
            # roof detail: water tank or solar panel, parapet line
            c = A.mean(axis=0)
            if rng.random() < 0.45:
                r = 0.9
                x, y = v.px(*c)
                d.ellipse([x - v.m(r), y - v.m(r), x + v.m(r), y + v.m(r)], fill=(40, 40, 44))
            elif rng.random() < 0.4:
                d.rectangle([*v.px(c[0] - 1.6, c[1] + 1), *v.px(c[0] + 1.6, c[1] - 1)], fill=(40, 52, 84))


def render_sat_nbh(D, path, px=3072, bare=False):
    R = D.R
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    ss = 1
    v = View(ox, oz, ox + S, oz + S, px, ss, (0, 0, 0, 0) if bare else (0, 60, 0, 0))
    D.mpp_hint = 1.0
    img, d = new_canvas(v, (20, 22, 26))
    X, Z = v.grid()
    shade = hillshade(D, X, Z, exaggerate=1.0)
    water = nbh_water(D, X, Z)
    tex = C.value_noise(X, Z, 12, 3) * 0.06 + C.value_noise(X, Z, 3, 4) * 0.05 + C.value_noise(X, Z, 0.8, 5) * 0.04
    rgb = np.full(X.shape + (3,), (178, 160, 132), dtype=float) * (1 + tex[..., None])
    wi = np.clip(np.floor(X - ox).astype(int), 0, D.walk.shape[1] - 1)
    wj = np.clip(np.floor(Z - oz).astype(int), 0, D.walk.shape[0] - 1)
    walk = D.walk[wj, wi] > 0
    rgb = np.where(walk[..., None], np.array([168, 160, 150], dtype=float) * (1 + tex[..., None] * 0.6), rgb)
    wtex = C.value_noise(X, Z, 20, 9) * 0.08
    rgb = np.where(water[..., None], np.array([56, 92, 92], dtype=float) * (1 + wtex[..., None]), rgb)
    rgb = rgb * (0.9 + 0.15 * shade[..., None])
    paste_raster(img, v, rgb)
    d = ImageDraw.Draw(img, "RGBA")
    for os_ in N["open_spaces"]:
        d.polygon(v.pts(os_["polygon"]), fill=(186, 170, 140))
    for st in N["streets"]:
        col = (74, 74, 76) if st["class"] in ("arterial", "collector") else (112, 106, 100)
        d.polygon(v.pts(st["polygon"]), fill=col)
        if st["class"] in ("arterial", "collector"):
            dashed(d, v, st["points"], (220, 210, 170), max(1, v.m(0.15)), v.m(3), v.m(5))
    for cr in N["crossings"]:
        st = next(s for s in N["streets"] if s["key"] == cr["street"])
        P = np.asarray(st["points"], dtype=float)
        k = int(np.argmin(np.hypot(P[:, 0] - cr["at"][0], P[:, 1] - cr["at"][1])))
        k2 = k + 1 if k < len(P) - 1 else k - 1
        dx, dz = P[k2] - P[k]
        L = math.hypot(dx, dz) or 1
        ux, uz = dx / L, dz / L
        half = st["width"] / 2
        for s_ in np.arange(-1.6, 1.61, 0.8):
            cx_, cz_ = cr["at"][0] + ux * s_, cr["at"][1] + uz * s_
            d.line([v.px(cx_ - uz * half, cz_ + ux * half), v.px(cx_ + uz * half, cz_ - ux * half)],
                   fill=(230, 230, 224), width=max(1, int(v.m(0.45))))
    # trees along the promenade and in the chowk
    rng = np.random.default_rng(5)
    for os_ in N["open_spaces"]:
        A = np.asarray(os_["polygon"])
        for _ in range(60):
            x = rng.uniform(A[:, 0].min(), A[:, 0].max())
            z = rng.uniform(A[:, 1].min(), A[:, 1].max())
            if C.point_in_polygon((x, z), A.tolist()):
                r = rng.uniform(2, 4)
                cx, cy = v.px(x, z)
                d.ellipse([cx - v.m(r), cy - v.m(r), cx + v.m(r), cy + v.m(r)], fill=(56, 78, 44, 220))
    if bare:
        img.save(path, quality=82)
        return
    draw_nbh_roofs(D, v, d, detail=True)
    for s in N["slots"]:
        if s.get("secured") and not s.get("interior"):
            x, y = v.px(*s["centre"])
            text(d, (x, y), N["placeholder_text"].replace("{name}", s["name"]), 13, fill=(255, 236, 200), halo=(40, 30, 20), bold=True)
    text(d, (14, 24), f"{N['name']}: satellite-style preview (0.25 m per pixel)", 22, fill=(240, 240, 240),
         halo=(20, 22, 26), bold=True, anchor="lm")
    text(d, (14, 48), "Every building is a real slot footprint from the plan; reserved slots show their 'coming soon' sign "
         "(WORLD-004). Roof colours and details are illustrative.", 12, fill=(190, 190, 190), halo=(20, 22, 26), anchor="lm")
    scale_bar(d, v, v.w - 100 / v.mpp - 60, v.mt + v.hgt - 36, 100, 1, dark=True)
    north_arrow(d, v.w - 40, v.mt + 60, 1, dark=True)
    img.save(path, optimize=True)


def main(which=None):
    D = Data()
    out = C.OUT
    jobs = {
        "world": lambda: render_world(D, out / "A_world_map.png"),
        "kesar": lambda: render_kesar(D, out / "B_kesar_plan.png"),
        "nbh": lambda: render_neighbourhood(D, out / "C_neighbourhood_plan.png"),
        "sat_world": lambda: render_world(D, out / "D1_world_satellite.png", sat=True, px=2048),
        "sat_kesar": lambda: render_sat_kesar(D, out / "D2_kesar_satellite.png"),
        "sat_nbh": lambda: render_sat_nbh(D, out / "D3_neighbourhood_satellite.png"),
        "bases": lambda: (render_world(D, DERIVED / "base_world.jpg", sat=True, px=2048, bare=True),
                          render_sat_kesar(D, DERIVED / "base_kesar.jpg", px=2048, bare=True),
                          render_sat_nbh(D, DERIVED / "base_nbh.jpg", px=2048, bare=True)),
    }
    for k, f in jobs.items():
        if which and k not in which:
            continue
        f()
        print("rendered", k)


if __name__ == "__main__":
    main(sys.argv[1:] or None)
