#!/usr/bin/env python3
"""FP1 planning estimate: what the buildings cost per frame with the optimised D and stand-ins for the other seven types.

Plain Python over the frozen M4 export (no Unity, no GPU). From points every 24 m along the neighbourhood's streets, lanes
and routes, in 12 directions with a 100 degree view, it adds up the triangles and draws (before batching) of every plot
inside the atmospheric radius. Nothing is hidden behind anything else, so dense streets read higher than they will draw.
Terrain, streets, people and the screen effects are not included.

Costs: the optimised D is the D pilot's measured copy (Docs/D_PILOT_REPORT.md): 148 renderers, 60 of them interior; every
other D variant is assumed to reach the same, which FP1.1 has to prove. A full model "as it is" is taken as 500 draws and
35,000 triangles (G3b measured 403-709 draws and 22k-46k triangles for the seven types). Stand-ins are one draw each.

Usage (from the project root): python3 Tools/worldmap/wm_fp1_frame.py
"""
import json
import math

D_NEAR = (3948 + 7512, 88)      # exterior + interactive parts; interior counted separately
D_INTERIOR = (14670, 60)        # added when the player is inside one
AS_IS = (35000, 500)
STAND_IN_NEAR_TRIS, PLACEHOLDER_TRIS = 350, (300, 30)
NEAR_M, MID_M = 12.0, 60.0
#         tier      radius  full-detail D  as-is models
SETUPS = [("Low", 156, 99, 0), ("Low", 156, 1, 0), ("Medium", 200, 3, 0), ("High", 250, 6, 0), ("High", 250, 6, 1)]


def seg_dist(px, pz, a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    n = dx * dx + dz * dz
    t = 0 if n == 0 else max(0, min(1, ((px - a[0]) * dx + (pz - a[1]) * dz) / n))
    return math.hypot(px - a[0] - t * dx, pz - a[1] - t * dz)


def main():
    m = json.load(open("WorldPlan/export/m4_map.json"))
    st = json.load(open("WorldPlan/export/g3a_streets.json"))
    plots = []
    for s in m["slots"]:
        d = (s["design"] or "").replace("design.", "")
        kind = "D" if d.startswith("D.") else "other" if d else "placeholder"
        p = s["poly"]
        plots.append((kind, [(p[i], p[i + 1]) for i in range(0, len(p), 2)], s["cx"], s["cz"]))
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
    spots = [p for p in spots if x0 <= p[0] <= x0 + 768 and z0 <= p[1] <= z0 + 768]
    print(f"{len(plots)} plots, {len(spots)} viewpoints x 12 directions; one D interior adds {D_INTERIOR[1]} draws, {D_INTERIOR[0]} triangles")
    for tier, radius, cap, as_is in SETUPS:
        draws, tris = [], []
        for x, z in spots:
            near = []
            for kind, poly, cx, cz in plots:
                if abs(cx - x) > radius + 40 or abs(cz - z) > radius + 40:
                    continue
                d = min(seg_dist(x, z, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))
                if d <= radius:
                    near.append((d, kind, [math.atan2(a[0] - x, a[1] - z) for a in poly + [(cx, cz)]]))
            near.sort(key=lambda q: q[0])
            for h in range(12):
                head, nd, na, dr, tr = h * math.pi / 6, 0, 0, 0, 0
                for d, kind, angles in near:
                    if d > 4 and not any(abs((a - head + math.pi) % (2 * math.pi) - math.pi) <= math.radians(50) for a in angles):
                        continue
                    if kind == "D" and d <= NEAR_M and nd < cap:
                        nd, tr, dr = nd + 1, tr + D_NEAR[0], dr + D_NEAR[1]
                    elif kind == "other" and d <= NEAR_M and na < as_is:
                        na, tr, dr = na + 1, tr + AS_IS[0], dr + AS_IS[1]
                    else:
                        dr += 1
                        tr += {"D": (294, 86), "placeholder": PLACEHOLDER_TRIS, "other": (STAND_IN_NEAR_TRIS, 160)}[kind][0 if d <= MID_M else 1]
                draws.append(dr)
                tris.append(tr)
        draws.sort(), tris.sort()
        q = lambda v, p: v[int(p * (len(v) - 1))]
        print(f"{tier:6} {radius} m, D in full detail: {'no limit' if cap == 99 else cap}, as-is models: {as_is} | draws median {q(draws, .5)}, "
              f"p95 {q(draws, .95)}, worst {draws[-1]} | triangles median {q(tris, .5)}, p95 {q(tris, .95)}, worst {tris[-1]}"
              f" | views over 110 draws {sum(d > 110 for d in draws) / len(draws):.1%}")


if __name__ == "__main__":
    main()
