#!/usr/bin/env python3
"""M1.25 pilot report: texture savings from the manifest (Android estimate, from the audit's per-texture figures),
derived meshes, and the before/after benchmark and resident census side by side.
Writes Build/AssetOptimization/REPORT.md.  usage: Tools/opt-report.py [before-tag] [after-tag]"""
import csv, json, os, re, sys, collections
B = sys.argv[1] if len(sys.argv) > 1 else "before"
A = sys.argv[2] if len(sys.argv) > 2 else "after"
root = "Build/AssetOptimization"
out = []
tex = {r["path"]: r for r in csv.DictReader(open("Build/AssetCost/textures.csv"))}
man = json.load(open("Docs/optimisation/pilot_manifest.json")) if os.path.exists("Docs/optimisation/pilot_manifest.json") else {"textures": [], "derived": []}
bpp = lambda f: 8 if "4x4" in f else 5.12 if "5x5" in f else 3.56 if "6x6" in f else 2 if "8x8" in f else 32 if "RGBA32" in f else 8
kinds = collections.defaultdict(lambda: [0, 0, 0, 0])   # count, before, after, in build
for c in man["textures"]:
    if c["platform"] != "Android": continue
    r = tex.get(c["path"])
    if not r: continue
    before = int(r["Android_bytes"]); w, h = int(r["Android_w"]), int(r["Android_h"]); m = max(w, h)
    scale = min(1.0, c["newMax"] / m) if m else 1.0
    nw, nh = max(1, round(w * scale)), max(1, round(h * scale))
    fmt = c["newFormat"] if c["newFormat"] != "Automatic" else r["Android_format"]
    after = int(nw * nh * bpp(fmt) / 8 * (4 / 3 if r["mips"] == "True" else 1))
    k = kinds[c["kind"].split(" (")[0]]
    k[0] += 1; k[1] += before; k[2] += after; k[3] += r["in_build"] == "True"
out.append("# M1.25 pilot report\n")
out.append("## Textures (Android, estimated from import settings; resident memory is measured below)\n")
out.append("| kind | textures | in a build | before MB | after MB | saved |\n|---|---|---|---|---|---|")
tb = ta = 0
for k, (n, b, a, ib) in sorted(kinds.items(), key=lambda x: -x[1][1]):
    out.append(f"| {k} | {n} | {ib} | {b/2**20:.1f} | {a/2**20:.1f} | {(b-a)/2**20:.1f} MB ({(1-a/b)*100 if b else 0:.0f}%) |"); tb += b; ta += a
out.append(f"| **all pilot textures** | {sum(v[0] for v in kinds.values())} | | **{tb/2**20:.1f}** | **{ta/2**20:.1f}** | **{(tb-ta)/2**20:.1f} MB** |\n")
allb = sum(int(r["Android_bytes"]) for r in tex.values() if r["in_build"] == "True")
out.append(f"Whole Android build estimate: {allb/2**20:.0f} MB before; the pilot set alone brings it to about {(allb-(tb-ta))/2**20:.0f} MB.\n")
if man.get("derived"):
    out.append("## Derived meshes (sources untouched)\n\n| source | triangles | derived | collision | how |\n|---|---|---|---|---|")
    for d in man["derived"]:
        out.append(f"| `{d['sourceMesh']}` | {d['sourceTris']:,} | {d['derivedTris']:,} (+{d['lodLevels']} LOD levels) | {d['collisionTris'] or '-'} | {d['how']} |")
    out.append("")
