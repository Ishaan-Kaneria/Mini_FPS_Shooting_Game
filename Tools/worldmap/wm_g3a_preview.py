#!/usr/bin/env python3
"""G3a previews: data images of the 3 x 3 Kesar tiles' streets, no GPU (these are plots of generated data, not renders).

Reads the dump the Studio suite writes (FPSKitBatch.VerifyWorldGenG3a -> Build/WorldGen/g3a/g3a-dump.json, and
g3a-report.json when present), G2's grid for the ground (Build/WorldGen/g2/g2-grid.json, optional) and the frozen map
(WorldPlan/export/m4_map.json) for the building plots, and writes PNGs and an index.html into the dump's folder:

  A overview                    B street hierarchy             C vehicle access classes
  D lane and junction graph     E bazaar (zoom)                F residential lanes and pols (zoom)
  G walking network             H bridge (plan + long section) I cross-sections
  J turning paths (swept body)  K tile seams and tile counts   L G2 ground vs G3a streets
  M per-tile budget

Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_g3a_preview.py [Build/WorldGen/g3a] [--dump other.json]
"""
import html, json, math, os, sys
from PIL import Image, ImageDraw

args = [a for a in sys.argv[1:] if not a.startswith("--")]
D = args[0] if args else "Build/WorldGen/g3a"
dump_path = sys.argv[sys.argv.index("--dump") + 1] if "--dump" in sys.argv else os.path.join(D, "g3a-dump.json")
os.makedirs(D, exist_ok=True)
d = json.load(open(dump_path))
rep = json.load(open(os.path.join(D, "g3a-report.json"))) if os.path.exists(os.path.join(D, "g3a-report.json")) else None
G2 = "Build/WorldGen/g2/g2-grid.json"
grid = json.load(open(G2)) if os.path.exists(G2) else None
m4 = json.load(open("WorldPlan/export/m4_map.json"))
g = d["graph"]
OX, OZ, SZ = d["ox"], d["oz"], d["size"]
PLOTS = [s for s in m4["slots"] if s.get("poly") and len(s["poly"]) >= 6 and
         OX - 5 <= s["cx"] <= OX + SZ + 5 and OZ - 5 <= s["cz"] <= OZ + SZ + 5]
CLS_COL = {"arterial": (200, 70, 50), "collector": (230, 150, 40), "street": (90, 140, 210), "lane": (120, 180, 120)}
ACC_COL = {"car": (60, 110, 200), "small-vehicle": (230, 150, 40), "pedestrian": (80, 170, 80)}
PED_COL = {"footway": (90, 90, 90), "crossing": (240, 240, 240), "shared": (120, 160, 220), "gali": (140, 120, 90), "passage": (170, 140, 100),
           "promenade": (60, 150, 170), "plaza": (200, 170, 90), "ghat": (40, 110, 200), "entrance": (200, 200, 200), "open-ground": (240, 120, 30),
           "bridge-footway": (180, 80, 160)}
written = []


class View:
    """World (x, z) -> image pixels, north up."""
    def __init__(self, x0, z0, x1, z1, ppm):
        self.x0, self.z0, self.x1, self.z1, self.ppm = x0, z0, x1, z1, ppm
        self.w, self.h = int((x1 - x0) * ppm) + 1, int((z1 - z0) * ppm) + 1

    def p(self, x, z): return ((x - self.x0) * self.ppm, (self.z1 - z) * self.ppm)

    def pts(self, flat): return [self.p(flat[i], flat[i + 1]) for i in range(0, len(flat) - 1, 2)]

    def pts3(self, flat): return [self.p(flat[i], flat[i + 2]) for i in range(0, len(flat) - 2, 3)]   # graph points: x, y, z

    def inside(self, flat, m=0):
        xs, zs = flat[0::2], flat[1::2]
        return max(xs) >= self.x0 - m and min(xs) <= self.x1 + m and max(zs) >= self.z0 - m and min(zs) <= self.z1 + m


_ground_cache = {}


