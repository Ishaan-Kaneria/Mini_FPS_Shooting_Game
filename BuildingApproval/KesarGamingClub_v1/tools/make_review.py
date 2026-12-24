"""Draws the checkpoint-1 SVGs and Review.html for the gaming club (agent 8). Pure Python, no Blender, no Unity.

Run from the project root (after tools/site_facts.py):
    python3 BuildingApproval/KesarGamingClub_v1/tools/make_review.py
Reads sites.json, tools/plans.py, tools/cabinet.py and the frozen map (read-only). Writes svg/*.svg and Review.html.
"""
import html, json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.dirname(HERE)
ROOT = os.path.abspath(os.path.join(FOLDER, "..", ".."))
sys.path.insert(0, HERE)
import plans  # noqa: E402
import cabinet  # noqa: E402

SVG_DIR = os.path.join(FOLDER, "svg")
os.makedirs(SVG_DIR, exist_ok=True)

INK, PAPER, GRID = "#2b2723", "#fbf8f2", "#e7e1d6"
SAFFRON, TEAL, PLUM = "#d9822b", "#2a9d8f", "#8e5ea2"
CAND_COL = {"A": SAFFRON, "B": TEAL, "C": PLUM}
ZONE_FILL = {"public": "#f3ecdf", "staff": "#efe3c8", "service": "#e2e0dc", "wet": "#dfe9ec", "private": "#ece8f0",
             "out": "#f6f3ec", "ruin": "#e9e2d8"}
GLOW = "filter='url(#glow)'"
FONT = "font-family='DejaVu Sans, Arial, sans-serif'"

def esc(s):
    return html.escape(str(s), quote=True)

def load(p):
    with open(os.path.join(ROOT, p)) as f:
        return json.load(f)

def write(name, body, w, h):
    svg = (f"<svg xmlns='http://www.w3.org/2000/svg' width='{w:.0f}' height='{h:.0f}' viewBox='0 0 {w:.0f} {h:.0f}' "
           f"{FONT} font-size='11'>\n<rect width='100%' height='100%' fill='{PAPER}'/>\n" + "\n".join(body) + "\n</svg>\n")
    with open(os.path.join(SVG_DIR, name), "w") as f:
        f.write(svg)
    return svg

def text(x, y, s, size=11, anchor="start", weight="normal", fill=INK, rot=None, italic=False):
    tr = f" transform='rotate({rot} {x:.1f} {y:.1f})'" if rot is not None else ""
    st = " font-style='italic'" if italic else ""
    return (f"<text x='{x:.1f}' y='{y:.1f}' font-size='{size}' text-anchor='{anchor}' font-weight='{weight}' "
            f"fill='{fill}'{st}{tr}>{esc(s)}</text>")

# ---------------------------------------------------------------- site map
def site_map(sites):
    M = load("WorldPlan/export/m4_map.json")
    G = load("WorldPlan/export/g3a_streets.json")
    R = load("Assets/Resources/KesarRoads.json")["roads"]
    X0, X1, Z0, Z1, S = -4600.0, -4140.0, 1225.0, 1532.0, 2.0
    PAD, LEG = 40, 300
    W, H = (X1 - X0) * S + 2 * PAD + LEG, (Z1 - Z0) * S + 2 * PAD + 30
    def P(x, z):
        return PAD + (x - X0) * S, PAD + 20 + (Z1 - z) * S
    def path(flat):
        return " ".join(f"{'M' if i == 0 else 'L'}{P(flat[i], flat[i+1])[0]:.1f},{P(flat[i], flat[i+1])[1]:.1f}"
                        for i in range(0, len(flat) - 1, 2))
    b = [text(PAD, 24, "Gaming club: three candidate sites (frozen M4 map, read-only)", 15, weight="bold")]
    b.append(f"<clipPath id='clip'><rect x='{PAD}' y='{PAD+20}' width='{(X1-X0)*S}' height='{(Z1-Z0)*S}'/></clipPath>")
    b.append(f"<g clip-path='url(#clip)'><rect x='{PAD}' y='{PAD+20}' width='{(X1-X0)*S}' height='{(Z1-Z0)*S}' fill='#f1ece2'/>")
    road_col = {"main_road": "#b8b0a3", "residential": "#cbc3b5", "bazaar": "#e2c48f", "pedestrian_only": "#eadcc0",
                "old_city_lane": "#d8ccb4"}
    for r in R:
        b.append(f"<path d='{path(r['pts'])}' stroke='{road_col.get(r['road'], '#ccc')}' stroke-width='{r['width']*S:.1f}' "
                 f"fill='none' stroke-linecap='butt'/>")
    for L in G["lanes"]:
        b.append(f"<path d='{path(L['pts'])}' stroke='#e8dcc4' stroke-width='{L['width']*S:.1f}' fill='none'/>")
    cand = {c["id"]: c for c in sites["candidates"]}
    alts = {a["id"] for a in sites["alternates"]}
    for s in M["slots"]:
        p = s["poly"]
        xs, zs = p[0::2], p[1::2]
        if max(xs) < X0 or min(xs) > X1 or max(zs) < Z0 or min(zs) > Z1:
            continue
        d = "M" + " L".join(f"{P(p[i], p[i+1])[0]:.1f},{P(p[i], p[i+1])[1]:.1f}" for i in range(0, len(p), 2)) + " Z"
        if s["id"] == sites["home"]["id"]:
            b.append(f"<path d='{d}' fill='#5b8db8' stroke='#2e5f87' stroke-width='1.5'/>")
        elif s["id"] in cand:
            col = CAND_COL[cand[s["id"]]["tag"]]
            b.append(f"<path d='{d}' fill='{col}' fill-opacity='0.75' stroke='{col}' stroke-width='2'/>")
        elif s["id"] in alts:
            b.append(f"<path d='{d}' fill='{TEAL}' fill-opacity='0.15' stroke='{TEAL}' stroke-width='1.2' stroke-dasharray='3 2'/>")
        elif s.get("design"):
            b.append(f"<path d='{d}' fill='#d9d3c9' stroke='#b4ab9e' stroke-width='0.6'/>")
        else:
            b.append(f"<path d='{d}' fill='#f7f3ea' stroke='#b4ab9e' stroke-width='0.6' stroke-dasharray='2 2'/>")
    for g in sites["gates"]:
        x, y = P(g["x"], g["z"])
        b.append(f"<rect x='{x-3:.1f}' y='{y-3:.1f}' width='6' height='6' fill='{INK}'/>")
    for c in sites["candidates"]:
        col = CAND_COL[c["tag"]]
        pts = c["route_from_home"]["points"]
        flat = [v for p in pts for v in p]
        b.append(f"<path d='{path(flat)}' stroke='{col}' stroke-width='2.6' fill='none' stroke-dasharray='7 4' "
                 f"stroke-linejoin='round'/>")
    b.append("</g>")
    # labels
    for r in R:
        p = r["pts"]
        mx, mz = (p[0] + p[2]) / 2, (p[1] + p[3]) / 2
        if not (X0 < mx < X1 and Z0 < mz < Z1):
            if abs(p[0] - p[2]) < 1 and X0 < p[0] < X1:       # vertical street crossing the view: label its middle
                mz = (max(Z0, min(p[1], p[3])) + min(Z1, max(p[1], p[3]))) / 2
            elif abs(p[1] - p[3]) < 1 and Z0 < p[1] < Z1:
                mx = (max(X0, min(p[0], p[2])) + min(X1, max(p[0], p[2]))) / 2
            else:
                continue                                    # outside the view: no label
        x, y = P(mx, mz)
        vertical = abs(p[0] - p[2]) < 1
        b.append(text(x + (4 if vertical else 0), y + (0 if vertical else 3.5), f"{r['name']} ({r['road'].replace('_', ' ')}, {r['width']} m)",
                      8.5, "middle", fill="#5a5248", rot=-90 if vertical else None, italic=True))
    hx, hy = P(*sites["home"]["door"])
    b.append(f"<circle cx='{hx:.1f}' cy='{hy:.1f}' r='4' fill='white' stroke='#2e5f87' stroke-width='2'/>")
    b.append(text(hx + 8, hy - 14, "Family home SLT-000003", 10, weight="bold", fill="#2e5f87"))
    b.append(text(hx + 8, hy - 3, "door (-4285, 1376)", 9, fill="#2e5f87"))
    offs = {"A": (10, 28), "B": (36, 12), "C": (0, -12)}
    for c in sites["candidates"]:
        x, y = P(*c["centre"])
        dx, dy = offs[c["tag"]]
        col = CAND_COL[c["tag"]]
        b.append(f"<circle cx='{x+dx:.1f}' cy='{y+dy:.1f}' r='10' fill='{col}'/>")
        b.append(text(x + dx, y + dy + 4, c["tag"], 12, "middle", "bold", "white"))
    # scale bar and north arrow
    sx, sy = PAD + 10, H - 22
    b.append(f"<rect x='{sx}' y='{sy}' width='{50*S}' height='5' fill='{INK}'/><rect x='{sx+50*S}' y='{sy}' width='{50*S}' height='5' fill='white' stroke='{INK}'/>")
    b.append(text(sx, sy - 4, "0", 9) + text(sx + 50 * S, sy - 4, "50", 9, "middle") + text(sx + 100 * S, sy - 4, "100 m", 9, "middle"))
    nx, ny = PAD + (X1 - X0) * S - 20, PAD + 45
    b.append(f"<path d='M{nx},{ny-18} L{nx-7},{ny+6} L{nx},{ny} L{nx+7},{ny+6} Z' fill='{INK}'/>" + text(nx, ny + 20, "N", 11, "middle", "bold"))
    # legend
    lx, ly = PAD + (X1 - X0) * S + 20, PAD + 30
    b.append(text(lx, ly, "Candidates", 12, weight="bold"))
    ly += 8
    for c in sites["candidates"]:
        col = CAND_COL[c["tag"]]
        ly += 20
        b.append(f"<rect x='{lx}' y='{ly-11}' width='14' height='14' fill='{col}'/>")
        b.append(text(lx + 20, ly, f"{c['tag']}  {c['id']}  {c['size_m']} m", 10.5, weight="bold"))
        ly += 14
        b.append(text(lx + 20, ly, f"{c['kind']}; walk ~{c['route_from_home']['length_m']:.0f} m", 9.5))
        ly += 12
        b.append(text(lx + 20, ly, f"straight line {c['straight_from_home_door_m']:.0f} m", 9.5))
    ly += 26
    items = [("#5b8db8", "solid", "Family home (SLT-000003)"), ("#d9d3c9", "solid", "Placement with a design"),
             ("#f7f3ea", "dash", "WORLD-004 placeholder slot"), (TEAL, "alt", "Same-size alternates for B"),
             (INK, "gate", "Pol gate (lane entry)")]
    for col, kind, lab in items:
        if kind == "gate":
            b.append(f"<rect x='{lx+4}' y='{ly-8}' width='6' height='6' fill='{INK}'/>")
        else:
            dash = " stroke-dasharray='3 2'" if kind in ("dash", "alt") else ""
            op = " fill-opacity='0.2'" if kind == "alt" else ""
            b.append(f"<rect x='{lx}' y='{ly-11}' width='14' height='12' fill='{col}'{op} stroke='#8d8478'{dash}/>")
        b.append(text(lx + 20, ly, lab, 9.5))
        ly += 17
    b.append(f"<path d='M{lx},{ly} L{lx+14},{ly}' stroke='{INK}' stroke-width='2.5' stroke-dasharray='7 4'/>")
    b.append(text(lx + 20, ly + 3, "Walking route from the home door", 9.5))
    ly += 22
    for ln in ["Routes follow street centre lines and the", "3 m block lanes of g3a (+-10 m).",
               "SLT-001631 (B) is reached through pol gate", "GTE-000012 on Vav Road; it stands 5.5 m",
               "across the lane from the playground SLT-001624", "(the recommended basketball court)."]:
        b.append(text(lx, ly, ln, 9, fill="#5a5248"))
        ly += 12
    return write("site_map.svg", b, W, H)

