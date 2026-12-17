#!/usr/bin/env python3
"""Kesar for one look (2026-12-16): the whole city plan with the playable 768 x 768 m outlined, numbered places and their distances
from the playable edge, and a second picture of the ways the playable area could grow. Reads the built plan (Build/WorldPlan/derived,
from run.sh); changes nothing in it. Writes Build/KesarTrial/city-map.png, expansion.png and expansion.json.
Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_city_map.py [city] [growth]   """
import json, math, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
import wm_common as C, wm_render as M

OUT = Path(__file__).resolve().parents[2] / "Build" / "KesarTrial"
BG = (250, 248, 243)
BOX = (-4608, 768, -3840, 1536)                              # the playable square, nine tiles
PLACES = [  # name, x, z, colour group
    ("Family home", -4275, 1376, "in"), ("Manek Bazaar", -4168, 1280, "in"), ("Police station", -4248, 1071, "in"), ("Old Stepwell", -4076, 1368, "in"),
    ("Vav school annex (empty plot now)", -4063, 951, "in"), ("River Vara (west half is in the square)", -3864, 1180, "water"),
    ("Old Bridge, Station Road", -3866, 1098, "bridge"), ("Highway Bridge", -3880, 1850, "bridge"), ("Ring Road North Bridge", -3850, 4430, "bridge"), ("Ring Road South Bridge", -3712, -1210, "bridge"),
    ("Nearest underpass (ghat path, under the Highway Bridge)", -3990, 1850, "road"), ("Nearest flyover (East Arterial over the Highway)", -2800, 1800, "road"),
    ("Hill Society", -5400, 3100, "place"), ("Modern Kesar (tower district)", -3050, 2950, "place"), ("City Mall", -3050, 1950, "place"), ("Civil Hospital", -6250, 1250, "place"),
    ("Kesar Public School", -6350, 1600, "place"), ("Riverside Academy (school)", -3100, 800, "place"), ("GIDC Industrial Estate", -2250, -1950, "place")]
AREAS = {"Hill Society": "dist.k.hill-society", "Modern Kesar (tower district)": "dist.k.cbd", "GIDC Industrial Estate": "dist.k.gidc"}
COL = {"in": (205, 60, 20), "water": (20, 95, 160), "bridge": (25, 25, 25), "road": (110, 45, 130), "place": (15, 90, 70)}


