"""Edit the game-rule catalogue safely. Every change bumps the revision, logs a dated `changes` line, regenerates
Docs/rules/RULES_INDEX.md, and is undone whole if the checker refuses it. Process: Docs/rules/CATALOG.md.

  python3 Tools/rules.py show ID
  python3 Tools/rules.py impact ID                       rules that depend on ID, directly or through others
  python3 Tools/rules.py approve ID [ID ...] -m WHY      (also: disable, retire)
  python3 Tools/rules.py set ID field=value ... -m WHY   value is JSON if it parses, else text;
                                                         parameters.NAME=value sets one parameter;
                                                         questions-=N removes question N (1-based)
  python3 Tools/rules.py add PREFIX title=... owner=... milestone=... when=... rule=... example=... -m WHY
                                                         next free number; starts as proposed
"""
import datetime
import importlib.util
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CATALOG = ROOT / "Docs/rules/catalog"
spec = importlib.util.spec_from_file_location("check", ROOT / "Tools/check-game-rules.py")
check = importlib.util.module_from_spec(spec)
spec.loader.exec_module(check)


def load_files():
    return {p: json.loads(p.read_text(encoding="utf-8")) for p in sorted(CATALOG.glob("*.json"))}


def find(files, key):
    for path, rows in files.items():
        for row in rows:
            if row["id"] == key:
                return path, row
    sys.exit(f"no rule {key}")


def value(text):
    try:
        return json.loads(text)
    except ValueError:
        return text


def log(row, why):
    row["revision"] += 1
    row["changes"].append(f"r{row['revision']} {datetime.date.today()} {why}")


def save(files, touched):
    before = {p: p.read_text(encoding="utf-8") if p.exists() else None for p in touched}
    for p in touched:
        p.write_text(json.dumps(files[p], indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    rules, errors = check.load()
    errors += check.validate(rules)
    if errors:
        for p, text in before.items():
            p.unlink() if text is None else p.write_text(text, encoding="utf-8")
        sys.exit("Refused, nothing changed:\n  " + "\n  ".join(errors))
    check.INDEX.write_text(check.index(rules), encoding="utf-8")
    # The game reads rule numbers from Assets/Resources/RuleParameters.json (Tools/rules-params.py, ARCH-013); refresh it
    # with every change so code never runs on a stale copy of the catalogue.
    params = ROOT / "Tools/rules-params.py"
    if params.exists():
        r = subprocess.run([sys.executable, str(params)], capture_output=True, text=True)
        print("game data refreshed (RuleParameters.json)" if r.returncode == 0 else
              f"WARNING: rules-params.py failed, game data is stale:\n{r.stdout}{r.stderr}")
    print(f"saved; {len(rules)} rules valid; index regenerated")


def main(argv):
    if len(argv) < 2 or argv[0] in ("-h", "--help"):
        sys.exit(__doc__)
    why = None
    if "-m" in argv:
        i = argv.index("-m")
        why, argv = " ".join(argv[i + 1:]).strip(), argv[:i]
    cmd, args = argv[0], argv[1:]
    files = load_files()
    if cmd == "show":
        print(json.dumps(find(files, args[0])[1], indent=2, ensure_ascii=False))
        return
    if cmd == "impact":
        rows = {r["id"]: r for rs in files.values() for r in rs}
        found, todo = [], [args[0]]
        while todo:
            k = todo.pop()
            for r in rows.values():
                if k in r["depends_on"] and r["id"] not in found:
                    found.append(r["id"])
                    todo.append(r["id"])
        print(f"{args[0]} affects: " + (", ".join(sorted(found)) or "nothing"))
        return
    if not why:
        sys.exit("every change needs -m WHY (it becomes the changes line)")
    if cmd in ("approve", "disable", "retire"):
        touched = set()
        for key in args:
            path, row = find(files, key)
            row["approval"] = {"approve": "approved", "disable": "disabled", "retire": "retired"}[cmd]
            log(row, f"{row['approval']}: {why}")
            touched.add(path)
        save(files, touched)
    elif cmd == "set":
        path, row = find(files, args[0])
        for pair in args[1:]:
            if pair.startswith("questions-="):
                del row["questions"][int(pair.split("=", 1)[1]) - 1]
                continue
            field, _, text = pair.partition("=")
            if field.startswith("parameters."):
                row["parameters"][field.split(".", 1)[1]] = value(text)
            elif field in ("id", "revision", "changes") or field not in check.FIELDS:
                sys.exit(f"cannot set {field!r}")
            else:
                row[field] = value(text) if field in ("depends_on", "questions", "evidence", "parameters") else text
        log(row, why)
        save(files, {path})
    elif cmd == "add":
        prefix = args[0].upper()
        path = CATALOG / f"{prefix.lower()}.json"
        rows = files.setdefault(path, [])
        used = [int(r["id"].split("-")[1]) for r in rows]
        row = {"id": f"{prefix}-{max(used, default=0) + 1:03d}", "title": "", "revision": 1, "approval": "proposed",
               "implementation": "none", "testing": "none", "milestone": "later", "owner": "", "depends_on": [],
               "source": why, "when": "", "rule": "", "parameters": {}, "example": "", "questions": [],
               "evidence": [], "changes": [f"r1 {datetime.date.today()} {why}"]}
        for pair in args[1:]:
            field, _, text = pair.partition("=")
            if field not in row or field in ("id", "revision", "changes"):
                sys.exit(f"cannot set {field!r}")
            row[field] = value(text) if field in ("depends_on", "questions", "parameters") else text
        rows.append(row)
        print(row["id"])
        save(files, {path})
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