# ---------------------------------------------------------------- plans
def rect(x0, y0, x1, y1, P, fill="none", stroke=INK, sw=1.0, extra=""):
    ax, ay = P(x0, y1)
    bx, by = P(x1, y0)
    return (f"<rect x='{min(ax,bx):.1f}' y='{min(ay,by):.1f}' width='{abs(bx-ax):.1f}' height='{abs(by-ay):.1f}' "
            f"fill='{fill}' stroke='{stroke}' stroke-width='{sw}' {extra}/>")

def dim_h(x0, x1, y, P, label, off=18, size=9.5):
    a, b_ = P(x0, y), P(x1, y)
    yy = a[1] + off
    return (f"<path d='M{a[0]:.1f},{yy:.1f} L{b_[0]:.1f},{yy:.1f} M{a[0]:.1f},{yy-4:.1f} L{a[0]:.1f},{yy+4:.1f} "
            f"M{b_[0]:.1f},{yy-4:.1f} L{b_[0]:.1f},{yy+4:.1f}' stroke='{INK}' stroke-width='0.8'/>"
            + text((a[0] + b_[0]) / 2, yy - 3, label, size, "middle"))

def dim_v(y0, y1, x, P, label, off=-18, size=9.5):
    a, b_ = P(x, y0), P(x, y1)
    xx = a[0] + off
    return (f"<path d='M{xx:.1f},{a[1]:.1f} L{xx:.1f},{b_[1]:.1f} M{xx-4:.1f},{a[1]:.1f} L{xx+4:.1f},{a[1]:.1f} "
            f"M{xx-4:.1f},{b_[1]:.1f} L{xx+4:.1f},{b_[1]:.1f}' stroke='{INK}' stroke-width='0.8'/>"
            + text(xx - 4, (a[1] + b_[1]) / 2, label, size, "middle", rot=-90))

def cabinets_svg(cabs, P, s):
    out = []
    for i, c in enumerate(cabs):
        out.append(rect(*c["stand"], P, fill=TEAL, stroke=TEAL, sw=0.6, extra="fill-opacity='0.14' stroke-dasharray='2 2'"))
        out.append(rect(*c["body"], P, fill="#6f6860", stroke=INK, sw=0.8))
        x0, y0, x1, y1 = c["body"]
        # screen edge toward the player
        if c["face"] == "+x":
            out.append(rect(x1 - 0.12, y0 + 0.08, x1 - 0.05, y1 - 0.08, P, fill=SAFFRON, stroke="none"))
        elif c["face"] == "-x":
            out.append(rect(x0 + 0.05, y0 + 0.08, x0 + 0.12, y1 - 0.08, P, fill=SAFFRON, stroke="none"))
        sx, sy = P((c["stand"][0] + c["stand"][2]) / 2, (c["stand"][1] + c["stand"][3]) / 2)
        out.append(f"<circle cx='{sx:.1f}' cy='{sy:.1f}' r='{0.3*s:.1f}' fill='none' stroke='{TEAL}' stroke-width='0.8'/>")
    return out

def door_svg(d, P, s):
    (x0, y0, x1, y1) = d["at"]
    a, b_ = P(x0, y0), P(x1, y1)
    out = [f"<path d='M{a[0]:.1f},{a[1]:.1f} L{b_[0]:.1f},{b_[1]:.1f}' stroke='{PAPER}' stroke-width='5'/>"]
    L = math.dist(a, b_)
    horiz = abs(y1 - y0) < 1e-6
    leaves = d["leaves"]
    col = "#b24a3a" if d.get("normally_shut") and "Emergency" in d["name"] else INK
    if horiz:
        # swing toward +y (in) or -y (out); y axis is flipped in svg
        sgn = -1 if d["swing"] == "in" else 1
        if len(leaves) == 2:
            for hx, w, dirn in ((a[0], leaves[0] * s, 1), (b_[0], leaves[1] * s, -1)):
                out.append(f"<path d='M{hx:.1f},{a[1]:.1f} L{hx:.1f},{a[1]+sgn*w:.1f} A{w:.1f},{w:.1f} 0 0 {1 if (dirn*sgn)<0 else 0} "
                           f"{hx+dirn*w:.1f},{a[1]:.1f}' fill='none' stroke='{col}' stroke-width='0.8'/>")
        else:
            w = L
            out.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{a[0]:.1f},{a[1]+sgn*w:.1f} A{w:.1f},{w:.1f} 0 0 {0 if sgn>0 else 1} "
                       f"{b_[0]:.1f},{a[1]:.1f}' fill='none' stroke='{col}' stroke-width='0.8'/>")
    else:
        sgn = 1 if d["swing"] == "in" else -1     # in = toward +x for walls at x
        if d["swing"] == "out-left":
            sgn = -1
        w = L
        out.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{a[0]+sgn*w:.1f},{a[1]:.1f} A{w:.1f},{w:.1f} 0 0 {1 if sgn>0 else 0} "
                   f"{a[0]:.1f},{b_[1]:.1f}' fill='none' stroke='{col}' stroke-width='0.8'/>")
    return out