def walk(path):
    if not os.path.exists(path): return None
    s = open(path).read(); g = {}
    def f(rx, key, cast=float):
        m = re.search(rx, s); g[key] = cast(m.group(1)) if m else None
    f(r"avg ([\d.]+) fps", "avg"); f(r"1% low ([\d.]+) fps", "low1"); f(r"worst frame ([\d.]+) ms", "worst")
    f(r"frame time p50 ([\d.]+)", "p50"); f(r"p95 ([\d.]+)", "p95"); f(r"p99 ([\d.]+) ms", "p99")
    f(r"batches ([\d.kM]+)", "batches", str); f(r"triangles ([\d.kM]+)", "tris", str); f(r"garbage collections: (\d+)", "gc", int)
    f(r"process resident (\d+) kB", "rss", lambda x: int(x) / 1024); f(r"peak (\d+) kB", "peak", lambda x: int(x) / 1024)
    f(r"resident now: textures \d+ = ([\d.]+) MB", "texMB"); f(r"meshes \d+ = ([\d.]+) MB", "meshMB")
    f(r"scene load ([\d.]+) s", "load"); f(r"ground ready ([\d.]+) s", "ground"); f(r"longest ([\d.]+) s", "tileMax")
    f(r"cpu package max (\d+) C", "cpu", int); f(r"on (mains|BATTERY)$", "power", str)
    g["refused"] = "refused" in s[:80]
    return g
out.append("## Benchmark: same build settings, route, tier (Medium), resolution (1920x1080), Vulkan, on mains\n")
cols = ["avg", "low1", "p50", "p95", "p99", "worst", "batches", "tris", "gc", "texMB", "meshMB", "rss", "peak", "load", "ground", "tileMax", "cpu"]
names = ["avg fps", "1% low", "p50 ms", "p95 ms", "p99 ms", "longest ms", "batches", "triangles", "GCs", "textures MB", "meshes MB", "process MB", "peak MB", "scene load s", "ground s", "tile load max s", "cpu max C"]
out.append("| run | " + " | ".join(names) + " |\n|" + "---|" * (len(names) + 1))
for tag in (B, A):
    for run in ("whole-iso", "whole-int", "stream-iso", "stream-int"):
        g = walk(f"{root}/bench/{tag}/{run}.txt")
        if not g: continue
        out.append(f"| {tag} {run} | " + " | ".join("-" if g.get(c) is None else (f"{g[c]:.1f}" if isinstance(g[c], float) else str(g[c])) for c in cols) + " |")
out.append("\n(whole = Desert Outpost as one scene; stream = the 2 x 2 patch's base + tiles; iso = population and autosave off; int = both on.)\n")
out.append("## Resident census (player build): what is actually loaded\n")
for tag in (B, A):
    for run in ("res-whole", "res-stream"):
        p = f"{root}/bench/{tag}/{run}/summary.txt"
        if os.path.exists(p): out.append(f"**{tag} {run}**\n```\n{open(p).read().strip()}\n```")
open(f"{root}/REPORT.md", "w").write("\n".join(out) + "\n")
print("\n".join(out))

# ---- what is resident at each moment, by source group (texture names matched to the audit's file names)
stem = collections.defaultdict(list)
for p, r in tex.items(): stem[os.path.splitext(os.path.basename(p))[0]].append(r)
def group_of(name):
    rs = stem.get(name)
    return rs[0]["group"] if rs and len(rs) == 1 else ("several: " + ",".join(sorted({x['group'] for x in rs}))[:40] if rs else "runtime/built-in")
extra = ["\n## Resident textures by source, per moment (player build)\n"]
for tag in (B, A):
    d = f"{root}/bench/{tag}/res-whole"
    if not os.path.isdir(d): continue
    for phase in ("menu", "enter", "gameplay", "menu-return"):
        p = f"{d}/{phase}.csv"
        if not os.path.exists(p): continue
        rows = [r for r in csv.DictReader(open(p)) if r["kind"] == "texture"]
        by = collections.Counter()
        for r in rows: by[group_of(r["name"])] += int(r["bytes"])
        tot = sum(by.values())
        extra.append(f"**{tag} / {phase}**: {len(rows)} textures, {tot/2**20:.0f} MB resident. Largest sources: " +
                     ", ".join(f"{k} {v/2**20:.0f} MB" for k, v in by.most_common(8)))
        if phase == "menu":
            top = sorted(rows, key=lambda r: -int(r["bytes"]))[:20]
            extra.append("  Largest at the menu: " + "; ".join(f"{r['name']} {int(r['bytes'])/2**20:.1f} MB ({group_of(r['name'])})" for r in top))
open(f"{root}/REPORT.md", "a").write("\n".join(extra) + "\n")
print("\n".join(extra))
