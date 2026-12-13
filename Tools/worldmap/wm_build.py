"""M4 orchestrator: build the world, Kesar and the first neighbourhood from WorldPlan/layers into ONE resolved data
file that every map (A-E) reads, so all scales share the same coordinates and measurements.

Outputs (git-ignored, regenerable): Build/WorldPlan/derived/*. Tracked: WorldPlan/layers/ids.json (WORLD-006).
"""
import base64
import datetime
import math
import os
import time

import numpy as np

import wm_common as C
import wm_neighbourhood
import wm_urban
import wm_world


def decimate(path, step):
    path = np.asarray(path)
    out = [path[0]]
    acc = 0.0
    for a, b in zip(path[:-1], path[1:]):
        acc += float(np.linalg.norm(b - a))
        if acc >= step:
            out.append(b)
            acc = 0.0
    if not np.allclose(out[-1], path[-1]):
        out.append(path[-1])
    return [[round(float(x), 1), round(float(z), 1)] for x, z in out]


def stops_along(points, every):
    p = np.asarray(points, float)
    arc = C.arc_lengths(p)
    out = []
    s = 0.0
    while s <= arc[-1] + 1e-6:
        i = int(np.searchsorted(arc, s, side="right") - 1)
        i = min(i, len(p) - 2)
        t = (s - arc[i]) / max(arc[i + 1] - arc[i], 1e-9)
        q = p[i] + (p[i + 1] - p[i]) * t
        out.append([round(float(q[0]), 1), round(float(q[1]), 1)])
        s += every
    return out


def structures_of(prof):
    """Runs of bridge / viaduct / tunnel along a graded profile."""
    out = []
    st = prof["structure"]
    path = prof["path"]
    i = 0
    while i < len(st):
        if st[i]:
            j = i
            while j + 1 < len(st) and st[j + 1] == st[i]:
                j += 1
            length = C.polyline_length(path[i:j + 1]) + 32.0
            out.append({"kind": str(st[i]), "from": [round(float(path[i][0]), 1), round(float(path[i][1]), 1)],
                        "to": [round(float(path[j][0]), 1), round(float(path[j][1]), 1)], "length_m": round(length)})
            i = j + 1
        else:
            i += 1
    return out


def max_grade(w, prof, window=64.0):
    """Max grade over `window` metres on the final ground, ignoring structure runs (bridges, viaducts, tunnels)."""
    path = prof["path"]
    hs = w.sample(w.h.astype(float), path[:, 0], path[:, 1])
    arc = C.arc_lengths(path)
    st = prof["structure"]
    best, where = 0.0, None
    k = max(1, int(round(window / 32.0)))
    for i in range(len(path) - k):
        if any(st[i:i + k + 1]):
            continue
        g = abs(hs[i + k] - hs[i]) / max(arc[i + k] - arc[i], 1e-6)
        if g > best:
            best, where = g, path[i]
    return best, where