def plan_b():
    p = plans.PLAN_B
    S, PADL, PADT = 40.0, 90, 92
    W_, D_ = p["size"]
    LEG = 330
    W, H = W_ * S + PADL + 60 + LEG, D_ * S + PADT + 120
    def P(x, y):
        return PADL + x * S, PADT + (D_ - y) * S
    b = [text(20, 26, "Plan B, SLT-001631 (18 x 12 m, 216 m2): Lattoo Game Club, provisional measured plan, 1:100 at print",
              14, weight="bold"),
         text(20, 44, "Single storey, 4.2 m floor to roof, plinth 0.15 m. x across the lane frontage (0 = north corner), "
                      "y into the plot. Grid 1 m.", 10, fill="#5a5248")]
    for i in range(int(W_) + 1):
        x, _ = P(i, 0)
        b.append(f"<path d='M{x:.1f},{PADT} L{x:.1f},{PADT + D_*S}' stroke='{GRID}' stroke-width='0.6'/>")
    for j in range(int(D_) + 1):
        _, y = P(0, j)
        b.append(f"<path d='M{PADL},{y:.1f} L{PADL + W_*S},{y:.1f}' stroke='{GRID}' stroke-width='0.6'/>")
    # lane
    lx0, ly0 = P(-1.5, -0.3)
    b.append(f"<rect x='{lx0:.1f}' y='{P(0,-0.3)[1]:.1f}' width='{(W_+3)*S:.1f}' height='{3*S:.1f}' fill='#eadcc4'/>")
    b.append(text(P(W_ / 2, 0)[0], P(0, -2.0)[1], "Main lane of the block, 3 m, pedestrian (from Vav Road gate GTE-000012, ~71 m north)",
                  10, "middle", italic=True))
    for name, r, kind in p["zones"]:
        b.append(rect(*r, P, fill=ZONE_FILL[kind], stroke="none"))
    # outer walls (as a thick outline of the envelope 0..12, 1.2..18)
    ex0, ey0, ex1, ey1 = 0.0, 1.2, W_, D_
    b.append(rect(ex0 + plans.WALL / 2, ey0 + plans.WALL / 2, ex1 - plans.WALL / 2, ey1 - plans.WALL / 2, P,
                  stroke=INK, sw=plans.WALL * S))
    for r, kind in p["partitions"]:
        b.append(rect(*r, P, fill=INK if kind == "full" else "#8d8478", stroke="none"))
    for name, r in p["windows"]:
        a, c = P(r[0], r[1]), P(r[2], r[3])
        b.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{c[0]:.1f},{c[1]:.1f}' stroke='#9fc4cf' stroke-width='5'/>")
    for d in p["doors"]:
        b += door_svg(d, P, S)
    for name, r in p["openings"]:
        a, c = P(r[0], r[1]), P(r[2], r[3])
        b.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{c[0]:.1f},{c[1]:.1f}' stroke='{PAPER}' stroke-width='5'/>")
    for name, r in p["furniture"]:
        fill = "#c9b79a" if "Desk" in name or "Bench" in name or "ounter" in name else "#d8d2c8"
        if "fridge" in name:
            fill = "#b9d2d6"
        b.append(rect(*r, P, fill=fill, stroke="#6d655b", sw=0.7))
    for x, y in p["stools"]:
        cx, cy = P(x, y)
        b.append(f"<circle cx='{cx:.1f}' cy='{cy:.1f}' r='{0.2*S:.1f}' fill='#c9b79a' stroke='#6d655b' stroke-width='0.7'/>")
    b += cabinets_svg(p["cabinets"], P, S)
    for x, y in p["fans"]:
        cx, cy = P(x, y)
        b.append(f"<circle cx='{cx:.1f}' cy='{cy:.1f}' r='{0.6*S:.1f}' fill='none' stroke='#8d8478' stroke-dasharray='3 3'/>")
    for x, y in p["roof_vents"]:
        cx, cy = P(x, y)
        b.append(f"<circle cx='{cx:.1f}' cy='{cy:.1f}' r='{0.3*S:.1f}' fill='none' stroke='{PLUM}' stroke-width='1.2'/>"
                 f"<path d='M{cx-0.3*S:.1f},{cy:.1f} L{cx+0.3*S:.1f},{cy:.1f} M{cx:.1f},{cy-0.3*S:.1f} L{cx:.1f},{cy+0.3*S:.1f}' stroke='{PLUM}'/>")
    for name, r in p["ac_indoor"]:
        b.append(rect(*r, P, fill="none", stroke=PLUM, sw=1, extra="stroke-dasharray='3 2'"))
    name, r = p["sign"]
    b.append(rect(*r, P, fill="none", stroke=SAFFRON, sw=1.4, extra="stroke-dasharray='6 3'"))
    b.append(rect(4.8, 0.1, 6.6, 1.1, P, fill="#e6dccb", stroke="#8d8478", sw=0.8))
    ra, rb = P(4.95, 0.6), P(6.45, 0.6)
    b.append(f"<path d='M{ra[0]:.1f},{ra[1]:.1f} L{rb[0]:.1f},{rb[1]:.1f} M{rb[0]-6:.1f},{rb[1]-4:.1f} L{rb[0]:.1f},{rb[1]:.1f} L{rb[0]-6:.1f},{rb[1]+4:.1f}' stroke='{INK}' fill='none'/>")
    # entrance point
    ex, ey = P(p["entrance_x"], 0)
    b.append(f"<path d='M{ex:.1f},{ey+16:.1f} L{ex-7:.1f},{ey+28:.1f} L{ex+7:.1f},{ey+28:.1f} Z' fill='{TEAL}'/>")
    b.append(text(ex + 10, ey + 28, "slot entrance (x 3.95)", 9, fill=TEAL, weight="bold"))
    # zone labels
    lab_at = {"Entry, waiting": (2.6, 3.3), "Reception + refreshment (staff side)": (10.35, 4.0),
              "Arcade hall": (8.0, 11.3), "Gaming-desk bay": (8.4, 14.2), "Corridor to emergency exit": (2.4, 12.55),
              "WC lobby + basin": (2.9, 15.0), "Electrical and equipment": (1.2, 14.0), "WC (accessible)": (1.2, 16.0),
              "Store and cleaning": (4.6, 14.0), "WC": (4.55, 16.1), "Otla, steps and ramp (outside)": (9.6, 0.45)}
    short = {"Reception + refreshment (staff side)": "Reception + chai", "Corridor to emergency exit": "Corridor",
             "WC lobby + basin": "Lobby", "Electrical and equipment": "Elec.", "WC (accessible)": "WC acc.",
             "Store and cleaning": "Store", "Otla, steps and ramp (outside)": "Otla + ramp 1:12"}
    for name, r, kind in p["zones"]:
        if name in lab_at:
            x, y = P(*lab_at[name])
            vertical = name in ("WC lobby + basin",)
            b.append(text(x, y, short.get(name, name), 10 if len(short.get(name, name)) > 6 else 9.5, "middle", "bold",
                          rot=-90 if vertical else None))
    # dimensions
    b.append(dim_h(0, W_, 0, P, "12.00", off=60))
    b.append(dim_v(0, D_, 0, P, "18.00", off=-52))
    b.append(dim_v(1.2, 5.2, 0, P, "4.00", off=-26, size=8.5))
    b.append(dim_v(5.2, 12.0, 0, P, "6.80", off=-26, size=8.5))
    b.append(dim_v(12.0, D_, 0, P, "6.00", off=-26, size=8.5))
    b.append(dim_v(0, 1.2, 0, P, "1.2", off=-26, size=8.5))
    b.append(dim_h(0.23, 1.98, 10.3, P, "0.85 + 0.90", off=-8, size=8))
    b.append(dim_h(1.98, 3.6, 10.3, P, "aisle 1.62", off=-8, size=8))
    b.append(dim_h(3.2, 4.7, 1.2, P, "1.50", off=-14, size=8))
    # neighbours
    nx, ny = P(-0.4, 12.6)
    b.append(text(nx - 6, ny, "3.3 m open strip -> courtyard SLT-001652", 8.5, "middle", rot=-90, fill="#5a5248", italic=True))
    sx_, sy_ = P(W_ + 0.45, 9.0)
    b.append(text(sx_ + 4, sy_, "0.92 m to SLT-001630 (vacant plot)", 8.5, "middle", rot=-90, fill="#5a5248", italic=True))
    rx, ry = P(W_ / 2, D_ + 0.5)
    b.append(text(rx, ry + 8, "Rear: 0.68 m to SLT-001640 (courtyard); house SLT-001645 1.8 m to the north-east", 8.5,
                  "middle", fill="#5a5248", italic=True))
    # legend
    lx, ly = PADL + W_ * S + 70, PADT + 4
    b.append(text(lx, ly, "Key", 12, weight="bold"))
    ly += 18
    def key(draw, lab):
        nonlocal ly
        b.append(draw)
        b.append(text(lx + 26, ly + 1, lab, 9.5))
        ly += 18
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='10' fill='#6f6860'/><rect x='{lx+14}' y='{ly-8}' width='3' height='8' fill='{SAFFRON}'/>",
        "Arcade cabinet 0.70 x 0.85 (screen side)")
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='10' fill='{TEAL}' fill-opacity='0.15' stroke='{TEAL}' stroke-dasharray='2 2'/>",
        "Player standing zone 0.70 x 0.90")
    key(f"<circle cx='{lx+9}' cy='{ly-4}' r='6' fill='none' stroke='{TEAL}'/>", "Player capsule r 0.30 at the stand anchor")
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='10' fill='#c9b79a' stroke='#6d655b'/>", "Desk, bench, counter")
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='10' fill='#b9d2d6' stroke='#6d655b'/>", "Drinks fridge (real storage)")
    key(f"<circle cx='{lx+9}' cy='{ly-4}' r='6' fill='none' stroke='#8d8478' stroke-dasharray='3 3'/>", "Ceiling fan")
    key(f"<circle cx='{lx+9}' cy='{ly-4}' r='5' fill='none' stroke='{PLUM}'/>", "Roof turbo ventilator (extract)")
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='10' fill='none' stroke='{PLUM}' stroke-dasharray='3 2'/>", "Split AC, high level")
    key(f"<path d='M{lx},{ly-4} L{lx+18},{ly-4}' stroke='#9fc4cf' stroke-width='5'/>", "Window / high louvres")
    key(f"<rect x='{lx}' y='{ly-9}' width='18' height='4' fill='#8d8478'/>", "Half-height partition 1.1 m")
    key(f"<path d='M{lx},{ly} L{lx},{ly-12} A12,12 0 0 1 {lx+12},{ly}' fill='none' stroke='#b24a3a'/>", "Emergency exit, opens out")
    ly += 8
    b.append(text(lx, ly, "Interior list (brief)", 12, weight="bold"))
    ly += 16
    rows = [("Entrance + signage", "1.5 m glazed pair, fascia sign"), ("Reception counter", "3.3 m, staff side 2.2 m"),
            ("Arcade machines", "10 (6 wall + 4 island)"), ("Waiting benches", "2 x 3.0 m + spectator 3.0 m"),
            ("Gaming desks", "6 (3 rear, 3 side)"), ("Refreshment", "chai counter, fridge, 2 stools"),
            ("Electrical / equipment", "4.1 m2, DB, inverter, rack"), ("Circulation", "aisles 1.5-1.6 m, doors 1.5/1.0"),
            ("Ventilation", "louvres, 2 roof vents, 3 fans, 2 AC"), ("Emergency exit", "1.0 m, north wall, to the strip"),
            ("Toilets", "1 accessible + 1 standard, lobby basin")]
    for k, v in rows:
        b.append(text(lx, ly, k, 9.5, weight="bold"))
        b.append(text(lx + 128, ly, v, 9.5))
        ly += 14
    ly += 10
    b.append(text(lx, ly, "Areas (m2, inside walls)", 12, weight="bold"))
    ly += 16
    for name, r, kind in p["zones"]:
        if kind == "out":
            continue
        a = (r[2] - r[0]) * (r[3] - r[1])
        if name == "Arcade hall":
            a -= (12 - plans.WALL - 8.9) * (6.2 - 5.2)
        b.append(text(lx, ly, name, 9.5) + text(lx + 250, ly, f"{a:.1f}", 9.5, "end"))
        ly += 13
    gross = W_ * (D_ - 1.2)
    b.append(text(lx, ly + 4, "Built envelope 12.0 x 16.8", 9.5, weight="bold") + text(lx + 250, ly + 4, f"{gross:.1f}", 9.5, "end", "bold"))
    return write("plan_B_SLT-001631.svg", b, W, H)

