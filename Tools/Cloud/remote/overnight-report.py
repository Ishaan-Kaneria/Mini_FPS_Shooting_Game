#!/usr/bin/env python3
"""Runs on the Studio. Reports for Tools/Cloud/remote/overnight.sh.

  overnight-report.py builds <root> <cold job> <warm job>   cold vs warm build comparison (markdown)
  overnight-report.py final <root> <queue id>               the consolidated morning report (markdown)

Reads only job folders, Unity logs, JSON build reports and the tools' own report files; never the whole log into the
report. Facts only: interpretation is left to the next session.
"""
import csv, glob, json, os, re, sys


def read(p, default=""):
    try:
        with open(p, errors="replace") as f:
            return f.read()
    except OSError:
        return default


def job_usage(root, job):
    rows = list(csv.DictReader(open(os.path.join(root, "Jobs", job, "usage.csv")))) if os.path.exists(os.path.join(root, "Jobs", job, "usage.csv")) else []
    def col(*names):
        for n in names:
            if rows and n in rows[0]:
                return [float(r[n] or 0) for r in rows]
        return []
    ours, vm = col("our_cpu_pct"), col("vm_cpu_busy_pct", "cpu_busy_pct")
    mem, rss = col("container_anon_mb", "container_mb"), col("job_rss_mb")
    io = read(os.path.join(root, "Jobs", job, "io_start")).split() + read(os.path.join(root, "Jobs", job, "io_end")).split()
    rd = wr = None
    if len(io) == 4:
        rd, wr = (int(io[2]) - int(io[0])) / 2**30, (int(io[3]) - int(io[1])) / 2**30
    avg = lambda v: sum(v) / len(v) if v else 0
    return dict(our_avg=avg(ours), our_peak=max(ours or [0]), vm_avg=avg(vm), mem_peak=max(mem or [0]),
                mem_kind="anon" if rows and "container_anon_mb" in rows[0] else "incl. file cache",
                rss_peak=max(rss or [0]), read_gb=rd, write_gb=wr, samples=len(rows))


def log_metrics(root, job):
    logs = sorted(glob.glob(os.path.join(root, "Logs", job + "-*.log")))
    text = "".join(read(p) for p in logs)
    m = {}
    m["shader_programs"] = len(re.findall(r'Compiling shader "', text))
    stripped = [int(x) for x in re.findall(r"After scriptable stripping:\s+(\d+)", text)]
    m["variants_after_stripping"] = sum(stripped)
    # One line per compiled pass: "Pass X (vp, vulkan) finished in S seconds. Local cache hits N (...), remote cache hits M
    # (...), compiled K variants (T s CPU time)".
    secs = hits = compiled = cpu = 0.0
    for mm in re.finditer(r"Pass .* finished in ([\d.]+) seconds\. Local cache hits (\d+).*?compiled (\d+) variants?(?: \(([\d.]+)s CPU time\))?", text):
        secs += float(mm.group(1)); hits += int(mm.group(2)); compiled += int(mm.group(3)); cpu += float(mm.group(4) or 0)
    m["shader_compile_s"], m["variants_compiled"], m["variants_cache_hits"], m["shader_cpu_s"] = secs, int(compiled), int(hits), cpu
    m["shader_cache_lines"] = len(re.findall(r"(?i)shader.*cache|cache.*shader", text))
    refresh = [float(x) for x in re.findall(r"Asset Pipeline Refresh \(id=[^)]*\): Total: ([\d.]+) seconds", text)]
    m["asset_refresh_s"] = sum(refresh)
    tundra = [float(x) for x in re.findall(r"Tundra build success \(([\d.]+) seconds\)", text)]
    m["script_compile_s"] = sum(tundra)
    m["imports"] = len(re.findall(r"Start importing ", text))
    return m


def build_report(root, job):
    return json.loads(read(os.path.join(root, "Reports", job + ".json"), "{}") or "{}")


def job_seconds(root, job):
    s, e = read(os.path.join(root, "Jobs", job, "started")).strip(), read(os.path.join(root, "Jobs", job, "ended")).strip()
    return int(e) - int(s) if s and e else None


