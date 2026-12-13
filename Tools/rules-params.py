#!/usr/bin/env python3
"""Rule parameters as game data (Docs/rules/CATALOG.md "How rules become code": "Parameters become validated data
assets generated from this catalogue, with a check that the build matches it"; ARCH-013).

Reads the catalogue (never writes it) and writes Assets/Resources/RuleParameters.json: every APPROVED rule's
parameters, with the rule's revision and a hash of the catalogue. Code reads numbers only through RuleParams
(Assets/Scripts/Runtime/RuleParams.cs), never types them.

  python3 Tools/rules-params.py           regenerate the data file
  python3 Tools/rules-params.py --check   exit 1 if the data file differs from what the catalogue gives (laptop, before a sync:
                                          Docs are not synced to the Studio)
"""
import hashlib, json, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
CAT = ROOT / "Docs" / "rules" / "catalog"
OUT = ROOT / "Assets" / "Resources" / "RuleParameters.json"


def build():
    files = sorted(CAT.glob("*.json"))
    h = hashlib.sha256()
    rules = []
    for f in files:
        raw = f.read_bytes()
        h.update(f.name.encode()); h.update(raw)
        d = json.loads(raw)
        for r in (d["rules"] if isinstance(d, dict) else d):
            if r.get("approval") != "approved":
                continue
            ps = []
            for name, v in sorted((r.get("parameters") or {}).items()):
                if isinstance(v, bool):
                    ps.append({"name": name, "value": "true" if v else "false", "kind": "bool"})
                elif isinstance(v, (int, float)):
                    ps.append({"name": name, "value": repr(v), "kind": "number"})
                elif v == "TBD":
                    ps.append({"name": name, "value": "TBD", "kind": "tbd"})
                else:
                    ps.append({"name": name, "value": v if isinstance(v, str) else json.dumps(v, sort_keys=True), "kind": "text" if isinstance(v, str) else "json"})
            rules.append({"id": r["id"], "revision": r.get("revision", 0), "parameters": ps})
    rules.sort(key=lambda r: r["id"])
    doc = {"generatedBy": "Tools/rules-params.py", "catalogHash": h.hexdigest()[:16], "rules": rules}
    return json.dumps(doc, indent=1, ensure_ascii=False) + "\n"


def main():
    if not CAT.is_dir():
        print(f"rules-params: no catalogue at {CAT.relative_to(ROOT)} (Docs are not synced to the Studio): run the check on the laptop")
        return 2
    text = build()
    if "--check" in sys.argv:
        cur = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        if cur != text:
            print(f"rules-params: {OUT.relative_to(ROOT)} is stale or missing: run python3 Tools/rules-params.py")
            return 1
        n = len(json.loads(text)["rules"])
        print(f"rules-params: data file matches the catalogue ({n} approved rules)")
        return 0
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    print(f"rules-params: wrote {OUT.relative_to(ROOT)} ({len(json.loads(text)['rules'])} approved rules)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