def plan_a():
    p = plans.PLAN_A
    S, PADL, PADT = 34.0, 70, 70
    W_, D_ = p["size"]
    W, H = W_ * S + PADL + 360, D_ * S + PADT + 90
    def P(x, y):
        return PADL + (x + 3.0) * S, PADT + (D_ - y) * S
    b = [text(20, 26, "Plan A, SLT-000054: D Shop-House shell as a gaming parlour (ground floor)", 14, weight="bold"),
         text(20, 44, "Same plot, doors and shell as design.D.closed-a; only the fit-out changes. 6 x 16 m plot, 3 storeys.",
              10, fill="#5a5248")]
    b.append(f"<rect x='{P(-4,0)[0]:.1f}' y='{P(0,0)[1]:.1f}' width='{8*S:.1f}' height='{2*S:.1f}' fill='#e2c48f'/>")
    b.append(text(P(0, 0)[0], P(0, -0.9)[1], "Manek Bazaar footway + carriageway (bazaar, 9 m)", 9.5, "middle", italic=True))
    for name, r, kind in p["zones"]:
        b.append(rect(*r, P, fill=ZONE_FILL[kind], stroke="#6d655b", sw=1.0))
        cx, cy = P((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)
        if (r[2] - r[0]) < 3:
            b.append(text(cx + 3, cy, name, 8.5, "middle", rot=-90))
        else:
            b.append(text(cx + (34 if "Arcade" in name else 0), cy - (60 if "Arcade" in name else 0), name.replace("(was shop)", "24.5 m2 (was the shop)"), 9, "middle", "bold"))
    b.append(rect(-3.0, 0.8, 3.0, 11.0, P, stroke=INK, sw=4))
    for name, r in p["furniture"]:
        b.append(rect(*r, P, fill="#c9b79a", stroke="#6d655b", sw=0.7))
    b += cabinets_svg(p["cabinets"], P, S)
    b.append(dim_h(-3, 3, 0, P, "6.00", off=50))
    b.append(dim_v(0, 16, -3, P, "16.00", off=-34))
    lx, ly = PADL + W_ * S + 30, PADT + 10
    b.append(text(lx, ly, "What fits", 12, weight="bold"))
    ly += 18
    for ln in ["4 cabinets on the party wall, 1.85 m aisle", "reception counter, one bench",
               "refreshment nook in the old store", "WC: the existing shop WC", "no gaming desks (no room)"] + [""] + \
              ["Notes"] + p["notes"]:
        if ln == "Notes":
            b.append(text(lx, ly, ln, 12, weight="bold")); ly += 16; continue
        words, line = ln.split(), ""
        for w_ in words:
            if len(line) + len(w_) > 46:
                b.append(text(lx, ly, line, 9.5)); ly += 13; line = ""
            line += w_ + " "
        b.append(text(lx, ly, line, 9.5)); ly += 15
    return write("plan_A_SLT-000054.svg", b, W, H)

def plan_c():
    p = plans.PLAN_C
    S, PADL, PADT = 11.0, 50, 70
    W_, D_ = p["size"]
    W, H = W_ * S + PADL + 330, D_ * S + PADT + 80
    def P(x, y):
        return PADL + x * S, PADT + (D_ - y) * S
    b = [text(20, 26, "Plan C, SLT-000011 Kesar Talkies (50 x 45 m): zoning only", 14, weight="bold"),
         text(20, 44, "The foyer wing reopens as the club; the auditorium stays a ruin for a later design.", 10, fill="#5a5248")]
    b.append(f"<rect x='{P(-2,0)[0]:.1f}' y='{P(0,0)[1]:.1f}' width='{54*S:.1f}' height='{12*S*0.6:.1f}' fill='#cbc3b5'/>")
    b.append(text(P(25, 0)[0], P(0, -2.2)[1], "Vav Road (residential, 12 m)", 10, "middle", italic=True))
    for name, r, kind in p["zones"]:
        b.append(rect(*r, P, fill=ZONE_FILL[kind], stroke="#6d655b", sw=1.0,
                      extra="stroke-dasharray='5 3'" if kind == "ruin" else ""))
        cx, cy = P((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)
        if (r[2] - r[0]) < 7:
            b.append(text(cx + 3, cy, name, 8, "middle", rot=-90))
        else:
            b.append(text(cx, cy, name, 9, "middle", "bold"))
    ex, ey = P(25, 0)
    b.append(f"<path d='M{ex:.1f},{ey+4:.1f} L{ex-7:.1f},{ey+16:.1f} L{ex+7:.1f},{ey+16:.1f} Z' fill='{PLUM}'/>")
    b.append(dim_h(0, 50, 0, P, "50.00", off=62))
    b.append(dim_v(0, 45, 0, P, "45.00", off=-24))
    lx, ly = PADL + W_ * S + 30, PADT + 10
    b.append(text(lx, ly, "Notes", 12, weight="bold"))
    ly += 18
    for ln in p["notes"] + ["Foyer wing 50 x 14 m = 700 m2: the whole interior list fits with room for 12-24 cabinets.",
                            "A building design of this size is the largest single Blender job in Kesar after the bungalow."]:
        words, line = ln.split(), ""
        for w_ in words:
            if len(line) + len(w_) > 44:
                b.append(text(lx, ly, line, 9.5)); ly += 13; line = ""
            line += w_ + " "
        b.append(text(lx, ly, line, 9.5)); ly += 17
    return write("plan_C_SLT-000011.svg", b, W, H)

# ---------------------------------------------------------------- cabinet
def cabinet_sheet():
    c = cabinet
    S = 260.0
    W, H = 1580, 780
    GY = 640                       # ground line
    b = [text(20, 28, "Common cabinet frame VAW-1 (Vara Arcade Works): elevations, anchors and player scale", 15, weight="bold"),
         text(20, 46, "Measured spec, drawn from tools/cabinet.py. Not a render: day and night are colour states of the same "
                      "materials. The Blender model follows after approval.", 10, fill="#5a5248")]
    def ground(x0, x1):
        return f"<path d='M{x0},{GY} L{x1},{GY}' stroke='{INK}' stroke-width='1.5'/>"
    # --- side section with player
    ox = 360                      # x of the cabinet's front lip (d = 0)
    def PS(d, h):
        return ox + d * S, GY - h * S
    b.append(text(60, 80, "Side section, player standing at ANCHOR_Stand", 12, weight="bold"))
    b.append(ground(40, 640))
    poly = " ".join(f"{PS(d, h)[0]:.1f},{PS(d, h)[1]:.1f}" for d, h in c.PROFILE)
    b.append(f"<polygon points='{poly}' fill='#8a8178' stroke='{INK}' stroke-width='1.2'/>")
    (sd0, sh0), (sd1, sh1) = c.SCREEN_EDGE
    a, e = PS(sd0, sh0), PS(sd1, sh1)
    b.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{e[0]:.1f},{e[1]:.1f}' stroke='{TEAL}' stroke-width='5'/>")
    mq = c.MARQUEE_FACE
    a, e = PS(*mq[0]), PS(*mq[1])
    b.append(f"<path d='M{a[0]:.1f},{a[1]:.1f} L{e[0]:.1f},{e[1]:.1f}' stroke='{SAFFRON}' stroke-width='5'/>")
    # joystick
    jx, jy = PS(0.12, 0.965)
    b.append(f"<path d='M{jx:.1f},{jy:.1f} L{jx:.1f},{jy-0.075*S:.1f}' stroke='{INK}' stroke-width='3'/>"
             f"<circle cx='{jx:.1f}' cy='{jy-0.085*S:.1f}' r='{0.02*S:.1f}' fill='#b24a3a'/>")
    # player: a simple 1.80 m figure and the 1.63 m capsule
    st_d = c.ANCHORS["ANCHOR_Stand"][1] + c.FRONT_Y   # d = y + FRONT_Y
    px = PS(st_d, 0)[0]
    cap_r, cap_h = 0.30 * S, 1.63 * S
    b.append(f"<rect x='{px-cap_r:.1f}' y='{GY-cap_h:.1f}' width='{2*cap_r:.1f}' height='{cap_h:.1f}' rx='{cap_r:.1f}' "
             f"fill='{TEAL}' fill-opacity='0.10' stroke='{TEAL}' stroke-dasharray='4 3'/>")
    fig = (f"M{px:.1f},{GY-1.80*S+0.12*S:.1f} "
           f"m-{0.11*S:.1f},0 a{0.11*S:.1f},{0.12*S:.1f} 0 1,0 {0.22*S:.1f},0 a{0.11*S:.1f},{0.12*S:.1f} 0 1,0 -{0.22*S:.1f},0")
    b.append(f"<path d='{fig}' fill='#d8cbb8' stroke='{INK}' stroke-width='0.8'/>")
    b.append(f"<path d='M{px-0.06*S:.1f},{GY-1.56*S:.1f} L{px-0.13*S:.1f},{GY-1.40*S:.1f} L{px-0.13*S:.1f},{GY-0.92*S:.1f} "
             f"L{px-0.10*S:.1f},{GY:.1f} L{px+0.08*S:.1f},{GY:.1f} L{px+0.12*S:.1f},{GY-0.92*S:.1f} L{px+0.13*S:.1f},{GY-1.40*S:.1f} "
             f"L{px+0.06*S:.1f},{GY-1.56*S:.1f} Z' fill='#d8cbb8' stroke='{INK}' stroke-width='0.8'/>")
    # arm to the stick
    b.append(f"<path d='M{px+0.10*S:.1f},{GY-1.36*S:.1f} L{px+0.30*S:.1f},{GY-1.10*S:.1f} L{jx:.1f},{jy-0.085*S:.1f}' "
             f"fill='none' stroke='{INK}' stroke-width='5' stroke-linecap='round' stroke-opacity='0.55'/>")
    # eye -> screen centre sight line
    cam = c.ANCHORS["ANCHOR_Camera"]
    scr = c.ANCHORS["ANCHOR_ScreenCentre"]
    ea, eb = PS(cam[1] + c.FRONT_Y, cam[2]), PS(scr[1] + c.FRONT_Y, scr[2])
    b.append(f"<path d='M{ea[0]:.1f},{ea[1]:.1f} L{eb[0]:.1f},{eb[1]:.1f}' stroke='{PLUM}' stroke-width='1.2' stroke-dasharray='5 3'/>")
    for name, (x, y, z) in c.ANCHORS.items():
        q = PS(y + c.FRONT_Y, z)
        b.append(f"<circle cx='{q[0]:.1f}' cy='{q[1]:.1f}' r='4' fill='{PLUM}' stroke='white'/>")
    labels = {"ANCHOR_Camera": (-150, -18), "ANCHOR_ScreenCentre": (12, -6), "ANCHOR_Interact": (12, 24),
              "ANCHOR_Stand": (8, -8), "ANCHOR_Payment": (14, -14), "ANCHOR_Speaker": (10, -16), "ANCHOR_TokenSlot": (10, 4)}
    for name, (x, y, z) in c.ANCHORS.items():
        q = PS(y + c.FRONT_Y, z)
        dx, dy = labels.get(name, (8, -6))
        b.append(text(q[0] + dx, q[1] + dy, name.replace("ANCHOR_", ""), 9, weight="bold", fill=PLUM))
    # dims
    def vd(h0, h1, d, lab, off):
        a_, e_ = PS(d, h0), PS(d, h1)
        x = a_[0] + off
        return (f"<path d='M{x:.1f},{a_[1]:.1f} L{x:.1f},{e_[1]:.1f} M{x-4:.1f},{a_[1]:.1f} L{x+4:.1f},{a_[1]:.1f} "
                f"M{x-4:.1f},{e_[1]:.1f} L{x+4:.1f},{e_[1]:.1f}' stroke='{INK}' stroke-width='0.8'/>" + text(x + 5, (a_[1] + e_[1]) / 2 + 3, lab, 9))
    b.append(vd(0, 1.80, 0.85, "1.80", 18))
    b.append(vd(0, 0.95, 0.85, "0.95 panel", 52))
    b.append(vd(0, 1.35, 0.85, "1.35 screen", 86))
    b.append(text(px, GY + 32, "player 1.80 m body, 1.63 m capsule, eye 1.48 m", 9, "middle"))
    b.append(text(PS(0.42, 0)[0], GY + 16, "depth 0.85", 9, "middle"))
    b.append(text(PS(0.30, 1.42)[0], PS(0, 1.42)[1], f"screen tilt {c.SCREEN_TILT_DEG:.1f} deg", 9, "end", fill=TEAL))
    # --- front elevations day and night
    def front(ox_, title, night):
        def PF(x, h):
            return ox_ + x * S, GY - h * S
        out = [text(ox_, 80, title, 12, "middle", "bold"), ground(ox_ - 130, ox_ + 130)]
        body = "#8a8178" if not night else "#4b4641"
        out.append(f"<rect x='{PF(-0.35,1.80)[0]:.1f}' y='{PF(0,1.80)[1]:.1f}' width='{0.70*S:.1f}' height='{1.80*S:.1f}' fill='{body}' stroke='{INK}'/>")
        # side art panels as a vertical band (variant colour)
        out.append(f"<rect x='{PF(-0.35,1.6)[0]:.1f}' y='{PF(0,1.6)[1]:.1f}' width='{0.04*S:.1f}' height='{1.5*S:.1f}' fill='#3c4a6b'/>")
        out.append(f"<rect x='{PF(0.31,1.6)[0]:.1f}' y='{PF(0,1.6)[1]:.1f}' width='{0.04*S:.1f}' height='{1.5*S:.1f}' fill='#3c4a6b'/>")
        # marquee
        mq_fill = "#c98a3e" if not night else "#ffb347"
        out.append(f"<rect x='{PF(-0.33,1.78)[0]:.1f}' y='{PF(0,1.78)[1]:.1f}' width='{0.66*S:.1f}' height='{0.18*S:.1f}' fill='{mq_fill}' "
                   f"{GLOW if night else ''}/>")
        out.append(text(ox_, PF(0, 1.665)[1], "SANNATA", 14, "middle", "bold", "#2b2723" if not night else "#3b2410"))
        # bezel + screen
        out.append(f"<rect x='{PF(-0.33,1.56)[0]:.1f}' y='{PF(0,1.56)[1]:.1f}' width='{0.66*S:.1f}' height='{0.46*S:.1f}' fill='#2b2b2b'/>")
        scr_fill = "#22313a" if not night else "#2f6f7a"
        out.append(f"<rect x='{PF(-0.31,1.52)[0]:.1f}' y='{PF(0,1.52)[1]:.1f}' width='{0.62*S:.1f}' height='{0.34*S:.1f}' fill='{scr_fill}' "
                   f"{GLOW if night else ''}/>")
        # placeholder attract art: a lamp and sound rings (original, no characters)
        lx_, ly_ = PF(0, 1.35)
        ring = "#e6a54a" if night else "#7d6a4b"
        for r_ in (12, 24, 36):
            out.append(f"<circle cx='{lx_:.1f}' cy='{ly_:.1f}' r='{r_}' fill='none' stroke='{ring}' stroke-width='1.2' stroke-opacity='0.8'/>")
        out.append(f"<circle cx='{lx_:.1f}' cy='{ly_:.1f}' r='5' fill='{ring}'/>")
        out.append(text(ox_, PF(0, 1.215)[1], "INSERT TOKEN / TAP", 8, "middle", fill=ring))
        # speaker grilles
        for sx in (-0.24, 0.24):
            q = PF(sx, 1.545)
            out.append(f"<circle cx='{q[0]:.1f}' cy='{q[1]:.1f}' r='4' fill='#555'/>")
        # control panel
        out.append(f"<rect x='{PF(-0.35,1.0)[0]:.1f}' y='{PF(0,1.0)[1]:.1f}' width='{0.70*S:.1f}' height='{0.14*S:.1f}' fill='#5b5550' stroke='{INK}'/>")
        js = PF(-0.17, 1.0)
        out.append(f"<path d='M{js[0]:.1f},{js[1]:.1f} L{js[0]:.1f},{js[1]-0.07*S:.1f}' stroke='{INK}' stroke-width='3'/>"
                   f"<circle cx='{js[0]:.1f}' cy='{js[1]-0.08*S:.1f}' r='{0.02*S:.1f}' fill='#b24a3a'/>")
        for i, bx in enumerate((-0.02, 0.05, 0.12)):
            for row, bh in enumerate((0.975, 0.935)):
                q = PF(bx, bh)
                col = [SAFFRON, TEAL, "#d9d3c9"][i]
                out.append(f"<circle cx='{q[0]:.1f}' cy='{q[1]:.1f}' r='{0.014*S:.1f}' fill='{col}' "
                           f"{GLOW if night else ''}/>")
        # payment terminal
        q = PF(0.22, 1.10)
        out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.10*S:.1f}' height='{0.10*S:.1f}' fill='#3a3a3a' stroke='{INK}'/>")
        out.append(f"<rect x='{q[0]+4:.1f}' y='{q[1]+4:.1f}' width='{0.10*S-8:.1f}' height='{0.05*S:.1f}' fill='{TEAL if night else '#4d6a66'}' "
                   f"{GLOW if night else ''}/>")
        # coin / maintenance door with token slot
        q = PF(-0.10, 0.63)
        out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.20*S:.1f}' height='{0.28*S:.1f}' fill='#6d665e' stroke='{INK}'/>")
        out.append(f"<rect x='{PF(-0.015,0.58)[0]:.1f}' y='{PF(0,0.58)[1]:.1f}' width='{0.03*S:.1f}' height='{0.035*S:.1f}' fill='#222'/>")
        out.append(text(ox_, PF(0, 0.40)[1], "service", 7.5, "middle", fill="#d9d3c9"))
        # vent slots
        for i in range(4):
            q = PF(-0.10, 0.25 - i * 0.03)
            out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.20*S:.1f}' height='3' fill='#4a4540'/>")
        # emissive strips (edge T-molding + under-lip)
        strip = "#5a8f88" if not night else "#4fe0cf"
        for sx in (-0.35, 0.345):
            q = PF(sx, 1.78)
            out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.008*S:.1f}' height='{1.68*S:.1f}' fill='{strip}' "
                       f"{GLOW if night else ''}/>")
        q = PF(-0.35, 0.865)
        out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.70*S:.1f}' height='3' fill='{SAFFRON if night else '#a07440'}' "
                   f"{GLOW if night else ''}/>")
        # plinth
        q = PF(-0.33, 0.08)
        out.append(f"<rect x='{q[0]:.1f}' y='{q[1]:.1f}' width='{0.66*S:.1f}' height='{0.08*S:.1f}' fill='#3d3934'/>")
        # dust: a faint lighter band at the foot
        if not night:
            out.append(f"<rect x='{PF(-0.35,0.3)[0]:.1f}' y='{PF(0,0.3)[1]:.1f}' width='{0.70*S:.1f}' height='{0.22*S:.1f}' fill='#c8b58f' fill-opacity='0.25'/>")
        out.append(text(ox_, GY + 16, "width 0.70", 9, "middle"))
        return out
    b.append("<defs><filter id='glow' x='-50%' y='-50%' width='200%' height='200%'><feGaussianBlur stdDeviation='4' result='b'/>"
             "<feMerge><feMergeNode in='b'/><feMergeNode in='SourceGraphic'/></feMerge></filter></defs>")
    b += front(870, "Front, day (lit hall, strips low)", False)
    b.append(f"<rect x='{1070}' y='{60}' width='{270}' height='{GY+30-60}' fill='#1d1f24'/>")
    nb = front(1205, "Front, night", True)
    nb[0] = text(1205, 80, "Front, night", 12, "middle", "bold", "#e9e4da")
    b += nb
    # --- top view
    tx, ty, TS = 1370, 150, 150.0
    b.append(text(tx + 20, 120, "Plan: footprint, stand zone", 11, weight="bold"))
    def PT(x, y):
        return tx + 70 + x * TS, ty + 120 - y * TS
    a, e = PT(-0.35, 0.425), PT(0.35, -0.425)
    b.append(f"<rect x='{a[0]:.1f}' y='{a[1]:.1f}' width='{e[0]-a[0]:.1f}' height='{e[1]-a[1]:.1f}' fill='#8a8178' stroke='{INK}'/>")
    a, e = PT(-0.35, -0.425), PT(0.35, -1.325)
    b.append(f"<rect x='{a[0]:.1f}' y='{a[1]:.1f}' width='{e[0]-a[0]:.1f}' height='{e[1]-a[1]:.1f}' fill='{TEAL}' fill-opacity='0.15' stroke='{TEAL}' stroke-dasharray='3 2'/>")
    q = PT(0, c.ANCHORS["ANCHOR_Stand"][1])
    b.append(f"<circle cx='{q[0]:.1f}' cy='{q[1]:.1f}' r='{0.3*TS:.1f}' fill='none' stroke='{TEAL}'/>")
    b.append(f"<path d='M{q[0]:.1f},{q[1]:.1f} L{q[0]:.1f},{q[1]-0.35*TS:.1f}' stroke='{PLUM}' stroke-width='2' marker-end=''/>")
    o = PT(0, 0)
    b.append(f"<path d='M{o[0]-6:.1f},{o[1]:.1f} L{o[0]+6:.1f},{o[1]:.1f} M{o[0]:.1f},{o[1]-6:.1f} L{o[0]:.1f},{o[1]+6:.1f}' stroke='white' stroke-width='2'/>")
    b.append(text(o[0] + 8, o[1] - 4, "pivot", 8.5, fill="white"))
    b.append(text(PT(0, 0.425)[0], PT(0, 0.425)[1] - 6, "back (+y)", 8.5, "middle"))
    b.append(text(PT(0, -1.325)[0], PT(0, -1.325)[1] + 14, "front (-y): stand 0.70 x 0.90", 8.5, "middle"))
    b.append(text(tx + 10, ty + 372, "Pivot: floor centre of the body", 9))
    b.append(text(tx + 10, ty + 386, "footprint; width on x; back +y.", 9))
    b.append(text(tx + 10, ty + 404, "Collision COL_Cabinet: one box", 9))
    b.append(text(tx + 10, ty + 418, "0.70 x 0.85 x 1.80.", 9))
    b.append(text(tx + 10, ty + 436, "Row pitch 0.78 (0.08 gap).", 9))
    return write("cabinet_frame.svg", b, W, H)