def builds(root, cold, warm):
    out = ["## Cold vs warm Linux menu build (Studio, 4 vCPU)", "",
           "| | cold | warm |", "|---|---|---|"]
    data = {}
    for k, j in (("cold", cold), ("warm", warm)):
        data[k] = dict(job=j, wall=job_seconds(root, j), rep=build_report(root, j), log=log_metrics(root, j), use=job_usage(root, j))
    def row(label, f):
        out.append(f"| {label} | {f(data['cold'])} | {f(data['warm'])} |")
    fmt = lambda v, u="": "n/a" if v is None else (f"{v:.0f}{u}" if isinstance(v, float) else f"{v}{u}")
    row("job", lambda d: d["job"])
    row("result", lambda d: d["rep"].get("result", "?"))
    row("wall time (Unity start to exit)", lambda d: fmt(d["wall"], " s"))
    row("BuildPipeline time", lambda d: fmt(d["rep"].get("seconds"), " s"))
    row("asset refresh (import) time", lambda d: fmt(d["log"]["asset_refresh_s"], " s"))
    row("script compilation (Tundra)", lambda d: fmt(d["log"]["script_compile_s"], " s"))
    row("shader programs compiled", lambda d: d["log"]["shader_programs"])
    row("shader variants after stripping", lambda d: d["log"]["variants_after_stripping"])
    row("variants compiled / taken from the local cache", lambda d: f"{d['log']['variants_compiled']} / {d['log']['variants_cache_hits']}")
    row("shader compile: pass wall time summed / CPU time", lambda d: f"{d['log']['shader_compile_s']:.0f} s / {d['log']['shader_cpu_s']:.0f} s")
    row("player size", lambda d: fmt((d["rep"].get("folderBytes") or 0) / 2**20, " MB"))
    row("our CPU avg / peak (% of 4)", lambda d: f"{d['use']['our_avg']:.0f} / {d['use']['our_peak']:.0f}")
    row("whole-VM CPU avg %", lambda d: f"{d['use']['vm_avg']:.0f}")
    row("memory peak", lambda d: f"{d['use']['mem_peak']:.0f} MB ({d['use']['mem_kind']}), Unity tree {d['use']['rss_peak']:.0f} MB")
    row("disk read / written", lambda d: "n/a" if d["use"]["read_gb"] is None else f"{d['use']['read_gb']:.2f} / {d['use']['write_gb']:.2f} GB")
    out.append("")
    for k in ("cold", "warm"):
        st = data[k]["rep"].get("slowestSteps") or []
        if st:
            out.append(f"{k} slowest build steps: " + "; ".join(f"{s['name']} {s['seconds']:.0f} s" for s in st[:5]))
    c, w = data["cold"]["log"], data["warm"]["log"]
    if c["variants_compiled"]:
        out.append(f"\nShader cache reuse: the cold build compiled {c['variants_compiled']} variants; the warm build compiled "
                   f"{w['variants_compiled']} and took {w['variants_cache_hits']} from the local cache "
                   f"(shader programs requested: {w['shader_programs']}; 0 means the build reused the built shader data outright).")
    return "\n".join(out) + "\n"


