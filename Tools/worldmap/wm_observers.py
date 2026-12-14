"""Export M4's landmark observer points (wm_urban.observers: major roads every 250 m within the skyline radius, the ring
road, the first neighbourhood's public spaces) with their category and Kesar district, for the G3b landmark recheck
(Ishaan 2026-12-14: "use the original M4 major-road and public-space observer points only"). Reads the resolved M4
world; writes WorldPlan/export/m4_observers.json. Changes nothing in the frozen layers."""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import wm_common as C  # noqa: E402
import wm_urban as U  # noqa: E402


def inside(poly, x, z):
    c = False
    for i in range(len(poly)):
        (ax, az), (bx, bz) = poly[i], poly[i - 1]
        if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax:
            c = not c
    return c


def main():
    R = json.loads((C.OUT / "derived" / "world_resolved.json").read_text())
    cfg = json.loads((C.LAYERS / "config.json").read_text())
    sky = next(v["skyline"] for v in cfg.values() if isinstance(v, dict) and "skyline" in v)
    obs = U.observers(R, None, R["kesar"]["ring"]["centre"], sky["observer_radius_m"])
    dists = R["kesar"]["districts"]
    out = []
    for cat, pts in obs.items():
        for k, p in enumerate(pts):
            d = next((d for d in dists if inside(d["polygon"], p[0], p[1])), None)
            out.append({"id": f"{cat.split()[0]}-{k:04d}", "category": cat, "x": round(float(p[0]), 2), "z": round(float(p[1]), 2),
                        "district": d["key"] if d else "outside Kesar"})
    lm = [{"key": L.get("key"), "name": L.get("name"), "x": L.get("x"), "z": L.get("z")} for L in R.get("landmarks", []) if isinstance(L, dict)]
    doc = {"_about": __doc__.split("\n")[0], "source": "Build/WorldPlan/derived/world_resolved.json (M4, tag m4-approved)",
           "observer_radius_m": sky["observer_radius_m"], "counts": {c: len(v) for c, v in obs.items()}, "observers": out}
    dst = C.ROOT / "WorldPlan" / "export" / "m4_observers.json"
    dst.write_text(json.dumps(doc, indent=0) + "\n")
    print(f"wrote {dst}: {len(out)} observers {doc['counts']}")


if __name__ == "__main__":
    main()