def build(verbose=True):
    t0 = time.time()
    w = wm_world.World().build()
    ids = C.IdRegistry()
    grid = w.grid
    cfg = w.cfg
    W = w.world
    K = w.kesar

    def gid(key):
        return ids.id_for(key)

    def cells_of(x, z):
        return {"cell": grid.cell_id(x, z), "tile": grid.tile_id(x, z), "region": grid.region_id(x, z)}

    R = {"meta": {"version": 1, "generated": datetime.datetime.now().isoformat(timespec="seconds"), "seed": w.seed,
                  "grid": cfg["grid"], "terrain_sample_m": w.step,
                  "layers": {n: C.file_hash(C.LAYERS / n) for n in
                             ("config.json", "world.json", "kesar.json", "designs.json", "neighbourhood.json", "perf.json")},
                  "notes": w.notes, "slope_cap": w.cap_stats}}

    # ---------------- world vectors
    R["countries"] = []
    for k, c in enumerate(W["countries"], start=1):
        land = (w.country == k) & ~w.in_sea
        R["countries"].append({"id": gid(c["key"]), "key": c["key"], "name": c["name"], "role": c["role"],
                               "identity": c["identity"], "colour": c["colour"],
                               "land_km2": round(float(land.sum()) * w.step ** 2 / 1e6, 1)})
    R["borders"] = [{"id": gid(b["key"]), "key": b["key"], "between": b["between"],
                     "points": b["points"], "maritime": b.get("maritime", [])} for b in W["borders"]]
    R["sea"] = {"id": gid(W["sea"]["key"]), "name": W["sea"]["name"], "polygon": W["sea"]["polygon"], "coast": w.coastline()}
    R["islands"] = [{"id": gid(i["key"]), "name": i["name"], "polygon": [[round(x, 1), round(z, 1)] for x, z in p]}
                    for i, p in zip(W["islands"], w.island_polys)]
    R["reefs"] = [{"id": gid(r["key"]), "name": r["name"],
                   "polygon": C.ellipse_polygon(r["centre"], r["radius"], r["rotation_deg"], 32)} for r in W["reefs"]]
    R["rivers"] = []
    for rv in W["rivers"]:
        path, lev, hw = w.river_paths[rv["key"]]
        idx = list(range(0, len(path), 3)) + [len(path) - 1]
        R["rivers"].append({"id": gid(rv["key"]), "key": rv["key"], "name": rv["name"],
                            "points": [[round(float(path[i][0]), 1), round(float(path[i][1]), 1)] for i in idx],
                            "levels": [round(float(lev[i]), 2) for i in idx], "half_widths": [round(float(hw[i]), 1) for i in idx],
                            "length_km": round(C.polyline_length(path) / 1000, 2)})
    R["lakes"] = [{"id": gid(l["key"]), "key": l["key"], "name": l["name"], "level_m": l["level_m"], "polygon": l["polygon"],
                   "area_km2": round(C.polygon_area(l["polygon"]) / 1e6, 2)} for l in W["lakes"]]
    R["dams"] = [dict(d, id=gid(d["key"])) for d in W["dams"]]
    R["relief"] = [{"id": gid(r["key"]), "name": r["name"], "kind": "ridge", "points": r["points"]} for r in W["relief"]["ridges"]]
    R["relief"] += [{"id": gid(r["key"]), "name": r["name"], "kind": "hill", "at": r["centre"]} for r in W["relief"]["hills"]]
    R["relief"] += [{"id": gid(r["key"]), "name": r["name"], "kind": "plateau", "at": r["centre"]} for r in W["relief"]["plateaus"]]
    R["zones"] = []
    for z in W["biome_zones"]:
        poly = z.get("polygon") or C.ellipse_polygon(z["ellipse"]["centre"], z["ellipse"]["radius"], z["ellipse"]["rotation_deg"])
        R["zones"].append({"id": gid(z["key"]), "key": z["key"], "biome": z["biome"], "polygon": poly})
    R["settlements"] = []
    for s in W["settlements"]:
        x, z = s["centre"]
        R["settlements"].append(dict({"id": gid(s["key"]), "key": s["key"], "name": s["name"], "country": s["country"],
                                      "rank": s["rank"], "centre": s["centre"], "radius_m": s["radius_m"],
                                      "pad_m": w.pad_levels[s["key"]], "ground_m": round(float(w.sample(w.h, x, z)), 1),
                                      "character": s.get("character", ""), "start": s.get("start", False),
                                      "outline": wm_urban.settlement_outline(w, s, cfg["urban"])}, **cells_of(x, z)))
    R["candidate_names"] = W["candidate_names"]["names"]
    R["landmarks"] = [dict(l, id=gid(l["key"]), ground_m=round(float(w.sample(w.h, *l["at"])), 1)) for l in W["landmarks"]]
    R["pads"] = [dict(p, id=gid(p["key"]), level=w.pad_levels[p["key"]]) for p in W["pads"]]
    R["bridges"] = [dict(b, id=gid(b["key"])) for b in W["bridges"]] + [dict(b, id=gid(b["key"]), scope="kesar") for b in K["bridges"]]
    R["border_crossings"] = [dict(b, id=gid(b["key"])) for b in W["border_crossings"]]
    R["grade_separations"] = [dict(g, id=gid(g["key"])) for g in K["grade_separations"]]

    def line_record(r, prof, scope):
        g, where = max_grade(w, prof)
        st = structures_of(prof)
        return {"id": gid(r["key"]), "key": r["key"], "name": r["name"], "class": r["class"], "scope": scope,
                "points": decimate(prof["path"], 48.0), "length_km": round(C.polyline_length(prof["path"]) / 1000, 2),
                "max_grade": round(float(g), 4), "max_grade_at": None if where is None else [round(float(where[0])), round(float(where[1]))],
                "grade_limit": cfg["grades"].get(r["class"], 0.08), "structures": st,
                "elevated": bool(r.get("elevated", False)), "edge_exit": r.get("edge_exit")}

    R["roads"] = [line_record(r, w.profiles[r["key"]], r["scope"]) for r in w.road_list]
    R["rails"] = [line_record(r, w.profiles[r["key"]], "world") for r in w.rail_list]
    R["transit"] = [dict(t, id=gid(t["key"])) for t in W["transit"]]
    for s in R["settlements"]:
        if s["rank"] == "village":
            s["fabric"] = wm_urban.village_fabric(w, s, s["outline"], R["roads"], cfg["urban"])

    # ---------------- Kesar
    ring = K["ring"]
    c, Rr = ring["centre"], ring["radius_m"]
    kz = {"ring": {"id": gid(ring["key"]), "centre": c, "radius_m": Rr, "diameter_m": 2 * Rr,
                   "interchanges": [{"id": gid(j["key"]), "key": j["key"], "name": j["name"],
                                     "at": [round(c[0] + Rr * math.cos(math.radians(j["angle_deg"])), 1),
                                            round(c[1] + Rr * math.sin(math.radians(j["angle_deg"])), 1)]}
                                    for j in ring["interchanges"]]}}
    kz["districts"] = []
    nbl = C.load("neighbourhood.json")
    box = [nbl["origin"][0], nbl["origin"][1], nbl["origin"][0] + nbl["size_m"], nbl["origin"][1] + nbl["size_m"]]
    vara = np.asarray(w.river_paths["river.vara"][0], float)[::4]
    U = cfg["urban"]
    for d in K["districts"]:
        poly = wm_urban.wobble_polygon(d["polygon"], [box], vara, U["district_edge_amp_m"], U["district_edge_wavelength_m"], w.seed + 501)
        rec = dict({k: v for k, v in d.items()}, id=gid(d["key"]), plan_polygon=d["polygon"], polygon=poly,
                   area_km2=round(C.polygon_area(poly) / 1e6, 3))
        rec["fabric"] = wm_urban.district_fabric(w, rec, U, [box])
        kz["districts"].append(rec)
    kz["ruins"] = [dict(r, id=gid(r["key"])) for r in K["ruins"]]
    kz["places"] = [dict(p, id=gid(p["key"]), **cells_of(*p["at"])) for p in K["places"]]
    kz["transit"] = []
    for t in K["transit"]:
        pts = t.get("points")
        if t.get("ring"):
            a = np.linspace(0, 2 * math.pi, 181)
            pts = [[round(c[0] + Rr * math.cos(v), 1), round(c[1] + Rr * math.sin(v), 1)] for v in a]
        kz["transit"].append(dict(t, id=gid(t["key"]), points=pts, stops=stops_along(pts, t["stop_every_m"])))
    R["kesar"] = kz

    # ---------------- neighbourhood
    nb = wm_neighbourhood.Neighbourhood(w, ids).build()
    ox, oz = nb.ox, nb.oz
    tw = lambda p: [round(float(p[0]) + ox, 3), round(float(p[1]) + oz, 3)]  # mm: rotated contract footprints stay exact
    slots = []
    for s in nb.slots:
        cx = float(np.mean(s["poly"][:, 0])) + ox
        cz = float(np.mean(s["poly"][:, 1])) + oz
        rec = {k: v for k, v in s.items() if k not in ("poly", "front", "entrances", "access", "axis_y")}
        rec.update({"polygon": [tw(p) for p in s["poly"]], "front": tw(s["front"]), "entrances": [tw(e) for e in s["entrances"]],
                    "access": [[a[0] + ox, a[1] + oz, a[2] + ox, a[3] + oz] for a in s["access"]],
                    "facing_deg": round(math.degrees(math.atan2(-s["axis_y"][0], -s["axis_y"][1])) % 360, 1),
                    "centre": [round(cx, 2), round(cz, 2)], **cells_of(cx, cz)})
        if s.get("design"):
            rec["design_id"] = gid(s["design"])
        slots.append(rec)
    streets = []
    for s in nb.nb["streets"]:
        streets.append({"id": gid(s["key"]), "key": s["key"], "name": s["name"], "class": s["class"], "width": s["width"],
                        "points": [tw(p) for p in s["points"]], "polygon": [tw(p) for p in nb.street_poly(s)],
                        "pedestrian_priority": s.get("pedestrian_priority", False), "gated_at": tw(s["gated_at"]) if s.get("gated_at") else None})
    ghat_e = nb.streets["st.ghat"]["points"][0][0] + nb.streets["st.ghat"]["width"] / 2
    edge = [tw([nb.water_edge_u(v)[0], v]) for v in range(0, nb.size + 1, 16)]
    open_spaces = []
    for o in nb.nb["open_spaces"]:
        if "rect" in o:
            u0, v0, u1, v1 = o["rect"]
            poly = [tw(p) for p in ([u0, v0], [u1, v0], [u1, v1], [u0, v1])]
        else:
            poly = [tw([ghat_e, 0]), tw([ghat_e, nb.size])] + list(reversed(edge))
        open_spaces.append({"id": gid(o["key"]), "key": o["key"], "name": o["name"], "polygon": poly})
    walk = nb.walk
    R["neighbourhood"] = {
        "id": gid(nb.nb["key"]), "name": nb.nb["name"], "origin": [ox, oz], "size_m": nb.size, "ground_m": nb.nb["ground_m"],
        "tiles": sorted({grid.tile_id(ox + i * 256 + 1, oz + j * 256 + 1) for i in range(3) for j in range(3)}),
        "cells": sorted({grid.cell_id(ox + i * 128 + 1, oz + j * 128 + 1) for i in range(6) for j in range(6)}),
        "streets": streets, "open_spaces": open_spaces, "slots": slots, "crossings": [dict(c_, at=tw(c_["at"])) for c_ in nb.crossings],
        "water_edge": edge, "routes": nb.routes, "frontage_counts": nb.frontage_stats,
        "unreachable": nb.unreachable, "long_links": nb.long_links, "walkable_m2": int(walk.sum() * nb.res ** 2),
        "placeholder_text": nb.placeholder_text,
        "lanes": [dict(l_, points=[tw(p) for p in l_["points"]]) for l_ in nb.lanes],
        "chowks": [{"id": gid(c_["key"]), "key": c_["key"], "at": tw(c_["at_local"]), "radius_m": c_["radius_m"]} for c_ in nb.chowks],
        "gates": [{"id": gid(g_["key"]), "key": g_["key"], "at": tw(g_["at_local"]), "street": g_["street"], "kind": "pol gate"} for g_ in nb.gates],
        "interior_plots": nb.interior_count, "interior_houses": nb.interior_houses, "interior_uses": nb.interior_uses,
        "house_shortfall": nb.house_shortfall, "house_threshold": nb.house_threshold,
        "house_threshold_calibrated": nb.house_threshold_calibrated,
    }
    # ---------------- skyline landmarks and countryside reservations (WORLD-004 reserved slots)
    sky = wm_urban.skyline(w, R, cfg["urban"]["skyline"])
    R["kesar"]["skyline"] = [dict(x, id=gid(x["key"]), sign=nb.placeholder_text.format(name=x["name"]), **cells_of(*x["at"])) for x in sky]
    outlines = {s["key"]: s["outline"] for s in R["settlements"]}
    pois = wm_urban.countryside(w, R, outlines, cfg["urban"]["countryside"])
    names = {p_["kind"]: p_["name"] for p_ in nb.placeholders.values()}
    R["countryside"] = [dict(q, id=gid(q["key"]), name=names.get(q["kind"], q["kind"]),
                             sign=nb.placeholder_text.format(name=names.get(q["kind"], q["kind"])), **cells_of(*q["at"])) for q in pois]
    share, wild = wm_urban.wilderness_share(w, R, pois, outlines, cfg["urban"]["countryside"]["wilderness_distance_m"])
    R["wilderness"] = {"share_of_land": share, "distance_m": cfg["urban"]["countryside"]["wilderness_distance_m"]}
    (C.OUT / "derived").mkdir(parents=True, exist_ok=True)
    np.save(C.OUT / "derived" / "wild_128m.npy", wild)
    R["designs"] = [dict(cn, id=gid(k)) for k, cn in nb.contracts.items()]
    R["placeholder_designs"] = [dict(p, id=gid(p["key"])) for p in nb.placeholders.values()]

    # ---------------- rasters for previews and the interactive map
    out = C.OUT / "derived"
    out.mkdir(parents=True, exist_ok=True)
    np.save(out / "height_32m.npy", w.h)
    np.save(out / "water_32m.npy", w.water.astype(np.float32))
    np.save(out / "biome_32m.npy", w.biome)
    np.save(out / "country_32m.npy", w.country)
    np.save(out / "walk_1m.npy", walk)
    h64 = w.h[::2, ::2].astype(np.float64)
    enc = np.clip(np.round((h64 + 100.0) * 20.0), 0, 65535).astype("<u2")
    R["height64"] = {"n": int(h64.shape[0]), "step_m": w.step * 2, "origin_m": grid.origin, "encoding": "uint16 LE: metres = v / 20 - 100",
                     "data": base64.b64encode(enc.tobytes()).decode("ascii")}
    b128 = w.biome[::4, ::4]
    R["biome128"] = {"n": int(b128.shape[0]), "step_m": w.step * 4, "names": wm_world.BIOMES,
                     "data": base64.b64encode(b128.astype(np.uint8).tobytes()).decode("ascii")}
    c128 = w.country[::4, ::4]
    R["country128"] = {"n": int(c128.shape[0]), "step_m": w.step * 4, "keys": w.country_names,
                       "data": base64.b64encode(c128.astype(np.uint8).tobytes()).decode("ascii")}

    retired = ids.retire_unseen()
    if os.environ.get("WM_FROZEN_GUARD", "1") != "0":
        # the approved M4 baseline (2026-12-13): a build never writes a registry that loses or changes a frozen id;
        # only Ishaan approves that (WorldPlan/baseline/approved_retirements.json). Test copies set WM_FROZEN_GUARD=0.
        import wm_baseline
        probs = wm_baseline.check_frozen(ids.data)
        if probs:
            raise SystemExit("REFUSED: this build would change frozen M4 ids; the registry was not written:\n  "
                             + "\n  ".join(probs[:20]) + "\nA frozen id may only retire with Ishaan's approval "
                             "(WorldPlan/baseline/approved_retirements.json).")
    ids.save()
    R["meta"]["ids_issued"] = len(ids.data["by_key"])
    R["meta"]["ids_retired_this_run"] = retired
    R["meta"]["build_seconds"] = round(time.time() - t0, 1)
    if verbose:
        print(f"built in {R['meta']['build_seconds']} s: {len(slots)} slots, {len(R['roads'])} roads, ids {R['meta']['ids_issued']}")
    return w, nb, R


if __name__ == "__main__":
    import wm_validate
    w, nb, R = build()
    report = wm_validate.validate(w, nb, R)
    R["validation"] = report
    C.save_json(C.OUT / "derived" / "world_resolved.json", R, indent=None)
    wm_validate.write_report(report, R)
