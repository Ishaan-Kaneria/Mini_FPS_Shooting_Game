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


def main():
    base = wm_baseline.load_baseline()
    R = json.loads((C.OUT / "derived" / "world_resolved.json").read_text())
    reg = json.loads((C.LAYERS / "ids.json").read_text())
    if wm_baseline.sha256(C.LAYERS / "ids.json") != base["registry"]["sha256"]:
        print("note: the registry differs from the frozen baseline's; the export records the baseline's checksum")
    d = export_map(R, base)
    export_frozen(base, d)
    ns, ng = export_vectors(base)
    for p in (EXPORT, FROZEN, VECTORS):
        print(f"wrote {p.relative_to(ROOT)} ({p.stat().st_size / 1024:.0f} KB, sha256 {wm_baseline.sha256(p)[:16]})")
    print(f"slots {len(d['slots'])}, districts {len(d['districts'])}, roads {len(d['roads'])}, points {len(d['points'])}; "
          f"seed vectors {ns}, grid vectors {ng}")


if __name__ == "__main__":
    main()