def variants_sheet():
    c = cabinet
    W, H = 1200, 330
    b = [text(20, 28, "Variants on one frame: marquee, side art, bezel colour and control module (original names and art only)",
              14, weight="bold")]
    for i, v in enumerate(c.VARIANTS):
        x = 20 + i * 295
        b.append(f"<rect x='{x}' y='50' width='280' height='265' fill='#efe9de' stroke='#cfc6b8'/>")
        b.append(f"<rect x='{x+15}' y='62' width='250' height='54' fill='{v['marquee']}'/>")
        b.append(text(x + 140, 96, v["title"], 20, "middle", "bold", v["ink"]))
        # emblem
        ex, ey = x + 60, 170
        if v["emblem"] == "lamp-rings":
            for r_ in (10, 20, 30):
                b.append(f"<circle cx='{ex}' cy='{ey}' r='{r_}' fill='none' stroke='{v['accent']}' stroke-width='2'/>")
            b.append(f"<circle cx='{ex}' cy='{ey}' r='5' fill='{v['accent']}'/>")
        elif v["emblem"] == "chevrons":
            for k in range(3):
                b.append(f"<path d='M{ex-30+k*18},{ey-20} L{ex-14+k*18},{ey} L{ex-30+k*18},{ey+20}' fill='none' stroke='{v['accent']}' stroke-width='5'/>")
        elif v["emblem"] == "dot-grid":
            for gx in range(4):
                for gy in range(4):
                    b.append(f"<circle cx='{ex-27+gx*18}' cy='{ey-27+gy*18}' r='4' fill='{v['accent']}'/>")
            b.append(f"<path d='M{ex-27},{ey-27} L{ex+27},{ey+27} M{ex+27},{ey-27} L{ex-27},{ey+27} M{ex-27},{ey} L{ex},{ey-27} L{ex+27},{ey} L{ex},{ey+27} Z' "
                     f"fill='none' stroke='{v['accent']}' stroke-width='2'/>")
        else:
            b.append(f"<path d='M{ex},{ey+30} L{ex-22},{ey-6} Q{ex},{ey-30} {ex+22},{ey-6} Z' fill='{v['accent']}'/>"
                     f"<path d='M{ex},{ey-26} L{ex},{ey-40}' stroke='{v['accent']}' stroke-width='4'/>")
        yy = 140
        for k in ("genre", "controls", "side_art", "bezel"):
            words, line = f"{k.replace('_', ' ')}: {v[k]}".split(), ""
            for w_ in words:
                if len(line) + len(w_) > 26:
                    b.append(text(x + 105, yy, line, 9.5)); yy += 13; line = ""
                line += w_ + " "
            b.append(text(x + 105, yy, line, 9.5)); yy += 17
        b.append(text(x + 15, 300, f"atlas row {v['atlas_row']}  |  {v['id']}", 9, fill="#5a5248"))
    return write("cabinet_variants.svg", b, W, H)

