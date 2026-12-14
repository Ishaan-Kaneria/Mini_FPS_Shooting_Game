#!/usr/bin/env python3
"""Rebuild the D pilot's d-pilot-bench.json from a logcat file (Firebase Test Lab's downloaded log, or `adb logcat -d`).

The pilot prints its results under the logcat tag DPILOT_JSON, one line per chunk: "<run> <i>/<n> <text>". The run is the
UTC time the bench finished (yyyyMMddHHmmss), so several runs in one log stay apart. This joins the chunks of each
complete run in order, checks that the result parses, and writes it pretty-printed.

Usage: python3 Tools/dpilot-from-logcat.py LOGCAT_FILE [-o OUT.json] [--run RUN]
With no --run, the latest complete run is written. Exit code 1 if no complete run is found.
"""
import argparse
import json
import re
import sys

LINE = re.compile(r"DPILOT_JSON\s*:\s(?P<run>\d{14}) (?P<i>\d+)/(?P<n>\d+) (?P<text>.*)$")


def runs_from(lines):
    runs = {}
    for raw in lines:
        m = LINE.search(raw.rstrip("\r\n"))
        if not m:
            continue
        r = runs.setdefault(m["run"], {"n": int(m["n"]), "parts": {}})
        r["parts"][int(m["i"])] = m["text"]
    return runs


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("logcat")
    ap.add_argument("-o", "--out", default="d-pilot-bench.json")
    ap.add_argument("--run")
    a = ap.parse_args()
    with open(a.logcat, encoding="utf-8", errors="replace") as f:
        runs = runs_from(f)
    complete = {k: v for k, v in runs.items() if len(v["parts"]) == v["n"] and all(i in v["parts"] for i in range(1, v["n"] + 1))}
    for k, v in sorted(runs.items()):
        print(f"run {k}: {len(v['parts'])} of {v['n']} chunks{'' if k in complete else ' (incomplete)'}")
    if not complete:
        print("no complete DPILOT_JSON run in this log", file=sys.stderr)
        return 1
    run = a.run or max(complete)
    if run not in complete:
        print(f"run {run} is not complete in this log", file=sys.stderr)
        return 1
    v = complete[run]
    data = json.loads("".join(v["parts"][i] for i in range(1, v["n"] + 1)))
    with open(a.out, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
    print(f"wrote {a.out} from run {run} ({v['n']} chunks; scenario {data.get('scenario')}, {len(data.get('results', []))} route results)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
