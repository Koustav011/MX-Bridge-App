#!/usr/bin/env python3
"""Draws the project's own pictures: the mouse in light and dark, and the app icon.

Everything here is drawn from scratch. The mouse is a plain, made-up one seen from above; it isn't a picture of any product.
Needs cairosvg and Pillow. Run it after a change: python3 tools/make_art.py
"""
import io, os
import cairosvg
from PIL import Image
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")


def mouse(dark):
    a, b, c, edge, wheel = ("#8b8783", "#5f5b58", "#3b3836", "#a5a09b", "#d9d4ce") if dark else ("#6e6965", "#454140", "#262322", "#7d7772", "#cfc9c3")
    return '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 560 307">
<defs><linearGradient id="g" x1="0" y1="0" x2="0.25" y2="1"><stop offset="0" stop-color="%s"/><stop offset=".45" stop-color="%s"/><stop offset="1" stop-color="%s"/></linearGradient>
<radialGradient id="h" cx=".62" cy=".2" r=".6"><stop offset="0" stop-color="#fff" stop-opacity=".26"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>
<filter id="s" x="-20%%" y="-20%%" width="140%%" height="160%%"><feGaussianBlur stdDeviation="9"/></filter></defs>
<ellipse cx="288" cy="256" rx="222" ry="22" fill="#000" opacity=".28"/>
<g transform="rotate(-9 280 150)">
<path id="b" d="M52 150C52 84 108 50 190 46C300 40 412 46 470 80C512 104 520 128 520 152C520 178 510 204 468 226C410 256 300 260 190 254C108 250 52 216 52 150Z" fill="url(#g)"/>
<path d="M52 150C52 84 108 50 190 46C300 40 412 46 470 80C512 104 520 128 520 152C520 178 510 204 468 226C410 256 300 260 190 254C108 250 52 216 52 150Z" fill="url(#h)"/>
<path d="M190 46C300 40 412 46 470 80C506 101 517 122 520 142" fill="none" stroke="%s" stroke-width="3" opacity=".7"/>
<path d="M53 150H250M250 48C262 82 262 220 250 254" fill="none" stroke="#000" stroke-opacity=".45" stroke-width="3.4"/>
<rect x="108" y="128" width="92" height="44" rx="22" fill="#000" opacity=".5"/><rect x="116" y="134" width="76" height="32" rx="16" fill="%s"/>
<path d="M132 135v30M146 134v32M161 134v32M176 135v30" stroke="#000" stroke-opacity=".35" stroke-width="4"/>
</g></svg>''' % (a, b, c, edge, wheel)


ICON = '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 36 36"><defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#b65a38"/><stop offset="1" stop-color="#96422a"/></linearGradient></defs>
<rect x="%s" y="%s" width="%s" height="%s" rx="%s" fill="url(#g)"/><path d="M8 24V14a5 5 0 0 1 10 0v8a5 5 0 0 0 10 0V12M13 24v-8m10-4v8" fill="none" stroke="#fff" stroke-width="2.4" stroke-linecap="round" transform="translate(18 18) scale(%s) translate(-18 -18)"/></svg>'''


def png(svg, w, h): return Image.open(io.BytesIO(cairosvg.svg2png(svg.encode(), output_width=w, output_height=h))).convert("RGBA")


def save(im, path):
    path = os.path.join(ROOT, path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)


if __name__ == "__main__":
    for dark in (False, True):
        im = png(mouse(dark), 560, 307)
        save(im, "windows/program/mouse%s.png" % ("-dark" if dark else ""))
        save(im, "android/app/res/drawable-nodpi/mouse_%s.png" % ("dark" if dark else "light"))
    icon = ICON % (1, 1, 34, 34, 10, 1)
    save(png(icon, 192, 192), "android/app/res/mipmap-nodpi/icon.png")
    big = png(icon, 256, 256)
    big.save(os.path.join(ROOT, "windows/program/app.ico"), sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
    save(png(ICON % (0, 0, 36, 36, 0, 0.86), 1024, 1024).convert("RGB"), "apple/art/icon-1024.png")
    open(os.path.join(ROOT, "docs/logo.svg") if os.path.isdir(os.path.join(ROOT, "docs")) else os.devnull, "w").write(icon)
