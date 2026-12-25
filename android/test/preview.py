#!/usr/bin/env python3
"""Draws the widget from its real layout files and from what the app itself sets, without a tablet.
usage: preview.py <file with Draw's output> <folder for pictures>
It follows Android's layout rules for the few parts the widget uses, and says so when something doesn't fit."""
import io, json, os, re, sys, xml.etree.ElementTree as ET
import cairosvg
from PIL import Image, ImageDraw, ImageFont
RES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "app", "res")
A = "{http://schemas.android.com/apk/res/android}"
D = 2.0
COL = {e.get("name"): e.text for e in ET.parse(RES + "/values/colors.xml").getroot() if e.tag == "color"}
FONT = {m: "/usr/share/fonts/truetype/roboto/unhinted/RobotoTTF/Roboto-%s.ttf" % (("Regular", "Medium", "Bold")[m]) for m in (0, 1, 2)}
problems = []
GAP = 20

def colour(v):
    v = COL[v[7:]] if v.startswith("@color/") else v
    v = v[1:]
    a = int(v[:2], 16) if len(v) == 8 else 255
    v = v[-6:]
    return tuple(int(v[i:i + 2], 16) for i in (0, 2, 4)) + (a,)

def css(v): c = colour(v); return "rgb(%d,%d,%d)" % c[:3], c[3] / 255
def dim(v): return float(re.match(r"-?[\d.]+", v).group()) * D

def drawable(name, w, h, tint=None):
    w, h = max(1, round(w)), max(1, round(h))
    png = RES + "/drawable-nodpi/%s.png" % name
    if os.path.exists(png):
        return Image.open(png).convert("RGBA").resize((w, h), Image.LANCZOS)
    r = ET.parse(RES + "/drawable/%s.xml" % name).getroot()
    if r.tag == "ripple": r = r.find("item")[0]
    return paint(r, w, h, tint)

def paint(r, w, h, tint=None):
    if r.tag == "layer-list":
        im = Image.new("RGBA", (w, h))
        for i in r:
            l, t, e, b = [round(dim(i.get(A + k, "0"))) for k in ("left", "top", "right", "bottom")]
            im.alpha_composite(paint(i[0], w - l - e, h - t - b), (l, t))
        return im
    if r.tag == "vector":
        body = ""
        for p in r:
            s = '<path d="%s" fill="%s" fill-opacity="%f"' % ((p.get(A + "pathData"),) + (css(p.get(A + "fillColor")) if p.get(A + "fillColor") else ("none", 1)))
            if p.get(A + "strokeColor"): s += ' stroke="%s" stroke-width="%s" stroke-linecap="%s" stroke-linejoin="round" stroke-opacity="%f"' % (css(p.get(A + "strokeColor"))[0], p.get(A + "strokeWidth"), p.get(A + "strokeLineCap", "butt"), css(p.get(A + "strokeColor"))[1])
            body += s + "/>"
        svg = '<svg xmlns="http://www.w3.org/2000/svg" preserveAspectRatio="none" viewBox="0 0 %s %s">%s</svg>' % (r.get(A + "viewportWidth"), r.get(A + "viewportHeight"), body)
    elif r.tag == "shape":
        f, fo = css(r.find("solid").get(A + "color")); rad = min(dim(r.find("corners").get(A + "radius")), h / 2, w / 2); st = r.find("stroke"); sw = dim(st.get(A + "width")) if st is not None else 0
        svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d"><rect x="%f" y="%f" width="%f" height="%f" rx="%f" fill="%s" fill-opacity="%f"%s/></svg>' % (w, h, sw / 2, sw / 2, w - sw, h - sw, rad, f, fo, ' stroke="%s" stroke-width="%f"' % (css(st.get(A + "color"))[0], sw) if sw else "")
    else: raise SystemExit("unknown drawing: " + r.tag)
    im = Image.open(io.BytesIO(cairosvg.svg2png(svg.encode(), output_width=w, output_height=h))).convert("RGBA")
    if tint: t = Image.new("RGBA", im.size, tint); t.putalpha(im.getchannel("A")); im = t
    return im

