#!/usr/bin/env python3
"""Analyses one G2 benchmark run (Tools/g2-bench.sh output folder): frame-time statistics with the heat guard's freeze
windows cut out, the interruptions reported separately, and an INVALID verdict when nothing was rendered.
Usage: python3 Tools/g2-bench-analyse.py Build/G2Bench/<run>"""
import json, os, sys

d = sys.argv[1]
b = json.load(open(os.path.join(d, "bench.json")))
fr = []
for line in open(os.path.join(d, "freezes.txt")) if os.path.exists(os.path.join(d, "freezes.txt")) else []:
    k, t = line.split()[:2]
    if k == "freeze": fr.append([float(t), None])
    elif k == "resume" and fr and fr[-1][1] is None: fr[-1][1] = float(t)
fr = [(a, z if z is not None else 1e18) for a, z in fr]
off = b["startWallUnixS"] - b["startRealtime"]
ms, ends = b["frameMs"], b["frameEnd"]
keep, cut = [], []
for m, e in zip(ms, ends):
    w_end = e + off; w_start = w_end - m / 1000.0
    (cut if any(a - 2.5 < w_end and w_start < z + 0.5 for a, z in fr) else keep).append(m)   # 2 s poll + margin


def stats(v):
    if not v: return {}
    s = sorted(v); P = lambda q: s[min(len(s) - 1, int(q * (len(s) - 1)))]
    return {"frames": len(s), "meanMs": sum(s) / len(s), "medianMs": P(.5), "p95Ms": P(.95), "p99Ms": P(.99), "maxMs": s[-1],
            "fps": 1000 * len(s) / sum(s), "over33ms": sum(x > 33.4 for x in s), "over50ms": sum(x > 50 for x in s), "over100ms": sum(x > 100 for x in s)}


res = {"status": b["status"], "cap": b["cap"], "workload": b["workload"], "streaming": b["streaming"], "gpu": b["gpu"], "api": b["api"],
       "scene": b["scene"], "framesRendered": b["framesRendered"], "screen": f'{b["screenW"]}x{b["screenH"]}',
       "excludingFreezes": stats(keep), "allFrames": stats(ms),
       "thermal": {"freezes": len(fr), "frozenSeconds": sum(min(z, 1e12) - a for a, z in fr if z < 1e17), "framesCut": len(cut)},
       "memory": {"peakAllocatedMB": b["peakAllocatedBytes"] / 1048576, "peakReservedMB": b["peakReservedBytes"] / 1048576,
                  "peakGraphicsDriverMB": b["peakGraphicsDriverBytes"] / 1048576},
       # per rendered frame, from the Render profiler counters (an unavailable counter is reported, never shown as zero)
       "render": {r["counter"]: ({"median": r["median"], "p95": r["p95"], "max": r["max"], "mean": r["mean"], "frames": r["frames"]} if r["available"] else "unavailable in this player")
                  for r in b.get("render", [])} or "not recorded (older benchmark player)"}
# peak temperatures during the run (g2-bench.sh logs the CPU package and the board sensor every 2 s)
tp = os.path.join(d, "temps.txt")
rows = [l.split() for l in open(tp)] if os.path.exists(tp) else []
pk = [int(r[1]) for r in rows if len(r) >= 2 and r[1].isdigit()]; bd = [int(r[2]) for r in rows if len(r) >= 3 and r[2].isdigit()]
res["temperature"] = {"samples": len(rows), "peakPackageC": max(pk) if pk else None, "peakBoardC": max(bd) if bd else None,
                      "startPackageC": pk[0] if pk else None} if rows else "not recorded"
json.dump(res, open(os.path.join(d, "analysis.json"), "w"), indent=1)
v = "INVALID (no rendered frames)" if b["framesRendered"] == 0 else b["status"]
e = res["excludingFreezes"]
print(f"G2 benchmark {res['scene']}: {v}; {res['workload']}; cap {res['cap']}; streaming {res['streaming']}; {res['gpu']} ({res['api']}) {res['screen']}")
if e:
    print(f"  excluding heat freezes: {e['frames']} frames, {e['fps']:.1f} fps, mean {e['meanMs']:.2f} ms, median {e['medianMs']:.2f}, P95 {e['p95Ms']:.2f}, "
          f"P99 {e['p99Ms']:.2f}, longest {e['maxMs']:.1f} ms, >33 ms {e['over33ms']}, >50 ms {e['over50ms']}, >100 ms {e['over100ms']}")
t = res["thermal"]
print(f"  thermal interruptions (reported separately): {t['freezes']} freezes, {t['frozenSeconds']:.1f} s frozen, {t['framesCut']} frames cut")
m = res["memory"]
print(f"  memory peaks: allocated {m['peakAllocatedMB']:.0f} MB, reserved {m['peakReservedMB']:.0f} MB, graphics driver {m['peakGraphicsDriverMB']:.0f} MB")
r = res["render"]
if isinstance(r, dict):
    print("  render per frame: " + "; ".join(f"{k} median {v['median']}, P95 {v['p95']}, max {v['max']}" if isinstance(v, dict) else f"{k} {v}" for k, v in r.items()))
else:
    print("  render per frame: " + r)
t = res["temperature"]
if isinstance(t, dict): print(f"  temperature: package {t['startPackageC']} C at start, peak {t['peakPackageC']} C; board peak {t['peakBoardC']} C ({t['samples']} samples)")
