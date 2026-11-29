#!/usr/bin/env python3
"""Ironclad's interface art, Assets/Resources/UI/Fx/*.png, in the riveted boiler-plate style: plates with clipped
corners, a blackened iron edge, a brass rim inside it and domed rivets, as on a locomotive's builder's plate.
Pieces the game tints are painted in whites and greys.

    python3 -I Tools/art/plates_art.py [out-folder]
"""
import math
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
FX = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "Resources", "UI", "Fx")
ZOOM = 4                                   # drawn at 4x, then reduced: smooth edges

IRON = (36, 29, 25)
CREAM, CREAM_SHADE = (244, 232, 204), (226, 209, 172)
BRASS = {"lo": (118, 82, 30), "mid": (198, 150, 64), "hi": (242, 208, 130)}
STEEL = {"lo": (70, 70, 70), "mid": (172, 172, 172), "hi": (246, 246, 246)}
WHITE = (255, 255, 255)


class Sheet:
    """One sprite: drawing calls take sprite pixels and are scaled up to the working size."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.img = Image.new("RGBA", (w * ZOOM, h * ZOOM), (0, 0, 0, 0))
        self.pen = ImageDraw.Draw(self.img)

    @staticmethod
    def up(points):
        return [(x * ZOOM, y * ZOOM) for x, y in points]

    def octagon(self, x0, y0, x1, y1, cut, colour, alpha=255):
        c = max(0.0, cut)
        pts = [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]
        self.pen.polygon(self.up(pts), fill=colour + (alpha,))

    def disc(self, cx, cy, r, colour, alpha=255, squash=0.0):
        self.pen.ellipse([(cx - r) * ZOOM, (cy - r) * ZOOM, (cx + r) * ZOOM, (cy + r - squash) * ZOOM], fill=colour + (alpha,))

    def shape(self, points, colour, alpha=255):
        self.pen.polygon(self.up(points), fill=colour + (alpha,))

    def bar(self, x0, y0, x1, y1, colour, alpha=255):
        self.pen.rectangle([x0 * ZOOM, y0 * ZOOM, x1 * ZOOM, y1 * ZOOM], fill=colour + (alpha,))

    def rivet(self, cx, cy, r, metal=BRASS):
        self.disc(cx, cy, r, metal["lo"])
        self.disc(cx, cy - 0.2, r - 1.2, metal["mid"], squash=0.4)
        self.disc(cx - r * 0.3, cy - r * 0.35, r * 0.27, metal["hi"])

    def save(self, name):
        self.img.resize((self.w, self.h), Image.LANCZOS).save(os.path.join(FX, name + ".png"), optimize=True)
        print(name, "%dx%d" % (self.w, self.h))


def plate(name, w, h, cut, face, edge=7, drop=7, rim=None, lip=None, shade=None, rivets=0, gleam=False):
    """The family's main piece. edge: the iron border's width; drop: the hard shadow below; rim: a brass line inside
    the iron; lip: a darker strip along the bottom (a button's front); shade: a second tone on the lower part;
    rivets: their inset from the corners; gleam: a light catch along the top."""
    s = Sheet(w, h)
    s.octagon(2, 2 + drop, w - 2, h - 1, cut, IRON, 80)
    s.octagon(2, 2, w - 2, h - 2 - drop, cut, IRON)
    x0, y0, x1, y1 = 2 + edge, 2 + edge, w - 2 - edge, h - 2 - drop - edge
    c = max(0.0, cut - edge * 0.6)
    if rim:
        s.octagon(x0, y0, x1, y1, c, rim)
        x0, y0, x1, y1, c = x0 + 3, y0 + 3, x1 - 3, y1 - 3, max(0.0, c - 2)
    if lip:
        s.octagon(x0, y0, x1, y1, c, lip)
        s.octagon(x0, y0, x1, y1 - 9, c, face)
    else:
        s.octagon(x0, y0, x1, y1, c, face)
    if shade:
        lower = Sheet(w, h)
        lower.octagon(x0, y0, x1, y1, c, shade)
        lower.bar(0, 0, w, y1 - 16, (0, 0, 0), 0)
        cut_off = Image.new("L", lower.img.size, 0)
        ImageDraw.Draw(cut_off).rectangle([0, int((y1 - 16) * ZOOM), w * ZOOM, h * ZOOM], fill=255)
        s.img.paste(lower.img, (0, 0), Image.composite(lower.img.getchannel("A"), Image.new("L", lower.img.size, 0), cut_off))
    if gleam:
        s.bar(x0 + c + 2, y0 + 3, x1 - c - 2, y0 + 7, WHITE, 120)
    if rivets:
        for cx, cy in ((rivets, rivets), (w - rivets, rivets), (rivets, h - drop - rivets), (w - rivets, h - drop - rivets)):
            s.rivet(cx, cy, 5.5)
    s.save(name)


def nameboard():
    """A screen's title board: long, clipped ends, a steel bolt at each end; the middle stretches (64 px ends)."""
    s = Sheet(256, 96)
    s.octagon(6, 14, 250, 86, 16, IRON, 80)
    s.octagon(6, 6, 250, 78, 16, IRON)
    s.octagon(13, 13, 243, 71, 11, (150, 150, 150))
    s.octagon(17, 17, 239, 67, 8, WHITE)
    s.bar(21, 58, 235, 67, (212, 212, 212))
    for x in (32, 224):
        s.rivet(x, 42, 6.5, STEEL)
    s.save("ribbon")


def badge():
    s = Sheet(128, 136)
    s.disc(64, 72, 60, IRON, 70)
    s.disc(64, 64, 60, IRON)
    s.disc(64, 64, 53, (196, 196, 196))
    s.disc(64, 64, 53, WHITE, squash=8)
    s.save("badge")


def token():
    """Scrip: an octagonal brass railway token with a spoked driving wheel stamped in it."""
    s = Sheet(128, 132)
    s.octagon(6, 12, 122, 128, 30, IRON, 80)
    s.octagon(6, 6, 122, 122, 30, IRON)
    s.octagon(12, 12, 116, 116, 26, (214, 140, 36))
    s.octagon(12, 12, 116, 110, 26, (250, 192, 60))
    s.octagon(22, 22, 106, 100, 20, (238, 170, 44))
    cx, cy, r = 64, 61, 30
    ink = (176, 104, 20)
    s.pen.ellipse([(cx - r) * ZOOM, (cy - r) * ZOOM, (cx + r) * ZOOM, (cy + r) * ZOOM], outline=ink + (255,), width=6 * ZOOM)
    for k in range(8):
        a = k * math.pi / 4
        s.pen.line([(cx * ZOOM, cy * ZOOM), ((cx + math.cos(a) * (r - 3)) * ZOOM, (cy + math.sin(a) * (r - 3)) * ZOOM)], fill=ink + (255,), width=4 * ZOOM)
    s.disc(cx, cy, 8, ink)
    s.disc(cx - 2, cy - 2, 3, (255, 226, 140))
    s.save("coin")


def ingot():
    s = Sheet(128, 132)

    def trapezoid(dy, colour, alpha=255, grow=0):
        s.shape([(14 - grow, 92 + grow + dy), (34 - grow, 38 - grow + dy), (94 + grow, 38 - grow + dy), (114 + grow, 92 + grow + dy)], colour, alpha)

    trapezoid(8, IRON, 80, 7)
    trapezoid(0, IRON, 255, 7)
    trapezoid(0, (120, 136, 156))
    s.shape([(34, 38), (94, 38), (100, 56), (28, 56)], (190, 204, 220))
    s.shape([(28, 56), (100, 56), (114, 92), (14, 92)], (146, 162, 182))
    s.bar(40, 45, 88, 47.5, (232, 240, 248))
    s.save("steel")


def gem():
    """An emerald-cut amethyst: stepped facets around a flat table."""
    s = Sheet(128, 132)
    s.octagon(10, 20, 118, 128, 26, IRON, 80)
    s.octagon(10, 14, 118, 122, 26, IRON)
    s.octagon(17, 21, 111, 115, 22, (88, 46, 150))
    s.shape([(39, 21), (89, 21), (111, 43), (111, 60), (17, 60), (17, 43)], (168, 112, 230))
    s.octagon(30, 34, 98, 102, 14, (122, 70, 196))
    s.octagon(42, 46, 86, 90, 8, (150, 98, 222))
    s.shape([(46, 50), (82, 50), (78, 58), (50, 58)], (226, 200, 255))
    s.save("gem")


def star():
    """A milestone star: brass, a darker inner step and a rivet at its heart."""
    s = Sheet(128, 132)

    def points(cx, cy, outer, inner):
        return [(cx + math.cos(-math.pi / 2 + k * math.pi / 5) * (outer if k % 2 == 0 else inner),
                 cy + math.sin(-math.pi / 2 + k * math.pi / 5) * (outer if k % 2 == 0 else inner)) for k in range(10)]

    s.shape(points(64, 72, 62, 30), IRON, 80)
    s.shape(points(64, 66, 62, 30), IRON)
    s.shape(points(64, 66, 50, 23), (244, 176, 44))
    s.shape(points(64, 63, 38, 17), (255, 214, 100))
    s.rivet(64, 66, 9)
    s.save("star")


def pointer_bubble():
    """The TAP bubble: a white clipped plate with a point at the bottom."""
    s = Sheet(128, 144)
    for dy, colour, alpha, inset in ((5, IRON, 70, 0), (0, IRON, 255, 0), (0, WHITE, 255, 7)):
        s.octagon(6 + inset, 6 + inset + dy, 122 - inset, 108 - inset + dy, 26 - inset * 0.6, colour, alpha)
        s.shape([(46 + inset, 100 + dy), (82 - inset, 100 + dy), (64, 136 - inset * 1.4 + dy)], colour, alpha)
    s.save("bubble")


if __name__ == "__main__":
    os.makedirs(FX, exist_ok=True)
    plate("panel", 192, 192, 22, CREAM, edge=8, drop=9, rim=BRASS["mid"], shade=CREAM_SHADE, rivets=26)
    plate("card", 128, 128, 12, WHITE, edge=6, drop=0)
    plate("button", 160, 144, 18, WHITE, lip=(186, 186, 186), gleam=True)
    plate("pill", 140, 132, 20, CREAM, drop=6, rim=BRASS["mid"])
    plate("tag", 96, 92, 12, CREAM, edge=6, drop=5)
    plate("plate", 128, 120, 16, WHITE, edge=6, drop=5, rivets=21)
    plate("well", 64, 64, 8, WHITE, edge=5, drop=0)
    nameboard()
    badge()
    token()
    ingot()
    gem()
    star()
    pointer_bubble()
