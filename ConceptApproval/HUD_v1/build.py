#!/usr/bin/env python3
"""HUD_v1 concept mock-ups: builds the data-driven files from the frozen Kesar map data (read only).

Concept only, NOT approved. Reads, never writes, these project files:
  WorldPlan/export/g3a_streets.json   streets, lanes, chowks, pol gates, open spaces, water edge (G3a, tag m4-approved)
  WorldPlan/export/m4_map.json        the 1,042 slot footprints, kinds and designs (M4 / G3b placements: design '' = placeholder)
  WorldPlan/layers/designs.json       placeholder names (WORLD-004 sign text)
  Assets/Resources/KesarJobs.json     the first job (Patel Kirana -> Desai house) used as the on-screen scenario
  Assets/Resources/KesarUI/Fonts/*.ttf  the two approved pixel fonts (OFL), embedded as data URIs in fonts.css

Writes only into this folder:
  fonts.css           @font-face with the pixel fonts embedded (no runtime fetch); Noto Sans comes from the system
  map/kesar_map.svg   the full 768 x 768 m Kesar map, standalone (open it directly)
  map/kesar_map.js    the same SVG as a string plus the scenario (route, player, target) for the HUD pages
  hud_1280x720.html, hud_1600x900.html, hud_1920x1080.html   thin pages; everything else is in hud.js / hud.css

Run:  python3 ConceptApproval/HUD_v1/build.py      (from the project root or anywhere; stdlib only)
"""
import base64, heapq, json, math, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))

def load(rel):
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return json.load(f)

ST = load("WorldPlan/export/g3a_streets.json")
M4 = load("WorldPlan/export/m4_map.json")
DS = load("WorldPlan/layers/designs.json")
JOBS = load("Assets/Resources/KesarJobs.json")

X0, Z0, S = ST["origin"]["x"], ST["origin"]["z"], ST["origin"]["size"]   # -4608, 768, 768

def U(x): return round(x - X0, 2)          # east, metres from the west edge
def V(z): return round(Z0 + S - z, 2)       # south, metres from the north edge (SVG y grows down: north up)

def pairs(a): return list(zip(a[0::2], a[1::2]))
def path_pts(a): return " ".join(f"{U(x)},{V(z)}" for x, z in pairs(a))
def esc(s): return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")

# ------------------------------------------------------------------ palette (KesarUI.cs, exact) and map tones
INK, PANEL, LINE, IVORY, MUTED = (11, 18, 40), (14, 22, 48), (122, 134, 178), (243, 235, 216), (160, 168, 196)
MINT, AMBER, ALARM = (62, 230, 160), (242, 179, 61), (236, 104, 88)
def hexc(c): return "#%02x%02x%02x" % c
def mix(a, b, t): return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))
TONE = {  # map tones: every one is a mix of two palette colours (departure D4 in index.html)
    "land": mix(INK, PANEL, 0.6),
    "water": mix(INK, LINE, 0.10),           # darker than any plot, with Line ripples; no new hue
    "promenade": mix(PANEL, IVORY, 0.16),
    "home": mix(PANEL, LINE, 0.34),
    "shop": mix(PANEL, IVORY, 0.30),
    "civic": mix(PANEL, IVORY, 0.50),
    "green": mix(PANEL, MINT, 0.14),
    "hatch": mix(PANEL, LINE, 0.55),
    "lane": mix(PANEL, IVORY, 0.42),
    "street": mix(PANEL, IVORY, 0.62),
    "collector": mix(PANEL, IVORY, 0.72),
    "arterial": mix(PANEL, IVORY, 0.82),
}

# ------------------------------------------------------------------ names (player-facing; never ids on screen)
PH_NAME = {k["kind"]: k["name"] for k in DS["placeholders"]["kinds"]}
PH_TEXT = M4.get("placeholderText", "{name} - coming soon")
SHOP = {"kirana": "Kirana", "chai": "Chai stall", "sweets": "Sweet shop", "stationery": "Stationery", "hardware": "Hardware",
        "tailor": "Tailor", "cloth": "Cloth shop", "pharmacy": "Pharmacy", "electronics": "Electronics", "closed": "Closed shop"}
KIND = {"house": "House", "pol-house": "Pol house", "row-houses": "Row houses", "bungalow": "Bungalow", "chawl": "Chawl",
        "courtyard": "Courtyard", "arcade": "Arcade flats", "police station": "Police station"}
