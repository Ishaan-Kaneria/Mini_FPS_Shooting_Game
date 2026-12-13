"""M4 validation: every check reads the same resolved data the maps draw (consistency between scales by construction),
and reports what it measured, the limit, and PASS / WARN / FAIL with the offending items.

Cites: WORLD-002/004/005/006 (slots, contracts, secured plots, ids), ARCH-005 (independently editable areas),
PROTOTYPE-004 (first-playable contents), CLAUDE.md 26 degree slope cap.
"""
import json
import math
import time
from collections import Counter, defaultdict

import numpy as np

import wm_common as C


class Report:
    def __init__(self):
        self.items = []

    def add(self, cid, name, status, measured, limit="", details=None):
        now = time.time()
        secs = round(now - getattr(self, "_t", now), 1)
        self._t = now
        self.items.append({"id": cid, "check": name, "status": status, "measured": measured, "limit": limit,
                           "details": details or [], "seconds": secs})

    def ok(self, cond, warn=False):
        return "PASS" if cond else ("WARN" if warn else "FAIL")


def validate(w, nb, R):
    rep = Report()
    rep._t = time.time()
    cfg = w.cfg
    grid = w.grid
    g = cfg["grid"]

    # V01 grid
    ok = g["tile_m"] == 2 * g["cell_m"] and g["region_m"] == 4 * g["tile_m"] and g["extent_m"] % g["tile_m"] == 0
    ox, oz = R["neighbourhood"]["origin"]
    size = R["neighbourhood"]["size_m"]
    aligned = grid.aligned(ox, g["tile_m"]) and grid.aligned(oz, g["tile_m"]) and size == 3 * g["tile_m"]
    rep.add("V01", "Grid: 128 m cells, 256 m tiles, 1,024 m regions; neighbourhood on the tile grid",
            rep.ok(ok and aligned and len(R["neighbourhood"]["tiles"]) == 9 and len(R["neighbourhood"]["cells"]) == 36),
            f"cells {g['cell_m']} m ({g['extent_m'] // g['cell_m']}^2), tiles {g['tile_m']} m ({g['extent_m'] // g['tile_m']}^2), regions {g['region_m']} m "
            f"({g['extent_m'] / g['region_m']} per side, the last half used); neighbourhood {size} m = "
            f"{len(R['neighbourhood']['tiles'])} tiles, {len(R['neighbourhood']['cells'])} cells, origin ({ox}, {oz})",
            "3 x 3 tiles, 6 x 6 cells, tile-aligned", R["neighbourhood"]["tiles"])

    # V02 slope cap: exact on the bilinear 32 m surface (worst corner of every cell)
    h = w.h.astype(np.float64)
    st = w.step
    gx = np.diff(h, axis=1) / st
    gz = np.diff(h, axis=0) / st
    worst = np.zeros((h.shape[0] - 1, h.shape[1] - 1))
    for ex in (gx[:-1, :], gx[1:, :]):
        for ez in (gz[:, :-1], gz[:, 1:]):
            worst = np.maximum(worst, np.hypot(ex, ez))
    cap = math.tan(math.radians(cfg["terrain"]["max_slope_deg"]))
    walls = getattr(w, "walls", np.zeros(h.shape, bool))
    wall_cell = walls[:-1, :-1] | walls[1:, :-1] | walls[:-1, 1:] | walls[1:, 1:]
    overm = worst > cap + 1e-6
    over = int((overm & ~wall_cell).sum())
    nwall = int((overm & wall_cell).sum())
    mx = float(np.where(wall_cell, 0, worst).max())
    wall_pts = [f"retaining wall at ({w.xs[i]:.0f}, {w.xs[j]:.0f})" for j, i in zip(*np.nonzero(overm & wall_cell))][:20]
    rep.add("V02", "Terrain gradient within the 26 degree cap (every 32 m cell, exact for the bilinear surface); "
            "only retaining walls between two road beds may exceed it",
            rep.ok(over == 0), f"max {math.degrees(math.atan(mx)):.2f} deg away from walls; cells over: {over}; "
            f"retaining-wall cells: {nwall} (about {nwall * st / 1000:.1f} km of wall)",
            f"<= {cfg['terrain']['max_slope_deg']} deg",
            [f"cap lowered {R['meta']['slope_cap']['cells_lowered_over_1m_pct']}% of cells by > 1 m (max {R['meta']['slope_cap']['max_lowered_m']} m)"] + wall_pts)

    # V03 rivers flow downhill and reach their outlet
    det = []
    good = True
    for rv in R["rivers"]:
        lev = np.asarray(rv["levels"])
        rises = int((np.diff(lev) > 1e-6).sum())
        src = next(r for r in w.world["rivers"] if r["key"] == rv["key"])
        end = rv["points"][-1]
        if src["outlet"] == "sea":
            reach = C.point_in_polygon(end, w.world["sea"]["polygon"]) or abs(lev[-1]) < 0.01
        else:
            o = next(x for x in R["rivers"] if x["key"] == src["outlet"])
            d, _, _ = C.dist_point_polyline(end, np.asarray(o["points"], float))
            lk = any(C.point_in_polygon(end, l["polygon"]) for l in w.world["lakes"])
            reach = d < 150 or lk
        good &= rises == 0 and reach
        det.append(f"{rv['name']}: {rv['length_km']} km, {lev[0]:.0f} -> {lev[-1]:.0f} m, rises {rises}, reaches outlet {reach}")
    rep.add("V03", "Rivers flow downhill and reach their outlets", rep.ok(good), f"{len(R['rivers'])} rivers", "no rise; ends at sea/river", det)

    # V04 river containment: ground beside the channel stays above the water
    fails = []
    total = 0
    for rv in R["rivers"]:
        pts = np.asarray(rv["points"], float)
        for i in range(1, len(pts) - 1, 2):
            if any(C.point_in_polygon(pts[i], l["polygon"]) for l in w.world["lakes"]):
                continue
            if C.point_in_polygon(pts[i], w.world["sea"]["polygon"]) or near_dam(w, pts[i]):
                continue
            src_rv = next(x for x in w.world["rivers"] if x["key"] == rv["key"])
            if src_rv["outlet"] != "sea" and math.dist(pts[i], pts[-1]) < 300:
                continue  # the confluence: this river meets its outlet's water
            tvec = pts[i + 1] - pts[i - 1]
            tvec /= max(np.linalg.norm(tvec), 1e-9)
            nvec = np.array([-tvec[1], tvec[0]])
            for sgn in (-1, 1):
                q = pts[i] + nvec * sgn * (rv["half_widths"][i] + 40)
                total += 1
                gq = float(w.sample(w.h, q[0], q[1]))
                water_there = not np.isnan(w.sample(w.water, q[0], q[1]))
                if gq < rv["levels"][i] - 0.05 and not water_there:
                    fails.append(f"{rv['name']} at ({q[0]:.0f}, {q[1]:.0f}): ground {gq:.1f} < water {rv['levels'][i]:.1f}")
    rep.add("V04", "Rivers stay in their channels (ground 40 m beyond each bank above the water)",
            rep.ok(len(fails) == 0, warn=len(fails) <= 3), f"{total - len(fails)}/{total} bank samples hold", "all", fails[:12])

    # V05 lakes held by their rims
    det, good = [], True
    for lk in w.world["lakes"]:
        ring = C.resample(lk["polygon"] + [lk["polygon"][0]], 40)
        low = []
        for x, z in ring:
            if any(math.hypot(x - o[0], z - o[1]) < 200 for o in lk["outlets"]) or near_dam(w, (x, z)):
                continue
            nrm = np.array([x, z]) - np.mean(lk["polygon"], axis=0)
            q = np.array([x, z]) + nrm / max(np.linalg.norm(nrm), 1) * 60
            gq = float(w.sample(w.h, q[0], q[1]))
            if gq < lk["level_m"]:
                low.append((round(float(q[0])), round(float(q[1])), round(gq, 1)))
        good &= not low
        det.append(f"{lk['name']}: level {lk['level_m']} m, {C.polygon_area(lk['polygon']) / 1e6:.2f} km2, rim points below the water: {len(low)}")
    rep.add("V05", "Lakes and reservoirs held by their rims (dams at the outlets)", rep.ok(good), f"{len(w.world['lakes'])} lakes", "0 low rim points", det)

    # V06 countries, cities, villages
    det = []
    labs = w.country
    good = True
    for k, c in enumerate(R["countries"], start=1):
        n_reg = count_regions(labs == k)
        good &= n_reg == 1
        det.append(f"{c['name']}: {c['land_km2']} km2 land, regions {n_reg}")
    mism = [s["name"] for s in R["settlements"] if w.country_at(*s["centre"]) != s["country"]]
    ranks = defaultdict(list)
    for s in R["settlements"]:
        ranks[s["rank"]].append(s["name"])
    cities = len(ranks["capital"]) + len(ranks["city"])
    caps = {s["country"] for s in R["settlements"] if s["rank"] == "capital"}
    good &= not mism and cities == 9 and len(caps) == 3
    det.append(f"capitals {ranks['capital']}; cities {ranks['city']}; villages {len(ranks['village'])}")
    if mism:
        det.append(f"settlements outside their country: {mism}")
    rep.add("V06", "Three countries (each one region), nine cities, one capital each", rep.ok(good),
            f"{len(R['countries'])} countries, {cities} cities, {len(ranks['village'])} villages", "3 / 9 / capital each", det)

    # V07 settlements on land, not in water, spaced, gentle
    det, good = [], True
    sett = R["settlements"]
    for s in sett:
        x, z = s["centre"]
        wet = not np.isnan(w.sample(w.water, x, z))
        mask = np.hypot(w.X - x, w.Z - z) < s["radius_m"] * 0.8
        gy, gx_ = np.gradient(w.h.astype(float), w.step)
        sl = float(np.degrees(np.arctan(np.hypot(gx_, gy)[mask].mean())))
        s["mean_slope_deg"] = round(sl, 2)
        mx = float(np.degrees(np.arctan(np.hypot(gx_, gy)[mask & ~w.walls].max())))
        cap = cfg["terrain"]["max_slope_deg"]
        if wet or mx > cap + 0.05:
            good = False
            det.append(f"{s['name']}: {'centre in water; ' if wet else ''}mean slope {sl:.1f} deg, steepest {mx:.1f} deg")
        elif sl > cfg["checks"]["settlement_max_mean_slope_deg"]:
            # his decision 2026-12-13: a hill town steeper than the guide is fine while it stays under the slope cap; noted
            det.append(f"note: {s['name']} is a hill town, mean slope {sl:.1f} deg (guide {cfg['checks']['settlement_max_mean_slope_deg']} deg), "
                       f"steepest {mx:.1f} deg, under the {cap} deg cap: accepted (2026-12-13)")
    gaps = []
    for i, a in enumerate(sett):
        for b in sett[i + 1:]:
            if math.dist(a["centre"], b["centre"]) > 2.6 * (a["radius_m"] + b["radius_m"]):
                continue
            gap = -1.0 if polys_intersect(a["outline"], b["outline"]) else poly_distance(a["outline"], b["outline"])
            gaps.append((gap, a["name"], b["name"]))
    gaps.sort()
    min_gap = gaps[0] if gaps else (math.inf, "-", "-")
    good &= min_gap[0] >= 0
    wet_o = []
    for s_ in sett:
        O = np.asarray(s_["outline"], float)
        wet_share = float(np.mean(~np.isnan(w.sample(w.water, O[:, 0], O[:, 1]))))
        rr = np.hypot(O[:, 0] - s_["centre"][0], O[:, 1] - s_["centre"][1])
        s_["outline_irregularity"] = round(float(rr.std() / rr.mean()), 3)
        if wet_share > 0.25:
            wet_o.append(f"{s_['name']}: {wet_share:.0%} of its outline in water")
    det.append(f"closest outlines: {min_gap[1]} - {min_gap[2]} {min_gap[0]:.0f} m" + (f"; next {gaps[1][1]} - {gaps[1][2]} {gaps[1][0]:.0f} m" if len(gaps) > 1 else ""))
    det.append("urban outlines (organic, seeded per settlement, pulled in on steep or wet ground): radius spread "
               + ", ".join(f"{s_['name']} {s_['outline_irregularity']:.2f}" for s_ in sett) + " (0 = a circle)")
    det += [f"note: {x} (a waterfront town; the water edge is the town's edge)" for x in wet_o]
    det.append("East Pass road at 7.5% grade approved 2026-12-13 (V11 checks it against its class limit and the 26 deg cap)")
    rep.add("V07", "Settlements on dry land, gentle ground, not overlapping", rep.ok(good, warn=min_gap[0] >= 0),
            f"{len(sett)} settlements", f"mean slope <= {cfg['checks']['settlement_max_mean_slope_deg']} deg; edges apart", det)

    # V08 river crossings have bridges
    bridges = [b["at"] for b in R["bridges"]]
    det, unmatched, elevated = [], [], []
    used = set()
    lines = [(r, "road") for r in R["roads"]] + [(r, "rail") for r in R["rails"]]
    for r, kind in lines:
        for rv in R["rivers"]:
            for p in C.polyline_intersections(np.asarray(r["points"], float), np.asarray(rv["points"], float)):
                if r.get("elevated"):
                    elevated.append(f"{r['name']} over the {rv['name']} at ({p[0]:.0f}, {p[1]:.0f}) (viaduct)")
                    continue
                d = [math.dist(p, b) for b in bridges]
                k = int(np.argmin(d))
                if d[k] <= cfg["checks"]["bridge_match_m"]:
                    used.add(k)
                    det.append(f"{r['name']} x {rv['name']}: {R['bridges'][k]['name']} ({d[k]:.0f} m)")
                else:
                    unmatched.append(f"{r['name']} x {rv['name']} at ({p[0]:.0f}, {p[1]:.0f}): nearest bridge {d[k]:.0f} m")
        for lk in R["lakes"]:
            for p in C.polyline_intersections(np.asarray(r["points"], float), np.asarray(lk["polygon"] + [lk["polygon"][0]], float)):
                unmatched.append(f"{r['name']} crosses {lk['name']} shore at ({p[0]:.0f}, {p[1]:.0f})")
    unused = [R["bridges"][k]["name"] for k in range(len(bridges)) if k not in used]
    rep.add("V08", "Every road and railway crosses water only on a named bridge", rep.ok(not unmatched),
            f"{len(det)} crossings matched, {len(unmatched)} unmatched, {len(elevated)} on elevated viaducts", "all matched",
            unmatched + det + elevated + ([f"bridges with no crossing: {unused}"] if unused else []))

    # V09 border crossings
    xs = [b["at"] for b in R["border_crossings"]]
    det, bad = [], []
    for r, kind in lines:
        for bd in R["borders"]:
            pts = bd["points"] + bd["maritime"][1:]
            for p in C.polyline_intersections(np.asarray(r["points"], float), np.asarray(pts, float)):
                d = [math.dist(p, x) for x in xs]
                k = int(np.argmin(d))
                if d[k] <= cfg["checks"]["border_crossing_match_m"]:
                    det.append(f"{r['name']}: {R['border_crossings'][k]['name']}")
                else:
                    bad.append(f"{r['name']} crosses {bd['key']} at ({p[0]:.0f}, {p[1]:.0f}); nearest post {d[k]:.0f} m")
    rep.add("V09", "Every road and railway crossing a border has a border post", rep.ok(not bad),
            f"{len(det)} crossings with posts, {len(bad)} without", "all", bad + det)

    # V10 connectivity
    conn = connectivity(R)
    rep.add("V10", "Road network connects every settlement and landmark to Kesar; railway links the cities it serves",
            rep.ok(not conn["road_missing"] and not conn["rail_missing"]),
            f"roads reach {conn['road_reached']}/{conn['road_total']}; rail stations {conn['rail_reached']}/{conn['rail_total']}",
            "all reachable", [f"not reached by road: {conn['road_missing']}", f"not on rail: {conn['rail_missing']}", conn["rail_note"]])

    # V11 grades: the road surface follows its graded profile; the ground under it must match the profile.
    # Within 64 m of a structure end (tunnel portal, viaduct or bridge abutment) a wall carries the change of level,
    # so those samples are not compared.
    det, bad, off = [], [], []
    tot = defaultdict(float)
    devs = []
    P95_LIM, MAX_LIM, ABUT = 1.5, 4.0, 64.0
    for r, prof in [(r, w.profiles[r["key"]]) for r in R["roads"] + R["rails"]]:
        for s_ in r["structures"]:
            tot[s_["kind"]] += s_["length_m"]
        path, p, stt = prof["path"], prof["profile"], prof["structure"]
        arc = C.arc_lengths(path)
        k = 4
        gmax = 0.0
        for i in range(len(path) - k):
            if any(x == "bridge" for x in stt[i:i + k + 1]):
                continue
            gmax = max(gmax, abs(p[i + k] - p[i]) / max(arc[i + k] - arc[i], 1e-6))
        ground = w.sample(w.h.astype(float), path[:, 0], path[:, 1])
        st_arc = arc[np.array([bool(x) for x in stt])]
        near_end = np.zeros(len(path), bool)
        if len(st_arc):
            near_end = np.min(np.abs(arc[:, None] - st_arc[None, :]), axis=1) <= ABUT
        on = ~near_end
        sd = (ground - p)[on] if on.any() else np.array([0.0])
        dev = np.abs(sd)
        devs.append(dev)
        lim = r["grade_limit"]
        r["profile_max_grade"] = round(float(gmax), 4)
        r["ground_dev_p95_m"] = round(float(np.percentile(dev, 95)), 2)
        r["ground_dev_max_m"] = round(float(dev.max()), 2)
        line = (f"{r['name']} ({r['class']}): profile max {gmax * 100:.1f}% (limit {lim * 100:.1f}%); ground vs road "
                f"p95 {r['ground_dev_p95_m']} m, max {r['ground_dev_max_m']} m (ground above the road by up to "
                f"{max(0.0, float(sd.max())):.1f} m, below by up to {max(0.0, float(-sd.min())):.1f} m); " +
                ", ".join(f"{s_['kind']} {s_['length_m']} m" for s_ in r["structures"]))
        if gmax > lim + 0.002:
            bad.append(line)
        elif r["ground_dev_p95_m"] > P95_LIM or r["ground_dev_max_m"] > MAX_LIM:
            off.append(line)
        else:
            det.append(line)
    alld = np.concatenate(devs)
    p95 = float(np.percentile(alld, 95))
    rep.add("V11", "Road and rail grades within their class limits; the ground under each road matches its profile "
            "(away from structure ends, where walls carry the change)",
            rep.ok(not bad and not off), f"profiles over the limit: {len(bad)}; roads off their ground: {len(off)}; all roads p95 "
            f"{p95:.2f} m, max {alld.max():.1f} m; structures: " + ", ".join(f"{k} {v / 1000:.1f} km" for k, v in sorted(tot.items())),
            f"class limits; each road p95 <= {P95_LIM} m and max <= {MAX_LIM} m", bad + off + det)

    # V12 Kesar ring
    kz = R["kesar"]
    c = kz["ring"]["centre"]
    Rr = kz["ring"]["radius_m"]
    a = np.linspace(0, 2 * math.pi, 360, endpoint=False)
    ring = np.stack([c[0] + Rr * np.cos(a), c[1] + Rr * np.sin(a)], 1)
    in_sura = all(w.country_at(x, z) == "country.sura" for x, z in ring)
    in_sea = any(C.point_in_polygon(p, w.world["sea"]["polygon"]) for p in ring[::6])
    ringd = [(float(np.min(np.hypot(ring[:, 0] - s["centre"][0], ring[:, 1] - s["centre"][1]))) - s["radius_m"], s["name"])
             for s in sett if s["key"] != "set.kesar"]
    ringd.sort()
    b_d = min(C.dist_point_polyline(p, np.asarray(next(b for b in R["borders"] if b["key"] == "border.sura-veyra")["points"], float))[0] for p in ring[::4])
    dam = next(d for d in R["dams"] if d["key"] == "dam.crown")
    dam_d = float(np.min(np.hypot(ring[:, 0] - dam["at"][0], ring[:, 1] - dam["at"][1])))
    base = next(l for l in R["landmarks"] if l["key"] == "lmk.ash-ridge-base")
    base_d = float(np.min(np.hypot(ring[:, 0] - base["at"][0], ring[:, 1] - base["at"][1])))
    lake = next(l for l in R["lakes"] if l["key"] == "lake.crown-reservoir")
    lake_d = min(C.dist_point_polyline(p, np.asarray(lake["polygon"] + [lake["polygon"][0]], float))[0] for p in ring[::4])
    gr = max(abs(float(w.sample(w.h, x, z)) - 140) for x, z in ring)
    ok = 2 * Rr <= cfg["kesar"]["ring_max_diameter_m"] and in_sura and not in_sea and ringd[0][0] > 0
    rep.add("V12", "Kesar's ring road fits the world (provisional 6 km maximum)", rep.ok(ok),
            f"diameter {2 * Rr / 1000:.1f} km, circumference {2 * math.pi * Rr / 1000:.1f} km, inside Sura {in_sura}",
            f"<= {cfg['kesar']['ring_max_diameter_m'] / 1000:.0f} km",
            [f"nearest other settlement: {ringd[0][1]} {ringd[0][0] / 1000:.2f} km beyond the ring; next {ringd[1][1]} {ringd[1][0] / 1000:.2f} km",
             f"Sura-Veyra border {b_d / 1000:.2f} km; Crown Dam {dam_d / 1000:.2f} km; Crown Reservoir shore {lake_d / 1000:.2f} km; Ash Ridge base {base_d / 1000:.2f} km",
             f"ring ground varies up to {gr:.0f} m from the 140 m city level",
             f"largest diameter that keeps 1 km from the reservoir shore and the border: about {2 * (Rr + min(lake_d, b_d) - 1000) / 1000:.1f} km"])

    # V13 Kesar old west / modern east, industry separation, overlaps
    rv = next(r for r in R["rivers"] if r["key"] == "river.vara")
    rpts = np.asarray(rv["points"], float)

    def river_x(z):
        k = int(np.argmin(np.abs(rpts[:, 1] - z) + (np.abs(rpts[:, 0] + 3800) > 1500) * 1e9))
        return rpts[k, 0]
    det, bad = [], []
    for d in kz["districts"]:
        cx, cz = np.mean(np.asarray(d["polygon"], float), axis=0)
        side = "west" if cx < river_x(cz) else "east"
        if d.get("side") and d["side"] != side:
            bad.append(f"{d['name']} planned {d['side']} but lies {side}")
    old_w = sum(d["area_km2"] for d in kz["districts"] if d["era"] in ("old", "ruin") and d["side"] == "west")
    old_e = sum(d["area_km2"] for d in kz["districts"] if d["era"] in ("old", "ruin") and d["side"] == "east")
    mod_e = sum(d["area_km2"] for d in kz["districts"] if d["era"] == "modern" and d["side"] == "east")
    mod_w = sum(d["area_km2"] for d in kz["districts"] if d["era"] == "modern" and d["side"] == "west")
    det.append(f"old/ruin districts: west {old_w:.2f} km2, east {old_e:.2f} km2; modern: east {mod_e:.2f} km2, west {mod_w:.2f} km2 (civic and hill society)")
    ind = [d for d in kz["districts"] if d["use"] == "industrial"]
    res = [d for d in kz["districts"] if d["use"] == "residential"]
    sep = []
    for a_ in ind:
        for b_ in res:
            sep.append((poly_distance(a_["polygon"], b_["polygon"]), a_["name"], b_["name"]))
    sep.sort()
    need = cfg["kesar"]["industry_residential_buffer_m"]
    if sep and sep[0][0] < need:
        bad.append(f"{sep[0][1]} is {sep[0][0]:.0f} m from {sep[0][2]} (< {need} m)")
    det.append(f"industry to nearest housing: {sep[0][0]:.0f} m ({sep[0][2]})" if sep else "no industry")
    overl = []
    ds = kz["districts"]
    for i, a_ in enumerate(ds):
        for b_ in ds[i + 1:]:
            if polys_intersect(a_["polygon"], b_["polygon"]):
                overl.append(f"{a_['name']} / {b_['name']}")
    det.append("district overlaps (later one has priority): " + ("; ".join(overl) if overl else "none"))
    rects = []
    nbx, nbz = R["neighbourhood"]["origin"]
    nbs = R["neighbourhood"]["size_m"]
    vara = np.asarray(next(r for r in R["rivers"] if r["key"] == "river.vara")["points"], float)
    for d_ in ds:
        P = np.asarray(d_["polygon"], float)
        e = np.diff(np.vstack([P, P[:1]]), axis=0)
        mid = P + e / 2
        on_box = (np.minimum.reduce([np.abs(mid[:, 0] - nbx), np.abs(mid[:, 0] - nbx - nbs), np.abs(mid[:, 1] - nbz), np.abs(mid[:, 1] - nbz - nbs)]) < 12) & \
                 (mid[:, 0] > nbx - 12) & (mid[:, 0] < nbx + nbs + 12) & (mid[:, 1] > nbz - 12) & (mid[:, 1] < nbz + nbs + 12)
        vk = vara[np.argmin(np.hypot(vara[:, 0, None] - mid[None, :, 0], vara[:, 1, None] - mid[None, :, 1]), axis=0)]
        on_river = np.hypot(*(vk - mid).T) < 160
        keep = ~(on_box | on_river)
        ang = np.degrees(np.arctan2(e[:, 1], e[:, 0])) % 90
        lens = np.hypot(e[:, 0], e[:, 1]) * keep
        axis_share = float(lens[(np.minimum(ang, 90 - ang) < 3)].sum() / max(lens.sum(), 1e-9))
        d_["fixed_edge_share"] = round(float(1 - lens.sum() / max(np.hypot(e[:, 0], e[:, 1]).sum(), 1e-9)), 2)
        d_["edge_vertices"] = len(P)
        d_["axis_aligned_share"] = round(axis_share, 2)
        if len(P) < 12 or axis_share > 0.5:
            rects.append(f"{d_['name']}: {len(P)} vertices, {axis_share:.0%} of its edge on the grid axes")
    bad += rects
    det.append("district edges (world-space noise, shared edges identical; edges on the neighbourhood box, fixed by the approved 768 m plan, "
               "and along the Vara's banks are kept as they are and left out of the measure): "
               + ", ".join(f"{d_['name'].replace('Old Kesar: ', '')} {d_['edge_vertices']} vertices, {d_['axis_aligned_share']:.0%} of the free edge on axis "
                           f"({d_['fixed_edge_share']:.0%} fixed)" for d_ in ds))
    rep.add("V13", "Kesar: old city west of the Vara, modern east; industry kept from housing; district edges natural, not rectangular", rep.ok(not bad),
            f"{len(ds)} districts; industry buffer {sep[0][0]:.0f} m" if sep else f"{len(ds)} districts", f">= {need} m", bad + det)

    # V14 Kesar crossings of the Vara only at its four bridges
    kb = [b for b in R["bridges"] if b.get("scope") == "kesar"]
    det, bad = [], []
    for r in [r for r in R["roads"] if r["scope"] == "kesar"]:
        for p in C.polyline_intersections(np.asarray(r["points"], float), rpts):
            d = min(math.dist(p, b["at"]) for b in kb)
            (det if d < 150 else bad).append(f"{r['name']} crosses at ({p[0]:.0f}, {p[1]:.0f}), {d:.0f} m from a Kesar bridge")
    rep.add("V14", "Kesar's roads cross the Vara only on its four bridges", rep.ok(not bad), f"{len(det)} crossings", "4 bridges", bad + det)

    # V15 interchanges join the world roads to the ring
    det, bad = [], []
    for r in [r for r in R["roads"] if r["scope"] == "world"]:
        for end in (r["points"][0], r["points"][-1]):
            dc = math.dist(end, c)
            if abs(dc - Rr) < 120:
                d = min(math.dist(end, j["at"]) for j in kz["ring"]["interchanges"])
                (det if d < 120 else bad).append(f"{r['name']} meets the ring {d:.0f} m from an interchange")
    rep.add("V15", "World roads meet Kesar's ring at its interchanges", rep.ok(not bad), f"{len(det)} joins", "< 120 m", bad + det)

    # V16 neighbourhood slots: inside, no overlaps, secured reserved plots (WORLD-004), contracts fit (WORLD-002/005)
    nbr = R["neighbourhood"]
    slots = nbr["slots"]
    polys = [np.asarray(s["polygon"], float) for s in slots]
    over = []
    for i in range(len(polys)):
        for j in range(i + 1, len(polys)):
            if C.polys_overlap(polys[i], polys[j], eps=0.05):
                over.append(f"{slots[i]['id']} {slots[i]['key']} / {slots[j]['id']} {slots[j]['key']}")
    st_over = []
    for s, p in zip(slots, polys):
        for strt in nbr["streets"]:
            if C.polys_overlap(p, np.asarray(strt["polygon"], float), eps=0.05):
                st_over.append(f"{s['id']} {s['key']} on {strt['name']}")
    outside = [s["key"] for s, p in zip(slots, polys)
               if p[:, 0].min() < ox - 0.01 or p[:, 0].max() > ox + size + 0.01 or p[:, 1].min() < oz - 0.01 or p[:, 1].max() > oz + size + 0.01]
    wet = []
    for s, p in zip(slots, polys):
        if s.get("placeholder") == "ghat":
            continue
        for q in p:
            if not np.isnan(w.sample(w.water, q[0], q[1])):
                wet.append(s["key"])
                break
    contracts = {d["design"]: d for d in R["designs"]}
    misfit = []
    for s, p in zip(slots, polys):
        if s.get("design"):
            cn = contracts[s["design"]]
            e1 = np.linalg.norm(p[1] - p[0])
            e2 = np.linalg.norm(p[3] - p[0])
            if abs(e1 - cn["footprint"]["width"]) > 0.01 or abs(e2 - cn["footprint"]["depth"]) > 0.01:
                misfit.append(f"{s['key']}: {e1:.2f} x {e2:.2f} vs contract {cn['footprint']['width']} x {cn['footprint']['depth']}")
    secured = [s for s in slots if s.get("secured")]
    sign_ok = all(s.get("sign") == nbr["placeholder_text"].format(name=s["name"]) for s in secured)
    good = not over and not st_over and not outside and not wet and not misfit and sign_ok
    rep.add("V16", "Slots: inside the neighbourhood, no overlaps, off streets and water; reserved plots secured; placements fit their contracts",
            rep.ok(good), f"{len(slots)} slots ({len(secured)} reserved placeholders); overlaps {len(over)}, on streets {len(st_over)}, "
            f"outside {len(outside)}, in water {len(wet)}, contract misfits {len(misfit)}", "all zero (WORLD-002/004/005)",
            over[:10] + st_over[:10] + outside[:10] + wet[:10] + misfit[:10] +
            [f"placeholder sign from WORLD-004 placeholder_text: '{nbr['placeholder_text']}' (all match: {sign_ok})"])

    # V17 first-playable contents (PROTOTYPE-004 order; Ishaan's 2026-12-12 list)
    by_key = {s["key"]: s for s in slots}
    shops_bazaar = [s for s in slots if s.get("frontage") in ("f.bazaar-w", "f.bazaar-e")]
    homes = [s for s in slots if s.get("use") == "residential"]
    ghats = [s for s in slots if s.get("placeholder") == "ghat"]
    need_keys = ["slot.k.family-home", "slot.k.old-stepwell", "slot.k.crime-data-station", "slot.k.patel-kirana"]
    missing = [k for k in need_keys if k not in by_key]
    good = not missing and len(shops_bazaar) >= 20 and len(homes) >= 20 and len(ghats) >= 4
    rep.add("V17", "First playable contents present", rep.ok(good),
            f"family home, stepwell, station, kirana: {'all' if not missing else 'missing ' + str(missing)}; bazaar shops {len(shops_bazaar)}; "
            f"residential buildings {len(homes)}; ghats {len(ghats)}; streets {len(nbr['streets'])}; crossings {len(nbr['crossings'])}",
            "all present", [f"designs used: {sorted({s['design'] for s in slots if s.get('design')})}"])

    # V18 walking: every entrance reaches the family home; routes and detours
    det = [f"{r['name']}: {r['length_m']} m walk, {r['straight_m']} m straight, detour x{r['detour']}" if r.get("ok") else f"{r['name']}: {r.get('why')}"
           for r in nbr["routes"]]
    bad_routes = [r for r in nbr["routes"] if not r.get("ok") or r["detour"] > cfg["neighbourhood"]["max_walk_detour_ratio"]]
    rep.add("V18", "Pedestrian access: every slot's entrance reaches the family home on foot; key routes direct",
            rep.ok(not nbr["unreachable"] and not bad_routes),
            f"unreachable {len(nbr['unreachable'])}/{len(slots)}; walkable {nbr['walkable_m2'] / 1e4:.2f} ha; entrance links > 3 m: {len(nbr['long_links'])}",
            f"all reachable; detour <= {cfg['neighbourhood']['max_walk_detour_ratio']}",
            [f"unreachable: {u['slot']} {u['key']}" for u in nbr["unreachable"][:15]] + det)

    # V19 riverfront access
    vs = sorted((np.mean(np.asarray(s["polygon"])[:, 1]) - oz) for s in ghats)
    gaps = np.diff([0] + vs + [size])
    E = np.asarray(R["neighbourhood"]["water_edge"], float)
    E = E[np.argsort(E[:, 1])]
    reach, gdet = [], []
    for s in ghats:
        P = np.asarray(s["polygon"], float)
        cz = float(P[:, 1].mean())
        edge = float(np.interp(cz, E[:, 1], E[:, 0]))
        ok_ = bool(s.get("secured")) and float(P[:, 0].max()) >= edge - 0.5 and "coming soon" in s.get("sign", "coming soon")
        reach.append(ok_)
        gdet.append(f"{s['id']} {s['name']}: reserved and secured (WORLD-004) {'yes' if s.get('secured') else 'NO'}; "
                    f"reaches the water edge {'yes' if float(P[:, 0].max()) >= edge - 0.5 else 'NO'}; "
                    f"drop {s.get('drop_m')} m from the promenade to the water; design: {s.get('design') or 'none yet (placeholder)'}")
    gap_ok = gaps.max() <= cfg["kesar"]["riverfront_access_max_gap_m"]
    rep.add("V19", "Riverfront: ghat plots every <= 250 m along the neighbourhood's bank, each a secured reserved slot reaching "
            "the water (WORLD-004 'coming soon' until its design exists)",
            rep.ok(gap_ok and all(reach)),
            f"{len(ghats)} ghat slots, largest gap {gaps.max():.0f} m; reserved and reaching the water: {sum(reach)}/{len(ghats)}",
            f"gap <= {cfg['kesar']['riverfront_access_max_gap_m']} m; every ghat secured and at the water",
            gdet + ["Steps down to the water arrive with a ghat design (one design type, copied into these slots, WORLD-001/002); "
                    "until then the placeholder stands on the plot and the promenade gives the riverside walk."])

    # V20 consistency between scales
    det, bad = [], []
    kroads = {r["key"]: r for r in w.kesar["roads"]}
    for s in R["neighbourhood"]["streets"]:
        src = next(x for x in nb.nb["streets"] if x["key"] == s["key"])
        kr = src.get("kesar_road")
        if not kr:
            continue
        line = np.asarray(kroads[kr]["points"], float)
        dmax = max(C.dist_point_polyline(p, line)[0] for p in s["points"])
        (det if dmax < 0.5 else bad).append(f"{s['name']} vs Kesar {kroads[kr]['name']}: {dmax:.2f} m")
    ob = next(b for b in R["bridges"] if b["key"] == "bridge.k.old")
    st_ = next(s for s in R["neighbourhood"]["streets"] if s["key"] == "st.station")
    d_ob = C.dist_point_polyline(ob["at"], np.asarray([st_["points"][0], [ob["at"][0], st_["points"][0][1]]], float))[0]
    (det if d_ob < 1 else bad).append(f"Old Bridge on the Station Road line: {d_ob:.2f} m")
    hashes = R["meta"]["layers"]
    det.append("one resolved file feeds maps A-E; layer hashes " + ", ".join(f"{k} {v}" for k, v in hashes.items()))
    rep.add("V20", "One set of coordinates for every map scale (world, Kesar, neighbourhood)", rep.ok(not bad), f"{len(det) - 1} alignments checked", "< 0.5 m", bad + det)

    # V21 stable ids (WORLD-006)
    reg = C.IdRegistry()
    vals = list(reg.data["by_key"].values())
    retired_ids = {v["id"] for v in reg.data["retired"].values()}
    dup = len(vals) - len(set(vals))
    reuse = len(set(vals) & retired_ids)
    all_ids = [s["id"] for s in slots]
    rep.add("V21", "Stable ids: unique, from the registry, retired ids never reused", rep.ok(dup == 0 and reuse == 0 and len(set(all_ids)) == len(all_ids)),
            f"{len(vals)} ids issued, {len(retired_ids)} retired, duplicates {dup}, reused {reuse}", "0 / 0", [])

    # V22 transport connectivity in Kesar
    kt = kz["transit"]
    stops = [p for t in kt for p in t["stops"]]
    centre = [ox + size / 2, oz + size / 2]
    nb_stops = [p for p in stops if ox <= p[0] <= ox + size and oz <= p[1] <= oz + size]
    jn = next(p for p in kz["places"] if p["key"] == "place.k.junction")
    rails_at = [r["name"] for r in R["rails"] if min(math.dist(jn["at"], q) for q in r["points"]) < 150]
    good = len(rails_at) >= 2 and len(nb_stops) >= 1
    rep.add("V22", "Public transport: Kesar Junction joins two railway lines; the neighbourhood has a bus stop",
            rep.ok(good), f"lines at Kesar Junction: {rails_at}; Kesar stops {len(stops)}; stops in the neighbourhood {len(nb_stops)}",
            ">= 2 lines; >= 1 stop", [f"{t['name']} ({t['mode']}): {len(t['stops'])} stops" for t in kt])

    # V23 expansion capacity
    resv = [d for d in kz["districts"] if d["use"] == "reserve"]
    area = sum(d["area_km2"] for d in resv)
    dev = [s for s in slots if s.get("placeholder") == "development"]
    rep.add("V23", "Future expansion capacity", rep.ok(area > 0.5), f"{len(resv)} reserves, {area:.2f} km2; development plots in the neighbourhood {len(dev)}",
            "> 0.5 km2", [f"{d['name']}: {d['area_km2']} km2" for d in resv])

    # V24 land and water against the vision's "about 500 km2 land, 125 km2 water"
    water_km2 = float((~np.isnan(w.water)).sum()) * w.step ** 2 / 1e6
    land_km2 = 25.088 ** 2 - water_km2
    play_water = float(((~np.isnan(w.water)) & (np.abs(w.X) <= 12500) & (np.abs(w.Z) <= 12500)).sum()) * w.step ** 2 / 1e6
    vw, vl = cfg["vision"]["water_km2"], cfg["vision"]["land_km2"]
    okw = vw[0] - 0.5 <= play_water <= vw[1] + 0.5 and vl[0] - 0.5 <= 625 - play_water <= vl[1] + 0.5
    rep.add("V24", f"Land and water against GAME_VISION.md (Option B, approved 2026-12-13: about {vw[0]}-{vw[1]} km2 water, {vl[0]}-{vl[1]} km2 land)",
            rep.ok(okw), f"water {play_water:.1f} km2, land {625 - play_water:.1f} km2 (playable 25 x 25 km)",
            f"water {vw[0]}-{vw[1]} km2, land {vl[0]}-{vl[1]} km2", ["the Gulf of Mira is most of the water; reservoir, lakes and rivers the rest",
                                       "the vision number was changed to the measured world (Option B); no water was added"])

    # V25 Low-phone frame budget with per-type stand-ins (planning estimate)
    pm = perf_model(nb, R)
    cur = pm["steps"]["low_tier"]
    P_ = C.load("perf.json")["low_tier"]
    unmet = [f"{k.split('.')[-1]} (exterior {v['exterior']:,} vs {P_['lod0_exterior'][k]:,}, interior {v['interior']:,} vs {P_['interior_max']:,})"
             for k, v in pm["types"].items() if v["exterior"] > P_["lod0_exterior"][k] or v["interior"] > P_["interior_max"]]
    fits = cur["worst_wedge"] <= pm["building_share"]
    rep.add("V25", f"Busiest frame on a {pm['tier']}: buildings within their share of the frame, with per-type stand-ins, LOD chain "
                   f"and Low-tier versions (planning estimate from measured designs)",
            rep.ok(fits and not unmet, warn=fits),
            f"worst frame {cur['worst_wedge']:,} triangles of buildings (at {cur['at']}, facing {cur['heading']} deg); "
            f"busiest tile {pm['busiest_tile']} at full detail {pm['tiles'][pm['busiest_tile']]['full']:,}; "
            f"types still above their Low targets: {len(unmet)}/{len(pm['types'])}",
            f"<= {pm['building_share']:,} of the {pm['frame']:,} frame, every type at its targets",
            pm["details"] + ([f"fits only once each type's Low version meets its targets; above them now: " + "; ".join(unmet)] if unmet else []))
    # V26 block interiors: 309 houses, the rest public or reserved uses, clustered (never alternating)
    cfgi = nb.nb["interiors"]
    nbr_ = R["neighbourhood"]
    ins = [s_ for s_ in slots if s_.get("interior")]
    houses = [s_ for s_ in ins if s_.get("design")]
    uses = Counter(s_["kind"] for s_ in ins if not s_.get("design"))
    A_ = np.asarray([s_["centre"] for s_ in ins], float)
    hv = np.array([1.0 if s_.get("design") else 0.0 for s_ in ins])
    Dm = np.hypot(A_[:, None, 0] - A_[None, :, 0], A_[:, None, 1] - A_[None, :, 1]) + np.eye(len(ins)) * 1e9
    nn = np.argmin(Dm, axis=1)
    same = float(np.mean(hv == hv[nn]))
    p_ = hv.mean()
    expect = p_ ** 2 + (1 - p_) ** 2
    unsec = [s_["key"] for s_ in ins if not s_.get("design") and not s_.get("secured")]
    good = len(houses) == cfgi["houses"] and not unsec and same >= expect
    rep.add("V26", "Block interiors (approved 2026-12-13): 309 houses, the other plots public, open or reserved uses; seeded by a "
            "smooth field and street context, clustered rather than alternating",
            rep.ok(good), f"{len(ins)} interior plots: {len(houses)} houses, {len(ins) - len(houses)} other uses; "
            f"nearest neighbour same use {same:.0%} (random {expect:.0%}, alternating 0%)",
            f"{cfgi['houses']} houses; every other plot secured; clustering >= random",
            [f"uses: " + ", ".join(f"{k} {v}" for k, v in uses.most_common()),
             f"designs: " + ", ".join(f"{k.split('.')[-1]} {v}" for k, v in Counter(s_['design'] for s_ in houses).items()),
             f"each plot decides from its own score (field and street context) against the threshold {nbr_.get('house_threshold')} "
             f"calibrated on the approved layers ({nbr_.get('house_threshold_calibrated')}), so an edit elsewhere never flips a plot",
             f"house shortfall {nbr_.get('house_shortfall', 0)}; lanes {len(nbr_.get('lanes', []))}, chowks {len(nbr_.get('chowks', []))}, "
             f"pol gates {len(nbr_.get('gates', []))}; plots were 618 boxes in the first pass and are {len(ins)} organic plots now "
             "(lanes, chowks and courtyards take the difference)"] + [f"unsecured: {k}" for k in unsec[:10]])

    # V27 skyline landmarks reserved and visible
    sk = R["kesar"].get("skyline", [])
    cs = cfg["urban"]["skyline"]
    sdet, sbad = [], []
    for L in sk:
        vis = L["visibility"]
        if vis["major roads"]["share"] < cs["min_road_share"] or vis["neighbourhood public spaces"]["share"] < cs["min_public_share"]:
            sbad.append(f"{L['name']}: seen from too little")
        if not L.get("secured") or "coming soon" not in L.get("sign", ""):
            sbad.append(f"{L['name']}: not a secured WORLD-004 reservation")
        sdet.append(f"{L['id']} {L['name']}: {L['height_m']} m on {L['ground_m']:.0f} m ground at ({L['at'][0]:.0f}, {L['at'][1]:.0f}); seen from "
                    + ", ".join(f"{k} {v['share']:.0%} ({v['seen']}/{v['of']})" for k, v in vis.items()) + f"; sign '{L.get('sign')}'")
    sdet.append("terrain line of sight only (buildings not modelled yet); measured again in G3 from the built city")
    rep.add("V27", "Skyline: one or two Kesar landmarks reserved where major roads and public spaces see them",
            rep.ok(1 <= len(sk) <= 2 and not sbad), f"{len(sk)} reserved", f">= {cs['min_road_share']:.0%} of major-road points, "
            f">= {cs['min_public_share']:.0%} of public spaces", sbad + sdet)

    # V28 countryside reservations and wilderness
    cc = cfg["urban"]["countryside"]
    cq = R.get("countryside", [])
    cbad = []
    gy, gx_ = np.gradient(w.h.astype(float), w.step)
    slope = np.degrees(np.arctan(np.hypot(gx_, gy)))
    for q in cq:
        x, z = q["at"]
        if not np.isnan(w.sample(w.water, x, z)) or w.sample(slope, x, z) > cfg["terrain"]["max_slope_deg"]:
            cbad.append(f"{q['id']} {q['name']}: in water or over the slope cap")
        if any(math.dist(q["at"], s_["centre"]) < s_["radius_m"] * 0.9 for s_ in R["settlements"]):
            cbad.append(f"{q['id']} {q['name']}: inside a town")
        if not q.get("secured"):
            cbad.append(f"{q['id']}: not secured")
    wild = R["wilderness"]["share_of_land"]
    kinds = Counter(q["kind"] for q in cq)
    by_country = Counter(min(R["settlements"], key=lambda s_: math.dist(s_["centre"], q["at"]))["country"] for q in cq)
    rep.add("V28", "Countryside: WORLD-004 reservations along routes and in the hills, on land, off towns; wild country kept",
            rep.ok(not cbad and wild >= cc["wilderness_min_share"]),
            f"{len(cq)} reservations; wild land (> {cc['wilderness_distance_m']} m from roads, towns and reservations) {wild:.0%}",
            f"on dry land under the cap, outside towns; wild >= {cc['wilderness_min_share']:.0%}",
            cbad[:15] + ["kinds: " + ", ".join(f"{k} {v}" for k, v in kinds.most_common()),
                         "by country (of the nearest town): " + ", ".join(f"{k.replace('country.', '')} {v}" for k, v in by_country.items())])

    # V29 street patterns per district (indicative fabric for G3)
    fdet = []
    for d_ in R["kesar"]["districts"]:
        f_ = d_.get("fabric", {})
        L = sum(np.hypot(*np.diff(np.asarray(st["points"], float), axis=0).T).sum() for st in f_.get("streets", []))
        fdet.append(f"{d_['name'].replace('Old Kesar: ', '')} ({d_['style']}): {f_.get('pattern', '-')}, {L / 1000:.1f} km of street, "
                    f"{len(f_.get('squares', []))} squares")
    vf = [s_ for s_ in R["settlements"] if s_.get("fabric")]
    fdet.append(f"villages with an organic street pattern and a market square: {len(vf)}")
    rep.add("V29", "Street patterns: old city organic, modern grid and avenues, hill societies on contours, GIDC freight roads (indicative)",
            rep.ok(all(d_.get("fabric", {}).get("pattern") for d_ in R["kesar"]["districts"] if d_["style"] not in ("reserve",))),
            f"{sum(1 for d_ in R['kesar']['districts'] if d_.get('fabric', {}).get('streets'))} districts with streets", "every built district patterned", fdet)
    # V30 the frozen M4 baseline (approved 2026-12-13, tag m4-approved): every frozen id kept
    import wm_baseline
    base = wm_baseline.load_baseline()
    if base:
        probs = wm_baseline.check_frozen(C.IdRegistry().data, base)
        rep.add("V30", f"Frozen M4 baseline ({base['tag']}, {base['commit']}): every frozen id present and unchanged, retired ids never reissued",
                rep.ok(not probs), f"{len(base['frozen_ids'])} frozen ids, {len(base['retired'])} retired at the freeze; problems {len(probs)}",
                "0 (a frozen id leaves only with his approval, listed in WorldPlan/baseline/approved_retirements.json)", probs[:30])
    return {"checks": rep.items, "summary": summarise(rep.items), "perf": dict(perf_assumptions(R), model=pm)}


