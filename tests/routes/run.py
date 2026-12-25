#!/usr/bin/env python3
"""Runs the route tables through the apps' real code. No Bluetooth, no real mouse, no real device.

usage: run.py <folder with case tables> <folder for results> [--part 1/4] [--only two|three|special]
Programs come from the environment: MXB_WINDOWS, MXB_ANDROID, MXB_APPLE (command lines). A kind without a
program is played by a stand-in that only knows the mouse's messages; its rows say so and prove nothing about an app."""
import csv, json, os, shlex, sys, time
from collections import Counter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from virtual_mouse import Program, World, Bad

KINDS = {"Windows": ("windows", "ble"), "Android tablet": ("android", "tablet"), "Android phone": ("android", "phone"), "macOS": ("apple", "mac"), "iPhone": ("apple", "phone"), "iPad": ("apple", "pad")}


class StandIn:
    """Plays an app that isn't built yet. Same commands, no app code."""
    kind = "stand-in"
    def __init__(self): self.h = {}; self.world = None; self.real = False
    def close(self): pass
    def ask(self, command):
        c = command.split(" ")
        if c[0] in ("clear", "time"): return {}
        if c[0] == "new": self.h[c[1]] = dict(place="Unknown", this=-1, active=-1, looks=[None] * 3, message="", told="", percent=-1, charging=False, stale=False, open=0)
        s, w = self.h[c[1]], self.world
        def here(): s.update(place="Here", this=w.hosts[c[1]].slot, active=w.hosts[c[1]].slot)
        if c[0] == "check" or c[0] == "near" and c[2] == "1": here()
        elif c[0] == "near" and s["place"] == "Here": s.update(place="Silent", active=-1)
        elif c[0] == "tap" and s["place"] == "Here":
            for feature, function, data in ((0, 0, [0x18, 0x14]), (w.mouse.places[0x1814], 1, [int(c[2])])): w.heard(c[1], bytes([feature, function << 4 | 9] + data + [0] * (16 - len(data))))
            s.update(place="Sent", active=int(c[2]))
        s["looks"] = [None if not w.mouse.paired[i] else ("Connected" if s["place"] == "Here" else "Sent") if i == s["active"] else "None" for i in range(3)]
        return dict(s)


def programs(out):
    made = {}
    for kind, name in (("windows", "MXB_WINDOWS"), ("android", "MXB_ANDROID"), ("apple", "MXB_APPLE")):
        line = os.environ.get(name)
        if line: made[kind] = Program(shlex.split(line)); made[kind].kind, made[kind].real = kind, True
        else: made[kind] = StandIn(); made[kind].kind = kind + " stand-in"
    return made


class Check:
    def __init__(self): self.good, self.wrong = 0, []
    def eq(self, a, b, what):
        if a == b: self.good += 1
        else: self.wrong.append("%s: got %s, want %s" % (what, a, b))


def look(h): return h.shows["looks"]


def world(progs, channels, receiver=False):
    """Each device meets the mouse once, as after setting it up. Then a minute passes."""
    w = World()
    for i, kind in enumerate(channels):
        if kind == "EMPTY": continue
        program, how = KINDS[kind]
        w.add("H%d" % (i + 1), kind, i, progs[program], "bolt" if receiver and kind in ("Windows", "macOS") else how)
    for h in w.hosts.values():
        w.mouse.on = h.slot
        h.do("check")
        w.now += 60_000
        h.do("near", 0)
    w.mouse.on = None
    w.sent.clear()
    return w


def leg(w, c, a, b, label):
    """One switch from channel a to channel b, looked at from every device."""
    src, dst = w.at(a), w.at(b)
    idle = {h.name: json.dumps(h.shows, sort_keys=True) for h in w.hosts.values() if h not in (src, dst)}
    w.sent.clear(); w.heard_from.clear()
    c.eq((src.shows["place"], look(src)[a]), ("Here", "Connected"), label + ": the mouse is confirmed on the first device")
    src.do("tap", b)
    c.eq(w.sent, [(src.name, b)], label + ": one command, to the right channel")
    c.eq((src.shows["place"], look(src)[b], look(src)[a]), ("Sent", "Sent", "None"), label + ": the first device says sent, not connected")
    got = w.lands(src)
    c.eq(got.name, dst.name, label + ": it reaches the second device")
    c.eq((dst.shows["place"], dst.shows["this"], look(dst)[b]), ("Here", b, "Connected"), label + ": confirmed there")
    c.eq([x for x in look(dst) if x not in (None, "None")], ["Connected"], label + ": and only there")
    c.eq((src.shows["place"], look(src)[b]), ("Sent", "Sent"), label + ": the first still says sent")
    for h in w.hosts.values():
        if h.name in idle: c.eq(json.dumps(h.shows, sort_keys=True), idle[h.name], label + ": the third device heard nothing"); c.eq(h.name in w.heard_from, False, label + ": and wasn't asked")
    c.eq(w.sent, [(src.name, b)], label + ": still one command")
    w.pass_time(12_000, [src, dst])                         # so that coming back is a return, not a failure
    c.eq((look(dst)[b], look(src)[b]), ("Connected", "Sent"), label + ": the same twelve seconds later")


