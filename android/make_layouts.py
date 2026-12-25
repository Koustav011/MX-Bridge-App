#!/usr/bin/env python3
"""Writes the widget's layouts, colours and battery icons into app/res.

A Home screen widget can't share one layout between light and dark, or give one row three looks,
without a lot of repetition. This keeps every size and colour in one place and writes out the rest.
Run it after changing a value here: python3 make_layouts.py
"""
import math, os
RES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "app", "res")

LIGHT = dict(card="#FFF8F0", second="#F5EBE0", active="#452619", ink="#321C14", quiet="#856B5C", accent="#D97742", accent_text="#A84B1C",
             divider="#DFCBBB", on_active="#FFFFFF", ring="#B08C76", green="#5F7F4C", amber="#B07A1E", orange="#D2622A", red="#BF3B2B", on_accent="#FFFFFF", sent="#22452619")
DARK = dict(card="#1C1917", second="#292524", active="#E7B89B", ink="#FAF5EF", quiet="#BDA99D", accent="#F28C52", accent_text="#F28C52",
            divider="#443B36", on_active="#211A16", ring="#8A7468", green="#9DBB86", amber="#E3B35C", orange="#F28C52", red="#F0776A", on_accent="#211A16", sent="#26E7B89B")
THEMES = ("light", "dark", "auto")


# ---- the other five themes ----

def rgb(h): return tuple(int(h[-6:][i:i + 2], 16) for i in (0, 2, 4))
def hexa(c): return "#%02X%02X%02X" % tuple(round(v) for v in c)
def mix(a, b, t): return hexa([x + (y - x) * t for x, y in zip(rgb(a), rgb(b))])
def light01(c):
    v = [x / 255 for x in rgb(c)]
    return sum(k * (x / 12.92 if x <= .03928 else ((x + .055) / 1.055) ** 2.4) for k, x in zip((.2126, .7152, .0722), v))
def contrast(a, b):
    x, y = sorted((light01(a), light01(b)), reverse=True)
    return (x + .05) / (y + .05)
def readable(c, back, wanted):
    """The same colour, moved towards black or white until it can be read on `back`."""
    to = "#000000" if light01(back) > .4 else "#FFFFFF"
    return next((mix(c, to, i / 20) for i in range(21) if contrast(mix(c, to, i / 20), back) >= wanted), to)


def palette(dark, base, fg, active, on, chip, accent, line, own_green=False):
    base_green, amber, orange, red = ("#9DBB86", "#E3B35C", "#F28C52", "#F0776A") if dark else ("#5F7F4C", "#B07A1E", "#D2622A", "#BF3B2B")
    return dict(card=base, second=chip, active=active, ink=fg, quiet=readable(mix(fg, base, .32), base, 4.5), accent=accent, accent_text=readable(accent, base, 4.5), divider=line, on_active=on,
                ring=mix(fg, base, .5), green=readable(accent if own_green else base_green, base, 3), amber=readable(amber, base, 4.5), orange=readable(orange, base, 4.5), red=readable(red, base, 4.5),
                on_accent=on, sent=base, badge=mix(base, accent, .22 if dark else .15), inset=mix(base, "#000000", .35 if dark else .05), shade=mix(chip, "#000000", .55 if dark else .28))


# name: light and dark colours as in Theme-Palettes.json, then the shape of a device's button
SKINS = {
    "graphite": (palette(False, "#F4F7FB", "#192435", "#125AE0", "#FFFFFF", "#E7ECF3", "#007D62", "#BBC4D0", True), palette(True, "#161B23", "#F1F5FF", "#145BE9", "#FFFFFF", "#2A313C", "#4CE7AE", "#424E5C", True), 12),
    "iris": (palette(False, "#F6F1FF", "#332551", "#5A3689", "#FFFFFF", "#EAE1F9", "#8246B0", "#D7C4EC"), palette(True, "#271E30", "#FBF6FF", "#CCB4FF", "#241639", "#45374D", "#C6AAFE", "#594962"), 22),
    "porcelain": (palette(False, "#FFFEFA", "#25352E", "#075844", "#FFFFFF", "#F2F5F1", "#08715D", "#CFDCD6", True), palette(True, "#152824", "#EBFCF4", "#A3E8CC", "#153D32", "#223F34", "#99F3C9", "#3B6053", True), 10),
    "glacier": (palette(False, "#D4EEFF", "#061D4C", "#092D63", "#FFFFFF", "#BDDFFB", "#169BE9", "#82BCEA"), palette(True, "#102E51", "#E9FAFF", "#90DDFF", "#091F39", "#1C416C", "#4FCBFF", "#336CA4"), 18),
    "signal": (palette(False, "#F7F4EF", "#1D1D1F", "#FF8B24", "#1C150A", "#E3DFD7", "#B0420D", "#C1BCB2"), palette(True, "#161616", "#F7F4EF", "#FF8A1A", "#171209", "#343434", "#FF8640", "#515151"), 13),
}
# The app's own pages: neutral, so that a theme can be judged against something quiet. As on the PC.
UI = [dict(back=b, card=c, ink=i, quiet=readable(mix(i, b, .32), b, 4.5), accent=a, on=o, second=s, line=l, accent_text=readable(a, b, 4.5), warn=w) for b, c, i, a, o, s, l, w in (
    ("#F8F8F6", "#FFFFFF", "#262521", "#A64A28", "#FFFFFF", "#ECEBE6", "#DFDED8", "#B3372A"), ("#1D1C1A", "#262522", "#F3F1EC", "#DE8A66", "#211A16", "#35332F", "#45423C", "#F0897C"))]
MORE = [k + "_" + t for k in SKINS for t in THEMES]         # "iris_auto" and so on; Studio's own files keep their short names
NS = 'xmlns:android="http://schemas.android.com/apk/res/android"'
HEAD = '<?xml version="1.0" encoding="utf-8"?>\n<!-- Written by make_layouts.py -->\n'


