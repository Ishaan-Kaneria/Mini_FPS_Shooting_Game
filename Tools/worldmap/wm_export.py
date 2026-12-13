"""Export the resolved M4 map for G1 (the Unity generation framework) and the cross-language test vectors.

Writes (tracked, deterministic, small):
  WorldPlan/export/m4_map.json            the elements G1 generates from, in a JsonUtility-friendly shape (flat float
                                          arrays, lists of records): slots, districts, roads and streets, chowks, gates,
                                          skyline and countryside reservations, each with its stable id and cells
  WorldPlan/baseline/m4-frozen-ids.json   the frozen key -> id list of the approved baseline, as a list (for C#)
  WorldPlan/fixtures/g1_vectors.json      key_seed and grid-name vectors: C# must produce exactly these (G1.1)
Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_export.py   (reads Build/WorldPlan/derived/world_resolved.json)
"""
import hashlib
import json
import math
import random
from pathlib import Path

import wm_baseline
import wm_common as C

ROOT = Path(__file__).resolve().parents[2]
EXPORT = ROOT / "WorldPlan" / "export" / "m4_map.json"
FROZEN = ROOT / "WorldPlan" / "baseline" / "m4-frozen-ids.json"
VECTORS = ROOT / "WorldPlan" / "fixtures" / "g1_vectors.json"


def flat(points, nd=3):
    return [round(float(v), nd) for p in points for v in p[:2]]


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=None, separators=(",", ":"), sort_keys=False) + "\n")


def export_map(R, base):
    designs = {d["design"]: d for d in R["designs"]}
    N = R["neighbourhood"]
    slots = []
    for s in sorted(N["slots"], key=lambda s: s["id"]):
        dz = designs.get(s.get("design") or "", {})
        slots.append({
            "id": s["id"], "key": s["key"], "kind": s["kind"], "design": s.get("design") or "",
            "designType": s.get("design_type") or "", "storeys": int(dz.get("storeys", 0)),
            "heightLimit": float(dz.get("height_limit_m", 0.0)), "secured": bool(s.get("secured")),
            "interior": bool(s.get("interior")), "fixed": bool(s.get("fixed")),
            "roofRemoved": sorted((s.get("overrides") or {}).get("roof_parts_removed", [])),
            "poly": flat(s["polygon"]), "cx": round(float(s["centre"][0]), 3), "cz": round(float(s["centre"][1]), 3),
            "entrances": flat(s.get("entrances", [])), "cell": s["cell"], "tile": s["tile"], "region": s["region"]})
    districts = [{"id": d["id"], "key": d["key"], "name": d["name"], "style": d["style"], "use": d["use"],
                  "poly": flat(d["polygon"], 2)} for d in sorted(R["kesar"]["districts"], key=lambda d: d["id"])]
    roads = [{"id": r["id"], "key": r["key"], "cls": r["class"], "width": float(r.get("width", 0.0) or 0.0),
              "pts": flat(r["points"], 2), "poly": []} for r in sorted(R["roads"], key=lambda r: r["id"])]
    roads += [{"id": s["id"], "key": s["key"], "cls": s["class"], "width": float(s["width"]), "pts": flat(s["points"]),
               "poly": flat(s["polygon"])} for s in sorted(N["streets"], key=lambda s: s["id"])]
    points = []
    for c in N.get("chowks", []):
        points.append({"id": c["id"], "key": c["key"], "kind": "chowk", "x": c["at"][0], "z": c["at"][1], "size": float(c.get("radius_m", 0))})
    for g in N.get("gates", []):
        points.append({"id": g["id"], "key": g["key"], "kind": "pol gate", "x": g["at"][0], "z": g["at"][1], "size": 0.0})
    for L in R["kesar"].get("skyline", []):
        points.append({"id": L["id"], "key": L["key"], "kind": L["kind"], "x": L["at"][0], "z": L["at"][1], "size": float(L["height_m"])})
    for q in R.get("countryside", []):
        points.append({"id": q["id"], "key": q["key"], "kind": q["kind"], "x": q["at"][0], "z": q["at"][1], "size": 0.0})
    points.sort(key=lambda p: p["id"])
    data = {
        "_about": "M4 map for G1 (Tools/worldmap/wm_export.py, from the approved baseline). Never edited by hand.",
        "version": 1, "tag": base["tag"], "commit": base["commit"], "seed": int(R["meta"]["seed"]),
        "registrySha256": base["registry"]["sha256"],
        "grid": {"origin": R["meta"]["grid"]["origin_m"], "extent": R["meta"]["grid"]["extent_m"], "cell": R["meta"]["grid"]["cell_m"],
                 "tile": R["meta"]["grid"]["tile_m"], "region": R["meta"]["grid"]["region_m"]},
        "neighbourhood": {"x": N["origin"][0], "z": N["origin"][1], "size": N["size_m"], "ground": float(N.get("ground_m", 0.0))},
        "placeholderText": N["placeholder_text"],
        "slots": slots, "districts": districts, "roads": roads, "points": points,
    }
    write_json(EXPORT, data)
    return data