class V:
    def __init__(self, e, sets, name):
        self.e, self.tag = e, e.tag
        if e.tag not in ("FrameLayout", "LinearLayout", "TextView", "ImageView", "ProgressBar"): problems.append("a widget may not contain " + e.tag)
        self.id = (e.get(A + "id") or "").split("/")[-1]
        self.set = sets.get(self.id, {}); self.scene = name
        vis = self.set.get("visible"); self.vis = {0: "visible", 4: "invisible", 8: "gone"}[vis] if vis is not None else e.get(A + "visibility", "visible")
        self.kids = [V(k, sets, name) for k in e]
        self.pad = [dim(e.get(A + "padding" + s, e.get(A + "padding", "0"))) for s in ("Start", "Top", "End", "Bottom")]
        self.mar = [dim(e.get(A + "layout_margin" + s, "0")) for s in ("Start", "Top", "End", "Bottom")]
        self.lw, self.lh = e.get(A + "layout_width"), e.get(A + "layout_height"); self.weight = float(e.get(A + "layout_weight", 0))
        if self.tag == "TextView":
            self.size = float(e.get(A + "textSize")[:-2]) * D; self.font = ImageFont.truetype(FONT[2 if e.get(A + "textStyle") == "bold" else e.get(A + "fontFamily") == "sans-serif-medium"], round(self.size)); self.text = self.set.get("text", e.get(A + "text", "")); self.lines = int(e.get(A + "maxLines", 1))

    def wrap(self, w):
        if self.lines == 1 or self.font.getlength(self.text) <= w: return [self.text]
        out, cur = [], ""
        for word in re.findall(r"\S+?-|\S+\s*", self.text):           # a line may also end after a hyphen
            if not cur or self.font.getlength((cur + word).rstrip()) <= w: cur += word
            else: out.append(cur.rstrip()); cur = word
        out.append(cur)
        return out[:self.lines - 1] + ["".join(out[self.lines - 1:]).rstrip()]

    def want(self, w):
        """Natural size when up to w wide."""
        if self.tag == "TextView":
            ls = self.wrap(w - self.pad[0] - self.pad[2]); return max(self.font.getlength(l) for l in ls) + 1 + self.pad[0] + self.pad[2], len(ls) * self.size * 1.18 + self.pad[1] + self.pad[3]
        ks = [k for k in self.kids if k.vis != "gone"]; W = H = 0
        if self.tag == "LinearLayout" and self.e.get(A + "orientation") == "horizontal":        # what has no width of its own gets what is left
            left = w - self.pad[0] - self.pad[2]
            for k in ks:
                left -= k.mar[0] + k.mar[2]
                if not (k.weight and k.lw == "0dp"): left -= min(left, k.natural(left)[0])
            took = 0
            for k in ks:
                own = k.weight and k.lw == "0dp"; room = max(0, left) if own else w - self.pad[0] - self.pad[2] - took - k.mar[0] - k.mar[2]
                kw, kh = k.natural(room); kw = min(kw, room) if k.tag != "ImageView" else kw; took += kw + k.mar[0] + k.mar[2]; W += kw + k.mar[0] + k.mar[2]; H = max(H, kh + k.mar[1] + k.mar[3])
            return W + self.pad[0] + self.pad[2], H + self.pad[1] + self.pad[3]
        for k in ks:
            kw, kh = k.natural(w - self.pad[0] - self.pad[2] - k.mar[0] - k.mar[2]); kw += k.mar[0] + k.mar[2]; kh += k.mar[1] + k.mar[3]
            if self.tag == "LinearLayout" and self.e.get(A + "orientation") == "horizontal": W += kw; H = max(H, kh)
            elif self.tag == "LinearLayout": H += kh; W = max(W, kw)
            else: W, H = max(W, kw), max(H, kh)
        return W + self.pad[0] + self.pad[2], H + self.pad[1] + self.pad[3]

    def natural(self, w):
        nw, nh = self.want(w)
        f = lambda s, n: n if s in ("wrap_content", "match_parent", "0dp") else dim(s)
        return max(f(self.lw, nw), dim(self.e.get(A + "minWidth", "0"))), max(f(self.lh, nh), dim(self.e.get(A + "minHeight", "0")))

    def place(self, x, y, w, h, im, clip):
        if self.vis != "visible": return
        self.box = (x, y, w, h)
        bg = self.e.get(A + "background")
        if bg: im.alpha_composite(Image.new("RGBA", (max(1, round(w)), max(1, round(h))), colour(bg)) if bg.startswith("@color") else drawable(bg[10:], w, h), (round(x), round(y)))
        if self.set.get("tap", "").startswith("tap") and self.id[:1] == "r" and (w < 39.5 * D or h < 39.5 * D): problems.append("%s: %s is %d x %d dp, small for a finger" % (self.scene, self.id, w / D, h / D))
        ix, iy, iw, ih = x + self.pad[0], y + self.pad[1], w - self.pad[0] - self.pad[2], h - self.pad[1] - self.pad[3]
        ks = [k for k in self.kids if k.vis != "gone"]
        if self.tag == "FrameLayout":
            for k in ks:
                nw, nh = k.natural(iw); kw = iw - k.mar[0] - k.mar[2] if k.lw == "match_parent" else min(nw, iw); kh = ih - k.mar[1] - k.mar[3] if k.lh == "match_parent" else min(nh, ih); g = k.e.get(A + "layout_gravity", "")
                kx = ix + iw - kw - k.mar[2] if "end" in g else ix + (iw - kw) / 2 if g == "center" else ix + k.mar[0]; ky = iy + (ih - kh) / 2 if "center" in g else iy + k.mar[1]
                k.place(kx, ky, kw, kh, im, clip)
        elif self.tag == "LinearLayout":
            hor = self.e.get(A + "orientation") == "horizontal"; total = iw if hor else ih; used = 0; sizes = []
            for k in ks:
                nw, nh = k.natural(iw - k.mar[0] - k.mar[2] if not hor else max(0, iw - used)); nw = min(nw, max(0, iw - used)) if hor and k.tag == "TextView" else nw; s = 0 if k.weight and (k.lw if hor else k.lh) == "0dp" else (nw if hor else nh)
                sizes.append([s, nw, nh]); used += s + (k.mar[0] + k.mar[2] if hor else k.mar[1] + k.mar[3])
            if used > total + 1 and not any(k.weight and k.lw == "wrap_content" for k in ks): problems.append("%s: %s needs %d dp, has %d" % (self.scene, self.id or self.tag, used / D, total / D))
            free = total - used if any(k.weight and (k.lw if hor else k.lh) != "0dp" for k in ks) else max(0, total - used); ws = sum(k.weight for k in ks) or 1; g = self.e.get(A + "gravity", ""); at = 0
            anyw = any(k.weight for k in ks)
            if g and not anyw and (g == "center" or not hor and g == "center_vertical"): at = max(0, (total - used) / 2)
            for k, (s, nw, nh) in zip(ks, sizes):
                if k.weight: s += free * k.weight / ws
                if hor and k.weight and k.lh == "wrap_content": nh = k.natural(s)[1]
                if hor:
                    kh = ih - k.mar[1] - k.mar[3] if k.lh == "match_parent" else min(nh, ih); ky = iy + k.mar[1] + ((ih - k.mar[1] - k.mar[3] - kh) / 2 if g in ("center_vertical", "center") or "center" in k.e.get(A + "layout_gravity", "") else 0)
                    k.place(ix + at + k.mar[0], ky, s, kh, im, clip); at += s + k.mar[0] + k.mar[2]
                else:
                    kw = iw - k.mar[0] - k.mar[2] if k.lw == "match_parent" else min(nw, iw); k.place(ix + k.mar[0] + (iw - k.mar[0] - k.mar[2] - kw) / 2 * (g == "center"), iy + at + k.mar[1], kw, s, im, clip); at += s + k.mar[1] + k.mar[3]
        elif self.tag == "ImageView" and (self.set.get("image") or self.e.get(A + "src")):
            src = self.set.get("image") or self.e.get(A + "src")[10:]; t = self.e.get(A + "tint")
            if src.startswith("mouse_"):
                if h < 20 * D: problems.append("%s: the mouse has only %d dp" % (self.scene, h / D))
                k = min(w / 560, h / 307); pw, ph = 560 * k, 307 * k; p = drawable(src, pw, ph); ox, oy = (w - pw) / 2, (h - ph) / 2
            else: p = drawable(src, w, h, colour(t) if t else None); ox = oy = 0
            al = self.set.get("setImageAlpha", 255)
            if al < 255: p.putalpha(p.getchannel("A").point(lambda v: v * al // 255))
            im.alpha_composite(p, (round(x + ox), round(y + oy)))
        elif self.tag == "ProgressBar":
            q = Image.new("RGBA", (round(w) * 4, round(h) * 4)); ImageDraw.Draw(q).arc((8, 8, q.width - 8, q.height - 8), -60, 190, fill=colour(self.e.get(A + "indeterminateTint")), width=round(9 * D)); im.alpha_composite(q.resize((round(w), round(h)), Image.LANCZOS), (round(x), round(y)))
        elif self.tag == "TextView":
            d = ImageDraw.Draw(im); ls = self.wrap(iw); lh = self.size * 1.18; cy = iy + (ih - lh * len(ls)) / 2 if "center" in self.e.get(A + "gravity", "") or self.lh == "match_parent" else iy
            for l in ls:
                if self.font.getlength(l) > iw + 2:
                    full = l
                    while l and self.font.getlength(l + "\u2026") > iw: l = l[:-1]
                    l += "\u2026"; problems.append("%s: '%s' is cut to '%s'" % (self.scene, full, l))
                tx = ix + (iw - self.font.getlength(l)) / 2 if self.e.get(A + "gravity") == "center" else ix
                d.text((tx, cy + self.size * .93), l, font=self.font, fill=colour(self.e.get(A + "textColor")), anchor="ls"); cy += lh

SIZES = {"wide": [(620, 212), (580, 190)], "mid": [(460, 190), (540, 180), (478, 214)], "tall": [(300, 330)], "bar": [(560, 72)], "mini": [(300, 72)], "icons": [(150, 76), (180, 90)], "chip": [(330, 76), (280, 70), (360, 100)], "card": [(330, 160), (360, 190), (280, 150)]}
if __name__ == "__main__":
    os.makedirs(sys.argv[2], exist_ok=True)
    keep = {}
    for line_ in open(sys.argv[1], encoding="utf-8"):
        if not line_.startswith("VIEW "): continue
        _, name, js = line_.split(" ", 2); j = json.loads(js); root = ET.parse(RES + "/layout/%s.xml" % j["layout"]).getroot(); kind = j["layout"].split("_")[1]
        have = {(e.get(A + "id") or "").split("/")[-1] for e in root.iter()}
        gone = {i for i in j["set"] if i not in have and i != "mouse" and not ("glacier" in j["layout"] and i.endswith("_off_name"))}
        if gone: problems.append("%s: not in the layout: %s" % (name, ", ".join(sorted(gone))))
        for w, h in SIZES[kind]:
            im = Image.new("RGBA", (round(w * D), round(h * D))); v = V(root, j["set"], "%s %dx%d" % (name, w, h))
            gap = 0 if kind in ("icons", "chip", "card") else max(0, min(GAP, (h - (230 if kind == "tall" else 60 if kind in ("bar", "mini") else 150)) // 2)); v.pad = [0, gap * D, 0, gap * D]     # as SwitchWidget.gap
            v.place(0, 0, w * D, h * D, im, None); im.save("%s/%s-%dx%d.png" % (sys.argv[2], name, w, h))
    print("\n".join(sorted(set(problems))) or "everything fits")
