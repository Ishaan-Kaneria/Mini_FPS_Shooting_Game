"""M4 determinism and isolation test (Ishaan 2026-12-13: "test both reproducibility and isolated local edits").

Runs the build on throw-away copies of WorldPlan/layers (the real registry is never touched):
  1. reproducibility: two clean builds from the same layers give identical elements, geometry and ids;
  2. a local building edit (one frontage shortened by 24 m) changes only elements near it;
  3. a local district edit (one vertex of one Kesar district moved 40 m, and its style changed) changes only that district.
For each edit it lists every element whose geometry or id changed and how far it is from the edit, and checks the id
rules: unchanged elements keep their ids, removed keys are retired, new keys get ids never used before (WORLD-006).
Writes Build/WorldPlan/ISOLATION.md and exits non-zero on a failure.
Usage: Tools/worldmap/run.sh --isolation   (about 8 minutes: four builds without validation or drawing)
"""
import hashlib
import json
import math
import os
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
WORK = ROOT / "Build" / "WorldPlan_isolation"
REPORT = ROOT / "Build" / "WorldPlan" / "ISOLATION.md"

DUMP = r'''
import hashlib, json, sys
import wm_build
w, nb, R = wm_build.build(verbose=False)
def h(x):
    return hashlib.sha1(json.dumps(x, sort_keys=True, separators=(",", ":")).encode()).hexdigest()[:12]
E = {}
def put(group, key, id_, geom, at):
    E[f"{group}:{key}"] = {"id": id_, "geom": h(geom), "at": [round(float(at[0]), 1), round(float(at[1]), 1)]}
for s in R["settlements"]:
    put("settlement", s["key"], s["id"], [s["outline"], s.get("fabric")], s["centre"])
for d in R["kesar"]["districts"]:
    P = d["polygon"]
    put("district", d["key"], d["id"], [P, d.get("fabric"), d.get("style")], [sum(p[0] for p in P) / len(P), sum(p[1] for p in P) / len(P)])
for r in R["roads"]:
    put("road", r["key"], r["id"], r["points"], r["points"][len(r["points"]) // 2])
for s in R["neighbourhood"]["slots"]:
    put("slot", s["key"], s["id"], [s["polygon"], s.get("design"), s.get("kind"), s.get("overrides")], s["centre"])
for g in ("chowks", "gates"):
    for c in R["neighbourhood"].get(g, []):
        put(g[:-1], c["key"], c["id"], c["at"], c["at"])
for L in R["kesar"].get("skyline", []):
    put("skyline", L["key"], L["id"], L["at"], L["at"])
for q in R.get("countryside", []):
    put("poi", q["key"], q["id"], q["at"], q["at"])
json.dump(E, open(sys.argv[1], "w"))
'''


def build(name, edit=None):
    d = WORK / name
    if d.exists():
        shutil.rmtree(d)
    shutil.copytree(ROOT / "WorldPlan" / "layers", d / "layers")
    if edit:
        edit(d / "layers")
    env = dict(os.environ, WM_LAYERS=str(d / "layers"), WM_OUT=str(d / "out"))
    out = d / "elements.json"
    subprocess.run([sys.executable, "-c", DUMP, str(out)], cwd=HERE, env=env, check=True)
    ids = json.loads((d / "layers" / "ids.json").read_text())
    return json.loads(out.read_text()), ids


def edit_frontage(layers):
    p = layers / "neighbourhood.json"
    n = json.loads(p.read_text())
    f = next(f for f in n["frontages"] if f["key"] == FRONTAGE)
    f["to"] -= 24
    p.write_text(json.dumps(n, indent=2))


def edit_district(layers):
    p = layers / "kesar.json"
    k = json.loads(p.read_text())
    d = next(d for d in k["districts"] if d["key"] == DISTRICT)
    d["polygon"][2] = [d["polygon"][2][0] + 40, d["polygon"][2][1]]
    d["style"] = "societies"
    p.write_text(json.dumps(k, indent=2))


FRONTAGE = "f.bazaar-w"
DISTRICT = "dist.k.hill-society"