def path(progs, channels, steps, receiver=False):
    c = Check()
    try:
        w = world(progs, channels, receiver)
        w.put(steps[0])
        w.pass_time(12_000, [w.at(steps[0])])
        for i, (a, b) in enumerate(zip(steps, steps[1:]), 1): leg(w, c, a, b, "leg %d, %d to %d" % (i, a + 1, b + 1))
        for h in w.hosts.values(): c.eq(h.shows.get("replies", 0), 0, "the mouse is left as it was found")
    except Bad as e: c.wrong.append("STOPPED " + str(e))
    return c


def main():
    cases, out = sys.argv[1], sys.argv[2]
    part = next((sys.argv[i + 1] for i, a in enumerate(sys.argv) if a == "--part"), "1/1"); k, n = map(int, part.split("/"))
    only = next((sys.argv[i + 1] for i, a in enumerate(sys.argv) if a == "--only"), "two,three,special").split(",")
    os.makedirs(out, exist_ok=True)
    progs = programs(out)
    rows, began = [], time.time()
    def add(case, what, channels, c):
        kinds = [x for x in channels if x != "EMPTY"]
        rows.append(dict(case=case, path=what, channels=" / ".join(channels), app_code="yes" if all(progs[KINDS[x][0]].real for x in kinds) else "partly" if any(progs[KINDS[x][0]].real for x in kinds) else "no",
                         checks=c.good + len(c.wrong), failed=len(c.wrong), first_failure=c.wrong[0] if c.wrong else ""))
    def steps(s): return [int(x) - 1 for x in s.split(">")]
    if "two" in only:
        for i, r in enumerate(csv.DictReader(open(os.path.join(cases, "Two-Host-Routes.csv")))):
            if i % n != k - 1: continue
            ch = [r["channel_1"], r["channel_2"], r["channel_3"]]
            add(r["case_id"], "there and back, Bluetooth", ch, path(progs, ch, steps(r["round_trip"])))
            if "Windows" in ch and progs["windows"].real or "macOS" in ch and progs["apple"].real: add(r["case_id"], "there and back, PCs and Macs on a Logi Bolt receiver", ch, path(progs, ch, steps(r["round_trip"]), True))
    if "three" in only:
        for i, r in enumerate(csv.DictReader(open(os.path.join(cases, "Three-Host-Routes.csv")))):
            if i % n != k - 1: continue
            ch = [r["channel_1"], r["channel_2"], r["channel_3"]]
            add(r["case_id"], "all three in a circle", ch, path(progs, ch, steps(r["full_cycle"])))
            add(r["case_id"], "there and back, third idle", ch, path(progs, ch, steps(r["return_with_third_idle"])))
    if "special" in only and k == 1:
        import special
        for name, channels, c in special.run(progs, Check, world): add(name, "special case", channels, c)
    for p in progs.values(): p.close()
    with open(os.path.join(out, "routes-%d.csv" % k), "w", newline="") as f:
        d = csv.DictWriter(f, list(rows[0]) if rows else ["case"]); d.writeheader(); d.writerows(rows)
    t = Counter()
    for r in rows: t[(r["path"], r["app_code"], "failed" if r["failed"] else "passed")] += 1
    for key, v in sorted(t.items()): print("%-48s app code: %-7s %s: %d" % (key[0], key[1], key[2], v))
    print("%d paths, %d checks, %d failed, %.0f s" % (len(rows), sum(r["checks"] for r in rows), sum(r["failed"] for r in rows), time.time() - began))
    seen = Counter(r["first_failure"].split(": ", 1)[-1][:300] for r in rows if r["failed"])
    for m, v in seen.most_common(8): print("  %d x %s" % (v, m))
    sys.exit(any(r["failed"] for r in rows))


if __name__ == "__main__": main()