def near_dam(w, p, extra=150.0):
    """A dam closes its valley: points within half its length (plus a margin) belong to the dam wall."""
    return any(math.dist(p, d["at"]) <= d["length_m"] / 2 + extra for d in w.world["dams"])


def summarise(items):
    s = defaultdict(int)
    for i in items:
        s[i["status"]] += 1
    return dict(s)


def count_regions(mask):
    mask = mask.copy()
    n = 0
    H, W = mask.shape
    from collections import deque
    seen = np.zeros_like(mask)
    for j, i in zip(*np.nonzero(mask)):
        if seen[j, i]:
            continue
        n += 1
        q = deque([(j, i)])
        seen[j, i] = True
        while q:
            y, x = q.popleft()
            for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if 0 <= yy < H and 0 <= xx < W and mask[yy, xx] and not seen[yy, xx]:
                    seen[yy, xx] = True
                    q.append((yy, xx))
    return n


def poly_distance(a, b):
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    if polys_intersect(a, b):
        return 0.0
    ca = np.vstack([a, a[:1]])
    cb = np.vstack([b, b[:1]])
    return min(min(C.dist_point_polyline(p, cb)[0] for p in a), min(C.dist_point_polyline(p, ca)[0] for p in b))


def polys_intersect(a, b):
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    if C.polyline_intersections(np.vstack([a, a[:1]]), np.vstack([b, b[:1]])):
        return True
    return C.point_in_polygon(a[0], b) or C.point_in_polygon(b[0], a)


