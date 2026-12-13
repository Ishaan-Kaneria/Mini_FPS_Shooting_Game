#!/usr/bin/env python3
"""Claude Code PreToolUse hook: only the rules keeper session may change the game-rule foundation.

Why: Ishaan, 2026-12-12: "all sessions have to obey the rulebook, and the keeper session is the leader for changing or
editing the rules". A note in CLAUDE.md is advice; this makes it hold. Keepers are listed in .claude/rules-keeper.json
by Claude Code session id (a resumed or compacted session keeps its id).

Protected: Docs/rules/catalog/, Docs/rules/CATALOG.md, Docs/rules/RULES_INDEX.md, Tools/rules.py,
Tools/check-game-rules.py, this file, .claude/rules-keeper.json, and removing this hook from .claude/settings.json.
Any session may read the rules, run the checker, `rules.py show/impact`, and write requests to Docs/rules/REQUESTS.md.
Shell commands are judged by what they would write (redirect targets, tee, sed/perl -i, rm, mv, cp destination,
git checkout/restore, script writes), not by the names they mention: `check-game-rules.py 2>&1 | tail` is a read.
Test: python3 Tools/hooks/test_guard_rules_keeper.py

Hand over (Ishaan only; type it with "!" so it runs outside Claude's tools):
  ! python3 Tools/hooks/guard-rules-keeper.py --add-keeper <session-id> "<session name>"
  ! python3 Tools/hooks/guard-rules-keeper.py --list
A session's id is the name of its transcript file in ~/.claude/projects/<project>/<id>.jsonl (or /status).
"""
import datetime
import json
import os
import re
import shlex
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
        return bash_violation(inp.get("command", "") or "")
    return None


# Shell checks. A command is judged by what it would WRITE, not by which names it mentions: reading the rules,
# running the checker and piping its output (`... 2>&1 | tail`) are allowed for every session.
NAMES = re.compile(r"(Docs/rules/(catalog\b|CATALOG\.md|RULES_INDEX\.md)|Tools/rules\.py|check-game-rules\.py|"
                   r"guard-rules-keeper|rules-keeper\.json|catalog/[a-z]+\.json)")
EDIT_IN_PLACE = re.compile(r"^(sed|perl|ruby)$")
ANY_ARG_WRITES = {"rm", "rmdir", "truncate", "touch", "chmod", "chown", "ln", "unlink", "shred", "dd"}
DEST_WRITES = {"cp", "install", "rsync"}  # the last argument is written; the sources are only read
GIT_WRITES = {"checkout", "restore", "rm", "mv", "reset", "stash", "apply", "am", "clean"}
SCRIPT_WRITES = re.compile(r"write_text|write_bytes|\.write\(|open\([^)]*['\"][wax+]|os\.(remove|unlink|rename|replace)|"
                           r"shutil\.|json\.dump\(|Path\([^)]*\)\.(unlink|rename|replace)")


def segments(cmd):
    """Split a command line into simple commands (on ;, &&, ||, |, newlines), keeping redirects attached."""
    return [s for s in re.split(r"&&|\|\||;|\||\n", cmd) if s.strip()]


def words(seg):
    try:
        return shlex.split(seg, comments=True)
    except ValueError:  # unbalanced quotes: fall back to plain splitting rather than guessing
        return seg.split()


def bash_violation(cmd):
    if re.search(r"Tools/rules\.py['\"]?\s+(approve|disable|retire|set|add)\b", cmd):
        return "changing a rule with Tools/rules.py"
    if "--add-keeper" in cmd or "--remove-keeper" in cmd:
        return "changing the keeper list"
    if not NAMES.search(cmd):
        return None  # fast path: nothing protected is named
    if re.search(r"check-game-rules\.py[^;&|\n]*--write", cmd):
        return "regenerating the rules index (check-game-rules.py --write)"
    if SCRIPT_WRITES.search(cmd):
        return "a script that may write a protected rule file"
    for seg in segments(cmd):
        # Redirects: `> file`, `>> file`, `&> file`; `2>&1` and `>&2` duplicate a stream and write nothing.
        for target in re.findall(r">>?\s*([^\s&|;<>][^\s;|<>]*)", seg):
            if NAMES.search(target.strip("'\"")):
                return f"redirecting output into {target}"
        w = words(seg)
        while w and re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", w[0]):  # leading VAR=value assignments
            w = w[1:]
        if w and w[0] in ("sudo", "env", "command", "nohup", "time"):
            w = w[1:]
        if not w:
            continue
        prog, args = os.path.basename(w[0]), [a for a in w[1:] if not a.startswith(">")]
        hit = [a for a in args if NAMES.search(a)]
        if not hit:
            continue
        if prog == "tee" or prog in ANY_ARG_WRITES:
            return f"{prog} on {hit[0]}"
        if EDIT_IN_PLACE.match(prog) and any(a.startswith("--in-place") or (re.match(r"^-[A-Za-z]+$", a) and "i" in a) for a in args):
            return f"{prog} -i on {hit[0]}"
        if prog == "mv":
            return f"mv of {hit[0]}"  # moving removes the source as well as writing the destination
        if prog in DEST_WRITES and args and NAMES.search(args[-1]):
            return f"{prog} into {args[-1]}"
        if prog == "git" and len(args) > 0 and args[0] in GIT_WRITES:
            return f"git {args[0]} on {hit[0]}"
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
