"""What can go wrong, one case at a time, for every kind of app."""
from run import KINDS, look

NINE = 9_000


def run(progs, Check, world):
    kinds = [k for k in KINDS if progs[KINDS[k][0]].real]
    for kind in kinds:
        other = "Windows" if kind != "Windows" else "Android tablet"
        if not progs[KINDS[other][0]].real: other = kind
        for name, f in list(globals().items()):
            if not name.startswith("case_"): continue
            receivers = (False, True) if kind in ("Windows", "macOS") and getattr(f, "receiver", False) else (False,)
            for r in receivers:
                c = Check(); channels = [kind, other, "EMPTY"]
                try:
                    w = world(progs, channels, r); w.put(0); a, b = w.at(0), w.at(1); f(w, c, a, b)
                except Exception as e: c.wrong.append("STOPPED %s: %s" % (type(e).__name__, e))
                yield "%s: %s%s" % (kind, name[5:].replace("_", " "), " (receiver)" if r else ""), channels, c


def words(h): return h.shows["message"].lower()


def case_target_asleep(w, c, a, b):
    """Nobody takes it: about five seconds later it is back, and that is a failure to be told."""
    b.awake = False
    a.do("tap", 1); c.eq(look(a)[1], "Sent", "sent first")
    got = w.lands(a); c.eq(got.name, a.name, "it comes back")
    said = words(a)
    c.eq((a.shows["place"], look(a)[0], look(a)[1]), ("Here", "Connected", "Failed"), "back here, and the other marked as failed")
    c.eq("back" in said and "asleep" in said, True, "and says why: " + said)
    w.pass_time(20_000, [a]); c.eq(look(a)[1], "None", "the mark goes away")
    b.awake = True; a.do("tap", 1); c.eq(w.lands(a).name, b.name, "and it can be tried again")
case_target_asleep.receiver = True


def back_after(ms):
    def f(w, c, a, b):
        a.do("tap", 1); sent = w.now; a.do("near", 0); w.now += 700; b.do("near", 1)
        b.do("tap", 0); b.do("near", 0); w.mouse.on = 0
        w.now = sent + ms; w.pass_time(0, [a]); a.do("near", 1)       # counted from when the app itself calls it sent
        early = ms < NINE
        c.eq((a.shows["place"], look(a)[0]), ("Here", "Connected"), "confirmed here again")
        c.eq(look(a)[1], "Failed" if early else "None", "%d ms: %s" % (ms, "looks like a failed switch" if early else "an ordinary return"))
    return f


case_back_after_4999_ms = back_after(4999)
case_back_after_8900_ms = back_after(8900)
case_back_after_9000_ms = back_after(9000)
case_back_after_9100_ms = back_after(9100)
case_back_after_a_minute = back_after(60_000)


def case_taps_in_a_hurry(w, c, a, b):
    a.do("tap", "1,1,1,0,1"); c.eq(w.sent, [(a.name, 1)], "five taps, one switch")


def case_current_channel(w, c, a, b):
    a.do("tap", 0); c.eq(w.sent, [], "nothing is sent"); c.eq((a.shows["place"], look(a)[0]), ("Here", "Connected"), "still here"); c.eq("already" in words(a), True, "and says so")
case_current_channel.receiver = True


def case_empty_channel(w, c, a, b):
    c.eq(look(a)[2], None, "an empty channel isn't offered"); a.do("tap", 2); c.eq(w.sent, [], "and never sent to")


def case_mouse_elsewhere(w, c, a, b):
    w.put(1); w.pass_time(20_000, [a]); c.eq(look(a)[0] != "Connected", True, "not shown as here")
    w.sent.clear(); a.do("tap", 0); c.eq(w.sent, [], "a device without the mouse can't fetch it"); c.eq(a.shows["place"] != "Here", True, "and doesn't claim it"); c.eq(len(words(a)) > 10, True, "but says why: " + words(a))
    c.eq(look(b)[1], "Connected", "the device that has it is undisturbed")
case_mouse_elsewhere.receiver = True


def case_refused(w, c, a, b):
    w.mouse.refuses = True; a.do("tap", 1); c.eq(a.shows["place"], "Here", "it stayed"); c.eq(look(a)[1], "Failed", "marked"); c.eq("didn't switch" in words(a) or "try again" in words(a), True, "and says so: " + words(a))
    w.mouse.refuses = False; w.pass_time(15_000, [a]); a.do("tap", 1); c.eq(w.sent[-1:], [(a.name, 1)], "works the next time")


def case_busy_mouse(w, c, a, b):
    w.mouse.busy = 2; a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "asks again when the mouse is busy")


def case_no_answer(w, c, a, b):
    w.mouse.silent = True; a.do("tap", 1); c.eq(w.sent, [], "nothing was switched"); c.eq(look(a)[1], "Failed", "marked as failed"); c.eq(len(words(a)) > 10, True, "says so: " + words(a))
    w.mouse.silent = False; w.pass_time(15_000, [a]); a.do("near", 1); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "and can be tried again")


def case_nonsense_answers(w, c, a, b):
    w.mouse.nonsense = True; a.do("tap", 1); c.eq(w.sent, [], "nonsense is never acted on")
    w.mouse.nonsense = False; w.pass_time(15_000, [a]); a.do("near", 1); c.eq(a.shows["percent"], 54, "and the battery keeps its last true figure")


def case_no_news_after_sending(w, c, a, b):
    """The target never tells the sender anything, so the sender must not turn solid however long it takes."""
    a.do("tap", 1); w.lands(a)
    for _ in range(6): w.pass_time(600_000, [a]); c.eq((a.shows["place"], look(a)[1]), ("Sent", "Sent"), "an hour of silence proves nothing")