def connectivity(R):
    """Roads join when an end lies within 100 m of another road, or when both reach into the same settlement."""
    roads = R["roads"]
    n = len(roads)
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    def union(a, b):
        parent[find(a)] = find(b)
    pts = [np.asarray(r["points"], float) for r in roads]
    for i in range(n):
        for j in range(n):
            if i == j:
                continue
            for end in (pts[i][0], pts[i][-1]):
                if C.dist_point_polyline(end, pts[j])[0] < 100:
                    union(i, j)
    for s in R["settlements"]:
        inside = [i for i in range(n) if min(math.dist(s["centre"], q) for q in (pts[i][0], pts[i][-1])) <= s["radius_m"]
                  or min(np.hypot(pts[i][:, 0] - s["centre"][0], pts[i][:, 1] - s["centre"][1])) <= s["radius_m"] * 0.5]
        for a, b in zip(inside, inside[1:]):
            union(a, b)
    ring = next(i for i, r in enumerate(roads) if r["key"] == "road.k.ring")
    comp = find(ring)
    targets = [(s["name"], s["centre"], s["radius_m"]) for s in R["settlements"]] + \
              [(l["name"], l["at"], 400) for l in R["landmarks"] if l["kind"] not in ("reef", "ruins (submerged)", "salt flat", "glacial spring")]
    missing = []
    for name, c, r in targets:
        hit = any(find(i) == comp and np.min(np.hypot(pts[i][:, 0] - c[0], pts[i][:, 1] - c[1])) <= max(r, 400) for i in range(n))
        if not hit:
            missing.append(name)
    rails = R["rails"]
    rpts = [np.asarray(r["points"], float) for r in rails]
    stations = [s for s in R["settlements"] if s["key"] in ("set.vardhana", "set.kesar", "set.aroha", "set.tovan", "set.mira-port")]
    rmiss = [s["name"] for s in stations if not any(np.min(np.hypot(p[:, 0] - s["centre"][0], p[:, 1] - s["centre"][1])) <= s["radius_m"] for p in rpts)]
    return {"road_reached": len(targets) - len(missing), "road_total": len(targets), "road_missing": missing,
            "rail_reached": len(stations) - len(rmiss), "rail_total": len(stations), "rail_missing": rmiss,
            "rail_note": "Himra, Elara, Luma and Saren are reached by road, cable car or ferry; mountain gradients rule out rail (2.5%)."}


