#!/usr/bin/env python3
"""Game Center pictures for Ironclad: docs/appstore/gamecenter/<name>.png, 1024x1024, one per award and board in
docs/appstore/gamecenter.json. Each is a riveted locomotive number plate (an octagon with a raised rim) cast in the
tier's metal (0 iron, 1 copper, 2 brass, 3 nickel-blue), over a dusk prairie with the rails running to the horizon;
the item's Phosphor glyph (MIT, as the menu icons) stands proud in the middle.

    ~/.cache/ironclad-svg/bin/python Tools/art/gc_plates.py [--all]
"""
import io
import json
import math
import os
import sys
import urllib.request

import cairosvg
from PIL import Image, ImageChops, ImageDraw, ImageFilter

DOCS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs", "appstore")
SOURCE = "https://unpkg.com/@phosphor-icons/core@2.1.1/assets/fill/{}-fill.svg"
N = 1024
GLYPHS = {"compass": "compass", "globe": "globe-hemisphere-west", "medal": "medal", "crown": "crown-simple",
          "hammer": "hammer", "road": "path", "star": "star", "bell": "bell-simple", "trophy": "trophy",
          "fire": "fire", "mountain": "mountains", "calendar": "calendar-dots"}
# (face light, face dark, rim) per tier
METALS = [((128, 132, 138), (58, 60, 66), (168, 172, 178)),
          ((214, 128, 82), (112, 52, 28), (236, 168, 120)),
          ((236, 196, 92), (138, 92, 22), (252, 226, 150)),
          ((150, 196, 222), (44, 84, 118), (200, 230, 246))]


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def backdrop():
    sky = Image.new("RGB", (1, N))
    for y in range(N):
        t = y / (N * 0.62)
        sky.putpixel((0, y), lerp((246, 178, 96), (94, 52, 74), min(1, t)) if t <= 1 else lerp((96, 72, 48), (54, 40, 30), (y - N * 0.62) / (N * 0.38)))
    im = sky.resize((N, N))
    d = ImageDraw.Draw(im)
    horizon = int(N * 0.62)
    # Rails and sleepers running away to a point on the horizon.
    vanish = (N / 2, horizon)
    for k in range(14):
        t = (k / 13) ** 1.8
        y = horizon + t * (N - horizon)
        half = 30 + t * 360
        d.line([(N / 2 - half * 1.25, y), (N / 2 + half * 1.25, y)], fill=(70, 50, 34), width=max(2, int(4 + 22 * t)))
    for side in (-1, 1):
        d.line([vanish, (N / 2 + side * 380, N)], fill=(150, 150, 156), width=14)
    return im


def plate_mask(c, r):
    mask = Image.new("L", (N, N), 0)
    cut = r * 0.38
    pts = [(c - r + cut, c - r), (c + r - cut, c - r), (c + r, c - r + cut), (c + r, c + r - cut),
           (c + r - cut, c + r), (c - r + cut, c + r), (c - r, c + r - cut), (c - r, c - r + cut)]
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    return mask, pts


def glyph(icon, fit):
    svg = urllib.request.urlopen(urllib.request.Request(SOURCE.format(icon), headers={"User-Agent": "ironclad-art"}), timeout=60).read().decode()
    if 'fill="currentColor"' not in svg:
        svg = svg.replace("<svg ", '<svg fill="currentColor" ', 1)
    a = Image.open(io.BytesIO(cairosvg.svg2png(bytestring=svg.replace("currentColor", "#fff").encode(), output_width=1024, output_height=1024))).getchannel("A")
    a = a.crop(a.getbbox())
    k = fit / max(a.size)
    return a.resize((round(a.width * k), round(a.height * k)), Image.LANCZOS)


def plate(item):
    light, dark, rim = METALS[item["tier"]]
    im = backdrop()
    c, r = N // 2, 360
    mask, pts = plate_mask(c, r)
    shadow = ImageChops.offset(mask, 18, 30).filter(ImageFilter.GaussianBlur(26))
    im.paste((24, 14, 10), (0, 0), shadow.point(lambda v: int(v * 0.7)))
    face = Image.new("RGB", (N, N))
    fd = ImageDraw.Draw(face)
    for y in range(N):         # lit from the upper left
        fd.line([(0, y), (N, y)], fill=lerp(light, dark, max(0, min(1, (y - (c - r)) / (2 * r)))))
    im.paste(face, (0, 0), mask)
    d = ImageDraw.Draw(im)
    d.line(pts + [pts[0]], fill=rim, width=22, joint="curve")
    inner, ipts = plate_mask(c, r - 58)
    d.line(ipts + [ipts[0]], fill=lerp(dark, (0, 0, 0), 0.25), width=8, joint="curve")
    for x, y in pts:           # a rivet near each corner
        rx, ry = c + (x - c) * 0.86, c + (y - c) * 0.86
        d.ellipse([rx - 20, ry - 20, rx + 20, ry + 20], fill=lerp(dark, (0, 0, 0), 0.3))
        d.ellipse([rx - 17, ry - 19, rx + 15, ry + 13], fill=rim)
    g = glyph(GLYPHS[item["glyph"]], 380)
    gx, gy = c - g.width // 2, c - g.height // 2
    im.paste(lerp(dark, (0, 0, 0), 0.45), (gx + 7, gy + 10), g.filter(ImageFilter.GaussianBlur(4)))
    im.paste(lerp(rim, (255, 255, 255), 0.55), (gx, gy), g)
    return im


def main():
    data = json.load(open(os.path.join(DOCS, "gamecenter.json")))
    os.makedirs(os.path.join(DOCS, "gamecenter"), exist_ok=True)
    for item in data["leaderboards"] + data["achievements"]:
        out = os.path.join(DOCS, item["image"])
        if os.path.exists(out) and "--all" not in sys.argv:
            continue
        plate(item).save(out, optimize=True)
        print(out)


if __name__ == "__main__":
    main()