def away(x, z):
    dx = max(BOX[0] - x, 0, x - BOX[2]); dz = max(BOX[1] - z, 0, z - BOX[3]); d = math.hypot(dx, dz)
    if d == 0: return 0, ""
    a = math.degrees(math.atan2((-1 if x < BOX[0] else 1) * dx, (-1 if z < BOX[1] else 1) * dz)) % 360
    return d, ["N", "NE", "E", "SE", "S", "SW", "W", "NW"][int((a + 22.5) // 45) % 8]


def said(d): return f"{d:.0f} m" if d < 995 else f"{d / 1000:.1f} km"


def base(D, bounds, name, px=2600):
    """The frozen plan drawn by its own code, without its small labels."""
    keep = M.text, M.legend, M.kesar_bounds, M.finish, M.View; got = {}
    place = M.label_point; M.label_point = lambda *a: (0, 0); M.text = lambda *a, **k: None; M.legend = lambda *a, **k: None; M.kesar_bounds = lambda R: bounds
    M.finish = lambda img, v, path: got.update(img=img, v=v); M.View = lambda x0, z0, x1, z1, w, ss, margin: keep[4](x0, z0, x1, z1, px, ss, margin)
    # only the stretches of road, rail and river near the picture: the rest of the basin is off it and costs minutes
    whole = D.R; x0, z0, x1, z1 = bounds; near = lambda p: x0 - 400 < p[0] < x1 + 400 and z0 - 400 < p[1] < z1 + 400
    def runs(o):
        P, run, out = o["points"], [], []
        for i, p in enumerate(P + [None]):
            if p is not None and (near(p) or (i > 0 and near(P[i - 1])) or (i + 1 < len(P) and near(P[i + 1]))): run.append(i); continue
            if len(run) > 1: out.append({**o, "points": [P[j] for j in run], **({"half_widths": [o["half_widths"][j] for j in run]} if "half_widths" in o else {})})
            run = []
        for q in out: q["structures"] = [t for t in o.get("structures", []) if near(t["from"]) and near(t["to"])]
        return out
    D.R = {**whole, **{k: [q for o in whole[k] for q in runs(o)] for k in ("roads", "rails", "rivers")}, "lakes": []}
    try: M.render_kesar(D, OUT / name)
    finally: D.R = whole; M.label_point = place; M.text, M.legend, M.kesar_bounds, M.finish, M.View = keep
    return got["img"], got["v"]


def city(D):
    img, v = base(D, (-7400, -2950, -850, 4950), "x"); d = ImageDraw.Draw(img, "RGBA"); s = v.ss; M.clear_margins(d, v, BG)
    d.rectangle([*v.px(BOX[0], BOX[3]), *v.px(BOX[2], BOX[1])], outline=(220, 30, 0), width=9 * s)
    M.text(d, v.px((BOX[0] + BOX[2]) / 2, BOX[3] + 95), "YOUR PLAYABLE AREA 768 x 768 m", 25 * s, fill=(200, 25, 0), bold=True)
    for t, x, z in (("OLD CITY", -5350, 420), ("MODERN CITY", -3100, 250), ("RIVER VARA", -3880, 3650)): M.text(d, v.px(x, z), t, 25 * s, fill=(60, 50, 45), bold=True)
    lx = (v.ml + v.w + 26) * s; y = (v.mt + 14) * s; M.text(d, (v.ml * s, 34 * s), "Kesar: the whole city", 38 * s, bold=True, anchor="lm", hw=0)
    M.text(d, (v.ml * s, 70 * s), "The frozen plan. Distances are straight lines from the edge of the playable square.", 19 * s, anchor="lm", hw=0, fill=(70, 70, 70))
    for i, (name, x, z, g) in enumerate(PLACES, 1):
        far, way = away(x, z); px, py = v.px(x, z); r = 17 * s; d.ellipse([px - r, py - r, px + r, py + r], fill=COL[g], outline=(255, 255, 255), width=3 * s); M.text(d, (px, py), str(i), 19 * s, fill=(255, 255, 255), halo=COL[g], bold=True, hw=0)
        if name in AREAS:
            P = next(q["polygon"] for q in D.R["kesar"]["districts"] if q["key"] == AREAS[name]); far, way = min((away(*p[:2]) for p in P), key=lambda t: t[0]); note = f"{said(far)} {way}, to its edge"
        elif name.startswith("Old Bridge"): note = "half inside; the far end is 96 m outside"
        else: note = "inside" if far == 0 else f"{said(far)} {way}"
        d.ellipse([lx, y, lx + 2 * r, y + 2 * r], fill=COL[g]); M.text(d, (lx + r, y + r), str(i), 19 * s, fill=(255, 255, 255), halo=COL[g], bold=True, hw=0)
        words = name.split(" "); lines = [""]
        for w in words:
            if len(lines[-1]) + len(w) > 34: lines.append("")
            lines[-1] = (lines[-1] + " " + w).strip()
        for k, t in enumerate(lines): M.text(d, (lx + 2 * r + 12 * s, y + (9 + 22 * k) * s), t, 18 * s, bold=True, anchor="lm", hw=0)
        M.text(d, (lx + 2 * r + 12 * s, y + (9 + 22 * len(lines)) * s), note, 18 * s, fill=COL[g], anchor="lm", hw=0); y += (44 + 22 * len(lines)) * s; print(i, name, "|", note)
    d.rectangle([v.ml * s, v.mt * s, (v.ml + v.w) * s, (v.mt + v.hgt) * s], outline=(40, 40, 40), width=2 * s)
    M.scale_bar(d, v, (v.ml + 20) * s, (v.mt + v.hgt + 22) * s, 1000, s); M.north_arrow(d, (v.ml + v.w - 34) * s, (v.mt + 54) * s, s); M.finish(img, v, OUT / "city-map.png")


def tiles(x0, z0, nx, nz): return {(x0 + i, z0 + k) for i in range(nx) for k in range(nz)}


NOW = tiles(31, 52, 3, 3)
WAYS = {"9 now": NOW, "12 (one column east)": NOW | tiles(34, 52, 1, 3), "16 as a 4 x 4 square": tiles(31, 52, 4, 4), "16 in an L (12 + 4 north)": NOW | tiles(34, 52, 1, 3) | tiles(33, 55, 2, 2),
        "25 (5 x 5 around it)": tiles(30, 51, 5, 5), "49 (7 x 7 around it)": tiles(29, 50, 7, 7)}


def square(t): return -12544 + 256 * t[0], -12544 + 256 * t[1]


def growth(D):
    R = D.R; step = 4; res = {}; spans = {r["key"]: [s for s in r.get("structures", []) if s["kind"] == "bridge"] for r in R["roads"]}
    old, high = spans["road.k.station"][0], spans["road.k.highway"][0]
    for name, ts in WAYS.items():
        pts = np.concatenate([np.stack(np.meshgrid(square(t)[0] + np.arange(step / 2, 256, step), square(t)[1] + np.arange(step / 2, 256, step)), -1).reshape(-1, 2) for t in sorted(ts)]); area = step * step / 1e4; X, Z = pts[:, 0], pts[:, 1]; left = np.ones(len(pts), bool); part = {}
        rv = next(r for r in R["rivers"] if r["key"] == "river.vara"); P = np.asarray([p[:2] for p in rv["points"]], float); o = np.argsort(P[:, 1]); cx = np.interp(Z, P[o, 1], P[o, 0]); hw = np.interp(Z, P[o, 1], np.asarray(rv["half_widths"], float)[o]); wet = np.abs(X - cx) < hw; part["river"] = round(float(wet.sum() * area), 1); left &= ~wet
        for q in R["kesar"]["districts"]:
            inside = C.points_in_polygon(X, Z, q["polygon"]) & left
            if inside.any(): part[q["name"]] = round(float(inside.sum() * area), 1); left &= ~inside
        has = lambda x, z: (math.floor((x + 12544) / 256), math.floor((z + 12544) / 256)) in ts
        def cover(s):
            a, b = s["from"], s["to"]; n = [has(a[0] + (b[0] - a[0]) * k / 60, a[1] + (b[1] - a[1]) * k / 60) for k in range(61)]; whole = all(n); run = [0, 0]
            if whole:
                for j, (p, w) in enumerate((((a, -1)), ((b, 1)))):
                    while has(p[0] + w * (run[j] + 4), p[1]) and run[j] < 2000: run[j] += 4
            return {"covered": round(sum(n) / 61, 2), "road_past_west_end_m": run[0], "road_past_east_end_m": run[1]}
        res[name] = {"tiles": len(ts), "hectares": round(len(ts) * 6.5536, 1), "old_bridge": cover(old), "highway_bridge": cover(high), "underpass": has(-3990, 1850), "land_ha": part, "other_ha": round(float(left.sum() * area), 1)}
    (OUT / "expansion.json").write_text(json.dumps(res, indent=1)); print(json.dumps(res, indent=1))
    img, v = base(D, (-5250, 130, -3200, 2180), "x", 1400); d = ImageDraw.Draw(img, "RGBA"); s = v.ss; M.clear_margins(d, v, BG)
    def cells(ts, fill, line, w):
        for t in ts:
            x, z = square(t); d.rectangle([*v.px(x, z + 256), *v.px(x + 256, z)], fill=fill)
            for a, b, n in (((x, z), (x, z + 256), (-1, 0)), ((x + 256, z), (x + 256, z + 256), (1, 0)), ((x, z), (x + 256, z), (0, -1)), ((x, z + 256), (x + 256, z + 256), (0, 1))):
                if (t[0] + n[0], t[1] + n[1]) not in ts: d.line([v.px(*a), v.px(*b)], fill=line, width=w * s)
    cells(WAYS["49 (7 x 7 around it)"], None, (70, 70, 70), 3); cells(WAYS["25 (5 x 5 around it)"], None, (30, 90, 190), 4)
    cells(tiles(33, 55, 2, 2), (130, 60, 180, 70), (110, 30, 160), 6); cells(tiles(34, 52, 1, 3), (0, 140, 90, 70), (0, 120, 75), 6); cells(NOW, None, (220, 30, 0), 9)
    for x, z, t, c in ((-4224, 1590, "PLAYABLE NOW: 9 tiles", (200, 25, 0)), (-3712, 860, "+3 = 12", (0, 95, 60)), (-3840, 1960, "+4 = 16", (95, 20, 145)), (-4700, 1745, "5 x 5", (30, 90, 190)), (-4950, 2000, "7 x 7", (60, 60, 60)), (-3866, 1140, "Old Bridge", (20, 20, 20)), (-3880, 1893, "Highway Bridge", (20, 20, 20)), (-4040, 1800, "underpass", (20, 20, 20)), (-4275, 1376, "home", (160, 60, 0)), (-3400, 1220, "societies, 7-14 floors", (70, 50, 30)), (-3690, 1330, "park", (20, 90, 30))):
        M.text(d, v.px(x, z), t, (19 if c[0] != 20 else 14) * s, fill=c, bold=True)
    M.text(d, (v.ml * s, 34 * s), "Ways to grow the playable area (proposal, nothing built)", 27 * s, bold=True, anchor="lm", hw=0); M.text(d, (v.ml * s, 68 * s), "Whole 256 m tiles. A plain 4 x 4 square stops 58 m short of the Highway; the L reaches it with the same 16 tiles.", 16 * s, anchor="lm", hw=0, fill=(70, 70, 70))
    d.rectangle([v.ml * s, v.mt * s, (v.ml + v.w) * s, (v.mt + v.hgt) * s], outline=(40, 40, 40), width=2 * s); M.scale_bar(d, v, (v.ml + 20) * s, (v.mt + v.hgt + 22) * s, 200, s)
    out = img.resize((img.width // s, img.height // s), Image.LANCZOS); out.crop((0, 0, v.ml + v.w + 40, out.height)).save(OUT / "expansion.png", optimize=True)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True); data = M.Data(); which = sys.argv[1:] or ["city", "growth"]
    if "city" in which: city(data)
    if "growth" in which: growth(data)
