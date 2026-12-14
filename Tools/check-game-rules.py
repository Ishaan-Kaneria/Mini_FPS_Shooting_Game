"""Validate the game-rule catalogue (Docs/rules/catalog/*.json) and keep its readable index current.

    python3 Tools/check-game-rules.py           check; fails if Docs/rules/RULES_INDEX.md is stale
    python3 Tools/check-game-rules.py --write   check, then regenerate the index

Standard library only. The process it enforces is in Docs/rules/CATALOG.md.
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CATALOG = ROOT / "Docs/rules/catalog"
INDEX = ROOT / "Docs/rules/RULES_INDEX.md"

APPROVAL = ("proposed", "approved", "disabled", "retired")
IMPLEMENTATION = ("none", "partial", "done")
TESTING = ("none", "written", "passing")
# One owner system per rule (ARCH-001). Add a system here when a new one is created.
OWNERS = ("world", "time", "identity", "appearance", "navigation", "schedule", "household", "economy", "inventory",
          "health", "reputation", "crime", "police", "justice", "missions", "streaming", "save", "multiplayer",
          "foundation")
# Docs/ROADMAP.md milestones, plus "foundation" (process, now) and "later" (after the first playables are evaluated).
MILESTONE = re.compile(r"^(foundation|later|first-playable|M[0-9]+(\.[0-9]+)?|G[0-9]+)$")
FIELDS = ("id", "title", "revision", "approval", "implementation", "testing", "milestone", "owner", "depends_on",
          "source", "when", "rule", "parameters", "example", "questions", "evidence", "changes")


def load():
    rules, errors = {}, []
    for path in sorted(CATALOG.glob("*.json")):
        try:
            rows = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError) as error:
            errors.append(f"{path.name}: unreadable JSON: {error}")
            continue
        if not isinstance(rows, list):
            errors.append(f"{path.name}: expected a list of rules")
            continue
        prefix = path.stem.upper()
        for n, row in enumerate(rows, 1):
            where = f"{path.name} row {n}"
            if not isinstance(row, dict):
                errors.append(f"{where}: not an object")
                continue
            key = row.get("id")
            if not isinstance(key, str) or not re.fullmatch(rf"{prefix}-[0-9]{{3}}", key):
                errors.append(f"{where}: id {key!r} must be {prefix}-NNN (the file name is the prefix)")
                continue
            if key in rules:
                errors.append(f"{where}: duplicate id {key} (ids are never reused, even when retired)")
                continue
            row["_file"] = path.name
            rules[key] = row
    return rules, errors


def validate(rules):
    errors = []
    for key, row in rules.items():
        e = lambda msg: errors.append(f"{key}: {msg}")
        missing = [f for f in FIELDS if f not in row]
        unknown = [f for f in row if f not in FIELDS and f != "_file"]
        if missing:
            e(f"missing fields {missing}")
            continue
        if unknown:
            e(f"unknown fields {unknown} (add them to FIELDS and CATALOG.md first)")
        for f in ("title", "source", "when", "rule", "example"):
            if not isinstance(row[f], str) or not row[f].strip():
                e(f"{f} must be non-empty text")
        if type(row["revision"]) is not int or row["revision"] < 1:
            e("revision must be a whole number >= 1")
        if row["approval"] not in APPROVAL:
            e(f"approval must be one of {APPROVAL}")
        if row["implementation"] not in IMPLEMENTATION:
            e(f"implementation must be one of {IMPLEMENTATION}")
        if row["testing"] not in TESTING:
            e(f"testing must be one of {TESTING}")
        if row["owner"] not in OWNERS:
            e(f"owner {row['owner']!r} is not a known system (OWNERS in this script)")
        if not isinstance(row["milestone"], str) or not MILESTONE.match(row["milestone"]):
            e("milestone must be foundation, first-playable, later, or a ROADMAP id such as M3 or G3")
        if not isinstance(row["parameters"], dict):
            e("parameters must be an object (name: value)")
        for f in ("depends_on", "questions", "evidence", "changes"):
            if not isinstance(row[f], list) or not all(isinstance(x, str) and x.strip() for x in row[f]):
                e(f"{f} must be a list of non-empty text")
        if errors and errors[-1].startswith(key):
            continue
        # Revision history: one line per revision, the last naming the current revision.
        if not row["changes"] or not row["changes"][-1].startswith(f"r{row['revision']} "):
            e(f"the last changes line must start with 'r{row['revision']} ' (bump revision and log every edit)")
        # Delivery needs evidence: a file or test that implements or proves the rule, citing its id.
        if row["implementation"] != "none" and not row["evidence"]:
            e("implementation is not 'none' but evidence is empty (name the code that cites this id)")
        if row["testing"] != "none" and not row["evidence"]:
            e("testing is not 'none' but evidence is empty (name the test)")
        if row["approval"] == "proposed" and row["implementation"] != "none":
            e("a proposed rule must not be implemented before it is approved")
        for dep in row["depends_on"]:
            if dep == key:
                e("depends on itself")
            elif dep not in rules:
                e(f"depends on {dep}, which does not exist")
            elif rules[dep]["approval"] == "retired" and row["approval"] != "retired":
                e(f"depends on retired {dep}: revise this rule or retire it too")
    # Cycles make an order of implementation impossible.
    state = {}

    def visit(k, trail):
        if state.get(k) == 1:
            errors.append("dependency cycle: " + " -> ".join(trail + [k]))
            return
        if state.get(k) == 2 or k not in rules:
            return
        state[k] = 1
        for d in rules[k].get("depends_on", []) if isinstance(rules[k].get("depends_on"), list) else []:
            visit(d, trail + [k])
        state[k] = 2

    for k in rules:
        visit(k, [])
    return errors


def cell(text):
    return str(text).replace("|", "/").replace("\n", " ")


def index(rules):
    by_file = {}
    for row in rules.values():
        by_file.setdefault(row["_file"], []).append(row)
    count = lambda f, v: sum(1 for r in rules.values() if r[f] == v)
    out = ["# Rules index", "",
           "Generated by `python3 Tools/check-game-rules.py --write` from `Docs/rules/catalog/`. Do not edit by hand;",
           "edit the JSON and regenerate. Process: `CATALOG.md`.", "",
           f"{len(rules)} rules: " + ", ".join(f"{count('approval', a)} {a}" for a in APPROVAL) + ". "
           + f"Implemented: {count('implementation', 'done')} done, {count('implementation', 'partial')} partial. "
           + f"Tested: {count('testing', 'passing')} passing.", ""]
    for name in sorted(by_file):
        out += [f"## {name[:-5].upper()} (`catalog/{name}`)", "",
                "| ID | Rev | Title | Approval | Built | Tested | Milestone | Owner | Depends on |",
                "|---|---|---|---|---|---|---|---|---|"]
        for r in sorted(by_file[name], key=lambda r: r["id"]):
            out.append(f"| {r['id']} | {r['revision']} | {cell(r['title'])} | {r['approval']} | {r['implementation']} "
                       f"| {r['testing']} | {r['milestone']} | {r['owner']} | {', '.join(r['depends_on']) or '-'} |")
        out.append("")
    params = [(r["id"], k, v) for r in sorted(rules.values(), key=lambda r: r["id"]) for k, v in r["parameters"].items()]
    out += ["## Parameters (every tunable number, one place)", "", "| Rule | Name | Value |", "|---|---|---|"]
    out += [f"| {i} | {k} | {cell(json.dumps(v, ensure_ascii=False))} |" for i, k, v in params]
    out += ["", "## Open questions (for Ishaan)", ""]
    qs = [(r["id"], q) for r in sorted(rules.values(), key=lambda r: r["id"]) for q in r["questions"]]
    out += [f"- **{i}**: {q}" for i, q in qs] or ["- none"]
    return "\n".join(out) + "\n"


def main():
    rules, errors = load()
    errors += validate(rules) if rules else ["empty rule catalogue"]
    if errors:
        sys.exit("Rule catalogue FAILED:\n  " + "\n  ".join(errors))
    text = index(rules)
    if "--write" in sys.argv:
        INDEX.write_text(text, encoding="utf-8")
        print(f"{len(rules)} rules validated; index written to {INDEX.relative_to(ROOT)}")
    elif not INDEX.exists() or INDEX.read_text(encoding="utf-8") != text:
        sys.exit(f"{len(rules)} rules valid, but {INDEX.relative_to(ROOT)} is stale: run with --write")
    else:
        print(f"{len(rules)} rules validated; index current")
    # The game's copy of the parameters (Assets/Resources/RuleParameters.json, ARCH-013) must match the catalogue.
    params = ROOT / "Tools/rules-params.py"
    if params.exists():
        import subprocess
        r = subprocess.run([sys.executable, str(params), "--check"], capture_output=True, text=True)
        if r.returncode != 0:
            sys.exit(f"Game data is stale: {(r.stdout + r.stderr).strip()}\n  fix: python3 Tools/rules-params.py")
        print("game data matches the catalogue (RuleParameters.json)")


if __name__ == "__main__":
    main()