def save(path, text):
    full = os.path.join(RES, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    open(full, "w").write(HEAD + text)


def colours():
    def block(items): return "<resources>\n" + "".join('    <color name="%s">%s</color>\n' % i for i in items)
    fixed = [("%s_%s" % (t, k), v) for t, p in (("light", LIGHT), ("dark", DARK)) for k, v in p.items()]
    fixed += [("%s_%s_%s" % (n, t, k), v) for n, (l, d, _) in SKINS.items() for t, p in (("light", l), ("dark", d), ("auto", l)) for k, v in p.items()]
    fixed += [("ui_" + k, v) for k, v in UI[0].items()]
    night = [("ui_" + k, v) for k, v in UI[1].items()] + [("%s_auto_%s" % (n, k), v) for n, (l, d, _) in SKINS.items() for k, v in d.items()]
    save("values/colors.xml", block(fixed + [("auto_" + k, v) for k, v in LIGHT.items()]) + '    <drawable name="mouse_auto">@drawable/mouse_light</drawable>\n</resources>\n')
    save("values-night/colors.xml", block([("auto_" + k, v) for k, v in DARK.items()] + night) + '    <drawable name="mouse_auto">@drawable/mouse_dark</drawable>\n</resources>\n')


def shapes():
    for t in THEMES:
        def shape(name, fill, radius, line=None):
            stroke = '<stroke android:width="1.4dp" android:color="@color/%s_%s" />' % (t, line) if line else ""
            save("drawable/%s_%s.xml" % (name, t), '<shape %s><solid android:color="%s" /><corners android:radius="%ddp" />%s</shape>\n' % (NS, fill, radius, stroke))
        shape("card", "@color/%s_card" % t, 20)     # as round as Samsung's own cards
        shape("row_on", "@color/%s_active" % t, 15)
        shape("row_sent", "@color/%s_sent" % t, 15, "active")
        # An unselected row answers a touch and is otherwise clear.
        save("drawable/row_off_%s.xml" % t, '<ripple %s android:color="@color/%s_divider"><item android:id="@android:id/mask"><shape><solid android:color="#FFFFFFFF" /><corners android:radius="15dp" /></shape></item></ripple>\n' % (NS, t))
        # The copper tick of the connected device.
        vector("tick_" + t, ['<path android:fillColor="@color/%s_accent" android:pathData="M12,1a11,11 0 1,0 0,22a11,11 0 1,0 0,-22z" />' % t, line("M7.4,12.4l3.1,3.1l6.2,-6.6", "@color/%s_on_accent" % t, 1.9)])

    for t in MORE:
        name, radius = t.split("_")[0], SKINS[t.split("_")[0]][2]
        def flat(fill, stroke="", width=1.4): return '<shape><solid android:color="@color/%s_%s" /><corners android:radius="%ddp" />%s</shape>' % (t, fill, radius, '<stroke android:width="%sdp" android:color="@color/%s_%s" />' % (width, t, stroke) if stroke else "")
        def cap(face, foot):
            """A key that stands up from the card."""
            return '<layer-list><item android:top="2dp"><shape><solid android:color="@color/%s_%s" /><corners android:radius="%ddp" /></shape></item><item android:bottom="2dp">%s</item></layer-list>' % (t, foot, radius, face)
        raised = name == "signal"
        shape_ = lambda file, body: save("drawable/%s_%s.xml" % (file, t), body.replace("<shape>", "<shape %s>" % NS, 1) if body.startswith("<shape>") else body.replace("<layer-list>", "<layer-list %s>" % NS, 1) + "\n")
        shape_("card", '<shape><solid android:color="@color/%s_card" /><corners android:radius="20dp" /></shape>' % t)
        shape_("row_on", cap(flat("active"), "shade") if raised else flat("active"))
        shape_("row_sent", flat("sent", "ink", 1.6))
        chip = flat("second", "divider", 1) if name in ("porcelain", "glacier") else flat("second")
        save("drawable/row_off_%s.xml" % t, '<ripple %s android:color="@color/%s_divider"><item>%s</item></ripple>\n' % (NS, t, cap(chip, "shade") if raised else chip))
        shape_("badge", '<shape><solid android:color="@color/%s_badge" /><corners android:radius="17dp" /></shape>' % t)
        shape_("inset", '<shape><solid android:color="@color/%s_inset" /><corners android:radius="13dp" /></shape>' % t)
        shape_("key", '<shape><solid android:color="#00000000" /><corners android:radius="6dp" /><stroke android:width="1.2dp" android:color="@color/%s_ring" /></shape>' % t)
        shape_("dot", '<shape><solid android:color="@color/%s_divider" /><corners android:radius="11dp" /></shape>' % t)
        vector("tick_" + t, [line("M5,12.6L10,17.4L19.4,7.4", "@color/%s_on_active" % t, 2.6)])


def vector(name, paths, w=24, h=24):
    save("drawable/%s.xml" % name, '<vector %s android:width="%sdp" android:height="%sdp" android:viewportWidth="%s" android:viewportHeight="%s">\n    %s\n</vector>\n' % (NS, w, h, w, h, "\n    ".join(paths)))


def line(d, colour="#FFFFFFFF", width=1.7):
    return '<path android:strokeColor="%s" android:strokeWidth="%s" android:strokeLineCap="round" android:strokeLineJoin="round" android:pathData="%s" />' % (colour, width, d)


BOLT = "M14.6,2.6L4.8,13.6L11.2,13.6L9.2,21.4L19.4,9.9L13,9.9z"
RING = "M12,3a9,9 0 1,0 0,18a9,9 0 1,0 0,-18z"


def icons():
    vector("i_usb", [line("M6.6,12.2V4.6a1.4,1.4 0 0,1 1.4,-1.4h8a1.4,1.4 0 0,1 1.4,1.4v7.6"), line("M5.4,12.2h13.2a1.6,1.6 0 0,1 1.6,1.6v5.4a1.6,1.6 0 0,1 -1.6,1.6H5.4a1.6,1.6 0 0,1 -1.6,-1.6v-5.4a1.6,1.6 0 0,1 1.6,-1.6z"), line("M9.9,7.2v0.6M14.1,7.2v0.6", width=1.9)])
    vector("i_tablet", [line("M3.8,4.6h16.4a1.8,1.8 0 0,1 1.8,1.8v11.2a1.8,1.8 0 0,1 -1.8,1.8H3.8a1.8,1.8 0 0,1 -1.8,-1.8V6.4a1.8,1.8 0 0,1 1.8,-1.8z"), line("M18.9,11.9v0.2", width=1.9)])
    vector("i_monitor", [line("M3.8,3.6h16.4a1.8,1.8 0 0,1 1.8,1.8v9a1.8,1.8 0 0,1 -1.8,1.8H3.8a1.8,1.8 0 0,1 -1.8,-1.8v-9a1.8,1.8 0 0,1 1.8,-1.8z"), line("M12,16.4v4M8,20.6h8")])
    vector("i_circle", [line("M12,2a10,10 0 1,0 0,20a10,10 0 1,0 0,-20z", width=1.5)])
    vector("i_arrow", [line("M4.5,12H19M13,6l6,6l-6,6", width=2)])
    vector("i_warn", [line(RING, width=1.7), line("M12,7.6v5M12,16.3v0.1", width=2)])
    vector("i_laptop", [line("M6.1,5h11.8a1.6,1.6 0 0,1 1.6,1.6v7.8a1.6,1.6 0 0,1 -1.6,1.6H6.1a1.6,1.6 0 0,1 -1.6,-1.6V6.6a1.6,1.6 0 0,1 1.6,-1.6z"), line("M2,19.4h20")])
    vector("i_phone", [line("M8.8,2.4h6.4a2.2,2.2 0 0,1 2.2,2.2v14.8a2.2,2.2 0 0,1 -2.2,2.2H8.8a2.2,2.2 0 0,1 -2.2,-2.2V4.6a2.2,2.2 0 0,1 2.2,-2.2z"), line("M11,18.4h2")])
    # The drawn mouse, how full it is, the ring around it, and digits made of dots. White: the layout gives the colour.
    vector("m_mouse", [line("M5.6,8.8a6.4,6.4 0 0,1 12.8,0v6.4a6.4,6.4 0 0,1 -12.8,0z", width=1.7), line("M12,6.4v3.2", width=1.7)])
    for i in range(21):
        a = i / 20 * 2 * math.pi * .9999
        track = '<path android:strokeColor="#4DFFFFFF" android:strokeWidth="2" android:pathData="M12,1.6a10.4,10.4 0 1,0 0,20.8a10.4,10.4 0 1,0 0,-20.8z" />'
        vector("dial_%d" % i, [track] + ([line("M12,1.6A10.4,10.4 0 %d,1 %.3f,%.3f" % (a > math.pi, 12 + 10.4 * math.sin(a), 12 - 10.4 * math.cos(a)), width=2)] if i else []))
        vector("fill_%d" % i, ['<path android:fillColor="#FFFFFFFF" android:pathData="%s" />' % mouse_fill(i / 20)] if i else ['<path android:pathData="M0,0h1" />'])
    for i in range(11):
        vector("seg_%d" % i, ['<path android:fillColor="%s" android:pathData="%s" />' % (c, "".join("M%.2f,1h1.76v2.6h-1.76z" % (k * 2.4 + .3) for k in ks)) for c, ks in (("#FFFFFFFF", range(i)), ("#4DFFFFFF", range(i, 10))) if len(ks)], 24, 4.6)
    for name, rows in DOTS.items():
        vector("dot_" + name, ['<path android:fillColor="#FFFFFFFF" android:pathData="%s" />' % "".join("M%.2f,%.2fa.46,.46 0 1,0 .92,0a.46,.46 0 1,0 -.92,0z" % (x + .04, y + .5) for y, row in enumerate(rows.split()) for x, v in enumerate(row) if v == "1")], 5, 7)
    for t in THEMES + tuple(MORE):
        def c(k): return "@color/%s_%s" % (t, k)
        def cell(level, fill, frame):
            shell = line("M4.7,6.5h11.6a3.2,3.2 0 0,1 3.2,3.2v4.6a3.2,3.2 0 0,1 -3.2,3.2H4.7a3.2,3.2 0 0,1 -3.2,-3.2V9.7a3.2,3.2 0 0,1 3.2,-3.2zM22.6,10.6v2.8", c(frame), 1.7)
            if not level: return [shell]
            return [shell, '<path android:fillColor="%s" android:pathData="M5.4,9h%.1fa1.4,1.4 0 0,1 1.4,1.4v3.2a1.4,1.4 0 0,1 -1.4,1.4H5.4a1.4,1.4 0 0,1 -1.4,-1.4v-3.2a1.4,1.4 0 0,1 1.4,-1.4z" />' % (c(fill), 10.2 * level)]
        for name, parts in dict(
                bolt=['<path android:fillColor="%s" android:strokeColor="%s" android:strokeWidth="1.2" android:strokeLineJoin="round" android:pathData="%s" />' % (c("accent"), c("accent"), BOLT)],
                good=cell(.85, "green", "quiet"), mid=cell(.42, "amber", "quiet"), low=cell(.16, "orange", "orange"), critical=cell(.04, "red", "red"), none=cell(0, "", "quiet"),
                full=[line("M5,12.6L10,17.4L19.4,7.4", c("green"), 2.6)], stale=[line(RING, c("quiet"), 1.7), line("M12,7.4v5l3.4,2", c("quiet"), 1.7)],
                problem=[line(RING, c("orange"), 1.7), line("M12,7.6v5M12,16.3v0.1", c("orange"), 2)]).items():
            vector("bat_%s_%s" % (name, t), parts)


def mouse_fill(level):
    """The inside of the drawn mouse, filled from below."""
    top = 21.6 - 19.2 * level
    x = lambda y: math.sqrt(max(0, 6.4 ** 2 - (8.8 - y) ** 2)) if y < 8.8 else math.sqrt(max(0, 6.4 ** 2 - (y - 15.2) ** 2)) if y > 15.2 else 6.4
    side = [y for y in [top] + [top + (21.6 - top) * k / 24 for k in range(1, 25)]]
    return "M" + "L".join(["%.2f,%.2f" % (12 - x(y), y) for y in side] + ["%.2f,%.2f" % (12 + x(y), y) for y in reversed(side)]) + "z"


DOTS = {"0": "01110 10001 10011 10101 11001 10001 01110", "1": "00100 01100 00100 00100 00100 00100 01110", "2": "01110 10001 00001 00010 00100 01000 11111", "3": "11111 00010 00100 00010 00001 10001 01110",
        "4": "00010 00110 01010 10010 11111 00010 00010", "5": "11111 10000 11110 00001 00001 10001 01110", "6": "00110 01000 10000 11110 10001 10001 01110", "7": "11111 00001 00010 00100 01000 01000 01000",
        "8": "01110 10001 10001 01110 10001 10001 01110", "9": "01110 10001 10001 01111 00001 00010 01100", "pc": "11000 11001 00010 00100 01000 10011 00011", "dash": "00000 00000 00000 11111 00000 00000 00000"}
STATES = (("ink", "accent"), ("quiet", "quiet"), ("low", "orange"), ("critical", "red"))


class Body:
    """One size of the widget in one theme."""
    def __init__(self, theme): self.t = theme
    def c(self, k): return "@color/%s_%s" % (self.t, k)

    def text(self, id, size, colour, medium=True, extra="", w="wrap_content", h="wrap_content", s="", visible=True, bold=False):
        return ('<TextView android:id="@+id/%s" android:layout_width="%s" android:layout_height="%s" android:textSize="%ssp" android:textColor="%s" android:fontFamily="%s" '
                'android:singleLine="true" android:ellipsize="end" android:includeFontPadding="false"%s %s android:text="%s" />') % (
                id, w, h, size, self.c(colour), "sans-serif" if bold else "sans-serif-medium" if medium else "sans-serif", (' android:textStyle="bold"' if bold else "") + ("" if visible else ' android:visibility="gone"'), extra, s)

    def image(self, id, size, src, tint=None, extra="", visible=True):
        return '<ImageView android:id="@+id/%s" android:layout_width="%sdp" android:layout_height="%sdp" android:src="@drawable/%s"%s%s %s />' % (
            id, size, size, src, ' android:tint="%s"' % self.c(tint) if tint else "", "" if visible else ' android:visibility="gone"', extra)

    def percent(self, size, status=14, gap=8):
        out = [self.image("battery_icon", round(size * .95), "bat_none_" + self.t, extra='android:layout_marginEnd="%ddp"' % gap)]
        for k, colour in (("ink", "ink"), ("quiet", "quiet"), ("low", "orange"), ("critical", "red")): out.append(self.text("percent_" + k, size, colour, visible=k == "ink", s="--%"))
        if status:
            for k, colour in (("accent", "accent_text"), ("quiet", "quiet")):
                out.append(self.text("status_" + k, status, colour, w="0dp", extra='android:layout_weight="1" android:layout_marginStart="%ddp"' % (gap + 2), visible=k == "quiet"))
        return "\n".join(out)

    def row(self, i, look, wide, visible, name=16):
        """look: on (connected), sent (asked for, not confirmed), off."""
        ink = "on_active" if look == "on" else "ink"
        p = "r%d_%s" % (i, look)
        parts = [self.text(p + "_number", 17 if wide else 16, ink, w="%ddp" % (24 if wide else 18), s=str(i), bold=look == "on")]
        parts.append(self.image(p + "_icon", 28 if wide else 24, "i_monitor", ink, 'android:layout_marginStart="%ddp" android:layout_marginEnd="%ddp"' % ((12, 18) if wide else (8, 12))))
        parts.append(self.text(p + "_name", 17 if wide else name, ink, w="0dp", extra='android:layout_weight="1" android:layout_marginEnd="8dp"', bold=look == "on"))
        parts += self.tail(i, look, 24)
        return self.box(p, look, parts, visible, 'android:layout_width="match_parent" android:layout_height="match_parent" android:paddingStart="%ddp" android:paddingEnd="%ddp"' % ((20, 18) if wide else (14, 14)))

    def tail(self, i, look, size):
        p = "r%d_%s" % (i, look)
        if look == "on": return ['<ImageView android:layout_width="%ddp" android:layout_height="%ddp" android:src="@drawable/tick_%s" />' % (size + 2, size + 2, self.t)]
        if look == "sent": return [self.image(p + "_mark", size - 2, "i_arrow", "ink")]
        return [self.image(p + "_circle", size, "i_circle", "ring"), self.image(p + "_warn", size, "i_warn", "red", visible=False),
                '<ProgressBar android:id="@+id/%s_wait" style="@android:style/Widget.Material.ProgressBar.Small" android:layout_width="%ddp" android:layout_height="%ddp" android:indeterminateTint="%s" android:visibility="gone" />' % (p, size, size, self.c("accent"))]

    def box(self, id, look, parts, visible, attrs, gravity="center_vertical"):
        return '<LinearLayout android:id="@+id/%s" android:orientation="horizontal" android:gravity="%s" android:background="@drawable/row_%s_%s"%s %s>\n%s\n</LinearLayout>' % (
            id, gravity, look, self.t, "" if visible else ' android:visibility="gone"', attrs, "\n".join(parts))

    def rows(self, wide, name=16):
        out = []
        for i in (1, 2, 3):
            if i > 1: out.append('<ImageView android:id="@+id/r%d_line" android:layout_width="match_parent" android:layout_height="1dp" android:layout_marginStart="16dp" android:layout_marginEnd="16dp" android:layout_marginTop="3dp" android:layout_marginBottom="3dp" android:background="%s" />' % (i, self.c("divider")))
            out.append('<FrameLayout android:id="@+id/r%d" android:layout_width="match_parent" android:layout_height="0dp" android:layout_weight="1" android:minHeight="40dp">\n%s\n</FrameLayout>' % (
                i, "\n".join(self.row(i, look, wide, look == "off", name) for look in ("on", "sent", "off"))))
        return "\n".join(out)

    def cells(self, names):
        """Three buttons side by side."""
        out = []
        for i in (1, 2, 3):
            looks = []
            for look in ("on", "sent", "off"):
                ink = "on_active" if look == "on" else "ink"
                p = "r%d_%s" % (i, look)
                parts = [self.text(p + "_number", 15, ink, s=str(i), extra='android:layout_marginEnd="%ddp"' % (8 if names else 6), bold=look == "on")]
                if names:
                    if look == "on": parts.insert(0, self.image(p + "_mark", 16, "check", ink, 'android:layout_marginEnd="6dp"'))
                    if look == "sent": parts.insert(0, self.image(p + "_mark", 16, "i_arrow", ink, 'android:layout_marginEnd="6dp"'))
                    parts.append(self.text(p + "_name", 15, ink, bold=look == "on"))
                else: parts.append(self.image(p + "_icon", 22, "i_monitor", ink))
                if look == "off":
                    parts.append(self.image(p + "_warn", 16, "i_warn", "red", 'android:layout_marginStart="6dp"', visible=False))
                    parts.append(self.tail(i, look, 18)[2].replace('android:visibility', 'android:layout_marginStart="6dp" android:visibility'))
                looks.append(self.box(p, look, parts, look == "off", 'android:layout_width="match_parent" android:layout_height="match_parent" android:paddingStart="4dp" android:paddingEnd="4dp"', "center"))
            out.append('<FrameLayout android:id="@+id/r%d" android:layout_width="%s" android:layout_height="match_parent" android:layout_weight="1" android:layout_marginStart="2dp" android:layout_marginEnd="2dp">\n%s\n</FrameLayout>' % (i, "wrap_content" if names else "0dp", "\n".join(looks)))
        return "\n".join(out)

    def mouse(self, attrs): return '<ImageView android:id="@+id/mouse" %s android:scaleType="fitCenter" android:src="@drawable/mouse_%s" />' % (attrs, self.t)
    def note(self): return self.text("note", 13, "accent_text", medium=False, w="match_parent", visible=False).replace('android:singleLine="true"', 'android:maxLines="3"')
    def bar(self, upright, margin): return '<ImageView android:id="@+id/divider" android:layout_width="%s" android:layout_height="%s" android:%s="%ddp" android:%s="%ddp" android:background="%s" />' % (
        ("1dp", "match_parent", "layout_marginTop", margin, "layout_marginBottom", margin, self.c("divider")) if upright else ("match_parent", "1dp", "layout_marginStart", margin, "layout_marginEnd", margin, self.c("divider")))

    def wide(self, roomy=True):
        """Two columns. Under 560 dp everything is a little smaller, so names still fit."""
        weight, start, end, title, percent, status = (43, 22, 12, 21, 26, 14) if roomy else (37, 16, 6, 18, 21, 12)
        return '''<LinearLayout android:id="@+id/left" android:layout_width="0dp" android:layout_height="match_parent" android:layout_weight="%d" android:orientation="vertical" android:paddingStart="%ddp" android:paddingEnd="%ddp" android:paddingTop="16dp" android:paddingBottom="14dp">
%s
%s
%s
<LinearLayout android:id="@+id/battery" android:layout_width="match_parent" android:layout_height="wrap_content" android:minHeight="34dp" android:gravity="center_vertical" android:orientation="horizontal">
%s
</LinearLayout>
</LinearLayout>
%s
<LinearLayout android:id="@+id/rows" android:layout_width="0dp" android:layout_height="match_parent" android:layout_weight="%d" android:orientation="vertical" android:padding="8dp">
%s
</LinearLayout>
%s''' % (weight, start, end, self.text("title", title, "ink", w="match_parent", s="MX Master 3S"), self.note(),
         self.mouse('android:layout_width="match_parent" android:layout_height="0dp" android:layout_weight="1" android:layout_marginTop="4dp" android:layout_marginBottom="2dp"'),
         self.percent(percent, status, 8 if roomy else 6), self.bar(True, 16), 100 - weight, self.rows(roomy, 15), self.setup())

    def tall(self):
        return '''<LinearLayout android:layout_width="match_parent" android:layout_height="wrap_content" android:orientation="horizontal" android:gravity="center_vertical" android:paddingStart="14dp" android:paddingEnd="14dp" android:paddingTop="12dp" android:paddingBottom="8dp">
%s
<LinearLayout android:id="@+id/left" android:layout_width="0dp" android:layout_height="wrap_content" android:layout_weight="1" android:orientation="vertical" android:layout_marginStart="12dp">
%s
%s
<LinearLayout android:id="@+id/battery" android:layout_width="match_parent" android:layout_height="wrap_content" android:minHeight="30dp" android:gravity="center_vertical" android:orientation="horizontal">
%s
</LinearLayout>
</LinearLayout>
</LinearLayout>
%s
<LinearLayout android:id="@+id/rows" android:layout_width="match_parent" android:layout_height="0dp" android:layout_weight="1" android:orientation="vertical" android:padding="8dp">
%s
</LinearLayout>
%s''' % (self.mouse('android:layout_width="104dp" android:layout_height="57dp"'), self.text("title", 17, "ink", w="match_parent", s="MX Master 3S"), self.note(), self.percent(20, 13, 6), self.bar(False, 16), self.rows(False), self.setup(True))

    def strip(self, names):
        return '''%s
<LinearLayout android:id="@+id/battery" android:layout_width="wrap_content" android:layout_height="match_parent" android:gravity="center_vertical" android:orientation="horizontal" android:paddingStart="%ddp" android:paddingEnd="12dp">
%s
</LinearLayout>
%s
<LinearLayout android:id="@+id/rows" android:layout_width="0dp" android:layout_height="match_parent" android:layout_weight="1" android:orientation="horizontal" android:baselineAligned="false" android:padding="8dp">
%s
</LinearLayout>
%s''' % (self.mouse('android:layout_width="86dp" android:layout_height="match_parent" android:layout_marginStart="12dp"') if names else "", 8 if names else 14, self.percent(19 if names else 17, 0, 6), self.bar(True, 14), self.cells(names), self.setup())

    # Shown in place of the devices until the mouse has been checked once.
    def setup(self, upright=False): return self.text("setup", 16, "ink", w="match_parent" if upright else "0dp", h="0dp" if upright else "match_parent", extra='android:layout_weight="57" android:gravity="center"', s="Tap to set up", visible=False)

    def write(self, name, upright, body):
        save("layout/w_%s_%s.xml" % (name, self.t), '''<FrameLayout %s android:id="@android:id/background" android:layout_width="match_parent" android:layout_height="match_parent">
<ImageView android:id="@+id/card" android:layout_width="match_parent" android:layout_height="match_parent" android:scaleType="fitXY" android:src="@drawable/card_%s" />
<LinearLayout android:layout_width="match_parent" android:layout_height="match_parent" android:orientation="%s" android:baselineAligned="false">
%s
</LinearLayout>
</FrameLayout>
''' % (NS, self.t, "vertical" if upright else "horizontal", body))


class Skinned(Body):
    """The five other themes. The same ids as Studio's layouts, so one piece of code fills all of them."""
    def __init__(self, token):
        Body.__init__(self, token)
        self.skin = token.split("_")[0]
        self.margin = 5 if self.skin == "signal" else 4

    def level(self, prefix, w, h):
        """Four colours of the same picture; the app shows the one that fits."""
        return "\n".join('<ImageView android:id="@+id/level_%s" android:layout_width="%sdp" android:layout_height="%sdp" android:src="@drawable/%s_0" android:tint="%s"%s />' % (
            k, w, h, prefix, self.c("accent" if k == "ink" else colour), "" if k == "ink" else ' android:visibility="gone"') for k, colour in STATES)

    def mark(self, size, attrs=""):
        """The mouse: only its outline, with a ring around it, or filled up like a glass."""
        inner = size if self.skin != "iris" else round(size * .56)
        pic = '<ImageView android:id="@+id/mouse" android:layout_width="%ddp" android:layout_height="%ddp" android:layout_gravity="center" android:src="@drawable/m_mouse" android:tint="%s" />' % (inner, inner, self.c("ink"))
        under = self.level("dial" if self.skin == "iris" else "fill", size, size) if self.skin in ("iris", "glacier") else ""
        return '<FrameLayout android:id="@+id/mark" android:layout_width="%ddp" android:layout_height="%ddp" %s>\n%s\n%s\n</FrameLayout>' % (size, size, attrs, under, pic)

    def digits(self, height):
        """The percentage in dots, with ten lamps under it."""
        w, out = round(height * 5 / 7, 1), []
        for k, colour in STATES:
            tint = self.c("accent_text" if k == "ink" else colour)
            row = "\n".join('<ImageView android:id="@+id/dot%d_%s" android:layout_width="%sdp" android:layout_height="%ddp"%s android:src="@drawable/dot_dash" android:tint="%s"%s />' % (
                i, k, w, height, ' android:layout_marginEnd="%.1fdp"' % (height / 7) if i < 4 else "", tint, ' android:visibility="gone"' if i == 3 else "") for i in (1, 2, 3, 4))
            out.append('<LinearLayout android:id="@+id/percent_%s" android:layout_width="wrap_content" android:layout_height="wrap_content" android:orientation="vertical"%s>\n<LinearLayout android:layout_width="wrap_content" android:layout_height="wrap_content" android:orientation="horizontal">\n%s\n</LinearLayout>\n<ImageView android:id="@+id/seg_%s" android:layout_width="%sdp" android:layout_height="%sdp" android:layout_marginTop="%sdp" android:scaleType="fitXY" android:src="@drawable/seg_0" android:tint="%s" />\n</LinearLayout>' % (
                k, "" if k == "ink" else ' android:visibility="gone"', row, k, round(w * 3 + height / 7 * 2, 1), round(height * .24, 1), round(height * .2, 1), tint))
        return "\n".join(out)

    def percent(self, size, status=12, gap=6):
        sign = self.image("battery_icon", round(size * .95), "bat_none_" + self.t, extra='android:layout_marginEnd="%ddp"' % gap, visible=self.skin in ("graphite", "porcelain"))
        if self.skin == "signal": figures = [self.digits(round(size * 1.05))]
        else: figures = [self.text("percent_" + k, size, "accent_text" if k == "ink" and self.skin == "iris" else "ink" if k == "ink" else colour, visible=k == "ink", s="--%") for k, colour in STATES]
        words = [self.text("status_" + k, status, colour, extra='android:layout_marginStart="%ddp"' % (gap + 2), visible=k == "quiet") for k, colour in (("accent", "accent_text"), ("quiet", "quiet"))] if status else []
        inside = "\n".join([sign] + figures)
        if self.skin == "porcelain": inside = '<LinearLayout android:layout_width="wrap_content" android:layout_height="%ddp" android:gravity="center_vertical" android:orientation="horizontal" android:background="@drawable/badge_%s" android:paddingStart="12dp" android:paddingEnd="12dp">\n%s\n</LinearLayout>' % (round(size * 1.85), self.t, inside)
        return "\n".join([inside] + words)

    def number(self, i, look, size):
        ink = "on_active" if look == "on" else "ink"
        p = "r%d_%s_number" % (i, look)
        if self.skin not in ("graphite", "iris"): return self.text(p, size, ink, s=str(i), bold=look == "on")
        back = "" if look == "on" else ' android:background="@drawable/%s_%s"' % ("key" if self.skin == "graphite" else "dot", self.t)
        return self.text(p, size - 2, ink, w="21dp", h="21dp", s=str(i), bold=look == "on", extra='android:gravity="center"' + back)

    def corner(self, i, look, size, small=False):
        """What stands in the corner of a tile: tick, arrow, warning or turning ring."""
        p, at = "r%d_%s" % (i, look), 'android:layout_gravity="top|end" android:layout_marginTop="%ddp" android:layout_marginEnd="%ddp"' % ((4, 5) if small and SKINS.get(self.skin, (0, 0, 14))[2] <= 14 else (6, 7) if small else (7, 8))
        if look == "on": return '<ImageView android:layout_width="%ddp" android:layout_height="%ddp" android:src="@drawable/tick_%s" %s />' % (size, size, self.t, at)
        if look == "sent": return self.image(p + "_mark", size, "i_arrow", "ink", at)
        return self.image(p + "_warn", size, "i_warn", "red", at, visible=False) + '\n<ProgressBar android:id="@+id/%s_wait" style="@android:style/Widget.Material.ProgressBar.Small" android:layout_width="%ddp" android:layout_height="%ddp" android:indeterminateTint="%s" android:visibility="gone" %s />' % (p, size, size, self.c("accent"), at)

    def tiles(self, names=True, icon=28, corner=17, name=14, small=False, apart=False):
        """Three devices side by side, each with its picture over its name. small: only pictures, for a phone."""
        out = []
        for i in (1, 2, 3):
            looks = []
            for look in ("on", "sent", "off"):
                ink, p = "on_active" if look == "on" else "ink", "r%d_%s" % (i, look)
                apart = apart or small or self.skin in ("porcelain", "signal", "studio")            # the number stands in the corner, as on a key
                short = self.skin == "glacier" and look == "off" and not small
                pic = self.image(p + "_icon", icon, "i_monitor", ink)
                word = [] if apart else [self.number(i, look, name)]
                if names and not short: word.append(self.text(p + "_name", name, ink, bold=look == "on", extra='android:gravity="center"' + ("" if apart else ' android:layout_marginStart="%ddp"' % (7 if self.skin != "glacier" else 6))).replace('android:singleLine="true"', 'android:maxLines="2"'))
                under = '<LinearLayout android:layout_width="wrap_content" android:layout_height="wrap_content" android:layout_marginTop="5dp" android:gravity="center_vertical" android:orientation="horizontal">\n%s\n</LinearLayout>' % "\n".join(word) if word else ""
                middle = '<LinearLayout android:layout_width="match_parent" android:layout_height="match_parent" android:gravity="center" android:orientation="vertical" android:paddingStart="5dp" android:paddingEnd="5dp"%s>\n%s\n%s\n</LinearLayout>' % (' android:paddingTop="%ddp"' % (8 if small else 4 if icon <= 24 else 10) if apart else "", pic, under)
                away = 9 if SKINS.get(self.skin, (0, 0, 14))[2] > 14 else 7        # clear of a round corner
                top = self.number(i, look, name).replace(' android:text="', ' android:layout_gravity="top|start" android:layout_marginStart="7dp" android:layout_marginTop="6dp" android:text="') if apart and not small and self.skin in ("graphite", "iris") else self.text(p + "_number", name, ink, s=str(i), bold=look == "on", extra='android:layout_gravity="top|start" android:layout_marginStart="%ddp" android:layout_marginTop="%ddp"' % ((away, away - 3) if small else (10, 7))) if apart else ""
                looks.append('<FrameLayout android:id="@+id/%s" android:layout_width="match_parent" android:layout_height="match_parent" android:background="@drawable/row_%s_%s"%s>\n%s\n%s\n%s\n</FrameLayout>' % (
                    p, look, self.t, "" if look == "off" else ' android:visibility="gone"', middle, top, self.corner(i, look, corner, small)))
            wide = self.skin == "glacier" and names
            out.append('<FrameLayout android:id="@+id/r%d" android:layout_width="%s" android:layout_height="match_parent" android:layout_weight="1" android:minWidth="%ddp" android:layout_marginStart="%ddp" android:layout_marginEnd="%ddp">\n%s\n</FrameLayout>' % (i, "wrap_content" if wide else "0dp", 40 if small else 48, 2 if small else self.margin, 2 if small else self.margin, "\n".join(looks)))
        return "\n".join(out)

    def across(self, body, attrs='android:layout_width="match_parent" android:layout_height="0dp"', pad=8):
        return '<LinearLayout android:id="@+id/rows" %s android:layout_weight="1" android:orientation="horizontal" android:baselineAligned="false" android:paddingStart="%ddp" android:paddingEnd="%ddp" android:paddingTop="%ddp" android:paddingBottom="%ddp">\n%s\n</LinearLayout>' % (attrs, pad, pad, ((10 if pad > 6 else 5) if self.skin == "porcelain" else 2) if "0dp" in attrs.split("height")[1] else pad + 2, pad + 2, body)

    def power(self, size, status=12, attrs=""):
        return '<LinearLayout android:id="@+id/battery" android:layout_width="wrap_content" android:layout_height="wrap_content" android:minHeight="34dp" android:gravity="center_vertical" android:orientation="horizontal" %s>\n%s\n</LinearLayout>' % (attrs, self.percent(size, status))

    def names(self, size, title_width="match_parent"):
        return self.text("title", size, "ink", w=title_width, s="MX Master 3S") + "\n" + self.note()

    def words(self, w="match_parent", size=12): return "\n".join(self.text("status_" + k, size, colour, w=w, visible=k == "quiet") for k, colour in (("accent", "accent_text"), ("quiet", "quiet")))

    def head(self, size, title, percent, side=14, narrow=False):
        """The line on top: mouse, name, battery."""
        return '<LinearLayout android:layout_width="match_parent" android:layout_height="wrap_content" android:minHeight="%ddp" android:gravity="center_vertical" android:orientation="horizontal" android:paddingStart="%ddp" android:paddingEnd="%ddp" android:paddingTop="8dp" android:paddingBottom="4dp">\n%s\n<LinearLayout android:id="@+id/left" android:layout_width="0dp" android:layout_height="wrap_content" android:layout_weight="1" android:orientation="vertical" android:layout_marginStart="10dp" android:layout_marginEnd="8dp">\n%s\n</LinearLayout>\n%s\n</LinearLayout>%s' % (
            size + 12, side, side, self.mark(size), self.names(title) + ("\n" + self.words() if narrow else ""), self.power(percent, 0 if narrow else 12), "\n" + self.bar(False, 12) if self.skin == "porcelain" else "")

    def wide(self, roomy=True):
        big = 1 if roomy else 0
        if self.skin == "glacier":
            left = '<LinearLayout android:id="@+id/left" android:layout_width="wrap_content" android:layout_height="match_parent" android:gravity="center_vertical" android:orientation="horizontal" android:paddingStart="%ddp" android:paddingEnd="%ddp">\n%s\n<LinearLayout android:layout_width="%ddp" android:layout_height="wrap_content" android:orientation="vertical" android:layout_marginStart="4dp">\n%s\n%s\n%s\n</LinearLayout>\n</LinearLayout>' % (
                10 + 6 * big, 8 + 4 * big, self.mark(66 + 18 * big), 92 + 10 * big, self.power(24 + 4 * big, 0), self.names(13 + big).replace('android:maxLines="3"', 'android:maxLines="4"').replace('android:textSize="13sp" android:textColor="%s"' % self.c("accent_text"), 'android:textSize="12sp" android:textColor="%s"' % self.c("accent_text")), self.words())
            return "\n".join([left, self.bar(True, 18), self.across(self.tiles(icon=30 + 4 * big, name=14 + big), 'android:layout_width="0dp" android:layout_height="match_parent"'), self.setup()])
        if self.skin == "signal":
            left = '<LinearLayout android:id="@+id/left" android:layout_width="%ddp" android:layout_height="match_parent" android:gravity="center_vertical" android:orientation="vertical" android:background="@drawable/inset_%s" android:layout_marginStart="10dp" android:layout_marginTop="10dp" android:layout_marginBottom="10dp" android:paddingStart="12dp" android:paddingEnd="10dp">\n<LinearLayout android:layout_width="match_parent" android:layout_height="wrap_content" android:gravity="center_vertical" android:orientation="horizontal">\n%s\n%s\n</LinearLayout>\n%s\n%s\n%s\n</LinearLayout>' % (
                140 + 40 * big, self.t, self.mark(24 + 4 * big), self.text("title", 12.5 + 2.5 * big, "ink", w="0dp", extra='android:layout_weight="1" android:layout_marginStart="6dp"', s="MX Master 3S"), self.note(),
                self.power(24 + 7 * big, 0, 'android:layout_marginTop="4dp" android:layout_marginBottom="3dp"'), self.words())
            return "\n".join([left, self.across(self.tiles(icon=30 + 4 * big, name=14), 'android:layout_width="0dp" android:layout_height="match_parent"', 7), self.setup()])
        return "\n".join([self.head((44 if self.skin == "iris" else 34) + 4 * big, 17 + big, 17 + 2 * big), self.across(self.tiles(icon=28 + 4 * big, name=14 + big)), self.setup(True)])
    def icons(self):
        """2 x 1 on a phone: only the three devices."""
        return self.across(self.tiles(False, 22, 13, 11, True), 'android:layout_width="match_parent" android:layout_height="match_parent"', 4) + "\n" + self.setup()

    def chip(self):
        """4 x 1 on a phone: battery and three devices."""
        return "\n".join(['<LinearLayout android:id="@+id/battery" android:layout_width="wrap_content" android:layout_height="match_parent" android:gravity="center_vertical" android:orientation="horizontal" android:paddingStart="12dp" android:paddingEnd="8dp">\n%s\n</LinearLayout>' % self.percent(16, 0, 5),
                          self.across(self.tiles(False, 24, 14, 12, True), 'android:layout_width="0dp" android:layout_height="match_parent"', 5), self.setup()])

    def lying(self):
        """4 x 2 on a phone: everything."""
        return "\n".join([self.head(32 if self.skin != "iris" else 40, 15, 17, 14, True), self.across(self.tiles(True, 24, 15, 13, apart=self.skin != "glacier"), pad=6), self.setup(True)])
    upright = property(lambda self: self.skin not in ("glacier", "signal"))

    def rows(self, wide, name=15):
        """The devices under each other, for a tall widget."""
        out = []
        for i in (1, 2, 3):
            looks = []
            for look in ("on", "sent", "off"):
                ink, p = "on_active" if look == "on" else "ink", "r%d_%s" % (i, look)
                parts = [self.number(i, look, 15), self.image(p + "_icon", 22, "i_monitor", ink, 'android:layout_marginStart="10dp" android:layout_marginEnd="11dp"'), self.text(p + "_name", name, ink, w="0dp", extra='android:layout_weight="1" android:layout_marginEnd="6dp"', bold=look == "on")]
                parts += [t.replace(' android:id="@+id/%s_circle"' % p, ' android:id="@+id/%s_circle"' % p) for t in self.tail(i, look, 20)]
                looks.append(self.box(p, look, parts, look == "off", 'android:layout_width="match_parent" android:layout_height="match_parent" android:paddingStart="13dp" android:paddingEnd="13dp"'))
            if i > 1: out.append('<ImageView android:id="@+id/r%d_line" android:layout_width="match_parent" android:layout_height="6dp" />' % i)
            out.append('<FrameLayout android:id="@+id/r%d" android:layout_width="match_parent" android:layout_height="0dp" android:layout_weight="1" android:minHeight="40dp">\n%s\n</FrameLayout>' % (i, "\n".join(looks)))
        return "\n".join(out)

    def tall(self):
        return "\n".join([self.head(46 if self.skin in ("iris", "glacier") else 34, 16, 18, 16, True), '<LinearLayout android:id="@+id/rows" android:layout_width="match_parent" android:layout_height="0dp" android:layout_weight="1" android:orientation="vertical" android:paddingStart="10dp" android:paddingEnd="10dp" android:paddingTop="4dp" android:paddingBottom="11dp">\n%s\n</LinearLayout>' % self.rows(False), self.setup(True)])

    def strip(self, names):
        mark = self.mark(38 if self.skin == "iris" else 32, 'android:layout_marginStart="12dp" android:layout_gravity="center_vertical"') if names else ""
        return "\n".join([mark, '<LinearLayout android:id="@+id/battery" android:layout_width="wrap_content" android:layout_height="match_parent" android:gravity="center_vertical" android:orientation="horizontal" android:paddingStart="%ddp" android:paddingEnd="10dp">\n%s\n</LinearLayout>' % (6 if names else 14, self.percent(17 if names else 16, 0, 5)),
                          self.bar(True, 14), '<LinearLayout android:id="@+id/rows" android:layout_width="0dp" android:layout_height="match_parent" android:layout_weight="1" android:orientation="horizontal" android:baselineAligned="false" android:padding="8dp">\n%s\n</LinearLayout>' % self.cells(names), self.setup()])


class Handy(Skinned):
    """Studio on a phone, with the photo of the mouse."""
    def __init__(self, theme):
        Skinned.__init__(self, theme)
        self.skin = "studio"
    def mark(self, size, attrs=""): return self.mouse('android:layout_width="%ddp" android:layout_height="%ddp" %s' % (round(size * 1.82), size, attrs))
    def percent(self, size, status=12, gap=6): return Body.percent(self, size, 0, gap)


if __name__ == "__main__":
    colours(); shapes(); icons()
    vector("check", [line("M5,12.6L10,17.4L19.4,7.4", width=2.6)])
    # Two bridges side by side, as on the PC.
    vector("logo", ['<path android:fillColor="#FFA34D2D" android:pathData="M11,0h14a11,11 0 0,1 11,11v14a11,11 0 0,1 -11,11H11a11,11 0 0,1 -11,-11V11a11,11 0 0,1 11,-11z" />',
                    line("M8,24V14a5,5 0 0,1 10,0v8a5,5 0 0,0 10,0V12", width=2.4), line("M13,24V16M23,12V20", width=2.4)], 36, 36)
    for t in THEMES:
        b = Body(t)
        b.write("wide", False, b.wide())
        b.write("mid", False, b.wide(False))
        b.write("tall", True, b.tall())
        b.write("bar", False, b.strip(True))
        b.write("mini", False, b.strip(False))
        b = Handy(t)
        for name, upright, body in (("icons", False, b.icons), ("chip", False, b.chip), ("card", True, b.lying)): b.write(name, upright, body())
    for t in MORE:
        b = Skinned(t)
        for name, upright, body in (("icons", False, b.icons), ("chip", False, b.chip), ("card", True, b.lying)): b.write(name, upright, body())
        b.write("wide", b.upright, b.wide())
        b.write("mid", b.upright, b.wide(False))
        b.write("tall", True, b.tall())
        b.write("bar", False, b.strip(True))
        b.write("mini", False, b.strip(False))
    # What Android shows while the first drawing is on its way.
    for folder, kind in (("layout", "chip"), ("layout-sw600dp", "wide")):
        with open(os.path.join(RES, "layout", "w_%s_auto.xml" % kind)) as f: save(folder + "/w_first.xml", f.read().split("-->", 1)[1].lstrip())