def ground(v, shade=True):
    """The G2 ground as a hillshade (grey when the grid is missing), the river in blue. Computed at 1 px per 2 m (the grid
    is 8 m) and scaled up, so it costs the same at any zoom."""
    key = (v.x0, v.z0, v.x1, v.z1, v.ppm, shade)
    if key in _ground_cache: return _ground_cache[key].copy()
    if not grid:
        im = Image.new("RGB", (v.w, v.h), (205, 200, 185)); _ground_cache[key] = im; return im.copy()
    N, st, gx0, gz0 = grid["n"], grid["step"], grid["x0"], grid["z0"]
    H, W = grid["h"], grid["water"]
    r = 0.5                                    # samples per metre of the coarse image
    cw, ch = max(2, int((v.x1 - v.x0) * r) + 1), max(2, int((v.z1 - v.z0) * r) + 1)
    small = Image.new("RGB", (cw, ch)); px = small.load()
    for yy in range(ch):
        z = v.z1 - yy / r
        j = max(0, min(N - 2, int((z - gz0) / st)))
        for xx in range(cw):
            x = v.x0 + xx / r
            i = max(0, min(N - 2, int((x - gx0) / st)))
            a, b, c = H[j * N + i], H[j * N + i + 1], H[(j + 1) * N + i]
            wet = W[j * N + i]
            if wet > -9000 and a < wet: col = (110, 160, 200)
            else:
                sh = 0.5 + 0.5 * max(-1, min(1, ((a - b) + (a - c)) / st * 3)) if shade else 0.5
                k = int(170 + 60 * sh); col = (k, k - 4, k - 16)
            px[xx, yy] = col
    im = small.resize((v.w, v.h), Image.BILINEAR)
    _ground_cache[key] = im
    return im.copy()


def draw_plots(dr, v, fill=(225, 215, 200), outline=(170, 160, 140)):
    for s in PLOTS:
        if v.inside(s["poly"], 2): dr.polygon(v.pts(s["poly"]), fill=fill, outline=outline)


def rgb(i): return ((i >> 16) & 255, (i >> 8) & 255, i & 255)


def draw_pieces(dr, v, deco=True):
    order = {"pavement": 0, "junction": 1, "road": 2, "bridge": 3, "deco": 4}
    for pc in sorted(d["pieces"], key=lambda p: order.get(p["kind"], 0)):
        if pc["kind"] == "deco" and not deco: continue
        if pc["sub"] in ("soffit",): continue
        if v.inside(pc["poly"], 1): dr.polygon(v.pts(pc["poly"]), fill=rgb(pc["rgb"]))


def frame(dr, v, title, lines=()):
    dr.rectangle([0, 0, v.w - 1, 22 + 14 * len(lines)], fill=(20, 20, 20))
    dr.text((8, 5), title, fill=(255, 210, 120))
    for k, l in enumerate(lines): dr.text((8, 20 + 14 * k), l, fill=(230, 230, 230))


def scale_bar(dr, v, m=None):
    m = m or (100 if v.ppm < 3 else 10 if v.ppm >= 8 else 20)
    x, y = 12, v.h - 18
    dr.rectangle([x, y, x + m * v.ppm, y + 5], fill=(20, 20, 20))
    dr.text((x + m * v.ppm + 6, y - 4), f"{m} m", fill=(20, 20, 20))


def save(im, name, title, kind="data"):
    p = os.path.join(D, name)
    im.save(p)
    written.append((name, title, kind))


def seg_by_name(*names):
    return [s for s in g["segments"] if any(n in s["name"] for n in names)]


def xz(flat3): return [v for i in range(0, len(flat3) - 2, 3) for v in (flat3[i], flat3[i + 2])]   # graph x, y, z -> x, z


def bbox_of(flats, pad):
    xs = [x for f in flats for x in f[0::2]]; zs = [z for f in flats for z in f[1::2]]
    return min(xs) - pad, min(zs) - pad, max(xs) + pad, max(zs) + pad


def arrow(dr, a, b, col, w=1):
    dr.line([a, b], fill=col, width=w)
    ang = math.atan2(b[1] - a[1], b[0] - a[0])
    for s in (2.6, -2.6):
        dr.line([b, (b[0] + 5 * math.cos(ang + s), b[1] + 5 * math.sin(ang + s))], fill=col, width=w)


FULL = View(OX, OZ, OX + SZ, OZ + SZ, 2)
summary = []