LANDMARK = {  # the hand-keyed slots (slot.k.*): the names the story and jobs use
    "slot.k.crime-data-station": "Crime-Data Station", "slot.k.patel-kirana": "Patel Kirana", "slot.k.family-home": "Home",
    "slot.k.old-stepwell": "Old Stepwell", "slot.k.mata-shrine": "Mata shrine", "slot.k.playground": "Playground",
    "slot.k.school-annex": "School annex", "slot.k.haveli-ruin": "Haveli ruin", "slot.k.parking": "Auto stand",
    "slot.k.water-atm": "Water ATM", "slot.k.talkies-ruin": "Talkies ruin", "slot.k.ghat-dhobi": "Dhobi Ghat",
    "slot.k.ghat-mata": "Mata Ghat", "slot.k.ghat-station": "Station Ghat", "slot.k.ghat-chhatri": "Chhatri Ghat",
    "slot.k.ghat-vav": "Vav Ghat", "slot.k.ghat-north": "North Ghat"}
GROUP = {"house": "home", "pol-house": "home", "row-houses": "home", "bungalow": "home", "chawl": "home", "arcade": "home",
         "courtyard": "home", "shop-house": "shop", "police station": "civic", "school": "civic", "utility": "civic",
         "stepwell": "civic", "shrine": "civic", "garden": "green", "playground": "green", "ghat": "civic"}

def seg_dist(px, pz, ax, az, bx, bz):
    dx, dz = bx - ax, bz - az
    L = dx * dx + dz * dz
    t = 0 if L == 0 else max(0, min(1, ((px - ax) * dx + (pz - az) * dz) / L))
    return math.hypot(px - (ax + t * dx), pz - (az + t * dz))

def nearest_street(x, z):
    best = None
    for st in ST["streets"]:
        p = pairs(st["pts"])
        d = min(seg_dist(x, z, *p[i], *p[i + 1]) for i in range(len(p) - 1)) - st["width"] / 2
        if best is None or d < best[0]: best = (d, st["name"])
    return best

def slot_label(sl):
    if sl["key"] in LANDMARK: return LANDMARK[sl["key"]]
    if sl["design"] == "":
        return PH_TEXT.replace("{name}", PH_NAME.get(sl["kind"], sl["kind"].capitalize()))
    if sl["kind"] == "shop-house":
        m = re.match(r"design\.D\.([a-z]+)", sl["design"])
        return SHOP.get(m.group(1), "Shop") if m else "Shop"
    return KIND.get(sl["kind"], sl["kind"].capitalize())

