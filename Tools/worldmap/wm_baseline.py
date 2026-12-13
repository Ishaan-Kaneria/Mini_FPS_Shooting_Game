"""The approved M4 baseline (frozen 2026-12-13, tag m4-approved): write it, check a registry against it, compare a build.

  wm_baseline.py --write    write WorldPlan/baseline/m4-approved.json from the current build (only at a freeze)
  wm_baseline.py --compare  compare the current build (Build/WorldPlan/derived/world_resolved.json) with the baseline:
                            every element's id and geometry hash; exit 1 if a frozen id is missing or changed

The baseline holds every frozen key and id (the whole active registry at approval), the retired records, the registry
checksum, the layer hashes, the seed, the validation results and a geometry hash per element. A frozen id may leave the
registry only when it is listed in WorldPlan/baseline/approved_retirements.json, which only Ishaan approves (his
2026-12-13 instruction: "change or remove a frozen stable ID" needs his approval). check_frozen() is what validation
check V30 and the G1 importer apply.
"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

import wm_common as C

ROOT = Path(__file__).resolve().parents[2]
BASE_DIR = ROOT / "WorldPlan" / "baseline"
BASELINE = BASE_DIR / "m4-approved.json"
APPROVED_RETIREMENTS = BASE_DIR / "approved_retirements.json"


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def _h(x):
    return hashlib.sha1(json.dumps(x, sort_keys=True, separators=(",", ":")).encode()).hexdigest()[:12]


def elements(R):
    """Every placed element with its id, a hash of its geometry and data, and a point (for distances)."""
    E = {}

    def put(group, key, id_, geom, at):
        E[f"{group}:{key}"] = {"id": id_, "geom": _h(geom), "at": [round(float(at[0]), 1), round(float(at[1]), 1)]}

    for s in R["settlements"]:
        put("settlement", s["key"], s["id"], [s["outline"], s.get("fabric")], s["centre"])
    for d in R["kesar"]["districts"]:
        P = d["polygon"]
        put("district", d["key"], d["id"], [P, d.get("fabric"), d.get("style")],
            [sum(p[0] for p in P) / len(P), sum(p[1] for p in P) / len(P)])
    for r in R["roads"]:
        put("road", r["key"], r["id"], r["points"], r["points"][len(r["points"]) // 2])
    for r in R["rails"]:
        put("rail", r["key"], r["id"], r["points"], r["points"][len(r["points"]) // 2])
    for s in R["neighbourhood"]["slots"]:
        put("slot", s["key"], s["id"], [s["polygon"], s.get("design"), s.get("kind"), s.get("overrides")], s["centre"])
    for g in ("chowks", "gates"):
        for c in R["neighbourhood"].get(g, []):
            put(g[:-1], c["key"], c["id"], c["at"], c["at"])
    for L in R["kesar"].get("skyline", []):
        put("skyline", L["key"], L["id"], L["at"], L["at"])
    for q in R.get("countryside", []):
        put("poi", q["key"], q["id"], q["at"], q["at"])
    return E


def load_baseline():
    return json.loads(BASELINE.read_text()) if BASELINE.exists() else None


def approved_retirements():
    if not APPROVED_RETIREMENTS.exists():
        return {}
    return {r["key"]: r for r in json.loads(APPROVED_RETIREMENTS.read_text()).get("approved", [])}


def check_frozen(reg_data, base=None, approved=None):
    """Problems with a registry against the frozen baseline: a frozen key missing, its id changed, a frozen id given to
    another key, or a retired id reissued. Empty list = consistent. A missing baseline is not a problem (before M4)."""
    base = base if base is not None else load_baseline()
    if not base:
        return []
    approved = approved if approved is not None else approved_retirements()
    by_key = reg_data["by_key"]
    owner = {}
    for k, v in by_key.items():
        owner.setdefault(v, []).append(k)
    problems = []
    for key, fid in base["frozen_ids"].items():
        if key in approved:
            continue
        if key not in by_key:
            problems.append(f"frozen id {fid} ({key}) is missing from the registry")
        elif by_key[key] != fid:
            problems.append(f"frozen key {key} changed id {fid} -> {by_key[key]}")
    frozen_vals = {v: k for k, v in base["frozen_ids"].items()}
    for v, keys in owner.items():
        if v in frozen_vals and any(k != frozen_vals[v] for k in keys):
            problems.append(f"frozen id {v} ({frozen_vals[v]}) given to {[k for k in keys if k != frozen_vals[v]]}")
        if len(keys) > 1:
            problems.append(f"id {v} held by {keys}")
    retired_now = {r["id"] for r in reg_data["retired"].values()}
    for r in base["retired"].values():
        if r["id"] not in retired_now:
            problems.append(f"retired id {r['id']} is no longer recorded as retired")
    reissued = retired_now & set(by_key.values())
    problems += [f"retired id {v} reissued to {owner[v]}" for v in sorted(reissued)]
    return problems


def write(tag, commit, approved_on):
    R = json.loads((C.OUT / "derived" / "world_resolved.json").read_text())
    reg_path = C.LAYERS / "ids.json"
    reg = json.loads(reg_path.read_text())
    E = elements(R)
    v = R["validation"]
    base = {
        "_about": "The approved M4 baseline (Ishaan, 2026-12-13). Never edited by hand; Tools/worldmap/wm_baseline.py.",
        "tag": tag, "commit": commit, "approved": approved_on,
        "seed": R["meta"]["seed"], "grid": R["meta"]["grid"],
        "registry": {"path": "WorldPlan/layers/ids.json", "sha256": sha256(reg_path), "active": len(reg["by_key"]),
                     "retired": len(reg["retired"]), "next": reg["next"]},
        "layers": {n: sha256(C.LAYERS / n) for n in ("config.json", "world.json", "kesar.json", "designs.json",
                                                    "neighbourhood.json", "perf.json")},
        "validation": {"summary": v["summary"], "checks": {c["id"]: c["status"] for c in v["checks"]}},
        "elements_sha256": hashlib.sha256(json.dumps(E, sort_keys=True).encode()).hexdigest(),
        "frozen_ids": dict(sorted(reg["by_key"].items())),
        "retired": reg["retired"],
        "elements": E,
    }
    BASE_DIR.mkdir(parents=True, exist_ok=True)
    BASELINE.write_text(json.dumps(base, indent=1, sort_keys=False) + "\n")
    if not APPROVED_RETIREMENTS.exists():
        APPROVED_RETIREMENTS.write_text(json.dumps({
            "_about": "Frozen M4 ids that Ishaan has approved to retire (key, id, date, why). Empty at the freeze.",
            "approved": []}, indent=1) + "\n")
    print(f"wrote {BASELINE}: {len(base['frozen_ids'])} frozen ids, {len(base['retired'])} retired, {len(E)} elements")


def compare():
    base = load_baseline()
    R = json.loads((C.OUT / "derived" / "world_resolved.json").read_text())
    reg = json.loads((C.LAYERS / "ids.json").read_text())
    E = elements(R)
    B = base["elements"]
    changed = sorted(k for k in B.keys() & E.keys() if B[k] != E[k])
    gone = sorted(B.keys() - E.keys())
    new = sorted(E.keys() - B.keys())
    probs = check_frozen(reg, base)
    same_reg = sha256(C.LAYERS / "ids.json") == base["registry"]["sha256"]
    print(f"baseline {base['tag']} ({base['commit']}): elements {len(B)} -> {len(E)}; changed {len(changed)}, "
          f"removed {len(gone)}, added {len(new)}; registry identical: {same_reg}; frozen-id problems: {len(probs)}")
    for k in changed[:20] + gone[:20] + new[:20]:
        print("  ", k)
    for p in probs[:20]:
        print("  FROZEN:", p)
    identical = not changed and not gone and not new
    print("RESULT:", "IDENTICAL to the baseline" if identical and same_reg else ("FROZEN IDS BROKEN" if probs else "differs (ids intact)"))
    return 1 if probs else 0


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--write", action="store_true")
    ap.add_argument("--compare", action="store_true")
    ap.add_argument("--tag", default="m4-approved")
    ap.add_argument("--commit", default="")
    ap.add_argument("--approved", default="2026-12-13")
    a = ap.parse_args()
    if a.write:
        write(a.tag, a.commit, a.approved)
    elif a.compare:
        sys.exit(compare())
    else:
        ap.print_help()
