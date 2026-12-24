"""Checks publish_lib with stand-in jobs (no Blender). Run: python3 -I BuildingApproval/KesarGamingClub_v1/tools/test_publish.py
Each case works in a fresh temporary copy named KesarGamingClub_v1; the real folder is never written."""
import json, os, signal, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import publish_lib as P

RESULTS = []
def check(name, ok):
    RESULTS.append(ok); print(("PASS " if ok else "FAIL ") + name)

def fresh():
    d = os.path.join(tempfile.mkdtemp(), "KesarGamingClub_v1")
    os.makedirs(os.path.join(d, "Export")); os.makedirs(os.path.join(d, "Renders"))
    with open(os.path.join(d, "Export", "VAW1_A.fbx"), "w") as f: f.write("good-old")       # last good output
    return d

def read(d, rel):
    with open(os.path.join(d, rel)) as f: return f.read()

def stage(job, files):
    for rel, text in files.items():
        with open(job.path(rel), "w") as f: f.write(text)

NEW = {"Export/VAW1_A.fbx": "new-A", "Export/VAW1_B.fbx": "new-B", "Renders/front.jpg": "img", "stats.json": "{}"}

# P1 validation failed
d = fresh(); j = P.Job(d, "job1"); stage(j, NEW); ok = j.publish(["LOD0 over cap"]); j.discard()
check("P1 validation failed: nothing published, last good file intact",
      not ok and read(d, "Export/VAW1_A.fbx") == "good-old" and not os.path.exists(os.path.join(d, "Export/VAW1_B.fbx"))
      and not os.path.exists(os.path.join(d, "PUBLISHED.json")))

# P2 a step failed after a passing validation
d = fresh(); j = P.Job(d, "job2"); stage(j, NEW); ok = j.publish([], steps_ok=False)
check("P2 a step failed: nothing published", not ok and read(d, "Export/VAW1_A.fbx") == "good-old")

# P3 stale .part files and a stale staging folder from earlier runs
d = fresh()
with open(os.path.join(d, "Export", "VAW1_C.part.fbx"), "w") as f: f.write("stale-part")
os.makedirs(os.path.join(d, P.STAGING, "old-job", "Export"))
with open(os.path.join(d, P.STAGING, "old-job", "Export", "VAW1_D.fbx"), "w") as f: f.write("stale-staged")
j = P.Job(d, "job3"); stage(j, {"Export/VAW1_A.fbx": "new-A"}); ok = j.publish([])
check("P3 stale .part and stale staging never published",
      ok and not os.path.exists(os.path.join(d, "Export/VAW1_C.fbx")) and not os.path.exists(os.path.join(d, "Export/VAW1_D.fbx"))
      and not os.path.exists(os.path.join(d, P.STAGING, "old-job")) and any("stale staging old-job" in n for n in j.notes))

# P4 success publishes exactly this job's files, recorded with hashes
d = fresh(); j = P.Job(d, "job4"); stage(j, NEW); ok = j.publish([])
rec = json.load(open(os.path.join(d, "PUBLISHED.json")))
check("P4 passed job: its files published, PUBLISHED.json lists exactly them with SHA-256",
      ok and read(d, "Export/VAW1_A.fbx") == "new-A" and set(rec["files"]) == set(NEW) and rec["job"] == "job4"
      and all(P._sha(os.path.join(d, r)) == h for r, h in rec["files"].items())
      and not os.path.exists(os.path.join(d, P.STAGING, "job4")))

# P5 a missing staged file blocks publication
d = fresh(); j = P.Job(d, "job5"); stage(j, NEW); os.remove(os.path.join(j.root, "Renders/front.jpg")); ok = j.publish([])
check("P5 a staged file missing: nothing published", not ok and read(d, "Export/VAW1_A.fbx") == "good-old")

# P6 publication killed after its first file (a child process dies with SIGKILL), then the next job repairs it
CHILD = r'''
import os, signal, sys
sys.path.insert(0, sys.argv[1]); import publish_lib as P
real = os.replace; moved = [0]
def dying(a, b):
    real(a, b)
    if "/.staging/" in a:
        moved[0] += 1
        if moved[0] == 1: os.kill(os.getpid(), signal.SIGKILL)
os.replace = dying
j = P.Job(sys.argv[2], "job6")
for rel, text in {"Export/VAW1_A.fbx": "half-A", "Export/VAW1_B.fbx": "half-B"}.items():
    open(j.path(rel), "w").write(text)
j.publish([])
'''
d = fresh(); r = subprocess.run([sys.executable, "-I", "-c", CHILD, HERE, d])
interrupted = os.path.exists(os.path.join(d, "PUBLISHING.json")) and not os.path.exists(os.path.join(d, "PUBLISHED.json"))
j = P.Job(d, "job7"); noted = any("interrupted" in n for n in j.notes)
stage(j, {"Export/VAW1_A.fbx": "new-A", "Export/VAW1_B.fbx": "new-B"}); ok = j.publish([])
check("P6 publication killed midway: marked interrupted, next job notes it, discards it and republishes cleanly",
      r.returncode == -signal.SIGKILL and interrupted and noted and ok and read(d, "Export/VAW1_B.fbx") == "new-B"
      and not os.path.exists(os.path.join(d, "PUBLISHING.json")) and not os.path.exists(os.path.join(d, P.STAGING, "job6")))

# P7 job killed before publishing (launcher stop): finals untouched; its staging discarded by the next job
KILLED = r'''
import os, signal, sys
sys.path.insert(0, sys.argv[1]); import publish_lib as P
j = P.Job(sys.argv[2], "job8"); open(j.path("Export/VAW1_A.fbx"), "w").write("unfinished")
os.kill(os.getpid(), signal.SIGTERM)
'''
d = fresh(); subprocess.run([sys.executable, "-I", "-c", KILLED, HERE, d])
untouched = read(d, "Export/VAW1_A.fbx") == "good-old"
j = P.Job(d, "job9")
check("P7 job stopped before publishing: last good file intact, its staging discarded next time",
      untouched and not os.path.exists(os.path.join(d, P.STAGING, "job8")))

print(f"{sum(RESULTS)} passed, {len(RESULTS) - sum(RESULTS)} failed")
sys.exit(0 if all(RESULTS) else 1)
