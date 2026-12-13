"""Stable-id registry tests (G1 requirements 6 and 8; WORLD-006), on throw-away copies; the real registry and the frozen
baseline are only read.

  6. a retired id is never given to anything else: not on reissue, not when its key comes back, not to a new key;
  8. a missing frozen id fails the check (V30 and the G1 importer use the same check_frozen); a frozen id handed to
     another key fails; an approved retirement (his decision, approved_retirements.json) passes.
Also: the real registry is consistent with the baseline right now.
Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_test_registry.py   (seconds; exit 1 on a failure)
"""
import copy
import json
import shutil
import sys
import tempfile
from pathlib import Path

import wm_baseline
import wm_common as C

results = []


def check(name, ok, detail=""):
    results.append((name, bool(ok), detail))
    print(f"{'PASS' if ok else 'FAIL'}  {name}" + (f"  ({detail})" if detail else ""))


def main():
    base = wm_baseline.load_baseline()
    real = json.loads((C.LAYERS / "ids.json").read_text())
    check("real registry matches the frozen baseline", not wm_baseline.check_frozen(real, base),
          f"{len(real['by_key'])} active, {len(real['retired'])} retired")
    tmp = Path(tempfile.mkdtemp(prefix="wm_reg_"))
    try:
        p = tmp / "ids.json"
        shutil.copy(C.LAYERS / "ids.json", p)
        reg = C.IdRegistry(p)
        retired_ids = {r["id"] for r in reg.data["retired"].values()}
        all_before = set(reg.data["by_key"].values()) | retired_ids

        # 6a: every key seen again keeps its id (a rebuild)
        same = all(reg.id_for(k) == v for k, v in list(reg.data["by_key"].items()))
        check("6a unchanged keys keep their ids on a rebuild", same)

        # 6b: a key disappears -> retired with its id; a brand-new key never receives it
        key = "slot.k.family-home"
        fid = reg.data["by_key"][key]
        reg.seen = set(reg.data["by_key"]) - {key}
        gone = reg.retire_unseen("2099-01-01")
        new_ids = [reg.id_for(f"inf:@test-{i}") for i in range(50)]
        check("6b a removed key is retired with its id", gone == [key] and reg.data["retired"][key]["id"] == fid, f"{key} {fid}")
        check("6c new keys never receive a retired or issued id", not (set(new_ids) & (all_before | {fid})), f"{len(new_ids)} new")

        # 6d: the retired key comes back -> a NEW id; the old record kept under a suffix, never reissued
        again = reg.id_for(key)
        kept = f"{key}#retired-{fid}" in reg.data["retired"]
        check("6d a returning key gets a new id and its old id stays retired", again != fid and kept and fid not in reg.data["by_key"].values(),
              f"{fid} -> {again}")

        # 8a: that same state fails the frozen check (a frozen id changed without his approval)
        probs = wm_baseline.check_frozen(reg.data, base, approved={})
        check("8a a missing or changed frozen id fails the check", any(fid in p_ for p_ in probs), probs[0] if probs else "no problem found")

        # 8b: a frozen key simply deleted from the registry fails
        d = copy.deepcopy(real)
        k2, v2 = next(iter(base["frozen_ids"].items()))
        d["by_key"].pop(k2)
        probs = wm_baseline.check_frozen(d, base, approved={})
        check("8b a frozen id deleted from the registry fails", any(v2 in p_ for p_ in probs), probs[0] if probs else "")

        # 8c: a frozen id handed to another key fails
        d = copy.deepcopy(real)
        d["by_key"]["slot.k.impostor"] = v2
        probs = wm_baseline.check_frozen(d, base, approved={})
        check("8c a frozen id given to another key fails", any("impostor" in p_ for p_ in probs))

        # 8d: a retired id reissued fails
        d = copy.deepcopy(real)
        rid = next(iter(base["retired"].values()))["id"]
        d["by_key"]["slot.k.reissued"] = rid
        probs = wm_baseline.check_frozen(d, base, approved={})
        check("8d a retired id reissued fails", any(rid in p_ for p_ in probs))

        # 8e: his approved retirement passes
        d = copy.deepcopy(real)
        d["retired"][k2] = {"id": d["by_key"].pop(k2), "retired": "2099-01-01"}
        probs = wm_baseline.check_frozen(d, base, approved={k2: {"key": k2, "id": v2}})
        check("8e a retirement he approved passes", not probs, probs[0] if probs else "")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    bad = [r for r in results if not r[1]]
    print(f"\n{len(results) - len(bad)}/{len(results)} passed")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
