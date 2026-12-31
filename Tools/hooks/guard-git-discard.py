#!/usr/bin/env python3
"""Claude Code PreToolUse hook (Bash): stops git commands that discard or overwrite uncommitted work until it is preserved.

Why: on 2026-12-06 a `git checkout -- ProjectSettings/EditorBuildSettings.asset` dropped the stream tiles' registration and
cost a day of failed walks (Docs/WORLD_ARCHITECTURE.md "Scene registration"). This tree also carries large uncommitted
groups that are his work in progress; one careless checkout, restore, reset or clean would erase them for good.

Blocked (anywhere in the command, after && ; | too):
  git checkout -- <path> / <ref> -- <path> / . / -f / --force     git restore (unless only --staged)
  git reset --hard / --merge / --keep                               git clean -f (any form)
  git stash drop / clear                                            git switch -f / --force / --discard-changes
  git checkout-index -f, git read-tree -u --reset

To go ahead deliberately: inspect (git status --short <paths>; git diff <paths>), preserve (copy the files, or
`git diff <paths> > Build/backups/<name>.patch`, or `git stash push -- <paths>` and keep the stash), then rerun the command
prefixed with FPSKIT_PRESERVED=<that backup path>. The backup must exist, and the user is still asked to confirm.
"""
import json, os, re, sys

try:
    cmd = json.load(sys.stdin).get("tool_input", {}).get("command", "") or ""
except Exception:
    sys.exit(0)   # not our input: never block on a parsing problem

# Heredoc bodies are data (a doc or script being written), not commands, unless the heredoc is fed to a shell.
def _strip_heredocs(text):
    rx = re.compile(r"(\S*)\s*<<-?\s*(['\"]?)(\w+)\2[^\n]*\n.*?\n\s*\3\b", re.S)
    return rx.sub(lambda m: m.group(0) if re.fullmatch(r"(ba|z|da)?sh", m.group(1) or "") else m.group(1), text)

cmd = _strip_heredocs(cmd)

GIT = r"\bgit(?:\s+-C\s+\S+|\s+-c\s+\S+)*\s+"
RULES = [
    (GIT + r"checkout\b[^;&|]*?(\s--(\s|$)|\s\.(\s|$)|\s-f\b|\s--force\b)", "git checkout over working-tree files"),
    (GIT + r"restore\b(?![^;&|]*--staged)[^;&|]*", "git restore of working-tree files"),
    (GIT + r"restore\b[^;&|]*--staged[^;&|]*--worktree", "git restore --worktree"),
    (GIT + r"reset\b[^;&|]*--(hard|merge|keep)\b", "git reset that rewrites the working tree"),
    (GIT + r"clean\b[^;&|]*\s-[a-zA-Z]*f", "git clean -f (deletes untracked files)"),
    (GIT + r"stash\s+(drop|clear)\b", "git stash drop/clear"),
    (GIT + r"switch\b[^;&|]*(\s-f\b|\s--force\b|--discard-changes)", "git switch discarding changes"),
    (GIT + r"checkout-index\b[^;&|]*(\s-f\b|--force)", "git checkout-index --force"),
    (GIT + r"read-tree\b[^;&|]*--reset", "git read-tree --reset"),
]
hit = next((why for rx, why in RULES if re.search(rx, cmd)), None)
if hit is None:
    sys.exit(0)

m = re.search(r"\bFPSKIT_PRESERVED=(\S+)", cmd)
root = os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()
if m:
    path = m.group(1).strip("'\"")
    full = path if os.path.isabs(path) else os.path.join(root, path)
    if os.path.exists(full) or re.fullmatch(r"stash@\{\d+\}", path):
        decision, reason = "ask", (f"{hit}: the affected work is said to be preserved at {path}. "
                                   "Confirm only if that backup holds everything this command will discard.")
    else:
        decision, reason = "deny", f"{hit}: FPSKIT_PRESERVED={path} does not exist. Preserve the files first."
else:
    decision, reason = "deny", (
        f"Blocked: {hit} discards or overwrites uncommitted work (project rule, CLAUDE.md 'Git safety'). First inspect "
        "the affected paths (git status --short <paths>; git diff --stat <paths>), then preserve them: copy the files or "
        "`git diff <paths> > Build/backups/<name>.patch` (untracked files: copy them), or `git stash push -- <paths>` and "
        "keep the stash. Then rerun prefixed with FPSKIT_PRESERVED=<backup path or stash@{n}>; the user confirms. "
        "If the work is someone else's uncommitted change, ask the user instead.")

print(json.dumps({"hookSpecificOutput": {"hookEventName": "PreToolUse",
                                         "permissionDecision": decision, "permissionDecisionReason": reason}}))