# ---- A overview
im = ground(FULL); dr = ImageDraw.Draw(im)
draw_plots(dr, FULL); draw_pieces(dr, FULL)
frame(dr, FULL, "A  G3a overview: streets, footways, paving and the bridge on the G2 ground (data plot, not a render)",
      [f"{len(g['segments'])} segments, {len(g['lanes'])} lanes, {len(g['nodes'])} nodes, {len(g['crossings'])} crossings; {len(d['pieces'])} surface pieces; baseline {d['baseline']}"])
scale_bar(dr, FULL); save(im, "g3a_A_overview.png", "A. Overview")

# ---- B hierarchy
im = ground(FULL); dr = ImageDraw.Draw(im); draw_plots(dr, FULL, (232, 226, 214), (200, 192, 176))
for s in sorted(g["segments"], key=lambda s: ["lane", "street", "collector", "arterial"].index(s["cls"]) if s["cls"] in CLS_COL else 0):
    dr.line(FULL.pts3(s["pts"]), fill=CLS_COL.get(s["cls"], (0, 0, 0)), width=max(2, int(s["width"] * FULL.ppm)))
for k, (c, col) in enumerate(CLS_COL.items()):
    dr.rectangle([FULL.w - 170, 40 + 18 * k, FULL.w - 150, 52 + 18 * k], fill=col); dr.text((FULL.w - 144, 40 + 18 * k), c, fill=(20, 20, 20))
frame(dr, FULL, "B  Street hierarchy (drawn at the M4 width; nothing widened)", ["arterial 20 m, collector 14 m, street 10-12 m, lane 6-9 m"])
scale_bar(dr, FULL); save(im, "g3a_B_hierarchy.png", "B. Street hierarchy")

# ---- C vehicle access
im = ground(FULL); dr = ImageDraw.Draw(im); draw_plots(dr, FULL, (232, 226, 214), (200, 192, 176))
for l in [p for p in d["pieces"] if p["kind"] == "pavement" and p["sub"] in ("gali", "passage")]:
    if FULL.inside(l["poly"]): dr.polygon(FULL.pts(l["poly"]), fill=ACC_COL["pedestrian"])
for s in g["segments"]:
    dr.line(FULL.pts3(s["pts"]), fill=ACC_COL.get(s["accessClass"], (0, 0, 0)), width=max(2, int(s["carriageway"] * FULL.ppm)))
for k, (c, txt) in enumerate([("car", "car (all vehicles)"), ("small-vehicle", "smaller vehicles only (auto, two-wheeler)"), ("pedestrian", "pedestrian only (galis, passages)")]):
    dr.rectangle([FULL.w - 300, 40 + 18 * k, FULL.w - 280, 52 + 18 * k], fill=ACC_COL[c]); dr.text((FULL.w - 274, 40 + 18 * k), txt, fill=(20, 20, 20))
from collections import Counter
cc = Counter(s["accessClass"] for s in g["segments"])
frame(dr, FULL, "C  Vehicle access by street (provisional vehicle sizes; narrow lanes kept narrow)", [f"segments: car {cc.get('car', 0)}, smaller vehicles only {cc.get('small-vehicle', 0)}; galis and passages pedestrian only"])
scale_bar(dr, FULL); save(im, "g3a_C_vehicle_access.png", "C. Vehicle access")

