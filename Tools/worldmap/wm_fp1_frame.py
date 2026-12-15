#!/usr/bin/env python3
"""FP1 frame estimate: what the buildings cost per view, from each building's measured numbers (Stop A, 2026-12-15).

Plain Python over the frozen M4 export and Docs/optimisation/fp1_buildings.json (written from the Studio's FP1.1 report by
`--collect`). No Unity, no GPU. From points every 24 m along the streets, lanes and routes, in 12 directions with a 100
degree view, it adds up the triangles and draws of every plot inside the haze radius. Nothing is hidden behind anything else,
so dense streets read higher than they will draw. Terrain, streets, people and the screen effects are not included.

A building in full detail counts its worst single view from the street; every other building is one draw.
The fix it compares: distant buildings (over 60 m) joined into 64 m blocks, one draw per block (they share one material).

Usage (project root): python3 Tools/worldmap/wm_fp1_frame.py [--collect]
"""
import json
import math
import sys
from collections import defaultdict

DATA = "Docs/optimisation/fp1_buildings.json"
PLACEHOLDER_TRIS = (300, 30)
NEAR_M, MID_M, BLOCK_M = 12.0, 60.0, 64.0
DRAWS_FOR_BUILDINGS, TRIS_FOR_BUILDINGS = {"Low": 110, "Medium": 400, "High": 1000}, {"Low": 70000, "Medium": 300000, "High": 600000}
SETUPS = [("Low", 156, 1), ("Medium", 200, 3), ("High", 250, 6)]   # tier, haze radius, buildings in full detail
HOME = "slot.k.family-home"


def collect():
    r = json.load(open("Build/FP1/fp1-buildings-all.json"))
    keep = ("design standInOnly extBefore intBefore moverBefore extAfter intAfter moverAfter drawsBefore drawsAfter streetBefore "
            "streetAfter insideBefore insideAfter lod1 lod2 standin simplified largestMoveMm pictureDifferencePct worstPictureDifferencePct").split()
    out = {"_about": "Measured on the Studio by FPSKitBatch.VerifyFp1Buildings (FP1.1). Draws: one per sub-mesh, before batching.",
           "utc": r["utc"], "buildings": [{k: x[k] for k in keep} for x in r["rows"]]}
    json.dump(out, open(DATA, "w"), indent=1)
    print(f"{len(out['buildings'])} buildings -> {DATA}")


def seg_dist(px, pz, a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    n = dx * dx + dz * dz
    t = 0 if n == 0 else max(0, min(1, ((px - a[0]) * dx + (pz - a[1]) * dz) / n))
    return math.hypot(px - a[0] - t * dx, pz - a[1] - t * dz)


def main():
    cost = {x["design"]: x for x in json.load(open(DATA))["buildings"]}
    m = json.load(open("WorldPlan/export/m4_map.json"))
    st = json.load(open("WorldPlan/export/g3a_streets.json"))
    plots = []
    for s in m["slots"]:
        d, p = s["design"] or "", s["poly"]
        c = cost.get(d)
        full = bool(c) and (d.startswith("design.D.") or s["key"] == HOME)
        plots.append((c, full, [(p[i], p[i + 1]) for i in range(0, len(p), 2)], s["cx"], s["cz"], s["key"]))
    spots = []
    for key in ("lanes", "streets", "routes"):
        for line in st[key]:
            pts = line.get("pts") or line.get("points") or []
            if pts and isinstance(pts[0], (int, float)):
                pts = [(pts[i], pts[i + 1]) for i in range(0, len(pts), 2)]
            for a, b in zip(pts, pts[1:]):
                n = max(1, int(math.hypot(b[0] - a[0], b[1] - a[1]) // 24))
                spots += [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(n)]
    x0, z0 = -4608, 768
    spots = sorted({(round(x, 1), round(z, 1)) for x, z in spots if x0 <= x <= x0 + 768 and z0 <= z <= z0 + 768})
    print(f"{len(plots)} plots, {len(spots)} viewpoints x 12 directions")
    for tier, radius, cap in SETUPS:
        rows = []
        for x, z in spots:
            near = []
            for c, full, poly, cx, cz, key in plots:
                if abs(cx - x) > radius + 40 or abs(cz - z) > radius + 40:
                    continue
                d = min(seg_dist(x, z, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))
                if d <= radius:
                    near.append((d, c, full, [math.atan2(a[0] - x, a[1] - z) for a in poly + [(cx, cz)]], (cx // BLOCK_M, cz // BLOCK_M), key))
            near.sort(key=lambda q: q[0])
            for h in range(12):
                head, n, dr, tr, blocks, far, which = h * math.pi / 6, 0, 0, 0, set(), 0, []
                for d, c, full, angles, block, key in near:
                    if d > 4 and not any(abs((a - head + math.pi) % (2 * math.pi) - math.pi) <= math.radians(50) for a in angles):
                        continue
                    if full and d <= NEAR_M and n < cap:
                        n += 1
                        dr += c["streetAfter"]
                        tr += c["extAfter"] + c["intAfter"] + c["moverAfter"]
                        which.append(c["design"].replace("design.", ""))
                        continue
                    dr += 1
                    tr += (c["lod1"] if d <= MID_M else c["lod2"]) if c else PLACEHOLDER_TRIS[0 if d <= MID_M else 1]
                    if d > MID_M:
                        far += 1
                        blocks.add(block)
                rows.append((dr, dr - far + len(blocks), tr, x, z, h * 30, which))
        limit = DRAWS_FOR_BUILDINGS[tier]
        q = lambda i, p: sorted(r[i] for r in rows)[int(p * (len(rows) - 1))]
        over, over_fix = [r for r in rows if r[0] > limit], [r for r in rows if r[1] > limit]
        print(f"\n{tier}, {radius} m, nearest {cap} in full detail (budget {limit} draws, {TRIS_FOR_BUILDINGS[tier]} triangles)")
        print(f"  draws     middle {q(0, .5)}, 95 % {q(0, .95)}, worst {q(0, 1)}; over budget {len(over)} of {len(rows)} views ({len(over) / len(rows):.2%})")
        print(f"  with far buildings joined: middle {q(1, .5)}, 95 % {q(1, .95)}, worst {q(1, 1)}; over budget {len(over_fix)} ({len(over_fix) / len(rows):.2%})")
        print(f"  triangles middle {q(2, .5)}, 95 % {q(2, .95)}, worst {q(2, 1)}; over budget {sum(r[2] > TRIS_FOR_BUILDINGS[tier] for r in rows)}")
        places = defaultdict(lambda: [0, 0, 0, ""])
        for r in over:
            k = (round(r[3] / 48) * 48, round(r[4] / 48) * 48)
            p = places[k]
            p[0] += 1
            if r[0] > p[1]:
                p[1], p[2], p[3] = r[0], r[1], ", ".join(r[6]) or "none in full detail"
        if places:
            print(f"  places over budget ({len(places)}; world x, z to 48 m: views, worst draws -> with the fix, in full detail there):")
            for k, p in sorted(places.items(), key=lambda kv: -kv[1][1])[:12]:
                print(f"    {k[0]:6}, {k[1]:5}: {p[0]:3} views, {p[1]} -> {p[2]} ({p[3]})")


if __name__ == "__main__":
    collect() if "--collect" in sys.argv else main()