def case_late_news_of_leaving(w, c, a, b):
    a.do("tap", 1); w.now += 3000; b.do("near", 1); w.now += 6000; a.do("near", 0); c.eq((a.shows["place"], look(a)[1]), ("Sent", "Sent"), "late news changes nothing")


def case_restart_while_away(w, c, a, b):
    a.do("tap", 1); w.lands(a); w.pass_time(30_000, [a]); a.do("restart"); c.eq(look(a)[1] in ("Sent", "None") and look(a)[0] != "Connected", True, "after a restart it still doesn't claim the mouse")
    w.pass_time(15_000, [a]); w.put(0); c.eq(look(a)[0], "Connected", "and sees it come back")


def case_restart_while_here(w, c, a, b):
    a.do("restart"); w.pass_time(15_000, [a]); a.do("near", 1); c.eq((a.shows["place"], look(a)[0]), ("Here", "Connected"), "here after a restart"); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "and can send it")


def case_mouse_without_names(w, c, a, b):
    w.mouse.no_names = True; a.do("check"); c.eq(look(a)[1], "None", "offered although the mouse can't say if it is paired"); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "works without names")


def case_other_feature_numbers(w, c, a, b):
    w.mouse.places = {0x1814: 0x15, 0x1815: 0x04, 0x1004: 0x1B, 0x1000: 0x1C, 0x0005: 0x02}; a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "the switch is looked up in the mouse, not assumed")


def case_a_channel_paired_later(w, c, a, b):
    w.mouse.paired[2], w.mouse.names[2] = True, "Third"; a.do("check"); c.eq(look(a)[2], "None", "a newly paired channel appears after a check"); a.do("tap", 2); c.eq(w.sent, [(a.name, 2)], "and can be chosen")


def case_only_this_device(w, c, a, b):
    w.mouse.paired[1] = False; a.do("check"); c.eq(look(a), ["Connected", None, None], "one device, nothing to switch to"); a.do("tap", 1); c.eq(w.sent, [], "nothing sent")


def case_channel_given_to_another_device(w, c, a, b):
    w.mouse.names[1] = "Newcomer"; w.now += 60_000; a.do("check"); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "goes by channel, whoever is on it now")


def case_battery_steps(w, c, a, b):
    told = []
    for p in (51, 50, 26, 25, 21, 20, 19, 11, 10, 9, 1, 25, 24, 20):
        w.mouse.percent = p; w.now += 11 * 60_000; a.do("near", 1); a.do("battery"); c.eq(a.shows["percent"], p, "reads %d%%" % p)
        if a.shows["told"] and a.shows["told"] not in told: told.append(a.shows["told"])
    c.eq(len(told) >= 2, True, "warned at 20 and at 10: %s" % told)
    w.mouse.state = 1; w.now += 180_000; a.do("battery"); c.eq(a.shows["charging"], True, "charging is seen"); w.mouse.percent, w.mouse.state = 100, 3; w.now += 180_000; a.do("battery"); c.eq((a.shows["percent"], a.shows["charging"]), (100, False), "full")
    c.eq(w.sent, [], "reading never switches")


def case_older_mouse_battery(w, c, a, b):
    w.mouse.old_battery, w.mouse.percent = True, 60; w.now += 600_000; a.do("battery"); c.eq(a.shows["percent"], 60, "an older mouse's report")


def case_no_battery_report(w, c, a, b):
    w.mouse.no_battery = True; w.now += 600_000; a.do("battery"); c.eq(a.shows["percent"], 54, "no report: the last figure stays, none is invented")


def case_battery_grows_old(w, c, a, b):
    a.do("tap", 1); w.lands(a); c.eq(a.shows["stale"], True, "the last figure is marked as old once the mouse is away"); w.pass_time(14 * 24 * 3600_000 - w.now % 1000 - 3600_000, [a]); c.eq(a.shows["percent"], 54, "still there after nearly fourteen days")


def case_bluetooth_off(w, c, a, b):
    if a.program.kind == "windows": return
    a.do("bluetooth", 0); a.do("tap", 1); c.eq(w.sent, [], "nothing sent"); c.eq("bluetooth is off" in words(a), True, "says Bluetooth is off"); a.do("bluetooth", 1); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "works again")


def case_permission_taken_away(w, c, a, b):
    if a.program.kind == "windows": return
    a.do("permission", 0); a.do("tap", 1); c.eq(w.sent, [], "nothing sent"); a.do("permission", 1); a.do("block", 1); a.do("tap", 1); c.eq(w.sent, [], "blocked by the system"); c.eq("blocked" in words(a) if a.program.kind == "android" else len(words(a)) > 10, True, "and says so"); a.do("block", 0); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "works again")


def case_receiver_pulled_out(w, c, a, b):
    if a.kind not in ("Windows", "macOS"): return
    a.do("near", 0); w.mouse.on = None; a.do("tap", 1); c.eq(w.sent, [], "nothing sent"); c.eq(look(a)[1], "Failed", "marked"); w.mouse.on = 0; w.pass_time(15_000, [a]); a.do("near", 1); a.do("tap", 1); c.eq(w.sent, [(a.name, 1)], "works when it is back")


def case_cleans_up(w, c, a, b):
    for _ in range(3): a.do("tap", 1); w.lands(a); w.pass_time(12_000, [a, b]); b.do("tap", 0); w.lands(b); w.pass_time(12_000, [a, b])
    c.eq(a.shows["open"] <= 1, True, "no conversations left open: %s" % a.shows["open"]); c.eq(a.shows.get("replies", 0), 0, "replies switched off again")