def perf_model(nb, R):
    """What one Low-phone frame draws in the neighbourhood, from measured designs: three steps of the plan (stand-ins
    only; plus each type's LOD chain; plus occlusion) and the interior density options on the full plan. Every stand-in
    and LOD is made once per design type and swapped in place for every copy (WORLD-001/002). The frame is searched
    over every walkable spot and heading; at most N interiors are loaded near their entrances."""
    import glob as _glob
    P = C.load("perf.json")
    root = C.ROOT / "BuildingApproval"
    extc = set(P["exterior_collections"])
    L = P["lod"]
    LT = P["lod_targets"]
    stin = P["stand_in"]
    types = {}
    for k, pat in P["sources"].items():
        if k.startswith("_"):
            continue
        tot = ext = inn = 0
        files = sorted(_glob.glob(str(root / pat)))
        for f in files:
            d = json.load(open(f))
            t_ = d["total"]["triangles"]
            e_ = sum(v["triangles"] for c_, v in d.get("per_collection", {}).items() if c_ in extc)
            tot, ext, inn = max(tot, t_), max(ext, e_), max(inn, t_ - e_)
        types[k] = {"total": tot, "exterior": ext, "interior": inn, "files": len(files), "stand_in": stin[k],
                    "lod1": LT[k][0], "lod2": LT[k][1]}
    sh = P["share_for_buildings"]
    share = P["frame_triangles"] - sum(v for k, v in sh.items() if not k.startswith("_"))
    slots = R["neighbourhood"]["slots"]
    N = len(slots)
    S = np.asarray([s["centre"] for s in slots], float)
    inter = np.array([bool(s.get("interior")) for s in slots])
    order = np.lexsort((S[:, 0], S[:, 1]))
    rank = np.empty(N, int)
    rank[order] = np.arange(N)
    stp = int(L["search_step_m"])
    jj, ii = np.nonzero(nb.walk[::stp, ::stp])
    pos = np.stack([(ii * stp + 0.5) * nb.res + nb.ox, (jj * stp + 0.5) * nb.res + nb.oz], 1)
    D = np.linalg.norm(pos[:, None, :] - S[None, :, :], axis=2)
    ang = np.degrees(np.arctan2(S[None, :, 1] - pos[:, None, 1], S[None, :, 0] - pos[:, None, 0]))
    b0, b1, b2 = L["bands_m"]

    def slot_types(option):
        out = []
        for n_, s in enumerate(slots):
            t = s.get("design_type")
            if s.get("interior"):
                built = option is not None and (option["built_share"] >= 1 or (option["built_share"] > 0 and rank[n_] % 2 == 0))
                t = option["type"] if built else ("plot", option)
            out.append(t)
        return out

    def levels(ts):
        """per slot: [LOD0, LOD1, LOD2, stand-in, interior] triangles"""
        c = np.zeros((N, 5))
        for n_, t in enumerate(ts):
            if isinstance(t, tuple):
                o = t[1] or {"per_plot_near": stin["placeholder_near"], "per_plot_far": stin["placeholder_far"]}
                c[n_] = [o["per_plot_near"], o["per_plot_near"], o["per_plot_far"], o["per_plot_far"], 0]
            elif isinstance(t, str) and t in types:
                T = types[t]
                c[n_] = [T["exterior"], T["lod1"], T["lod2"], T["stand_in"], T["interior"]]
            else:
                c[n_] = [stin["placeholder_near"], LT["placeholder"][0], LT["placeholder"][1], stin["placeholder_far"], 0]
        return c

    # 2D occlusion: a building is hidden when every ray from the eye to its corners and centre meets another building first
    res = 1.0
    n = int(nb.size / res)

    def occupancy(ts):
        lab = -np.ones((n, n), np.int32)
        cs = (np.arange(n) + 0.5) * res
        for n_, s in enumerate(slots):
            if not (isinstance(ts[n_], str) and ts[n_] in types):
                continue
            poly = np.asarray(s["polygon"], float) - [nb.ox, nb.oz]
            i0, i1 = max(0, int(poly[:, 0].min())), min(n, int(poly[:, 0].max()) + 1)
            j0, j1 = max(0, int(poly[:, 1].min())), min(n, int(poly[:, 1].max()) + 1)
            if i0 >= i1 or j0 >= j1:
                continue
            U, V = np.meshgrid(cs[i0:i1], cs[j0:j1])
            m = C.points_in_polygon(U, V, poly)
            sub = lab[j0:j1, i0:i1]
            sub[m] = n_
        return lab

    targets = []
    for s in slots:
        poly = np.asarray(s["polygon"], float)
        c = poly.mean(0)
        pts = [c] + [v + (c - v) / max(np.linalg.norm(c - v), 1e-6) * 0.7 for v in poly[:4]]
        targets.append(np.asarray(pts))
    targets = np.asarray(targets)  # N x 5 x 2

    def visible(lab):
        vis = np.ones((len(pos), N), bool)
        for pi in range(len(pos)):
            near_ = np.nonzero(D[pi] < b2)[0]
            if len(near_) == 0:
                continue
            T = targets[near_] - pos[pi]  # K x 5 x 2
            Ln = np.linalg.norm(T, axis=2)
            steps = int(np.ceil(Ln.max() / 1.0)) + 1
            f = np.linspace(0, 1, steps)[None, None, :, None]
            Q = pos[pi][None, None, None, :] + T[:, :, None, :] * f - [nb.ox, nb.oz]
            qi = np.clip(Q[..., 0].astype(int), 0, n - 1)
            qj = np.clip(Q[..., 1].astype(int), 0, n - 1)
            hit = lab[qj, qi]  # K x 5 x steps
            own = near_[:, None, None]
            blocked = (hit >= 0) & (hit != own)
            reached = (hit == own)
            first_own = np.where(reached.any(2), reached.argmax(2), steps)
            first_blk = np.where(blocked.any(2), blocked.argmax(2), steps)
            ray_ok = first_own <= first_blk
            vis[pi, near_] = ray_ok.any(1)
        return vis

    LW = P["low_tier"]

    def low(c, ts):
        """the Low-tier version of every type: LOD0 exterior and interior capped by the per-type targets"""
        c = c.copy()
        for n_, t in enumerate(ts):
            if isinstance(t, str) and t in types:
                c[n_, 0] = min(c[n_, 0], LW["lod0_exterior"][t])
                c[n_, 4] = min(c[n_, 4], LW["interior_max"])
        return c

    def frame(c, vis=None, chain=True, lowt=False):
        if chain:
            per = np.where(D < b0, c[None, :, 0], np.where(D < b1, c[None, :, 1], np.where(D < b2, c[None, :, 2], c[None, :, 3])))
        else:
            per = np.where(D < b2, c[None, :, 0], c[None, :, 3])
        if vis is not None:
            per = np.where(vis, per, c[None, :, 3])
        if lowt:
            per = np.where(D >= LW["block_massing_beyond_m"], np.minimum(per, LW["block_massing_per_building"]), per)
        ins = np.where(D < L["interior_load_radius_m"], c[None, :, 4], 0.0)
        nload = LW["interiors_loaded_at_once"] if lowt else L["interiors_loaded_at_once"]
        top = -np.sort(-ins, axis=1)[:, :nload].sum(1)
        ring = per.sum(1) + top
        best = (-1.0, 0, 0.0)
        half = L["view_wedge_deg"] / 2
        for h in np.linspace(-180, 180, L["headings"], endpoint=False):
            m = (np.abs((ang - h + 180) % 360 - 180) <= half) | (D < 15)
            v = (per * m).sum(1) + top
            k = int(np.argmax(v))
            if v[k] > best[0]:
                best = (float(v[k]), k, float(h))
        k = best[1]
        return {"worst_wedge": int(round(best[0])), "worst_ring": int(round(ring[k])),
                "at": [round(float(pos[k, 0])), round(float(pos[k, 1]))], "heading": round(best[2])}

    ts0 = slot_types(None)
    c0 = levels(ts0)
    vis0 = visible(occupancy(ts0))
    steps_ = {"stand_ins_only": dict(frame(c0, chain=False), name="Stand-ins beyond 150 m only (measured exteriors nearer)"),
              "lod_chain": dict(frame(c0), name="+ per-type LOD chain (LOD1/LOD2 targets)"),
              "occlusion": dict(frame(c0, vis0), name="+ occlusion culling (hidden buildings draw only their stand-in)"),
              "low_tier": dict(frame(low(c0, ts0), vis0, lowt=True), name="+ Low-tier version of each type (LOD0 and interior targets, one interior, block massing far)")}
    opts = {}
    for key, o in P["interior_density_options"].items():
        if key.startswith("_"):
            continue
        ts = slot_types(o)
        c = levels(ts)
        built = int(sum(1 for t, m_ in zip(ts, inter) if m_ and isinstance(t, str) and t in types))
        r_ = dict(frame(low(c, ts), visible(occupancy(ts)), lowt=True), name=o["name"], what=o["what"], plots=int(inter.sum()), built=built)
        r_["all_full_detail"] = int(round((c[:, 0] + c[:, 4]).sum()))
        r_["households_added"] = built
        opts[key] = r_
    tiles = defaultdict(lambda: {"full": 0, "stand_in": 0, "slots": 0})
    for n_, s in enumerate(slots):
        T = tiles[s["tile"]]
        T["full"] += int(c0[n_, 0] + c0[n_, 4]); T["stand_in"] += int(c0[n_, 3]); T["slots"] += 1
    busiest = max(tiles, key=lambda t: tiles[t]["full"])
    tt = tiles[busiest]
    det = ["design types (heaviest finished variant, measured; LOD1/LOD2/stand-in are targets): " + "; ".join(
        f"{k.split('.')[-1]} exterior {v['exterior']:,} + interior {v['interior']:,} -> LOD1 {v['lod1']:,}, LOD2 {v['lod2']}, stand-in {v['stand_in']}"
        for k, v in types.items())]
    det.append(f"busiest tile {busiest}: {tt['slots']} slots; everything at full detail {tt['full']:,} triangles; everything as its stand-in {tt['stand_in']:,}")
    det.append(f"frame model: LOD0 within {b0} m, LOD1 to {b1} m, LOD2 to {b2} m, stand-ins beyond; {L['interiors_loaded_at_once']} interiors "
               f"loaded (within {L['interior_load_radius_m']} m of an entrance); {L['view_wedge_deg']} deg view; worst over {len(pos)} walkable spots x {L['headings']} headings")
    det.append(f"frame split ({P['frame_triangles']:,}): terrain and roads {sh['terrain_roads']:,}, vegetation and props {sh['vegetation_props']:,}, "
               f"people and vehicles {sh['people_vehicles']:,}, first person and effects {sh['first_person_and_effects']:,}; buildings {share:,}")
    for k, v in steps_.items():
        det.append(f"step '{v['name']}': worst frame {v['worst_wedge']:,} (at {v['at']}, facing {v['heading']} deg), all around {v['worst_ring']:,}")
    nh = sum(1 for s in slots if s.get("interior") and s.get("design"))
    det.append(f"the approved plan is the one measured above: {nh} houses inside the blocks (half built, approved 2026-12-13), "
               f"worst Low frame {steps_['low_tier']['worst_wedge']:,}; whole neighbourhood at full detail {int(round((c0[:, 0] + c0[:, 4]).sum())):,}")
    for k, v in opts.items():
        det.append(f"for comparison only, the 2026-12-13 option '{v['name']}' ({v['built']} of {v['plots']} plots built"
                   f"{', strict alternation' if 0 < v['built'] < v['plots'] else ''}): worst frame {v['worst_wedge']:,}, "
                   f"all around {v['worst_ring']:,}; whole neighbourhood at full detail {v['all_full_detail']:,}")
    return {"tier": P["budget_tier"], "frame": P["frame_triangles"], "building_share": share, "types": types,
            "tiles": dict(tiles), "busiest_tile": busiest, "steps": steps_, "options": opts, "details": det}