def export_frozen(base, data):
    exported = sorted({e["id"] for grp in ("slots", "districts", "roads", "points") for e in data[grp]})
    write_json(FROZEN, {"_about": "Frozen M4 ids (key -> id) as a list, from m4-approved.json; never edited by hand. "
                                  "generationIds: the frozen ids G1 generates from (in m4_map.json); each must stay there.",
                        "tag": base["tag"], "commit": base["commit"], "generationIds": exported,
                        "frozen": [{"key": k, "id": v} for k, v in sorted(base["frozen_ids"].items())],
                        "retired": sorted({r["id"] for r in base["retired"].values()})})


def export_vectors(base):
    grid = C.Grid({"grid": base["grid"]})
    rnd = random.Random(20261213)
    keys = list(base["frozen_ids"].keys()) + ["", "a", "slot.k.family-home", "inf:@-12,999", "Kesar Qila (hill fort)",
                                              "unicode.केसर", "x" * 300]
    bases = [0, 1, 7, 501, 230012, 230113, 230115, 2 ** 31 - 1, 2 ** 31, -5]
    seeds = [{"key": k, "base": b, "seed": C.key_seed(k, b)} for i, k in enumerate(keys) for b in (bases if i % 50 == 0 else bases[:1] + [230012])]
    pts = []
    for x, z in [(-12544, -12544), (-12543.999, 0), (12543.999, 12543.999), (-4608, 768), (-4608.0001, 767.9999), (0, 0),
                 (-12545, -12545), (12544, 12544), (-1e-9, 1e-9), (127.99999, 128.0)]:
        pts.append((x, z))
    for _ in range(500):
        pts.append((round(rnd.uniform(-12600, 12600), rnd.choice([0, 1, 3, 6])), round(rnd.uniform(-12600, 12600), rnd.choice([0, 1, 3, 6]))))
    grid_v = [{"x": float(x), "z": float(z), "cell": grid.cell_id(x, z), "tile": grid.tile_id(x, z), "region": grid.region_id(x, z)} for x, z in pts]
    write_json(VECTORS, {"_about": "Cross-language vectors (G1.1): C# WorldKeySeed and WorldGrid must reproduce these exactly.",
                         "seeds": seeds, "grid": grid_v})
    return len(seeds), len(grid_v)


G2_TERRAIN = ROOT / "WorldPlan" / "export" / "g2_terrain.json"