def final(root, qid):
    q = os.path.join(root, "Jobs", qid)
    tasks = {}
    order = []
    for r in csv.DictReader(open(os.path.join(q, "tasks.tsv")), delimiter="\t"):
        if r["task"] not in tasks: order.append(r["task"])
        tasks[r["task"]] = r
    out = [f"# Overnight report {qid}", "",
           "Studio: free 4 vCPU CPU-only machine. **No number here is a game frame rate**: CPU-only timings say nothing about Android "
           "or integrated-graphics performance. Detailed logs: `~/FPSKitCloud/Jobs/<job>/`, `~/FPSKitCloud/Logs/<job>-<n>.log`.", "",
           "**Summary: " + ", ".join(f"{sum(1 for t in order if tasks[t]['status'] == k)} {k}" for k in ("passed", "failed", "skipped")) +
           f" task groups of {len(order)}.** A failed group may hold passed checks (see Checks).", "",
           "## Tasks", "", "| task | result | minutes | note |", "|---|---|---|---|"]
    for t in order:
        r = tasks[t]
        mins = f"{(int(r['end']) - int(r['start'])) / 60:.1f}" if r["end"] and r["start"] else ""
        out.append(f"| {t} | **{r['status']}** | {mins} | {r['note'][:140].replace('|', '/')} |")
    # Per check, from the job's steps file
    out += ["", "## Checks (one Unity process each)", ""]
    for t in order:
        jf = os.path.join(q, "job_" + t)
        job = read(jf).strip()
        steps = read(os.path.join(root, "Jobs", job, "steps")) if job else ""
        if steps and t not in ("warm-build", "android-build"):
            out.append(f"**{t}** ({job})")
            for line in steps.strip().splitlines():
                n, m, code, cls, secs, att = (line.split("|") + [""] * 6)[:6]
                out.append(f"- {m.replace('FPSKit.EditorTools.FPSKitBatch.', '')}: {cls} ({code}, {secs})")
            errs = []
            for lp in sorted(glob.glob(os.path.join(root, "Logs", job + "-*.log"))):
                for line in read(lp).splitlines():
                    if re.search(r"error CS\d+|\[FPSKitBatch\] FAILED|FAIL[: ]|Exception:", line):
                        errs.append(f"{os.path.basename(lp)}: {line.strip()[:200]}")
            if errs:
                out.append("  first failure lines:")
                out += [f"  - `{e}`" for e in errs[:8]]
    b = read(os.path.join(q, "builds.md"))
    if b: out += ["", b]
    for name, path, n in (("Asset cost audit (read-only, estimates from import settings)", os.path.join(root, "Project/Build/AssetCost/summary.md"), 70),):
        txt = read(path)
        if txt: out += ["", f"## {name}", "", "\n".join(txt.splitlines()[:n]), f"\n(full: `{path}`)"]
    for p in sorted(glob.glob(os.path.join(root, "Project/Build/StreamTest/*.txt"))):
        if os.path.getmtime(p) < os.path.getmtime(os.path.join(q, "tasks.tsv")) - 86400: continue
        lines = read(p).splitlines()
        keep = [l for l in lines if re.search(r"PASS|FAIL|longest|peak|hitch|missing|seam|duplicate|ground|reload|shift|error", l, re.I)]
        out += ["", f"## {os.path.basename(p)}", "", "```", *keep[:30], "```", f"(full: `{p}`)"]
    m15 = read(os.path.join(q, "m15-errors.txt"))
    out += ["", "## M1.5 network drafts (compile-only; no network test is integrated yet)", "",
            read(os.path.join(q, "m15-compile.out")).strip().splitlines()[-1:] and read(os.path.join(q, "m15-compile.out")).strip().splitlines()[-1] or "not run",
            ("```\n" + m15 + "```") if m15.strip() else ""]
    out += ["", "## Android", "", read(os.path.join(q, "android-install.out")).strip()[-800:] or "not run"]
    out += ["", "## Not run (and why)", "",
            "- Screenshots, before/after comparison shots, the M1.25 optimisation pilot (`OptPilotRun` needs a GPU for its shots), light baking, "
            "FPS / frame-time / GPU / resident-memory player benchmarks, Android device tests: graphics or device needed.",
            "- M1.5 two-player process tests, enemy sync, reward duplication: the network test is drafted, not integrated (compile-only above).",
            "- Property and job persistence: not implemented yet.",
            "", "## Retrieve", "",
            "```", f"ssh <studio> 'cat ~/FPSKitCloud/Reports/{qid}.md'",
            f"Tools/Cloud/cloud-fetch.sh <job id>        # a job's build, report, logs -> Build/Cloud/<job>/",
            f"ssh <studio> 'bash ~/FPSKitCloud/bin/overnight.sh status {qid}'", "```"]
    return "\n".join(out) + "\n"


if __name__ == "__main__":
    if sys.argv[1] == "builds":
        print(builds(sys.argv[2], sys.argv[3], sys.argv[4]), end="")
    else:
        print(final(sys.argv[2], sys.argv[3]), end="")
