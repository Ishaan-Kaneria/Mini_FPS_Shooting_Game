"""Site survey facts for the gaming club (agent 8, checkpoint 1). Pure Python, read-only on the world data.

Reads (never writes): WorldPlan/export/m4_map.json, WorldPlan/export/g3a_streets.json, Assets/Resources/KesarRoads.json.
Writes: BuildingApproval/KesarGamingClub_v1/sites.json.

Run from the project root:  python3 BuildingApproval/KesarGamingClub_v1/tools/site_facts.py
"""
import json, math, os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "BuildingApproval", "KesarGamingClub_v1", "sites.json")
HOME_ID, HOME_DOOR = "SLT-000003", (-4285.0, 1376.0)

def load(p):
    with open(os.path.join(ROOT, p)) as f:
        return json.load(f)

M = load("WorldPlan/export/m4_map.json")
G = load("WorldPlan/export/g3a_streets.json")
R = load("Assets/Resources/KesarRoads.json")["roads"]
SLOTS = {s["id"]: s for s in M["slots"]}

def pts(flat):
    return [(flat[i], flat[i + 1]) for i in range(0, len(flat) - 1, 2)]

def plen(poly):
    return sum(math.dist(a, b) for a, b in zip(poly, poly[1:]))

def segd(p, a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    L = dx * dx + dz * dz
    t = 0 if not L else max(0, min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / L))
    return math.dist(p, (a[0] + t * dx, a[1] + t * dz))

def poly_gap(p, q):
    best = 1e9
    for P, Q in ((p, q), (q, p)):
        for v in P:
            for i in range(len(Q)):
                best = min(best, segd(v, Q[i], Q[(i + 1) % len(Q)]))
    return best

def lane(key_prefix):
    for L in G["lanes"]:
        if L["key"].startswith(key_prefix):
            return pts(L["pts"])
    raise KeyError(key_prefix)

def sub_lane(line, z_from, z_to):
    """The part of a roughly north-south lane between two z values, in walking order."""
    out = []
    lo, hi = min(z_from, z_to), max(z_from, z_to)
    for p in line:
        if lo <= p[1] <= hi:
            out.append(p)
    if z_from > z_to:
        out.sort(key=lambda p: -p[1])
    else:
        out.sort(key=lambda p: p[1])
    return out

def road(name):
    return next(r for r in R if r["name"] == name)

# Walking routes from the family home door, along street centre lines and the lanes of g3a (approximate: +-10 m).
main_lane = lane("gali.main-lane@-4246,1263>-4238,1443")
ROUTES = {
    "A": [HOME_DOOR, (-4288, 1376), (-4288, 1468), (-4168, 1468), (-4168, 1341.0), (-4172.5, 1341.25)],
    "B": [HOME_DOOR, (-4288, 1376), (-4288, 1468), (-4238.4, 1468), (-4238.4, 1443.2)]
         + sub_lane(main_lane, 1443.2, 1372.7) + [(-4235.879, 1373.398)],
    "C": [HOME_DOOR, (-4288, 1376), (-4288, 1468), (-4563, 1468), (-4563, 1474)],
}

CANDIDATES = [
    dict(tag="A", id="SLT-000054", title="Closed shop on Manek Bazaar (west side)",
         use="design swap of one placement: design.D.closed-a -> a new D variant 'gaming parlour'",
         access="Shop front straight onto Manek Bazaar (class bazaar, 9 m); two street doors (shop shutter and home door); "
                "rear yard to the 3 m back lane."),
    dict(tag="B", id="SLT-001631", title="Vacant block-interior plot behind the family home's pol",
         use="new single-storey club design on a WORLD-004 placeholder slot (recommended)",
         access="Faces the 3 m pedestrian main lane of the block (g3a gali.main-lane@-4246,1263>-4238,1443), 1.8 m from "
                "its centre. The lane is entered from Vav Road (residential, 12 m) at pol gate GTE-000012, or from Kansara "
                "Pol lane (old-city lane, 7 m) at GTE-000011. No vehicle reaches the door."),
    dict(tag="C", id="SLT-000011", title="Kesar Talkies (abandoned cinema), Vav Road",
         use="large design on a fixed named ruin slot: the foyer wing reopened as the club",
         access="50 m frontage directly on Vav Road (residential, 12 m), one entrance at the centre of the front."),
]
ALTERNATES = ["SLT-001629", "SLT-001630", "SLT-001636"]

def nearest_street(s):
    poly = pts(s["poly"])
    best = None
    for r in R:
        line = pts(r["pts"])
        d = min(segd(v, line[i], line[i + 1]) for v in poly for i in range(len(line) - 1)) - r["width"] / 2
        if best is None or d < best[0]:
            best = (round(max(d, 0), 1), r["name"], r["road"], r["width"])
    return best

def describe(sid, tag=None):
    s = SLOTS[sid]
    poly = pts(s["poly"])
    sides = [round(math.dist(poly[i], poly[(i + 1) % len(poly)]), 2) for i in range(len(poly))]
    area = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                         for i in range(len(poly))))
    nb = []
    for t in M["slots"]:
        if t["id"] == sid:
            continue
        g = poly_gap(poly, pts(t["poly"]))
        if g < 8:
            nb.append(dict(id=t["id"], kind=t["kind"], design=t.get("design") or "(placeholder)", gap_m=round(g, 2)))
    nb.sort(key=lambda x: x["gap_m"])
    st = nearest_street(s)
    d = dict(id=sid, key=s["key"], kind=s["kind"], design=s.get("design") or "(none: WORLD-004 placeholder)",
             designType=s.get("designType"), storeys=s["storeys"], heightLimit_m=s["heightLimit"],
             fixed=s["fixed"], secured=s["secured"], tile=s["tile"], cell=s["cell"],
             sides_m=sides, area_m2=round(area, 1), size_m=f"{max(sides):g} x {min(sides):g}",
             entrances=s["entrances"], centre=[s["cx"], s["cz"]],
             straight_from_home_door_m=round(math.dist(HOME_DOOR, (s["cx"], s["cz"])), 1),
             nearest_street=dict(name=st[1], road_class=st[2], width_m=st[3], gap_from_kerb_m=st[0]),
             neighbours_within_8m=nb[:10])
    if tag and tag in ROUTES:
        d["route_from_home"] = dict(points=[[round(x, 2), round(z, 2)] for x, z in ROUTES[tag]],
                                    length_m=round(plen(ROUTES[tag]), 0))
    return d

def main():
    home = SLOTS[HOME_ID]
    out = dict(
        _about="Computed by tools/site_facts.py from the frozen M4 map (read-only). Walking routes follow street centre "
               "lines and g3a lanes and are approximate (+-10 m).",
        source=dict(map=M["tag"], commit=M["commit"], registrySha256=M["registrySha256"]),
        home=dict(id=HOME_ID, key=home["key"], door=list(HOME_DOOR), poly=home["poly"]),
        candidates=[dict(c, **describe(c["id"], c["tag"])) for c in CANDIDATES],
        alternates=[describe(a) for a in ALTERNATES],
        gates=[g for g in G["gates"] if -4600 < g["x"] < -4140 and 1230 < g["z"] < 1530],
    )
    with open(OUT, "w") as f:
        json.dump(out, f, indent=1)
    for c in out["candidates"]:
        print(c["tag"], c["id"], c["size_m"], c["area_m2"], c["nearest_street"], c["route_from_home"]["length_m"],
              c["straight_from_home_door_m"])

if __name__ == "__main__":
    main()
