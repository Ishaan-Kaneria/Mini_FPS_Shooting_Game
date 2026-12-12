#!/usr/bin/env python3
"""Claude Code PreToolUse hook: only the rules keeper session may change the game-rule foundation.

Why: Ishaan, 2026-12-12: "all sessions have to obey the rulebook, and the keeper session is the leader for changing or
editing the rules". A note in CLAUDE.md is advice; this makes it hold. Keepers are listed in .claude/rules-keeper.json
by Claude Code session id (a resumed or compacted session keeps its id).

Protected: Docs/rules/catalog/, Docs/rules/CATALOG.md, Docs/rules/RULES_INDEX.md, Tools/rules.py,
Tools/check-game-rules.py, this file, .claude/rules-keeper.json, and removing this hook from .claude/settings.json.
Any session may read the rules, run the checker, `rules.py show/impact`, and write requests to Docs/rules/REQUESTS.md.

Hand over (Ishaan only; type it with "!" so it runs outside Claude's tools):
  ! python3 Tools/hooks/guard-rules-keeper.py --add-keeper <session-id> "<session name>"
  ! python3 Tools/hooks/guard-rules-keeper.py --list
A session's id is the name of its transcript file in ~/.claude/projects/<project>/<id>.jsonl (or /status).
"""
import datetime
import json
import os
import re
import sys
from pathlib import Path

ROOT = Path(os.environ.get("CLAUDE_PROJECT_DIR") or Path(__file__).resolve().parents[2])
KEEPERS = ROOT / ".claude/rules-keeper.json"
PROTECTED = ("Docs/rules/catalog/", "Docs/rules/CATALOG.md", "Docs/rules/RULES_INDEX.md", "Tools/rules.py",
             "Tools/check-game-rules.py", "Tools/hooks/guard-rules-keeper.py", ".claude/rules-keeper.json")
HOOK_NAME = "guard-rules-keeper"


def keepers():
    try:
        return json.loads(KEEPERS.read_text())["keepers"]
    except (OSError, ValueError, KeyError):
        return []


def cli(args):
    if args[0] == "--list":
        for k in keepers():
            print(f"{k['session_id']}  {k['name']}  (since {k['since']})")
    elif args[0] == "--add-keeper" and len(args) >= 3:
        data = {"keepers": [k for k in keepers() if k["session_id"] != args[1]]}
        data["keepers"].append({"session_id": args[1], "name": " ".join(args[2:]),
                                "since": str(datetime.date.today())})
        KEEPERS.write_text(json.dumps(data, indent=2) + "\n")
        print(f"keeper added: {args[1]}")
    elif args[0] == "--remove-keeper" and len(args) == 2:
        KEEPERS.write_text(json.dumps({"keepers": [k for k in keepers() if k["session_id"] != args[1]]}, indent=2) + "\n")
        print(f"keeper removed: {args[1]}")
    else:
        sys.exit(__doc__)


def rel(path):
    try:
        return str(Path(path).resolve().relative_to(ROOT.resolve()))
    except (ValueError, OSError):
        return str(path)


def protected(path):
    p = rel(path)
    return any(p == x or p.startswith(x) for x in PROTECTED)


def violation(tool, inp):
    if tool in ("Edit", "Write", "MultiEdit", "NotebookEdit"):
        path = inp.get("file_path") or inp.get("notebook_path") or ""
        if protected(path):
            return f"{tool} of {rel(path)}"
        if rel(path) == ".claude/settings.json":
            before = inp.get("old_string", "") + "".join(e.get("old_string", "") for e in inp.get("edits", []))
            after = inp.get("new_string", "") + "".join(e.get("new_string", "") for e in inp.get("edits", []))
            if tool == "Write" and HOOK_NAME not in inp.get("content", ""):
                return "rewriting .claude/settings.json without the rules-keeper hook"
            if HOOK_NAME in before and HOOK_NAME not in after:
                return "removing the rules-keeper hook from .claude/settings.json"
        return None
    if tool == "Bash":
        cmd = inp.get("command", "") or ""
        if re.search(r"Tools/rules\.py\s+(approve|disable|retire|set|add)\b", cmd):
            return "changing a rule with Tools/rules.py"
        if "--add-keeper" in cmd or "--remove-keeper" in cmd:
            return "changing the keeper list"
        names = r"(Docs/rules/(catalog|CATALOG\.md|RULES_INDEX\.md)|Tools/rules\.py|check-game-rules\.py|guard-rules-keeper|rules-keeper\.json|catalog/[a-z]+\.json)"
        writes = r"(>|\btee\b|sed\s+-i|\brm\b|\bmv\b|\bcp\b|\btruncate\b|write_text|open\([^)]*['\"][wa]|git\s+(checkout|restore|rm|mv))"
        if re.search(names, cmd) and re.search(writes, cmd):
            return "a shell command that may write a protected rule file"
    return None


def main():
    if len(sys.argv) > 1:
        return cli(sys.argv[1:])
    try:
        data = json.load(sys.stdin)
    except Exception:
        return  # not our input: never block on a parsing problem
    what = violation(data.get("tool_name", ""), data.get("tool_input") or {})
    if not what or data.get("session_id") in {k["session_id"] for k in keepers()}:
        return
    names = ", ".join(k["name"] for k in keepers()) or "none set"
    print(json.dumps({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": "deny",
        "permissionDecisionReason": (
            f"Blocked: {what}. Only the rules keeper session ({names}) changes the game rules (CLAUDE.md "
            "'Foundation and authority'). Read them freely (Docs/rules/RULES_INDEX.md, rules.py show/impact). To ask "
            "for a change, append it to Docs/rules/REQUESTS.md (rule ID, the change, why) and tell Ishaan.")}}))


if __name__ == "__main__":
    main()
