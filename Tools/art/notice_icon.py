#!/usr/bin/env python3
"""Ironclad's Android notification glyph, Assets/Icon/notice_small.png (192x192): the armoured engine side on, white
on transparent, as Android wants for the status bar (it keeps only the alpha). A sloped armoured hull with a gun
turret, a cab and a stack, over three wheels with arches cut round them. Drawn here at 4x and scaled down; free.
Android shows it about 24 dp across, so the shapes stay chunky. Registered as "icon_0" by Shipyard.ReadyForPlay.

    python3 -I Tools/art/notice_icon.py [out.png]
"""
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Icon", "notice_small.png")
SIZE = 192
UNIT = SIZE * 4 / 96.0     # the drawing is laid out on a 96-unit square, drawn at 4x
LIFT = 4                   # the drawing spans y 22..82.5: lift it to the middle
FIT = 0.9                  # and shrink it inside Android's 1 dp margin (22 of 24 dp)


def pt(x, y):
    return (((x - 48) * FIT + 48) * UNIT, ((y - LIFT - 48) * FIT + 48) * UNIT)


def box(x0, y0, x1, y1):
    return [pt(x0, y0), pt(x1, y1)]


def disc(cx, cy, r):
    return box(cx - r, cy - r, cx + r, cy + r)


def main():
    big = SIZE * 4
    alpha = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(alpha)
    on, off = 255, 0
    wheels = [(27, 69), (47, 69), (67, 69)]

    # hull: long armoured body, the nose sloped down to a plough
    d.polygon([pt(8, 40), pt(72, 40), pt(88, 56), pt(90, 64), pt(8, 64)], fill=on)
    # cab at the back, raised, with a slit window
    d.rectangle(box(8, 24, 28, 41), fill=on)
    d.rectangle(box(13, 28, 23, 32), fill=off)
    # stack, flared at the top
    d.rectangle(box(64, 28, 71, 41), fill=on)
    d.polygon([pt(61, 22), pt(74, 22), pt(72, 29), pt(63, 29)], fill=on)
    # turret dome amidships and its gun, pointing up the line
    d.pieslice(disc(45, 41, 11), 180, 360, fill=on)
    d.polygon([pt(50, 31), pt(60, 26.5), pt(61.5, 30), pt(52, 35)], fill=on)
    # wheel arches cut out of the hull, then the wheels inside them with a hub hole
    for cx, cy in wheels:
        d.ellipse(disc(cx, cy, 10.5), fill=off)
    for cx, cy in wheels:
        d.ellipse(disc(cx, cy, 8), fill=on)
        d.ellipse(disc(cx, cy, 2.4), fill=off)
    # the rail it runs on
    d.rectangle(box(4, 79, 92, 82.5), fill=on)

    alpha = alpha.resize((SIZE, SIZE), Image.LANCZOS)
    glyph = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    glyph.putalpha(alpha)
    # Fully transparent pixels stay white too, so no dark fringe shows if Android scales it again.
    glyph.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