def perf_assumptions(R):
    """Assumptions recorded for later benchmarks (WORLD_ARCHITECTURE.md budgets); none of this is measured yet."""
    nb = R["neighbourhood"]
    return {
        "assumptions": [
            "Low phone (4 GB, 30 fps): full detail only within ~150 m; <= 150 draw calls, <= 150k triangles, <= 1.2 GB app memory (WORLD_ARCHITECTURE.md budgets, provisional).",
            "A placement's interior loads only when the player is near its entrance or inside (interiors are their own streaming unit); exteriors merge per tile by material.",
            "Terraced runs (bazaar, Station Road) are drawn as one merged facade mesh per block at distance; each design keeps its own LODs.",
            "Terrain: 8 m height samples at G2 (16 per 128 m cell); preview here is 32 m. Mesh chunks vs Unity Terrain decided by measurement (G2).",
            "Distant view: a horizon mesh of the whole basin plus impostors for landmarks (Crown Dam, CBD towers, Aroha, Frostline), never streamed tiles.",
            "Rivers, lakes and the sea are flat water planes per tile at their resolved levels; no per-tile water simulation.",
            "Placeholders (WORLD-004) are a fence, a ground slab and a sign: a few hundred triangles each.",
            "Vegetation and props are instanced per tile from seeds (generated at runtime in empty land, stored as nothing).",
            "NPCs: tier rules (ARCH-006); only nearby NPCs animate; the walk network here becomes the per-tile navmesh at G4.",
        ],
    }


