#!/usr/bin/env python3
"""Camera places for before/after pictures of the repairs, for the built Kesar player (-kesarSpots FILE -kesarTour OUT).
   python3 Tools/geometry/views.py OUT.json      the same file is used for the old and the new build, so every pair matches."""
import json, math, sys
from pathlib import Path
R = Path(__file__).resolve().parents[2]
HIS = [("his_home_street", -4285.43, 141.90, 1379.98, 359.5, 15.3), ("his_roof_door_1", -4276.65, 148.01, 1271.09, 74.0, 24.7),
       ("his_roof_door_2", -4276.32, 148.01, 1271.43, 62.7, 18.5), ("his_stains", -4185.97, 141.29, 1238.67, 16.9, 1.8)]
spots = []
def spot(name, x, y, z, yaw, pitch, **more): spots.append(dict(name=name, at=dict(x=x, y=y, z=z), yaw=yaw, pitch=pitch, openDoors=0.0, fromEye=False, eye=dict(x=0, y=0, z=0), fov=0.0, only="", version=-1, fade=0.0) | more)
place = {}
for l in (R / "Build/Kesar/kesar-placements.txt").read_text().splitlines():
    f = l.split("|")
    if len(f) > 6: place[f[0]] = (f[1].split("_no-")[0], [float(v) for v in f[3].split()], float(f[4]))
def world(slot, p):
    _, o, yaw = place[slot]; a = math.radians(yaw); return o[0] + p[0] * math.cos(a) + p[2] * math.sin(a), o[1] + p[1], o[2] - p[0] * math.sin(a) + p[2] * math.cos(a)
def look(name, slot, eye, to, **more):
    e, t = world(slot, eye), world(slot, to); d = [t[i] - e[i] for i in range(3)]; yaw = math.degrees(math.atan2(d[0], d[2])); pitch = -math.degrees(math.atan2(d[1], math.hypot(d[0], d[2])))
    spot(name, e[0], e[1] - 1.6, e[2], yaw, pitch, fromEye=True, eye=dict(x=e[0], y=e[1], z=e[2]), fov=68.0, **more)
for h in HIS: spot(*h)
look("his_home_corner", "SLT-000003", (1.2, 2.05, -12.4), (2.7, 1.2, -13.3))
# one building of every design that had its stair room taken away: from the roof back to the door
import csv
taken = [r["id"] for r in csv.DictReader(open(R / "Build/Kesar/audit-17-dec.csv")) if r["stair_room_removed"] == "1"]
model = {}
def find(x):
    if isinstance(x, dict):
        if str(x.get("key", "")).startswith("design.") and x.get("manifest"): model[x["key"]] = x.get("parts_from") or x["manifest"]
        for v in x.values(): find(v)
    elif isinstance(x, list):
        for v in x: find(v)
find(json.loads((R / "WorldPlan/layers/designs.json").read_text()))
seen = set()
for slot in taken:
    if slot not in place or place[slot][0] in seen: continue
    m = model.get("design." + place[slot][0].replace("_", ".", 1), ""); src = R / "Assets/FPSKit_Generated/StreetSet/Source"; n = "D_ShopHouse_kirana_b" if place[slot][0] == "D_kirana-patel" else Path(m).stem
    f = src / f"{n}.json" if (src / f"{n}.json").exists() else None
    if not f: print("no plan for", place[slot][0]); continue
    doc = json.loads(f.read_text()); top = max(l["z"] for l in doc["levels"]); r = next((r for r in doc["routes"] if "roof" in r["label"]), None)
    if not r: continue
    pts = [(p["x"], p["y"], p["z"]) if isinstance(p, dict) else tuple(p) for p in r["points"]]; on = [p for p in pts if abs(p[2] - top) < .1]
    if len(on) < 2: continue
    seen.add(place[slot][0]); a, b = on[-1], on[0]; look("roof_" + place[slot][0], slot, (-a[0], a[2] + 1.6, -a[1]), (-b[0], b[2] + 1.2, -b[1]))
# the street version alone, from below its balconies
for d in ("D_chai-a", "B_teacher", "E_arcade-flats", "F_pol-house2", "bungalow_finish", "G_chawl-three"):
    s = next((k for k, v in place.items() if v[0] == d), None)
    if s: look("outside_" + d, s, (3.5, 1.6, 8.0), (-1.0, 4.2, -2.0), only=s, version=1)
# the same wall in small steps: what flickers changes from picture to picture
for i in range(int(sys.argv[2]) if len(sys.argv) > 2 else 16):
    a = math.radians(16.9); spot(f"move_{i:02}", -4185.97 + .06 * i * math.sin(a + 1.2), 141.29, 1238.67 + .06 * i * math.cos(a + 1.2), 25.0, 1.8)
Path(sys.argv[1]).write_text(json.dumps(dict(spots=spots), indent=1)); print(len(spots), "views:", ", ".join(s["name"] for s in spots if not s["name"].startswith("move")))