# ---- D lanes and junctions
V = View(OX, OZ, OX + SZ, OZ + SZ, 2.5)
im = Image.new("RGB", (V.w, V.h), (245, 243, 238)); dr = ImageDraw.Draw(im)
for s in g["segments"]: dr.line(V.pts3(s["pts"]), fill=(225, 220, 210), width=max(2, int(s["carriageway"] * V.ppm)))
for l in g["lanes"]:
    pts = V.pts3(l["pts"])
    col = (60, 110, 200) if l["access"] & 1 else (230, 150, 40)
    dr.line(pts, fill=col, width=1)
    if len(pts) >= 2: arrow(dr, pts[len(pts) // 2 - 1] if len(pts) > 2 else pts[0], pts[len(pts) // 2], col)
for c in g["connectors"]:
    dr.line(V.pts3(c["pts"]), fill=(200, 60, 60) if c["encroaches"] else (120, 120, 120), width=1)
for n in g["nodes"]:
    x, y = V.p(n["x"], n["z"]); r = 5 if n["kind"] == "junction" else 4
    dr.ellipse([x - r, y - r, x + r, y + r], fill={"junction": (20, 20, 20), "external": (150, 150, 150), "gate": (80, 170, 80)}.get(n["kind"], (180, 80, 160)))
frame(dr, V, "D  Lane and junction graph (left-hand traffic, provisional)",
      [f"{len(g['lanes'])} lanes (blue car, orange smaller vehicles), {len(g['connectors'])} turning connectors (red: uses the opposite lane to turn), {len(g['nodes'])} nodes"])
scale_bar(dr, V); save(im, "g3a_D_lane_graph.png", "D. Lane and junction graph")


def zoom(name, title, segs, pad, ppm, lines=(), extra=None):
    x0, z0, x1, z1 = bbox_of([xz(s["pts"]) for s in segs], pad)
    ppm = min(ppm, 2400 / max(x1 - x0, z1 - z0))   # stays viewable (no side over 2400 px)
    v = View(x0, z0, x1, z1, ppm)
    im = ground(v); dr = ImageDraw.Draw(im); draw_plots(dr, v); draw_pieces(dr, v)
    if extra: extra(dr, v)
    frame(dr, v, title, lines); scale_bar(dr, v); save(im, name, title.split("  ", 1)[1] if "  " in title else title)


# ---- E bazaar, F pols
def labels(dr, v):
    for s in g["segments"]:
        f = xz(s["pts"])
        if v.inside(f):
            m = len(f) // 4 * 2; x, y = v.p(f[m], f[m + 1])
            dr.text((x + 3, y + 3), f"{s['name']} ({s['cls']}, {s['width']:.0f} m, {s['accessClass']})", fill=(20, 20, 20))


zoom("g3a_E_bazaar.png", "E  Bazaar: Manek and Kansara Bazaar (shared surfaces, pedestrian priority)", seg_by_name("Bazaar"), 25, 5,
     ["shared lanes: no kerb, smaller vehicles at walking pace; footways where the street has them"], labels)
pol = seg_by_name("Pol", "Mochi", "Chawl")
zoom("g3a_F_pols.png", "F  Residential lanes and pols (gates, galis, chowks)", pol, 20, 3, ["gated pols closed to cars at the gate; galis pedestrian only"],
     lambda dr, v: (labels(dr, v), [dr.ellipse([v.p(n["x"], n["z"])[0] - 5, v.p(n["x"], n["z"])[1] - 5, v.p(n["x"], n["z"])[0] + 5, v.p(n["x"], n["z"])[1] + 5], outline=(200, 40, 40), width=2) for n in g["nodes"] if n["kind"] == "gate"]))

# ---- G walking network
V = View(OX, OZ, OX + SZ, OZ + SZ, 2.5)
im = ground(V); dr = ImageDraw.Draw(im); draw_plots(dr, V, (232, 226, 214), (210, 200, 185))
pn = {p["id"]: p for p in g["pedNodes"]}
for l in sorted(g["pedLinks"], key=lambda l: l["kind"] == "open-ground"):
    a, b = pn[l["a"]], pn[l["b"]]
    col = PED_COL.get(l["kind"], (0, 0, 0))
    dr.line([V.p(a["x"], a["z"]), V.p(b["x"], b["z"])], fill=col, width=3 if l["kind"] in ("crossing", "open-ground") else 1)
for c in g["crossings"]:
    x, y = V.p(c["x"], c["z"]); dr.rectangle([x - 3, y - 3, x + 3, y + 3], outline=(20, 20, 20))
kc = Counter(l["kind"] for l in g["pedLinks"])
og = sum(l["lengthM"] for l in g["pedLinks"] if l["kind"] == "open-ground")
frame(dr, V, "G  Walking network (one connected network; footways, zebras with kerb ramps, galis, promenade, ghats, entrances)",
      [", ".join(f"{k} {v}" for k, v in kc.most_common()) + " links",
       f"orange: {kc.get('open-ground', 0)} unpaved open-ground links ({og:.0f} m) joining galis that stop short of a street in M4"])
scale_bar(dr, V); save(im, "g3a_G_walking.png", "G. Walking network")

# ---- H bridge: plan + long section
br = [p for p in d["pieces"] if p["kind"] == "bridge"]
if br:
    x0, z0, x1, z1 = bbox_of([p["poly"] for p in br], 30)
    v = View(x0, z0, x1, z1, 4)
    im = ground(v); dr = ImageDraw.Draw(im); draw_plots(dr, v); draw_pieces(dr, v)
    sec = next((s for s in d["sections"] if "abutment" in s["name"]), None)
    frame(dr, v, "H  Station Road bridge: deck, footways, parapets; abutment fill to x %.1f" % d["abutmentEndX"], ["plan; the long section is below"])
    scale_bar(dr, v)
    # long section along the deck centreline from the walls' heights (parapet tops) and the sections
    H_ = 260; im2 = Image.new("RGB", (v.w, v.h + H_), (255, 255, 255)); im2.paste(im, (0, 0)); dr2 = ImageDraw.Draw(im2)
    walls = [w for w in d["walls"] if w["kind"] == "bridge"]
    ys = [h for w in walls for h in w["h"]] or [130, 145]
    lo, hi = min(ys) - 2, max(ys) + 1
    def yy(h): return v.h + H_ - 20 - (h - lo) / (hi - lo) * (H_ - 40)
    for w in walls:
        a, b = w["ab"][0], w["ab"][2]
        dr2.line([(v.p(a, 0)[0], yy(w["h"][1])), (v.p(b, 0)[0], yy(w["h"][3]))], fill=(120, 60, 140), width=1)
        dr2.line([(v.p(a, 0)[0], yy(w["h"][0])), (v.p(b, 0)[0], yy(w["h"][2]))], fill=(200, 180, 210), width=1)
    if grid:
        N, st, gx0, gz0 = grid["n"], grid["step"], grid["x0"], grid["z0"]
        zc = (z0 + z1) / 2; j = int((zc - gz0) / st)
        prev = None
        for i in range(N):
            x = gx0 + i * st
            if x < x0 or x > x1: continue
            p = (v.p(x, 0)[0], yy(grid["h"][j * N + i])); dr2.line([prev, p], fill=(120, 100, 70), width=2) if prev else None; prev = p
    dr2.text((8, v.h + 6), f"long section (vertical exaggerated): wall tops and bottoms (purple), G2 ground (brown); heights {lo:.1f}..{hi:.1f} m", fill=(20, 20, 20))
    im2.save(os.path.join(D, "g3a_H_bridge.png")); written.append(("g3a_H_bridge.png", "H. Bridge", "data"))

# ---- I cross-sections
W_, Hs = 900, 220
im = Image.new("RGB", (W_, Hs * len(d["sections"]) + 30), (255, 255, 255)); dr = ImageDraw.Draw(im)
dr.text((8, 8), "I  Cross-sections: G2 ground (brown) and the built surface (black); 10 cm vertical grid, exaggerated", fill=(20, 20, 20))
for k, s in enumerate(d["sections"]):
    y0 = 30 + k * Hs
    vals = [h for h in s["terrain"] + [x for x in s["surface"] if x > -9000]]
    lo, hi = min(vals) - 0.1, max(vals) + 0.1
    L = s["s"][-1] or 1
    def P(si, h): return (40 + si / L * (W_ - 60), y0 + Hs - 30 - (h - lo) / (hi - lo) * (Hs - 60))
    for t in range(int(lo * 10), int(hi * 10) + 1):
        _, yy_ = P(0, t / 10); dr.line([(40, yy_), (W_ - 20, yy_)], fill=(238, 238, 238))
    dr.line([P(a, b) for a, b in zip(s["s"], s["terrain"])], fill=(150, 110, 70), width=2)
    run = []
    for a, b in zip(s["s"], s["surface"]):
        if b > -9000: run.append(P(a, b))
        elif len(run) > 1: dr.line(run, fill=(0, 0, 0), width=2); run = []
        else: run = []
    if len(run) > 1: dr.line(run, fill=(0, 0, 0), width=2)
    dr.text((44, y0 + 4), f"{s['name']}: {L:.0f} m wide, {lo:.2f}..{hi:.2f} m", fill=(20, 20, 20))
save(im, "g3a_I_sections.png", "I. Cross-sections")

# ---- J turning paths
turns = [t for t in d["turns"] if t["turn"] in ("left", "right") and t["vehicle"] in ("Saloon", "Minibus")]
nodes_t = sorted({t["node"] for t in turns})
pick = [n for n in nodes_t if any(t["encroach"] for t in turns if t["node"] == n)][:2] + [n for n in nodes_t][:2]
pick = list(dict.fromkeys(pick))[:4]
tiles = []
for nid in pick:
    tt = [t for t in turns if t["node"] == nid]
    flats = [t["path"] for t in tt]
    x0, z0, x1, z1 = bbox_of(flats, 8)
    v = View(x0, z0, x1, z1, 8)
    im = ground(v, False); dr = ImageDraw.Draw(im); draw_plots(dr, v); draw_pieces(dr, v, deco=True)
    for t in tt:
        col = (200, 40, 40) if t["encroach"] else ((40, 90, 200) if t["vehicle"] == "Saloon" else (40, 160, 80))
        P_ = t["path"]; Hh = t["heading"]
        for q in range(0, len(Hh), 6):
            x, z, h = P_[2 * q], P_[2 * q + 1], Hh[q]
            fx, fz = math.cos(h), math.sin(h); lx, lz = -fz, fx
            r = t["ro"]; L, W2 = t["L"], t["W"] / 2
            cs = [(x + fx * (L - r) + lx * W2, z + fz * (L - r) + lz * W2), (x + fx * (L - r) - lx * W2, z + fz * (L - r) - lz * W2),
                  (x - fx * r - lx * W2, z - fz * r - lz * W2), (x - fx * r + lx * W2, z - fz * r + lz * W2)]
            dr.polygon([v.p(a, b) for a, b in cs], outline=col)
        dr.line(v.pts(P_), fill=col, width=1)
    nt = len(tt); ne = sum(t["encroach"] for t in tt)
    frame(dr, v, f"J  Turning paths at {nid}", [f"{nt} left/right movements (Saloon blue, Minibus green); {ne} use the opposite lane (red); body with 0.2 m clearance"])
    scale_bar(dr, v, 10)
    tiles.append(im)
if tiles:
    Wt = sum(t.width for t in tiles) + 10 * (len(tiles) - 1); Ht = max(t.height for t in tiles)
    im = Image.new("RGB", (Wt, Ht), (255, 255, 255)); x = 0
    for t in tiles: im.paste(t, (x, 0)); x += t.width + 10
    save(im, "g3a_J_turning.png", "J. Turning paths")

# ---- K tile seams and per-tile counts
im = ground(FULL); dr = ImageDraw.Draw(im); draw_plots(dr, FULL, (232, 226, 214), (210, 200, 185)); draw_pieces(dr, FULL, deco=False)
for k in range(4):
    x = FULL.p(OX + k * 256, OZ)[0]; dr.line([(x, 0), (x, FULL.h)], fill=(220, 30, 30), width=2)
    y = FULL.p(OX, OZ + k * 256)[1]; dr.line([(0, y), (FULL.w, y)], fill=(220, 30, 30), width=2)
for k in range(7):
    x = FULL.p(OX + k * 128, OZ)[0]; dr.line([(x, 0), (x, FULL.h)], fill=(220, 120, 120), width=1)
    y = FULL.p(OX, OZ + k * 128)[1]; dr.line([(0, y), (FULL.w, y)], fill=(220, 120, 120), width=1)
res = {r["id"]: r for r in d["results"]}
for t in d["tiles"]:
    pass
seam = [res.get(k, {}).get("detail", "") for k in ("G3A-01", "G3A-02")]
frame(dr, FULL, "K  Tile seams (red 256 m tiles, pink 128 m cells)", [s[:200] for s in seam])
save(im, "g3a_K_seams.png", "K. Tile seams")

# ---- L G2 vs G3a (the same crop)
x0, z0 = OX + 300, OZ + 280
v = View(x0, z0, x0 + 220, z0 + 220, 4)
a = ground(v); da = ImageDraw.Draw(a); draw_plots(da, v); frame(da, v, "L  G2: ground and building plots only")
b = ground(v); db = ImageDraw.Draw(b); draw_plots(db, v); draw_pieces(db, v); frame(db, v, "L  G3a: the same ground with streets, footways, paving")
im = Image.new("RGB", (v.w * 2 + 10, v.h), (255, 255, 255)); im.paste(a, (0, 0)); im.paste(b, (v.w + 10, 0))
save(im, "g3a_L_g2_vs_g3a.png", "L. G2 vs G3a")

# ---- M per-tile budget
tiles_ = (rep or {}).get("tiles") or []
source = "measured in Unity (g3a-report.json)" if tiles_ else "from the network tessellation (dump; the Unity report adds memory and asset sizes)"
if not tiles_:
    tiles_ = [{"tile": t["tile"], "solidTris": t["roadTris"] + t["junctionTris"] + t["pavementTris"] + t["pavingTris"] + t["bridgeTris"], "decoTris": t["decoTris"],
               "trisByCategory": f"road {t['roadTris']}, junction {t['junctionTris']}, pavement {t['pavementTris']}, paving {t['pavingTris']}, bridge {t['bridgeTris']}, detail {t['decoTris']}"} for t in d["tiles"]]
BS, BD = 10000, 5000
W_, H_ = 980, 420
im = Image.new("RGB", (W_, H_), (255, 255, 255)); dr = ImageDraw.Draw(im)
dr.text((8, 8), f"M  Street triangles per 256 m tile vs the provisional budget (solid <= {BS}, detail <= {BD}); {source}", fill=(20, 20, 20))
top = 60; base = H_ - 60; mx = max(BS + BD, max(t["solidTris"] + t["decoTris"] for t in tiles_)) * 1.1
def Y(v_): return base - v_ / mx * (base - top)
bw = (W_ - 100) / len(tiles_)
for k, t in enumerate(tiles_):
    x = 60 + k * bw
    dr.rectangle([x, Y(t["solidTris"]), x + bw * 0.6, base], fill=(90, 120, 170))
    dr.rectangle([x, Y(t["solidTris"] + t["decoTris"]), x + bw * 0.6, Y(t["solidTris"])], fill=(230, 170, 70))
    dr.text((x, base + 6), t["tile"].replace("T_", ""), fill=(20, 20, 20))
    dr.text((x, Y(t["solidTris"] + t["decoTris"]) - 14), str(t["solidTris"] + t["decoTris"]), fill=(20, 20, 20))
for val, lab in ((BS, "solid budget"), (BS + BD, "solid + detail budget")):
    dr.line([(50, Y(val)), (W_ - 20, Y(val))], fill=(200, 40, 40), width=1); dr.text((W_ - 180, Y(val) - 14), lab, fill=(200, 40, 40))
dr.text((60, H_ - 30), "blue: solid (road, junction, footway, paving, bridge; MeshCollider)   orange: detail (kerb faces, markings, zebras, tactile; Backdrop, no collider)", fill=(20, 20, 20))
save(im, "g3a_M_budget.png", "M. Per-tile budget")

# ---- index
rows = "".join(f'<figure><img src="{html.escape(n)}" loading="lazy"><figcaption>{html.escape(t)} <em>(data preview, not a rendered screenshot)</em></figcaption></figure>' for n, t, _ in written)
chk = ""
if rep:
    chk = "<h2>Unity report</h2><ul>" + "".join(f"<li><b>{html.escape(r['status'])}</b> {html.escape(r['id'])} {html.escape(r['name'])}</li>" for r in rep["results"]) + "</ul>"
else:
    chk = "<h2>Network checks (dump)</h2><ul>" + "".join(f"<li><b>{html.escape(r['status'])}</b> {html.escape(r['id'])} {html.escape(r['name'])}</li>" for r in d["results"]) + "</ul>"
open(os.path.join(D, "index.html"), "w").write(
    "<!doctype html><meta charset=utf-8><title>G3a previews</title><style>body{font:14px sans-serif;margin:20px;background:#f4f2ee}"
    "img{max-width:100%;border:1px solid #ccc}figure{margin:0 0 28px}</style>"
    f"<h1>G3a streets: data previews</h1><p>Plots of generated data (CPU only). They are not rendered screenshots: the rendered look is a pending graphics test. "
    f"Baseline {html.escape(d['baseline'])}; network input {html.escape(d['inputHash'][:12])}, graph {html.escape(d['graphHash'][:12])}.</p>{chk}{rows}")
print(f"wrote {len(written)} images and index.html to {D}")
