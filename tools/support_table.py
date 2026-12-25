#!/usr/bin/env python3
"""Writes docs/support-table.md from the route results. usage: support_table.py <folder that summary.py filled>"""
import csv, json, os, sys
d = sys.argv[1]; m = {r[0]: r[1:] for r in csv.reader(open(os.path.join(d, "matrix.csv")))}; s = json.load(open(os.path.join(d, "summary.json")))
kinds = ["Windows", "Android tablet", "Android phone", "macOS", "iPhone", "iPad"]
apple = {"macOS", "iPhone", "iPad"}
owner = {("Windows", "Android tablet"), ("Android tablet", "Windows")}
emulator = {"Windows": "real Windows Server", "Android tablet": "Android 14 emulator", "Android phone": "Android 14 emulator", "macOS": "real macOS", "iPhone": "iOS simulator", "iPad": "iPadOS simulator"}
ok = {"Windows": "works", "Android tablet": "works", "Android phone": "should work, same code as the tablet", "macOS": "experimental", "iPhone": "experimental, source only", "iPad": "experimental, source only"}
o = ["# Which device to which", "", "Three kinds of evidence, never mixed:", "",
     "- **Real devices:** somebody moved a real mouse between two real devices.",
     "- **Made-up mouse:** the decisions and messages of both apps, run against a mouse that exists only in the tests. Every pair is tried on every pair of channels, there and back, over Bluetooth and, for PCs and Macs, over a Bolt receiver.",
     "- **App started:** the finished app ran on a real or emulated system, with no real mouse.", "",
     "The Mac, iPhone and iPad rows run the shared Swift code. They don't show that Apple's Bluetooth lets the app reach the mouse.", "",
     "| # | From | To | Real devices | Made-up mouse | State |", "|---|---|---|---|---|---|"]
n = 0
for a in kinds:
    for i, b in enumerate(kinds):
        n += 1; sim = m[a][i]; good, all_ = sim.split(" paths")[0].split(" of ")
        real = "**works**, owner tested on 2.2.0" if (a, b) in owner else "not tested"
        state = "works" if (a, b) in owner else "source only" if {a, b} & {"iPhone", "iPad"} else "experimental" if "macOS" in (a, b) else "should work"
        o.append("| P%02d | %s | %s | %s | %s of %s routes | %s |" % (n, a.replace("macOS", "Mac"), b.replace("macOS", "Mac"), real, good, all_, state))
o += ["", "**Real devices:** 2 of 36 directions tested. The other 34 need somebody with both devices. [Here is how](test-guide.md).", "",
      "**Made-up mouse, all together:** %s routes with %s checks, %s failed. They include all 1,296 arrangements of three devices, each in a circle and there and back with the third one idle, and the cases where something goes wrong: the other device asleep, a return just before and after nine seconds, a refusal, no answer, nonsense answers, a restart, Bluetooth off." % (format(s["paths"], ","), format(s["checks"], ","), s["failed_checks"]), "",
      "**App started on:**", ""] + ["- %s: %s" % (k.replace("macOS", "Mac"), v) for k, v in emulator.items()] + [""]
open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "support-table.md"), "w").write("\n".join(o))
print(n, "pairs")