# ---------------------------------------------------------------- access and parking (site B)
def access_map(sites):
    M = load("WorldPlan/export/m4_map.json")
    G = load("WorldPlan/export/g3a_streets.json")
    A, PK = plans.ACCESS, plans.PARKING
    X0, X1, Z0, Z1, S = -4300.0, -4195.0, 1360.0, 1492.0, 7.0
    PAD, LEG = 30, 330
    W, H = (X1 - X0) * S + 2 * PAD + LEG, (Z1 - Z0) * S + 2 * PAD + 30
    def P(x, z):
        return PAD + (x - X0) * S, PAD + 30 + (Z1 - z) * S
    def R(x0, z0, x1, z1, **kw):
        a, b_ = P(x0, z1), P(x1, z0)
        fill, stroke, extra = kw.get("fill", "none"), kw.get("stroke", "none"), kw.get("extra", "")
        return f"<rect x='{a[0]:.1f}' y='{a[1]:.1f}' width='{b_[0]-a[0]:.1f}' height='{b_[1]-a[1]:.1f}' fill='{fill}' stroke='{stroke}' {extra}/>"
    b = [text(PAD, 22, "Site B access and parking: pedestrian lane from Vav Road, proposed bays (data only)", 14, weight="bold"),
         f"<clipPath id='ac'><rect x='{PAD}' y='{PAD+30}' width='{(X1-X0)*S}' height='{(Z1-Z0)*S}'/></clipPath><g clip-path='url(#ac)'>",
         R(X0, Z0, X1, Z1, fill="#f1ece2"),
         R(X0, 1462.0, X1, 1474.0, fill="#e3ddd2"),                       # footways
         R(X0, A["south_kerb_z"], X1, A["north_kerb_z"], fill="#bdb5a8")]  # carriageway
    for L in G["lanes"]:
        d = " ".join(f"{'M' if i == 0 else 'L'}{P(L['pts'][i], L['pts'][i+1])[0]:.1f},{P(L['pts'][i], L['pts'][i+1])[1]:.1f}" for i in range(0, len(L["pts"]) - 1, 2))
        b.append(f"<path d='{d}' stroke='#e2d3b6' stroke-width='{L['width']*S:.1f}' fill='none'/>")
    b.append(R(-4291, Z0, -4285, 1462.0, fill="#eadcc0"))                # Desai ni Pol
    for s in M["slots"]:
        p = s["poly"]
        d = "M" + " L".join(f"{P(p[i], p[i+1])[0]:.1f},{P(p[i], p[i+1])[1]:.1f}" for i in range(0, len(p), 2)) + " Z"
        if s["id"] == "SLT-001631":
            b.append(f"<path d='{d}' fill='{TEAL}' fill-opacity='0.8' stroke='{TEAL}'/>")
        elif s["id"] == "SLT-000003":
            b.append(f"<path d='{d}' fill='#5b8db8'/>")
        else:
            b.append(f"<path d='{d}' fill='{'#d9d3c9' if s.get('design') else '#f7f3ea'}' stroke='#b4ab9e' stroke-width='0.6'"
                     f"{'' if s.get('design') else ' stroke-dasharray=\"2 2\"'}/>")
    for x, sid in A["zebras"]:
        for k in range(6):
            b.append(R(x - 1.5, A["south_kerb_z"] + k * 1.2, x + 1.5, A["south_kerb_z"] + k * 1.2 + 0.6, fill="white"))
    for x, sid in A["doors_south"]:
        q = P(x, 1462.0); b.append(f"<rect x='{q[0]-4:.1f}' y='{q[1]-3:.1f}' width='8' height='4' fill='{INK}'/>")
    for x, sid in A["doors_north"]:
        q = P(x, 1474.0); b.append(f"<rect x='{q[0]-4:.1f}' y='{q[1]-1:.1f}' width='8' height='4' fill='{INK}'/>")
    sb = A["starter_bay"]["near"]
    b.append(R(-4281.5, 1464.5, -4275.5, 1466.7, fill="none", stroke="#5b8db8", extra="stroke-width='2' stroke-dasharray='4 2'"))
    for pk in PK:
        x0, z0, x1, z1 = pk["box"]
        col = SAFFRON if pk["id"].endswith("s1") else ("#c9a46a" if pk["id"].endswith("s2") else PLUM)
        b.append(R(x0, z0, x1, z1, fill=col, stroke=INK, extra="fill-opacity='0.85'"))
    # walking route bay -> gate -> lane -> door
    route = [(-4247.2, 1465.6), (-4247.2, 1463.2), (-4239.7, 1463.2), (-4238.4, 1443.2)]
    ml = next(L for L in G["lanes"] if L["key"].startswith("gali.main-lane@-4246,1263"))["pts"]
    route += [(ml[i], ml[i+1]) for i in range(0, len(ml), 2) if 1372.7 <= ml[i+1] < 1443.2][::-1] + [(-4235.879, 1373.398)]
    d = " ".join(f"{'M' if i == 0 else 'L'}{P(*q)[0]:.1f},{P(*q)[1]:.1f}" for i, q in enumerate(route))
    b.append(f"<path d='{d}' stroke='{TEAL}' stroke-width='2.5' fill='none' stroke-dasharray='7 4'/>")
    gq = P(A["gate"]["x"], A["gate"]["z"])
    b.append(f"<rect x='{gq[0]-5:.1f}' y='{gq[1]-5:.1f}' width='10' height='10' fill='{INK}'/>")
    b.append("</g>")
    b.append(text(gq[0] + 10, gq[1] + 4, "pol gate GTE-000012", 10, weight="bold"))
    q = P(-4232, 1372); b.append(text(q[0] + 14, q[1], "club SLT-001631", 11, weight="bold", fill=TEAL))
    q = P(-4240, 1405); b.append(text(q[0] + 10, q[1], "3 m pedestrian lane, ~71 m", 9.5, italic=True, rot=-90))
    q = P(-4268, 1468); b.append(text(q[0], q[1] + 3, "Vav Road (12 m: 2.5 footway | 7 carriageway | 2.5)", 9.5, italic=True))
    q = P(-4278.5, 1462.3); b.append(text(q[0] + 4, q[1] + 10, "starter car bay, approx. (ITEM-005)", 9, "middle", fill="#2e5f87"))
    q = P(-4288, 1400); b.append(text(q[0], q[1], "Desai ni Pol", 9, "middle", italic=True, rot=-90))
    q = P(-4275, 1376); b.append(text(q[0], q[1] + 4, "home", 9, "middle", "bold", "white"))
    lx, ly = PAD + (X1 - X0) * S + 20, PAD + 44
    b.append(text(lx, ly, "Proposed (data only)", 12, weight="bold")); ly += 18
    for pk in PK:
        col = SAFFRON if pk["id"].endswith("s1") else ("#c9a46a" if pk["id"].endswith("s2") else PLUM)
        b.append(f"<rect x='{lx}' y='{ly-10}' width='14' height='12' fill='{col}'/>")
        b.append(text(lx + 20, ly, pk["id"], 10, weight="bold")); ly += 13
        for chunk in [pk["role"], f"walk to the club door ~{pk['walk_to_club_door_m']} m", "clear of: " + pk["clear_of"]]:
            words, line = chunk.split(), ""
            for w_ in words:
                if len(line) + len(w_) > 48:
                    b.append(text(lx + 20, ly, line, 9)); ly += 12; line = ""
                line += w_ + " "
            b.append(text(lx + 20, ly, line, 9)); ly += 12
        ly += 8
    for ln in ["No vehicle can reach the club: the lane is", "pedestrian only. Deliveries to the club are by",
               "hand cart from the bay. Bays sit on the gate's", "side (south), so no road crossing is needed.",
               "Streetlight posts (not placed yet) must keep", "1 m clear of the bays."]:
        b.append(text(lx, ly, ln, 9, fill="#5a5248")); ly += 12
    return write("access_parking_B.svg", b, W, H)

