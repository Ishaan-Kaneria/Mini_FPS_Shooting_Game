"""M4 validation: every check reads the same resolved data the maps draw (consistency between scales by construction),
and reports what it measured, the limit, and PASS / WARN / FAIL with the offending items.

Cites: WORLD-002/004/005/006 (slots, contracts, secured plots, ids), ARCH-005 (independently editable areas),
PROTOTYPE-004 (first-playable contents), CLAUDE.md 26 degree slope cap.
"""
import math
from collections import defaultdict

import numpy as np

import wm_common as C


class Report:
    def __init__(self):
        self.items = []

    def add(self, cid, name, status, measured, limit="", details=None):
        self.items.append({"id": cid, "check": name, "status": status, "measured": measured, "limit": limit,
                           "details": details or []})

    def ok(self, cond, warn=False):
        return "PASS" if cond else ("WARN" if warn else "FAIL")


def validate(w, nb, R):
    rep = Report()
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
    mx = float(worst.max())
    over = int((worst > cap + 1e-6).sum())
    rep.add("V02", "Terrain gradient within the 26 degree cap (every 32 m cell, exact for the bilinear surface)",
            rep.ok(over == 0), f"max {math.degrees(math.atan(mx)):.2f} deg; cells over: {over}",
            f"<= {cfg['terrain']['max_slope_deg']} deg",
            [f"cap lowered {R['meta']['slope_cap']['cells_lowered_over_1m_pct']}% of cells by > 1 m (max {R['meta']['slope_cap']['max_lowered_m']} m)"])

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
        if wet or sl > cfg["checks"]["settlement_max_mean_slope_deg"]:
            good = False
            det.append(f"{s['name']}: {'centre in water; ' if wet else ''}mean slope {sl:.1f} deg")
    gaps = []
    for i, a in enumerate(sett):
        for b in sett[i + 1:]:
            gap = math.dist(a["centre"], b["centre"]) - a["radius_m"] - b["radius_m"]
            gaps.append((gap, a["name"], b["name"]))
    gaps.sort()
    min_gap = gaps[0]
    good &= min_gap[0] >= 0
    det.append(f"closest edges: {min_gap[1]} - {min_gap[2]} {min_gap[0]:.0f} m; next {gaps[1][1]} - {gaps[1][2]} {gaps[1][0]:.0f} m")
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

    # V11 grades: the road surface follows its graded profile; the ground under it must match the profile
    det, bad = [], []
    tot = defaultdict(float)
    devs = []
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
        on = np.array([not x for x in stt])
        dev = np.abs(ground - p)[on] if on.any() else np.array([0.0])
        devs.append(dev)
        lim = r["grade_limit"]
        r["profile_max_grade"] = round(float(gmax), 4)
        r["ground_dev_p95_m"] = round(float(np.percentile(dev, 95)), 2)
        r["ground_dev_max_m"] = round(float(dev.max()), 2)
        line = (f"{r['name']} ({r['class']}): profile max {gmax * 100:.1f}% (limit {lim * 100:.1f}%); ground under the road "
                f"p95 {r['ground_dev_p95_m']} m, max {r['ground_dev_max_m']} m; " +
                ", ".join(f"{s_['kind']} {s_['length_m']} m" for s_ in r["structures"]))
        (bad if gmax > lim + 0.002 else det).append(line)
    side = [l for l in det if float(l.split("p95 ")[1].split(" m")[0]) > 5.0]
    det = side + [l for l in det if l not in side]
    alld = np.concatenate(devs)
    p95 = float(np.percentile(alld, 95))
    rep.add("V11", "Road and rail grades within their class limits; the ground under each road matches its profile",
            rep.ok(not bad and p95 <= 1.5 and not side, warn=not bad and p95 <= 1.5), f"profiles over the limit: {len(bad)}; ground vs profile p95 {p95:.2f} m, "
            f"max {alld.max():.1f} m; roads whose ground differs from the profile by > 5 m (p95): {len(side)}; structures: " + ", ".join(f"{k} {v / 1000:.1f} km" for k, v in sorted(tot.items())),
            "class limits; p95 <= 1.5 m", bad + det)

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
    rep.add("V13", "Kesar: old city west of the Vara, modern east; industry kept from housing", rep.ok(not bad),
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
            [f"unreachable: {u['id']} {u['key']}" for u in nbr["unreachable"][:15]] + det)

    # V19 riverfront access
    vs = sorted((np.mean(np.asarray(s["polygon"])[:, 1]) - oz) for s in ghats)
    gaps = np.diff([0] + vs + [size])
    designed = [s for s in ghats if s.get("design")]
    rep.add("V19", "Riverfront access along the neighbourhood's 768 m of west bank",
            rep.ok(gaps.max() <= cfg["kesar"]["riverfront_access_max_gap_m"] and len(designed) > 0, warn=gaps.max() <= cfg["kesar"]["riverfront_access_max_gap_m"]),
            f"{len(ghats)} ghat slots, largest gap {gaps.max():.0f} m; ghats with a design: {len(designed)}",
            f"gap <= {cfg['kesar']['riverfront_access_max_gap_m']} m and steps to the water",
            ["the promenade reaches every ghat slot, but no ghat design exists yet: until one does, the WORLD-004 placeholder (fenced) "
             "stands where the steps go, so the water cannot be reached on foot"] +
            [f"{s['name']}: drop {s.get('drop_m')} m from the promenade to the water" for s in ghats])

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
    rep.add("V24", "Land and water against GAME_VISION.md (about 500 km2 land, 125 km2 water)",
            rep.ok(abs(play_water - 125) / 125 <= 0.25, warn=True), f"water {play_water:.0f} km2, land {625 - play_water:.0f} km2 (playable 25 x 25 km)",
            "within 25% of 125 km2", ["the Gulf of Mira is most of the water; reservoir, lakes and rivers the rest"])

    return {"checks": rep.items, "summary": summarise(rep.items), "perf": perf_assumptions(R)}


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


def perf_assumptions(R):
    """Assumptions recorded for later benchmarks (WORLD_ARCHITECTURE.md budgets); none of this is measured yet."""
    nb = R["neighbourhood"]
    tris = {"design.D_ShopHouse": 6126, "design.B_TwoBedHouse": 6716, "design.KesarCrimeDataStation": 33288}
    per_tile = defaultdict(lambda: {"slots": 0, "designed": 0, "placeholders": 0, "known_tris": 0, "unknown_tri_slots": 0})
    for s in nb["slots"]:
        t = per_tile[s["tile"]]
        t["slots"] += 1
        if s.get("design"):
            t["designed"] += 1
            k = s.get("design_type")
            if k in tris:
                t["known_tris"] += tris[k]
            else:
                t["unknown_tri_slots"] += 1
        else:
            t["placeholders"] += 1
    return {
        "per_tile": dict(sorted(per_tile.items())),
        "triangle_sources": "D 6,126 and B 6,716 (KesarBuildingSet_v1 checkpoint 2, exterior+interior), Crime-Data Station 33,288 "
                            "(model_stats.json); other types not yet measured",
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
    lines.append(f"- Triangle sources: {report['perf']['triangle_sources']}")
    lines.append("")
    lines.append("| Tile | Slots | Designed | Placeholders | Known triangles (designed slots of measured types) | Slots of unmeasured types |")
    lines.append("|---|---|---|---|---|---|")
    for t, v in report["perf"]["per_tile"].items():
        lines.append(f"| {t} | {v['slots']} | {v['designed']} | {v['placeholders']} | {v['known_tris']:,} | {v['unknown_tri_slots']} |")
    (C.OUT / "VALIDATION.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines[:8 + len(report["checks"])]))