def diff(a, b):
    changed = sorted(k for k in a.keys() & b.keys() if a[k] != b[k])
    return changed, sorted(a.keys() - b.keys()), sorted(b.keys() - a.keys())


def main():
    WORK.mkdir(parents=True, exist_ok=True)
    lines = ["# M4 determinism and local-edit test", "",
             "Builds on copies of `WorldPlan/layers` in `Build/WorldPlan_isolation/` (the real `ids.json` is not touched). "
             "An element is a settlement, Kesar district, road, neighbourhood slot, chowk, pol gate, skyline landmark or "
             "countryside reservation; it changes when its geometry, design, overrides or id changes.", ""]
    fails = []
    base, ids0 = build("base")
    again, ids1 = build("again")
    ch, gone, new = diff(base, again)
    same_ids = ids0["by_key"] == ids1["by_key"]
    ok = not ch and not gone and not new and same_ids
    fails += [] if ok else ["reproducibility"]
    lines += ["## 1. Reproducibility", "",
              f"Two clean builds of the same layers: {len(base)} elements; changed {len(ch)}, missing {len(gone)}, extra {len(new)}; "
              f"id registries identical: {same_ids}. **{'PASS' if ok else 'FAIL'}**", ""]
    lines += [f"- changed: {k}" for k in ch[:20]]

    for title, name, edit, centre, radius in (
            ("2. Local building edit", "frontage", edit_frontage, None, 260.0),
            ("3. Local district edit", "district", edit_district, None, None)):
        e, ide = build(name, edit)
        ch, gone, new = diff(base, e)
        if name == "frontage":
            what = f"frontage `{FRONTAGE}` shortened by 24 m at its far end"
            moved = [base[k]["at"] for k in gone] or [e[k]["at"] for k in new] or [base[k]["at"] for k in ch]
            cx = sum(p[0] for p in moved) / max(len(moved), 1)
            cz = sum(p[1] for p in moved) / max(len(moved), 1)
            far = [k for k in ch + gone if math.dist(base[k]["at"], (cx, cz)) > radius] + \
                  [k for k in new if math.dist(e[k]["at"], (cx, cz)) > radius]
            rule = f"every changed element within {radius:.0f} m of the edit (one block)"
        else:
            what = f"district `{DISTRICT}`: one vertex moved 40 m east and its style changed (villas -> societies)"
            far = [k for k in ch + gone + new if k != f"district:{DISTRICT}"]
            rule = "only that district changes (its outline, street pattern and style)"
        kept = [k for k in base.keys() & e.keys() if k not in ch]
        id_kept = all(base[k]["id"] == e[k]["id"] for k in kept)
        retired_ok = all(k.split(":", 1)[1] in ide["retired"] or any(r.startswith(k.split(":", 1)[1] + "#") for r in ide["retired"])
                         for k in gone)
        used = set(ids0["by_key"].values()) | {v["id"] for v in ids0["retired"].values()}
        fresh = all(e[k]["id"] not in used for k in new)
        ok = not far and id_kept and retired_ok and fresh
        if not ok:
            fails.append(name)
        lines += [f"## {title}", "", f"Edit: {what}.", "",
                  f"Elements changed {len(ch)}, removed {len(gone)}, added {len(new)} of {len(base)}; rule: {rule}.", "",
                  f"- outside the edit's reach: {len(far)}" + (f" ({', '.join(far[:12])})" if far else ""),
                  f"- unchanged elements keep their ids: {id_kept}",
                  f"- removed keys retired in the registry: {retired_ok}",
                  f"- added keys get ids never issued or retired before: {fresh}", "",
                  f"**{'PASS' if ok else 'FAIL'}**", "", "Changed: " + (", ".join(ch[:40]) or "none"),
                  "", "Removed: " + (", ".join(gone[:40]) or "none"), "", "Added: " + (", ".join(new[:40]) or "none"), ""]
    lines.insert(2, f"Result: **{'PASS' if not fails else 'FAIL: ' + ', '.join(fails)}**\n")
    REPORT.parent.mkdir(parents=True, exist_ok=True)
    REPORT.write_text("\n".join(lines) + "\n")
    print("\n".join(lines[:4]))
    print(f"Report: {REPORT}")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