# ------------------------------------------------------------------ route over street and lane centrelines
def build_graph():
    nodes, edges = [], {}
    def add_line(pts, step=4.0):
        ids, out = [], []
        for (ax, az), (bx, bz) in zip(pts, pts[1:]):
            n = max(1, int(math.hypot(bx - ax, bz - az) / step))
            for k in range(n): out.append((ax + (bx - ax) * k / n, az + (bz - az) * k / n))
        out.append(pts[-1])
        for p in out:
            nodes.append(p); ids.append(len(nodes) - 1)
        for a, b in zip(ids, ids[1:]):
            d = math.dist(nodes[a], nodes[b]); edges.setdefault(a, []).append((b, d)); edges.setdefault(b, []).append((a, d))
        return ids
    for st in ST["streets"]: add_line(pairs(st["pts"]))
    for ln in ST["lanes"]: add_line(pairs(ln["pts"]))
    grid = {}
    for i, (x, z) in enumerate(nodes): grid.setdefault((int(x // 6), int(z // 6)), []).append(i)
    for i, (x, z) in enumerate(nodes):   # junctions: link nodes of different lines closer than 6 m
        gx, gz = int(x // 6), int(z // 6)
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for j in grid.get((gx + dx, gz + dz), []):
                    if j > i:
                        d = math.dist(nodes[i], nodes[j])
                        if d < 6: edges.setdefault(i, []).append((j, d)); edges.setdefault(j, []).append((i, d))
    return nodes, edges

def route(a, b):
    nodes, edges = build_graph()
    na = min(range(len(nodes)), key=lambda i: math.dist(nodes[i], a))
    nb = min(range(len(nodes)), key=lambda i: math.dist(nodes[i], b))
    dist, prev, pq = {na: 0}, {}, [(0, na)]
    while pq:
        d, u = heapq.heappop(pq)
        if u == nb: break
        if d > dist[u]: continue
        for v, w in edges.get(u, []):
            if d + w < dist.get(v, 1e18): dist[v] = d + w; prev[v] = u; heapq.heappush(pq, (d + w, v))
    path, u = [nb], nb
    while u != na: u = prev[u]; path.append(u)
    pts = [a] + [nodes[i] for i in reversed(path)] + [b]
    simp = [pts[0]]   # drop collinear points
    for i in range(1, len(pts) - 1):
        (ax, az), (bx, bz), (cx, cz) = simp[-1], pts[i], pts[i + 1]
        if abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax)) > 0.5: simp.append(pts[i])
    simp.append(pts[-1])
    return simp

def along(pts, frac):
    segs = [math.dist(p, q) for p, q in zip(pts, pts[1:])]
    total, want = sum(segs), sum(segs) * frac
    for (p, q), L in zip(zip(pts, pts[1:]), segs):
        if want <= L:
            t = want / L if L else 0
            pos = (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)
            heading = math.degrees(math.atan2(q[0] - p[0], q[1] - p[1])) % 360   # 0 = north, 90 = east
            return pos, heading, total - total * frac
        want -= L
    return pts[-1], 0, 0

# ------------------------------------------------------------------ the SVG
def build_svg(standalone):
    o = []
    font_attr = ' font-family="Noto Sans, DejaVu Sans, sans-serif"' if standalone else ""
    o.append(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {S} {S}" class="kmap"{font_attr} shape-rendering="geometricPrecision">')
    o.append('<defs><pattern id="kh-hatch" width="3" height="3" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
             f'<rect width="3" height="3" fill="{hexc(TONE["home"])}" opacity="0.35"/>'
             f'<rect width="1" height="3" fill="{hexc(TONE["hatch"])}"/></pattern>'
             f'<pattern id="kh-water" width="14" height="6" patternUnits="userSpaceOnUse"><rect width="14" height="6" fill="{hexc(TONE["water"])}"/>'
             f'<rect x="2" y="2" width="6" height="0.6" fill="{hexc(LINE)}" opacity="0.45"/></pattern></defs>')
    o.append(f'<rect width="{S}" height="{S}" fill="{hexc(TONE["land"])}"/>')
    we = pairs(ST["waterEdge"])
    o.append(f'<polygon class="water" fill="url(#kh-water)" points="{path_pts(ST["waterEdge"])} {S},{V(we[-1][1])} {S},{V(we[0][1])}"/>')
    for os_ in ST["openSpaces"]:
        fill = TONE["promenade"]   # the promenade and Vav Chowk are paved
        o.append(f'<polygon fill="{hexc(fill)}" points="{path_pts(os_["poly"])}" data-n="{esc(os_["name"])}" class="slot"/>')
    # slots
    o.append('<g class="slots">')
    for sl in M4["slots"]:
        ph = sl["design"] == ""
        grp = GROUP.get(sl["kind"], "home")
        if ph and sl["kind"] in ("ruin", "abandoned"): style = f'fill="none" stroke="{hexc(LINE)}" stroke-width="0.6" stroke-dasharray="1.5 1.5"'
        elif grp == "green": style = f'fill="{hexc(TONE["green"])}" stroke="{hexc(TONE["hatch"])}" stroke-width="0.5" stroke-dasharray="2 1"'
        elif ph and grp != "civic": style = f'fill="url(#kh-hatch)" stroke="{hexc(TONE["hatch"])}" stroke-width="0.4"'
        elif grp == "civic": style = f'fill="{hexc(TONE[grp])}" stroke="{hexc(IVORY)}" stroke-width="0.8"'
        else: style = f'fill="{hexc(TONE[grp])}"'
        dst, street = nearest_street(sl["cx"], sl["cz"])
        where = street if dst < 30 else f"a lane off {street}"
        cls = "slot" + (" lm" if sl["key"] in LANDMARK else "")
        o.append(f'<polygon class="{cls}" {style} points="{path_pts(sl["poly"])}" data-n="{esc(slot_label(sl))}" data-s="{esc(where)}"/>')
    o.append("</g>")
    # lanes, then streets on top
    o.append(f'<g class="lanes" fill="none" stroke="{hexc(TONE["lane"])}" stroke-linecap="round" stroke-linejoin="round">')
    for ln in ST["lanes"]:
        o.append(f'<polyline class="st" points="{path_pts(ln["pts"])}" stroke-width="{ln["width"]}" data-n="{esc(ln["kind"].capitalize())}"/>')
    o.append("</g><g class=\"streets\">")
    for st in ST["streets"]:
        o.append(f'<polygon class="st" fill="{hexc(TONE[st["cls"] if st["cls"] in TONE else "street"])}" points="{path_pts(st["poly"])}" data-n="{esc(st["name"])}"/>')
    o.append("</g>")
    o.append(f'<g class="chowks" fill="{hexc(TONE["lane"])}">' +
             "".join(f'<circle class="st" cx="{U(c["x"])}" cy="{V(c["z"])}" r="{c["r"]}" data-n="Chowk"/>' for c in ST["chowks"]) + "</g>")
    o.append(f'<g class="gates" fill="{hexc(IVORY)}" stroke="{hexc(INK)}" stroke-width="0.6">' +
             "".join(f'<rect class="st" x="{U(g["x"]) - 2}" y="{V(g["z"]) - 2}" width="4" height="4" data-n="Pol gate"/>' for g in ST["gates"]) + "</g>")
    # labels (font size is set per zoom by hud.js; the standalone file gets fixed sizes)
    o.append(f'<g class="labels" fill="{hexc(IVORY)}" stroke="{hexc(INK)}" paint-order="stroke" stroke-linejoin="round">')
    for st in ST["streets"]:
        p = pairs(st["pts"]); (ax, az), (bx, bz) = p[0], p[-1]
        mx, mz = (ax + bx) / 2, (az + bz) / 2
        if st["id"] == "RD-000042": mx = -4300   # keep Station Road's name clear of the bazaar label
        vert = abs(bx - ax) < abs(bz - az)
        rot = f' transform="rotate(-90 {U(mx)} {V(mz)})"' if vert else ""
        size = ' font-size="9" stroke-width="2.4"' if standalone else ""
        o.append(f'<text class="lbl-street" x="{U(mx)}" y="{V(mz)}" text-anchor="middle" dominant-baseline="central"{rot}{size}>{esc(st["name"])}</text>')
    for sl in M4["slots"]:
        if sl["key"] in LANDMARK and sl["key"] != "slot.k.family-home":
            size = ' font-size="7" stroke-width="2"' if standalone else ""
            o.append(f'<text class="lbl-place" x="{U(sl["cx"])}" y="{V(sl["cz"])}" text-anchor="middle" dominant-baseline="central"{size}>{esc(LANDMARK[sl["key"]])}</text>')
    for os_ in ST["openSpaces"]:
        p = pairs(os_["poly"]); cx = sum(a for a, _ in p) / len(p); cz = sum(b for _, b in p) / len(p)
        size = ' font-size="7" stroke-width="2"' if standalone else ""
        nm = os_["name"].split(" (")[0]
        rot = f' transform="rotate(-90 {U(cx)} {V(cz)})"' if "promenade" in os_["key"] else ""
        o.append(f'<text class="lbl-place" x="{U(cx)}" y="{V(cz)}" text-anchor="middle" dominant-baseline="central"{rot}{size}>{esc(nm)}</text>')
    o.append("</g></svg>")
    return "\n".join(o)

def main():
    os.makedirs(os.path.join(HERE, "map"), exist_ok=True)
    # fonts.css: pixel fonts embedded; the body sans is the system Noto Sans (OFL) with DejaVu Sans as the fallback
    css = ["/* Generated by build.py. Silkscreen Bold and Pixelify Sans: SIL OFL 1.1 (licences beside the TTFs in "
           "Assets/Resources/KesarUI/Fonts). Embedded as data URIs so nothing is fetched at run time. */"]
    for fam, fn in (("KH Silkscreen", "Silkscreen-Bold.ttf"), ("KH Pixelify", "PixelifySans.ttf")):
        with open(os.path.join(ROOT, "Assets/Resources/KesarUI/Fonts", fn), "rb") as f:
            b64 = base64.b64encode(f.read()).decode()
        css.append(f'@font-face{{font-family:"{fam}";src:url(data:font/ttf;base64,{b64}) format("truetype");font-display:block}}')
    css.append('@font-face{font-family:"KH Sans";src:local("Noto Sans"),local("NotoSans-Regular"),local("DejaVu Sans");font-weight:400}')
    css.append('@font-face{font-family:"KH Sans";src:local("Noto Sans Bold"),local("NotoSans-Bold"),local("DejaVu Sans Bold");font-weight:700}')
    with open(os.path.join(HERE, "fonts.css"), "w") as f: f.write("\n".join(css) + "\n")

    with open(os.path.join(HERE, "map", "kesar_map.svg"), "w") as f: f.write(build_svg(True) + "\n")

    job = JOBS["jobs"][0]
    a, b = tuple(job["pickup"]["point"]["at"][0::2]), tuple(job["dropoff"]["point"]["at"][0::2])
    r = route(a, b)
    length = sum(math.dist(p, q) for p, q in zip(r, r[1:]))
    (px, pz), head, left = along(r, 0.45)
    _, head0, _ = along(r, 0.0)
    street_now = nearest_street(px, pz)[1]
    def dist_of(n): return next(d["name"] for d in M4["districts"] if d["key"] == n)
    scen = {
        "route": [[U(x), V(z)] for x, z in r], "routeLen": round(length), "routeLenData": job["route_m"],
        "pickup": {"uv": [U(a[0]), V(a[1])], "name": job["pickup"]["name"], "street": job["pickup"]["street"]},
        "dropoff": {"uv": [U(b[0]), V(b[1])], "name": job["dropoff"]["name"].split(",")[0], "street": job["dropoff"]["street"]},
        "atShop": {"uv": [U(a[0]), V(a[1])], "heading": round(job["pickup"]["point"]["facing_deg"]), "left": round(length), "street": job["pickup"]["street"]},
        "onWay": {"uv": [round(U(px), 1), round(V(pz), 1)], "heading": round(head), "left": round(left), "street": street_now},
        "district": dist_of("dist.k.bazaar-ghats").split(": ")[-1],
        "job": {"title": job["title"], "pay": job["pay"], "collect": job["texts"]["collect_prompt"],
                "deliver": job["texts"]["deliver_prompt"], "hint": job["hint"]},
        "home": [U(-4275.0), V(1376.0)],
        "police": [[U(-4248.0), V(1092.0)], [U(-4300), V(1240)]],   # two illustrative police pips for the M1 wanted state
    }
    with open(os.path.join(HERE, "map", "kesar_map.js"), "w") as f:
        f.write("/* Generated by build.py from the frozen Kesar data (read only). */\n")
        f.write("window.KESAR_MAP = " + json.dumps({"svg": build_svg(False), "size": S, "scenario": scen, "tones": {k: hexc(v) for k, v in TONE.items()}}) + ";\n")

    for w, h in ((1280, 720), (1600, 900), (1920, 1080)):
        with open(os.path.join(HERE, f"hud_{w}x{h}.html"), "w") as f:
            f.write(f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>HUD v1 concept - {w} x {h}</title>
<link rel="stylesheet" href="fonts.css"><link rel="stylesheet" href="hud.css"></head>
<body class="page" data-w="{w}" data-h="{h}">
<div class="bar"><a href="index.html">Index</a> <b>HUD v1, {w} x {h}</b> <span class="tag">Concept only, NOT approved</span>
<span id="controls"></span></div>
<div id="stage"></div>
<p class="foot">View at browser zoom 100 % (Ctrl+0); the frame is drawn at exactly {w} x {h} CSS px. Press <b>M</b> (or the MAP button) for the
full-screen map. In the map: W A S D or arrows pan, + and - zoom (two-finger scroll too), C centres on you, Enter sets a waypoint at
the crosshair, X clears it, L hides labels, M or Esc closes. A single click on the map centres it there; nothing needs a drag.</p>
<script src="map/kesar_map.js"></script><script src="hud.js"></script><script>KH.mountHud({w}, {h});</script>
</body></html>
""")
    print(f"route {round(length)} m (job data says {job['route_m']} m); on-the-way point on {street_now}, heading {round(head)}, {round(left)} m left")

if __name__ == "__main__":
    main()
