#!/usr/bin/env python3
"""Adds the parts up: summary.json and matrix.csv. usage: summary.py <folder with routes-*.csv>"""
import csv, glob, json, os, sys
from collections import Counter
out = sys.argv[1]; rows = [r for f in sorted(glob.glob(os.path.join(out, "routes-*.csv"))) for r in csv.DictReader(open(f))]
KINDS = ["Windows", "Android tablet", "Android phone", "macOS", "iPhone", "iPad"]
total = Counter((r["path"], r["app_code"], "failed" if int(r["failed"]) else "passed") for r in rows)
pair = {}
for r in rows:
    if not r["case"].startswith("P"): continue
    ch, (a, b) = r["channels"].split(" / "), r["case"].split("-")[1]
    key = (ch[int(a) - 1], ch[int(b) - 1]); p = pair.setdefault(key, [0, 0, r["app_code"]]); p[0] += 1; p[1] += int(r["failed"]) > 0
with open(os.path.join(out, "matrix.csv"), "w", newline="") as f:
    w = csv.writer(f); w.writerow(["from \\ to"] + KINDS)
    for a in KINDS: w.writerow([a] + ["%d of %d paths passed, app code on both sides: %s" % (pair[a, b][0] - pair[a, b][1], pair[a, b][0], pair[a, b][2]) if (a, b) in pair else "not run" for b in KINDS])
s = dict(paths=len(rows), checks=sum(int(r["checks"]) for r in rows), failed_checks=sum(int(r["failed"]) for r in rows), failed_paths=sum(int(r["failed"]) > 0 for r in rows), by_path=[dict(path=k[0], app_code_on_every_side=k[1], result=k[2], count=v) for k, v in sorted(total.items())])
json.dump(s, open(os.path.join(out, "summary.json"), "w"), indent=1)
for x in s["by_path"]: print("%-48s app code: %-7s %s: %d" % (x["path"], x["app_code_on_every_side"], x["result"], x["count"]))
print("%(paths)d paths, %(checks)d checks, %(failed_checks)d failed" % s)
for r in rows:
    if int(r["failed"]): print("FAIL %s, %s (%s): %s" % (r["case"], r["path"], r["channels"], r["first_failure"][:400]))
