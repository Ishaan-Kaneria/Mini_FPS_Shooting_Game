"""Checks Tools/hooks/guard-rules-keeper.py: reads allowed for every session, writes denied except for the keeper."""
import json, subprocess, sys
from pathlib import Path
H = str(Path(__file__).with_name("guard-rules-keeper.py"))
KEEP = json.loads((Path(__file__).resolve().parents[2] / ".claude/rules-keeper.json").read_text())["keepers"][0]["session_id"]
def run(tool, inp, sid="other-session"):
    r = subprocess.run([sys.executable, H], input=json.dumps({"session_id": sid, "tool_name": tool, "tool_input": inp}),
                       capture_output=True, text=True)
    assert r.returncode == 0, r.stderr
    return "deny" if '"deny"' in r.stdout else "allow"
B = lambda c: ("Bash", {"command": c})
cases = [
 # allowed reads
 ("allow", B("python3 Tools/check-game-rules.py 2>&1 | tail -5")),
 ("allow", B("python3 Tools/check-game-rules.py > /tmp/out.txt 2>&1")),
 ("allow", B("python3 Tools/check-game-rules.py >/dev/null 2>&1; echo $?")),
 ("allow", B("python3 Tools/rules.py show LAW-006")),
 ("allow", B("python3 Tools/rules.py impact TIME-001 2>&1")),
 ("allow", B("cat Docs/rules/RULES_INDEX.md | grep LAW")),
 ("allow", B("grep -rn WORLD-004 Docs/rules/catalog/ > /tmp/hits.txt")),
 ("allow", B("cp Docs/rules/RULES_INDEX.md /tmp/copy.md")),
 ("allow", B("git diff Docs/rules/catalog/law.json")),
 ("allow", B("git log --oneline -- Docs/rules/catalog/")),
 ("allow", B("python3 Tools/hooks/guard-rules-keeper.py --list")),
 ("allow", B("echo 'request' >> Docs/rules/REQUESTS.md")),
 ("allow", B("ls Docs/rules/catalog && echo ok")),
 ("allow", B("git status --short")),
 ("allow", ("Edit", {"file_path": "Docs/rules/REQUESTS.md", "old_string": "a", "new_string": "b"})),
 ("allow", ("Write", {"file_path": "Assets/Scripts/Runtime/Foo.cs", "content": "x"})),
 ("allow", ("Edit", {"file_path": ".claude/settings.json", "old_string": "x", "new_string": "y"})),
 # denied writes
 ("deny", B("python3 Tools/check-game-rules.py --write")),
 ("deny", B("python3 Tools/rules.py set LAW-006 title=x -m why")),
 ("deny", B("python3 Tools/rules.py approve LAW-006 -m why")),
 ("deny", B("echo x > Docs/rules/catalog/law.json")),
 ("deny", B("echo x >> Docs/rules/RULES_INDEX.md")),
 ("deny", B("echo x 2>&1 > Docs/rules/CATALOG.md")),
 ("deny", B("sed -i 's/a/b/' Docs/rules/catalog/law.json")),
 ("deny", B("perl -pi -e 's/a/b/' Docs/rules/catalog/law.json")),
 ("deny", B("rm Docs/rules/catalog/law.json")),
 ("deny", B("mv Docs/rules/catalog/law.json /tmp/")),
 ("deny", B("cp /tmp/x.json Docs/rules/catalog/law.json")),
 ("deny", B("echo x | tee Docs/rules/catalog/law.json")),
 ("deny", B("git checkout -- Docs/rules/catalog/law.json")),
 ("deny", B("git restore Docs/rules/RULES_INDEX.md")),
 ("deny", B("python3 -c \"open('Docs/rules/catalog/law.json','w').write('x')\"")),
 ("deny", B("python3 -c \"from pathlib import Path; Path('Tools/rules.py').write_text('')\"")),
 ("deny", B("python3 Tools/hooks/guard-rules-keeper.py --add-keeper abc me")),
 ("deny", B("echo '{}' > .claude/rules-keeper.json")),
 ("deny", B("FOO=1 sed -i s/a/b/ Tools/check-game-rules.py")),
 ("deny", ("Edit", {"file_path": "Docs/rules/catalog/law.json", "old_string": "a", "new_string": "b"})),
 ("deny", ("Write", {"file_path": "Tools/hooks/guard-rules-keeper.py", "content": ""})),
 ("deny", ("Edit", {"file_path": ".claude/settings.json", "old_string": "guard-rules-keeper.py", "new_string": ""})),
 ("deny", ("Write", {"file_path": ".claude/settings.json", "content": "{}"})),
]
bad = 0
for want, (tool, inp) in cases:
    got = run(tool, inp)
    if got != want:
        bad += 1; print("WRONG", want, got, inp)
# keeper may do anything
for want, (tool, inp) in cases:
    if run(tool, inp, KEEP) != "allow":
        bad += 1; print("KEEPER BLOCKED", inp)
# garbage input never blocks
r = subprocess.run([sys.executable, H], input="not json", capture_output=True, text=True)
if r.returncode or r.stdout: bad += 1; print("garbage", r)
print(f"{len(cases)} cases x 2 sessions + garbage: {'all correct' if not bad else str(bad)+' wrong'}")
sys.exit(1 if bad else 0)