def write_report(report, R):
    lines = ["# M4 validation report", "", f"Generated {R['meta']['generated']} by `Tools/worldmap/run.sh`; seed {R['meta']['seed']}.", "",
             "Summary: " + ", ".join(f"{k} {v}" for k, v in sorted(report["summary"].items())), "",
             "| Check | Status | Measured | Limit |", "|---|---|---|---|"]
    for i in report["checks"]:
        lines.append(f"| {i['id']} {i['check']} | **{i['status']}** | {i['measured']} | {i['limit']} |")
    lines.append("")
    for i in report["checks"]:
        if i["details"]:
            lines.append(f"### {i['id']} {i['check']} ({i['status']})")
            lines.append("")
            for d in i["details"]:
                lines.append(f"- {d}")
            lines.append("")
    lines.append("## Performance assumptions (to benchmark at G5 and M8; not measured)")
    lines.append("")
    for a in report["perf"]["assumptions"]:
        lines.append(f"- {a}")
    pm = report["perf"]["model"]
    lines.append("- Triangle sources: each design type's finished variants, measured (BuildingApproval/*/REPORTS/model_stats.json); "
                 "LOD and stand-in counts are targets in WorldPlan/layers/perf.json")
    lines.append("")
    lines.append("| Tile | Slots | Everything at full detail (exterior + interior) | Everything as its stand-in |")
    lines.append("|---|---|---|---|")
    for t, v in sorted(pm["tiles"].items()):
        lines.append(f"| {t} | {v['slots']} | {v['full']:,} | {v['stand_in']:,} |")
    (C.OUT / "VALIDATION.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines[:8 + len(report["checks"])]))
