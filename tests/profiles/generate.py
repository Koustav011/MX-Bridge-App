#!/usr/bin/env python3
"""Writes the profile files that every client's importer is tested with.

valid/    must be accepted. Names here are made up.
invalid/  must be refused by every client and by the offline editor.
strict/   must be refused by the installed apps. The offline editor lets some of them through, because a browser reads JSON more loosely.
"""
import copy, json, os, shutil
HERE = os.path.dirname(os.path.abspath(__file__))
DEVICES = ["windows", "androidTablet", "androidPhone", "macOS", "iPhone", "iPad"]
THEMES = ["graphite", "iris", "porcelain", "glacier", "studio", "signal"]


def profile(**more):
    p = dict(theme="studio", mode="system", size="medium", opacity=100, tabletGap="normal", showMouse=True, showBattery=True, motion="system", compact=False, delay=1.5, alwaysOnTop=True,
             startAtLogin=False, tray=False, listen=True, phoneLayout="compact", refresh="30", low=True, critical=True, full=False,
             channels=[dict(label="", icon="usb", shortcut=""), dict(label="", icon="tab", shortcut=""), dict(label="", icon="pc", shortcut="")])
    p.update(more)
    return p


def pack(**more): return {"format": "mx-bridge.profiles", "version": 1, "profiles": {d: profile(**copy.deepcopy(more)) for d in DEVICES}, "last": "windows"}


def save(folder, name, value):
    path = os.path.join(HERE, folder, name + ".json")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(value if isinstance(value, str) else json.dumps(value, indent=1, ensure_ascii=False) + "\n")


def change(path, value):
    p = pack()
    at = p
    for k in path[:-1]: at = at[k]
    if value is KeyError: del at[path[-1]]
    else: at[path[-1]] = value
    return p


def channels(**more): return [dict(dict(label="", icon="pc", shortcut=""), **more) for _ in range(3)]


for f in ("valid", "invalid", "strict"):
    shutil.rmtree(os.path.join(HERE, f), ignore_errors=True)
    os.makedirs(os.path.join(HERE, f))

save("valid", "defaults", pack())
for t in THEMES:
    for m in ("signature", "system", "light", "dark"): save("valid", "theme-%s-%s" % (t, m), pack(theme=t, mode=m))
everything = pack(theme="signal", mode="dark", size="large", opacity=70, tabletGap="large", showMouse=False, showBattery=True, motion="off", compact=True, delay=3, alwaysOnTop=False, startAtLogin=True, tray=True,
                  listen=False, phoneLayout="expanded", refresh="15", low=False, critical=False, full=True,
                  channels=[dict(label="Meeting room", icon="mac", shortcut="Ctrl+Alt+1"), dict(label="Kitchen tablet", icon="tab", shortcut="Alt+Shift+K"), dict(label="", icon="phone", shortcut="")])
save("valid", "everything-changed", everything)
save("valid", "names-from-everywhere", pack(channels=[dict(label="Büro \"links\" \\ 1", icon="pc", shortcut=""), dict(label="কলকাতা 平板", icon="tab", shortcut=""), dict(label="🖱️ desk", icon="usb", shortcut="Ctrl+Shift+9")]))
save("valid", "longest-name", pack(channels=[dict(label="n" * 40, icon="pc", shortcut="")] * 3))
save("valid", "edges", pack(opacity=100, delay=0.5, refresh="arrival"))
nolast = pack(); del nolast["last"]
save("valid", "no-last", nolast)

P = "profiles"
bad = {
    "not-json": "hello", "empty": "", "cut-off": json.dumps(pack())[:900], "a-list": [], "null": "null", "wrong-format": change(["format"], "other"), "version-2": change(["version"], 2), "version-text": change(["version"], "1"),
    "no-version": change(["version"], KeyError), "no-profiles": change([P], KeyError), "profiles-list": change([P], []), "missing-ipad": change([P, "iPad"], KeyError), "profile-null": change([P, "windows"], None),
    "unknown-theme": change([P, "iPhone", "theme"], "neon"), "theme-number": change([P, "windows", "theme"], 3), "unknown-mode": change([P, "windows", "mode"], "auto"), "unknown-size": change([P, "windows", "size"], "huge"),
    "opacity-999": change([P, "macOS", "opacity"], 999), "opacity-39": change([P, "windows", "opacity"], 39), "opacity-half": change([P, "windows", "opacity"], 70.5), "opacity-text": change([P, "windows", "opacity"], "100"),
    "tablet-opacity-82": change([P, "androidTablet", "opacity"], 82), "delay-negative": change([P, "windows", "delay"], -1), "delay-0.7": change([P, "windows", "delay"], 0.7), "delay-11": change([P, "windows", "delay"], 11),
    "windows-refresh-off": change([P, "windows", "refresh"], "off"), "refresh-5": change([P, "macOS", "refresh"], "5"), "refresh-number": change([P, "macOS", "refresh"], 30), "bool-as-number": change([P, "windows", "tray"], 1),
    "missing-setting": change([P, "windows", "low"], KeyError), "two-channels": change([P, "windows", "channels"], channels()[:2]), "four-channels": change([P, "windows", "channels"], channels() + channels()[:1]),
    "channel-null": change([P, "windows", "channels"], [None] * 3), "label-41": change([P, "windows", "channels", 0, "label"], "n" * 41), "label-number": change([P, "windows", "channels", 0, "label"], 5),
    "label-newline": change([P, "windows", "channels", 0, "label"], "a\nplace=own"), "unknown-icon": change([P, "windows", "channels", 1, "icon"], "car"), "icon-prototype": change([P, "windows", "channels", 1, "icon"], "constructor"),
    "shortcut-word": change([P, "windows", "channels", 0, "shortcut"], "XYZ"), "shortcut-letter-only": change([P, "windows", "channels", 0, "shortcut"], "A"), "shortcut-shift-only": change([P, "windows", "channels", 0, "shortcut"], "Shift+A"),
    "shortcut-win": change([P, "windows", "channels", 0, "shortcut"], "Win+L"), "shortcut-lowercase": change([P, "windows", "channels", 0, "shortcut"], "Ctrl+a"), "shortcut-trailing": change([P, "windows", "channels", 0, "shortcut"], "Ctrl+A\n"),
    "shortcut-twice": change([P, "windows", "channels"], channels(shortcut="Ctrl+A")), "gap-unknown": change([P, "iPad", "tabletGap"], "wide"), "layout-unknown": change([P, "androidPhone", "phoneLayout"], "4x2"), "motion-unknown": change([P, "windows", "motion"], True),
}
for k, v in bad.items(): save("invalid", k, v)

one = json.dumps(pack())
save("strict", "unknown-top-part", dict(pack(), run="calc.exe"))
save("strict", "unknown-device", change([P, "linux"], profile()))
save("strict", "unknown-setting", change([P, "windows", "switchTo"], 2))
save("strict", "unknown-channel-part", change([P, "windows", "channels", 0, "address"], "x"))
save("strict", "last-unknown", change(["last"], "toaster"))
save("strict", "setting-twice", one.replace('"theme": "studio"', '"theme": "studio", "theme": "iris"', 1))
save("strict", "too-large", one + " " * 100001)
print({f: len(os.listdir(os.path.join(HERE, f))) for f in ("valid", "invalid", "strict")})