def plan_b_world():
    """plan_B.json: the plan in its local frame plus the local -> world transform (read by the Blender script)."""
    p = plans.PLAN_B
    o = (-4235.086, 1377.268)
    ux = ((-4237.494 - o[0]) / 12.0, (1365.512 - o[1]) / 12.0)
    uy = ((-4217.452 - o[0]) / 18.0, (1373.656 - o[1]) / 18.0)
    out = dict(_about="Provisional plan of the Lattoo Game Club on SLT-001631, from tools/plans.py. Local x across the "
                      "lane frontage, y into the plot; world = origin + x*ux + y*uy (map x, map z).",
               slot=p["slot"], origin=o, ux=[round(v, 6) for v in ux], uy=[round(v, 6) for v in uy],
               plan={k: v for k, v in p.items()}, access=plans.ACCESS, parking=plans.PARKING)
    with open(os.path.join(FOLDER, "plan_B.json"), "w") as f:
        json.dump(out, f, indent=1)

# ---------------------------------------------------------------- html
def page(sites, svgs):
    cands = sites["candidates"]
    rows = []
    for c in cands:
        nb = "; ".join(f"{n['id']} {n['kind']} ({n['design'].replace('design.', '')}) {n['gap_m']} m" for n in c["neighbours_within_8m"][:5])
        rows.append(f"<tr><td><b style='color:{CAND_COL[c['tag']]}'>{c['tag']}</b></td><td><b>{c['id']}</b><br><code>{esc(c['key'])}</code></td>"
                    f"<td>{esc(c['title'])}</td><td>{c['size_m']} m<br>{c['area_m2']:.0f} m2</td>"
                    f"<td>{esc(c['kind'])}<br><small>{esc(c['design'])}</small></td><td>{esc(c['access'])}</td>"
                    f"<td>~{c['route_from_home']['length_m']:.0f} m walk<br>{c['straight_from_home_door_m']:.0f} m straight</td>"
                    f"<td><small>{esc(nb)}</small></td></tr>")
    def md(path):
        with open(os.path.join(FOLDER, path)) as f:
            return f.read()
    def mdhtml(src):
        """Tiny markdown subset: headings, tables, bullets, paragraphs, code spans, bold."""
        import re
        out, table, lst = [], [], False
        def inline(s):
            s = esc(s)
            s = re.sub(r"`([^`]+)`", r"<code>\1</code>", s)
            s = re.sub(r"\*\*([^*]+)\*\*", r"<b>\1</b>", s)
            return s
        def flush_table():
            nonlocal table
            if table:
                hdr = table[0]
                body = [r for r in table[2:]]
                out.append("<table><tr>" + "".join(f"<th>{inline(c)}</th>" for c in hdr) + "</tr>" +
                           "".join("<tr>" + "".join(f"<td>{inline(c)}</td>" for c in r) + "</tr>" for r in body) + "</table>")
                table = []
        for line in src.splitlines():
            if line.startswith("|"):
                table.append([c.strip() for c in line.strip().strip("|").split("|")])
                continue
            flush_table()
            if line.startswith("- ") or line.startswith("  - "):
                if not lst:
                    out.append("<ul>"); lst = True
                out.append(f"<li>{inline(line.strip()[2:])}</li>")
                continue
            if lst:
                out.append("</ul>"); lst = False
            if line.startswith("#"):
                n = len(line) - len(line.lstrip("#"))
                out.append(f"<h{n+1}>{inline(line[n:].strip())}</h{n+1}>")
            elif line.strip():
                out.append(f"<p>{inline(line)}</p>")
        flush_table()
        if lst:
            out.append("</ul>")
        return "\n".join(out)
    sections = [("Site comparison", "SITES.md"), ("Club plan and performance budget", "CLUB_PLAN.md"),
                ("Arcade cabinet specification", "CABINET_SPEC.md"), ("Blender build plan (not run)", "BLENDER_PLAN.md")]
    body = []
    body.append("<h1>Kesar gaming club: checkpoint 1 (site and cabinet prototype plan)</h1>")
    body.append("<p class='note'>Agent 8, 2026-12-24. No Blender was run: every picture here is a measured SVG drawn from data. "
                "Renders (day, night, player scale, dust) come after the keeper confirms where Blender may run.</p>")
    body.append("<h2>Three candidates</h2><table><tr><th></th><th>Placement</th><th>Site</th><th>Size</th><th>Reserved purpose</th>"
                "<th>Street access</th><th>From home (SLT-000003)</th><th>Nearest neighbours</th></tr>" + "".join(rows) + "</table>")
    body.append("<div class='fig'>" + svgs["site_map.svg"] + "</div>")
    body.append("<h2>Recommended: B, SLT-001631</h2><div class='fig'>" + svgs["plan_B_SLT-001631.svg"] + "</div>")
    body.append("<h2>Access and parking (B)</h2><div class='fig'>" + svgs["access_parking_B.svg"] + "</div>")
    body.append("<h2>Alternatives</h2><div class='fig'>" + svgs["plan_A_SLT-000054.svg"] + "</div><div class='fig'>" +
                svgs["plan_C_SLT-000011.svg"] + "</div>")
    body.append("<h2>Cabinet frame</h2><div class='fig'>" + svgs["cabinet_frame.svg"] + "</div><div class='fig'>" +
                svgs["cabinet_variants.svg"] + "</div>")
    for title, f in sections:
        body.append(f"<section><h2 class='doc'>{esc(title)} <small>({f})</small></h2>{mdhtml(md(f))}</section>")
    css = ("body{font-family:'DejaVu Sans',Arial,sans-serif;background:#fbf8f2;color:#2b2723;max-width:1560px;margin:24px auto;padding:0 20px;font-size:14px}"
           "h1{font-size:24px}h2{margin-top:34px;border-bottom:2px solid #d9822b;padding-bottom:4px}h2.doc{border-color:#2a9d8f}"
           "table{border-collapse:collapse;margin:10px 0}td,th{border:1px solid #d6cfc3;padding:5px 7px;vertical-align:top;text-align:left}"
           "th{background:#efe7d8}code{background:#efe9de;padding:0 3px}.fig{overflow-x:auto;margin:12px 0;border:1px solid #e3dccf;background:#fff}"
           ".note{background:#efe3c8;padding:8px 12px;border-left:4px solid #d9822b}small{color:#6b6359}")
    return f"<!DOCTYPE html><html><head><meta charset='utf-8'><title>Kesar gaming club - checkpoint 1</title><style>{css}</style></head><body>{''.join(body)}</body></html>"

def main():
    with open(os.path.join(FOLDER, "sites.json")) as f:
        sites = json.load(f)
    svgs = {"site_map.svg": site_map(sites), "plan_B_SLT-001631.svg": plan_b(), "plan_A_SLT-000054.svg": plan_a(),
            "plan_C_SLT-000011.svg": plan_c(), "cabinet_frame.svg": cabinet_sheet(), "cabinet_variants.svg": variants_sheet(),
            "access_parking_B.svg": access_map(sites)}
    plan_b_world()
    strip = lambda s: s.split("\n", 0)[0]
    svgs = {k: strip(v) for k, v in svgs.items()}
    with open(os.path.join(FOLDER, "Review.html"), "w") as f:
        f.write(page(sites, svgs))
    print("wrote", ", ".join(svgs), "and Review.html")

if __name__ == "__main__":
    main()