def export_g2(R, base):
    """G2 terrain source: the approved M4 height field (32 m, graded and slope-capped so that its bilinear surface never
    exceeds 26 degrees) over a window covering the first neighbourhood and both skyline landmarks; the Vara's centreline,
    water levels and half widths (the same path M4 carved); the ghats; the roads crossing the 3 x 3 tiles with their
    structures; M4's retaining-wall cells in the window; the 128 m basin for the horizon. Unity refines it to 8 m
    without adding geography (Docs/G2_PLAN.md)."""
    import numpy as np
    H = np.load(C.OUT / "derived" / "height_32m.npy").astype(np.float64)
    Wt = np.load(C.OUT / "derived" / "water_32m.npy").astype(np.float64)
    cfg = C.load("config.json")
    o, st = base["grid"]["origin_m"], 32
    N = R["neighbourhood"]
    nx0, nz0, S = N["origin"][0], N["origin"][1], N["size_m"]
    sky = R["kesar"]["skyline"]
    xs = [nx0, nx0 + S] + [p[0] for L in sky for p in L["polygon"]]
    zs = [nz0, nz0 + S] + [p[1] for L in sky for p in L["polygon"]]
    i0 = int((min(xs) - 512 - o) // st); i1 = int((max(xs) + 512 - o) // st) + 1
    j0 = int((min(zs) - 512 - o) // st); j1 = int((max(zs) + 512 - o) // st) + 1
    win = H[j0:j1 + 1, i0:i1 + 1]
    box = (nx0 - 1500, nz0 - 1500, nx0 + S + 1500, nz0 + S + 1500)
    rivers = []
    for rv in R["rivers"]:
        P = rv["points"]
        keep = [k for k, p in enumerate(P) if box[0] <= p[0] <= box[2] and box[1] <= p[1] <= box[3]]
        if not keep:
            continue
        a, b = max(0, keep[0] - 2), min(len(P), keep[-1] + 3)
        rivers.append({"id": rv["id"], "key": rv["key"], "name": rv["name"], "pts": flat(P[a:b]),
                       "levels": [round(float(v), 3) for v in rv["levels"][a:b]],
                       "halfWidths": [round(float(v), 3) for v in rv["half_widths"][a:b]]})
    roads = []
    for r in R["roads"]:
        P = r["points"]
        if any(nx0 - 64 <= p[0] <= nx0 + S + 64 and nz0 - 64 <= p[1] <= nz0 + S + 64 for p in P):
            roads.append({"id": r["id"], "key": r["key"], "cls": r["class"], "pts": flat(P),
                          "bridges": [v for s_ in r.get("structures", []) for v in (s_["from"] + s_["to"])]})
    ghats = [{"id": s["id"], "key": s["key"], "name": s.get("name", ""), "waterLevel": float(s["water_level_m"]),
              "datum": float(s["ground_m"]), "poly": flat(s["polygon"])}
             for s in N["slots"] if s.get("placeholder") == "ghat" and s.get("water_level_m") is not None]
    walls = []
    for chk in R["validation"]["checks"]:
        if chk["id"] == "V02":
            for d_ in chk.get("details", []):
                if d_.startswith("retaining wall at ("):
                    x, z = (float(v) for v in d_[len("retaining wall at ("):-1].split(","))
                    walls += [x, z]
    b128 = H[::4, ::4]
    w128 = Wt[::4, ::4]
    data = {
        "_about": "G2 terrain source from the approved M4 baseline (wm_export.py); never edited by hand.",
        "version": 1, "tag": base["tag"], "commit": base["commit"],
        "params": {"sampleM": cfg["terrain"]["final_sample_m"], "maxSlopeDeg": cfg["terrain"]["max_slope_deg"],
                   "bankFreeboardM": cfg["terrain"]["river_bank_freeboard_m"], "leveeGrade": cfg["terrain"]["levee_grade"],
                   "ghatDepthM": 26.0, "ghatWaterStepM": 0.3, "eyeM": 1.7},
        "grades": {k: v for k, v in cfg["grades"].items() if not k.startswith("_") and isinstance(v, (int, float))},
        "base": {"x0": o + i0 * st, "z0": o + j0 * st, "step": st, "nx": win.shape[1], "nz": win.shape[0],
                 "h": [round(float(v), 3) for v in win.ravel()]},
        "basin": {"x0": o, "z0": o, "step": 128, "nx": b128.shape[1], "nz": b128.shape[0],
                  "h": [round(float(v), 2) for v in b128.ravel()],
                  "water": [round(float(v), 2) if np.isfinite(v) else -9999.0 for v in w128.ravel()]},
        "rivers": rivers, "roads": roads, "ghats": ghats, "walls": walls,
        "landmarks": [{"id": L["id"], "key": L["key"], "name": L["name"], "x": L["at"][0], "z": L["at"][1],
                       "ground": L["ground_m"], "height": float(L["height_m"])} for L in sky],
    }
    write_json(G2_TERRAIN, data)
    return data


G3A_STREETS = ROOT / "WorldPlan" / "export" / "g3a_streets.json"


def export_g3a(R, base, g2):
    """G3a input: the neighbourhood's street network exactly as M4 resolved it (streets, sidewalk widths, crossings,
    block-interior lanes, chowks, pol gates, open spaces, slot access corridors, routes) plus the trunk roads' bridge
    spans from the G2 export. Nothing is re-planned here; Unity builds the geometry and the lane graph from this.
    Interior lanes have no M4 id: their stable key is their kind and end points (unique, checked)."""
    N = R["neighbourhood"]
    cfg = json.loads((C.LAYERS / "neighbourhood.json").read_text())
    streets = []
    for st in sorted(N["streets"], key=lambda s: s["id"]):
        streets.append({"id": st["id"], "key": st["key"], "name": st["name"], "cls": st["class"], "width": float(st["width"]),
                        "pts": flat(st["points"]), "poly": flat(st["polygon"]), "pedestrianPriority": bool(st.get("pedestrian_priority")),
                        "gatedAt": flat([st["gated_at"]]) if st.get("gated_at") else []})
    crossings, per = [], {}
    sid = {st["key"]: st["id"] for st in N["streets"]}
    for c in sorted(N["crossings"], key=lambda c: (sid[c["street"]], c["at"][0], c["at"][1])):
        k = per[c["street"]] = per.get(c["street"], 0) + 1
        crossings.append({"id": f"{sid[c['street']]}:X{k:02d}", "street": sid[c["street"]], "x": c["at"][0], "z": c["at"][1], "kind": c["kind"]})
    lanes, seen = [], set()
    for l in N["lanes"]:
        a_, b_ = l["points"][0], l["points"][-1]
        key = f"gali.{l['kind'].replace(' ', '-')}@{a_[0]:.0f},{a_[1]:.0f}>{b_[0]:.0f},{b_[1]:.0f}"
        assert key not in seen, key
        seen.add(key)
        lanes.append({"key": key, "kind": l["kind"], "width": float(l["width"]), "pts": flat(l["points"])})
    lanes.sort(key=lambda l: l["key"])
    access = [{"slot": s_["id"], "rects": [round(float(v), 3) for r_ in s_["access"] for v in r_]} for s_ in sorted(N["slots"], key=lambda s: s["id"]) if s_.get("access")]
    data = {
        "_about": "G3a street network input (Tools/worldmap/wm_export.py, from the approved M4 baseline). Never edited by hand.",
        "version": 1, "tag": base["tag"], "commit": base["commit"],
        "origin": {"x": N["origin"][0], "z": N["origin"][1], "size": N["size_m"]},
        "sidewalks": [{"cls": k, "width": float(v)} for k, v in sorted(cfg["sidewalk_m"].items())],
        "crossingMaxSpacingM": float(json.loads((C.LAYERS / "config.json").read_text())["neighbourhood"]["crossing_max_spacing_m"]),
        "streets": streets, "crossings": crossings, "lanes": lanes,
        "chowks": [{"id": c["id"], "key": c["key"], "x": c["at"][0], "z": c["at"][1], "r": float(c.get("radius_m", 0))} for c in sorted(N["chowks"], key=lambda c: c["id"])],
        "gates": [{"id": g_["id"], "key": g_["key"], "x": g_["at"][0], "z": g_["at"][1], "street": sid.get(g_.get("street"), "")} for g_ in sorted(N["gates"], key=lambda g: g["id"])],
        "openSpaces": [{"id": o["id"], "key": o["key"], "name": o["name"], "poly": flat(o["polygon"])} for o in sorted(N["open_spaces"], key=lambda o: o["id"])],
        "waterEdge": flat(N["water_edge"]),
        "access": access,
        "routes": [{"id": r_["id"], "key": r_["key"], "name": r_["name"], "from": r_["from"], "to": r_["to"], "lengthM": float(r_["length_m"])} for r_ in N["routes"] if r_.get("ok")],
        "trunk": [{"id": r_["id"], "key": r_["key"], "cls": r_["cls"], "pts": r_["pts"], "bridges": r_["bridges"]} for r_ in g2["roads"]],
    }
    write_json(G3A_STREETS, data)
    return data


def main():
    base = wm_baseline.load_baseline()
    R = json.loads((C.OUT / "derived" / "world_resolved.json").read_text())
    reg = json.loads((C.LAYERS / "ids.json").read_text())
    if wm_baseline.sha256(C.LAYERS / "ids.json") != base["registry"]["sha256"]:
        print("note: the registry differs from the frozen baseline's; the export records the baseline's checksum")
    d = export_map(R, base)
    export_frozen(base, d)
    ns, ng = export_vectors(base)
    g2 = export_g2(R, base)
    g3 = export_g3a(R, base, g2)
    for p in (EXPORT, FROZEN, VECTORS, G2_TERRAIN, G3A_STREETS):
        print(f"wrote {p.relative_to(ROOT)} ({p.stat().st_size / 1024:.0f} KB, sha256 {wm_baseline.sha256(p)[:16]})")
    print(f"slots {len(d['slots'])}, districts {len(d['districts'])}, roads {len(d['roads'])}, points {len(d['points'])}; "
          f"seed vectors {ns}, grid vectors {ng}; g2 base {g2['base']['nx']}x{g2['base']['nz']} at 32 m, "
          f"basin {g2['basin']['nx']}x{g2['basin']['nz']} at 128 m, rivers {len(g2['rivers'])}, roads {len(g2['roads'])}, "
          f"ghats {len(g2['ghats'])}, wall cells {len(g2['walls']) // 2}; g3a streets {len(g3['streets'])}, crossings "
          f"{len(g3['crossings'])}, lanes {len(g3['lanes'])}, chowks {len(g3['chowks'])}, gates {len(g3['gates'])}")


if __name__ == "__main__":
    main()
