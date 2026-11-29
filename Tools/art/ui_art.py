#!/usr/bin/env python3
"""Paints the interface art into Assets/Resources/UI/Fx: python3 -I Tools/art/ui_art.py
The look: riveted boiler plate. Squared plates with clipped corners, a dark iron edge, a thin brass rim inside it and
brass rivets on the big plates, like the nameboards and builder's plates on a locomotive. Buttons, badges and bars are
painted in greys so the game tints them."""
import math, os
from PIL import Image, ImageDraw, ImageFilter
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Resources", "UI", "Fx")
os.makedirs(OUT, exist_ok=True)
S = 4                                   # supersampling
INK = (38, 30, 26)                      # blackened iron
PAPER, PAPER2 = (244, 232, 204), (226, 209, 172)
BRASS, BRASS_HI, BRASS_LO = (196, 148, 62), (240, 206, 128), (120, 84, 30)


def canvas(w, h): return Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))
def save(im, name, w, h): im.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, name + ".png")); print(name)
def rr(d, box, r, fill): d.rounded_rectangle([b * S for b in box], r * S, fill=fill)


def clipped(d, box, cut, fill):
    """A plate with its four corners clipped off (an octagon stretched to the box)."""
    x0, y0, x1, y1 = box; c = max(0, cut)
    pts = [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]
    d.polygon([(x * S, y * S) for x, y in pts], fill=fill)


def rivet(d, cx, cy, r, grey=False):
    """A domed rivet: a dark ring, the head, a highlight up and to the left."""
    lo, mid, hi = ((70, 70, 70), (170, 170, 170), (245, 245, 245)) if grey else (BRASS_LO, BRASS, BRASS_HI)
    d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], fill=lo + (255,))
    d.ellipse([(cx - r + 1.2) * S, (cy - r + 1.2) * S, (cx + r - 1.2) * S, (cy + r - 1.6) * S], fill=mid + (255,))
    d.ellipse([(cx - r * 0.55) * S, (cy - r * 0.6) * S, (cx - r * 0.05) * S, (cy - r * 0.1) * S], fill=hi + (255,))


def plate(name, w, h, cut, fill, lip=None, line=7, drop=7, shade=None, rim=None, rivets=0, bevel=False):
    """A clipped-corner plate: hard shadow, iron edge, an optional brass rim inside it, the face, an optional darker lip
    along the bottom (a button's edge), rivets in the corners (their distance from the edge)."""
    im = canvas(w, h); d = ImageDraw.Draw(im)
    clipped(d, (2, 2 + drop, w - 2, h - 1), cut, INK + (80,))                 # the shadow, straight down
    clipped(d, (2, 2, w - 2, h - 2 - drop), cut, INK + (255,))               # the iron edge
    inner = (2 + line, 2 + line, w - 2 - line, h - 2 - drop - line)
    ic = max(0, cut - line * 0.6)
    if rim:
        clipped(d, inner, ic, rim + (255,))
        inner = (inner[0] + 3, inner[1] + 3, inner[2] - 3, inner[3] - 3); ic = max(0, ic - 2)
    if lip:
        clipped(d, inner, ic, lip + (255,))
        clipped(d, (inner[0], inner[1], inner[2], inner[3] - 9), ic, fill + (255,))
    else:
        clipped(d, inner, ic, fill + (255,))
    if shade:                                                                # the second paper tone along the bottom
        m = canvas(w, h); clipped(ImageDraw.Draw(m), inner, ic, (255, 255, 255, 255))
        band = canvas(w, h); ImageDraw.Draw(band).rectangle([0, int((inner[3] - 16) * S), w * S, h * S], fill=shade + (255,))
        im.paste(band, (0, 0), Image.composite(band, canvas(w, h), m).split()[3])
    if bevel:                                                                # a machined top edge catching the light
        d.rectangle([(inner[0] + ic + 2) * S, (inner[1] + 3) * S, (inner[2] - ic - 2) * S, (inner[1] + 7) * S], fill=(255, 255, 255, 120))
    if rivets:
        for cx, cy in ((rivets, rivets), (w - rivets, rivets), (rivets, h - drop - rivets), (w - rivets, h - drop - rivets)):
            rivet(d, cx, cy, 5.5)
    save(im, name, w, h)


plate("panel", 192, 192, 22, PAPER, shade=PAPER2, line=8, drop=9, rim=BRASS, rivets=26)
plate("card", 128, 128, 12, (255, 255, 255), line=6, drop=0)               # a row inside a panel (tinted)
plate("button", 160, 144, 18, (255, 255, 255), lip=(186, 186, 186), line=7, drop=6, bevel=True)
plate("pill", 140, 132, 20, PAPER, line=7, drop=6, rim=BRASS)
plate("tag", 96, 92, 12, PAPER, line=6, drop=5)
plate("plate", 128, 120, 16, (255, 255, 255), line=6, drop=5, rivets=21)  # tinted slabs (the guide, toasts)
plate("well", 64, 64, 8, (255, 255, 255), line=5, drop=0)                 # a bar's track / fill (tinted)

# A round badge (tinted) and its plain disc.
im = canvas(128, 136); d = ImageDraw.Draw(im)
d.ellipse([4 * S, 12 * S, 124 * S, 132 * S], fill=INK + (70,)); d.ellipse([4 * S, 4 * S, 124 * S, 124 * S], fill=INK + (255,))
d.ellipse([11 * S, 11 * S, 117 * S, 117 * S], fill=(196, 196, 196, 255)); d.ellipse([11 * S, 11 * S, 117 * S, 109 * S], fill=(255, 255, 255, 255))
save(im, "badge", 128, 136)

# The nameboard a screen's name is lettered on: a long plate with clipped ends and a bolt at each end (tinted; the
# middle stretches, the 64 px ends keep their shape).
im = canvas(256, 96); d = ImageDraw.Draw(im)
clipped(d, (6, 14, 250, 86), 16, INK + (80,))
clipped(d, (6, 6, 250, 78), 16, INK + (255,))
clipped(d, (13, 13, 243, 71), 11, (150, 150, 150, 255))                   # a darker frame line inside the iron
clipped(d, (17, 17, 239, 67), 8, (255, 255, 255, 255))
d.rectangle([21 * S, 58 * S, 235 * S, 67 * S], fill=(212, 212, 212, 255))     # the board's lower edge, in shade
for cx in (32, 224): rivet(d, cx, 42, 6.5, grey=True)
save(im, "ribbon", 256, 96)

# The coin (scrip): gold, with a star stamped on it.
im = canvas(128, 132); d = ImageDraw.Draw(im)
d.ellipse([4 * S, 10 * S, 124 * S, 130 * S], fill=INK + (80,)); d.ellipse([4 * S, 4 * S, 124 * S, 124 * S], fill=INK + (255,))
d.ellipse([11 * S, 11 * S, 117 * S, 117 * S], fill=(230, 150, 30, 255)); d.ellipse([11 * S, 11 * S, 117 * S, 110 * S], fill=(255, 197, 51, 255))
d.ellipse([22 * S, 20 * S, 106 * S, 102 * S], outline=(255, 226, 130, 255), width=4 * S)
mark = (214, 132, 22, 255)
import math
pts = []
for i in range(10):
    ang = -math.pi / 2 + i * math.pi / 5; rad = 30 if i % 2 == 0 else 13
    pts.append(((64 + math.cos(ang) * rad) * S, (61 + math.sin(ang) * rad) * S))
d.polygon(pts, fill=mark)
save(im, "coin", 128, 132)

# Steel: an ingot.
im = canvas(128, 132); d = ImageDraw.Draw(im)
def ingot(off, col, grow=0):
    d.polygon([((14 - grow) * S, (92 + grow + off) * S), ((34 - grow) * S, (38 - grow + off) * S), ((94 + grow) * S, (38 - grow + off) * S), ((114 + grow) * S, (92 + grow + off) * S)], fill=col)
ingot(8, INK + (80,), 7); ingot(0, INK + (255,), 7); ingot(0, (120, 136, 156, 255)); 
d.polygon([(34 * S, 38 * S), (94 * S, 38 * S), (100 * S, 56 * S), (28 * S, 56 * S)], fill=(190, 204, 220, 255))
d.polygon([(28 * S, 56 * S), (100 * S, 56 * S), (114 * S, 92 * S), (14 * S, 92 * S)], fill=(146, 162, 182, 255))
d.line([(40 * S, 46 * S), (88 * S, 46 * S)], fill=(232, 240, 248, 255), width=3 * S)
save(im, "steel", 128, 132)

# The gem: an emerald-cut stone, step facets, in deep amethyst.
im = canvas(128, 132); d = ImageDraw.Draw(im)
def poly(pts, col, off=0): d.polygon([(x * S, (y + off) * S) for x, y in pts], fill=col)
def octo(x0, y0, x1, y1, c): return [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]
poly(octo(10, 14, 118, 122, 26), INK + (80,), 6); poly(octo(10, 14, 118, 122, 26), INK + (255,))
poly(octo(17, 21, 111, 115, 22), (88, 46, 150, 255))                       # the outer step, in shadow
poly(octo(17, 21, 111, 60, 22)[:3] + [(111, 60), (17, 60)] + octo(17, 21, 111, 60, 22)[7:], (168, 112, 230, 255))   # its lit top
poly(octo(30, 34, 98, 102, 14), (122, 70, 196, 255))                       # the second step
poly(octo(42, 46, 86, 90, 8), (150, 98, 222, 255))                         # the table
poly([(46, 50), (82, 50), (78, 58), (50, 58)], (226, 200, 255, 255))       # light on the table
save(im, "gem", 128, 132)

# The star for milestones.
im = canvas(128, 132); d = ImageDraw.Draw(im)
def star(cx, cy, r1, r2, col):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5; r = r1 if i % 2 == 0 else r2
        pts.append(((cx + math.cos(a) * r) * S, (cy + math.sin(a) * r) * S))
    d.polygon(pts, fill=col)
star(64, 72, 62, 30, INK + (80,)); star(64, 66, 62, 30, INK + (255,)); star(64, 66, 49, 22, (255, 197, 51, 255)); star(64, 62, 30, 13, (255, 226, 130, 255))
save(im, "star", 128, 132)

# The TAP bubble: a white speech bubble with its point at the bottom.
im = canvas(128, 144); d = ImageDraw.Draw(im)
def bubble(off, col, grow):
    rr(d, (6 - grow, 6 - grow + off, 122 + grow, 108 + grow + off), 34 + grow, col)
    d.polygon([((46 - grow) * S, (100 + off) * S), ((82 + grow) * S, (100 + off) * S), (64 * S, (136 + grow + off) * S)], fill=col)
bubble(5, INK + (70,), 0); bubble(0, INK + (255,), 0); bubble(0, (255, 255, 255, 255), -7)
save(im, "bubble", 128, 144)

# The up arrow on level signs (white, tinted).
im = canvas(64, 64); d = ImageDraw.Draw(im)
d.polygon([(32 * S, 8 * S), (58 * S, 36 * S), (42 * S, 36 * S), (42 * S, 56 * S), (22 * S, 56 * S), (22 * S, 36 * S), (6 * S, 36 * S)], fill=(255, 255, 255, 255))
save(im, "up", 64, 64)

# Sun rays behind prizes and on the loading screen (white, tinted, soft).
im = canvas(512, 512); d = ImageDraw.Draw(im)
for i in range(12):
    a0 = i * math.pi / 6; a1 = a0 + math.pi / 12
    d.polygon([(256 * S, 256 * S), ((256 + math.cos(a0) * 400) * S, (256 + math.sin(a0) * 400) * S), ((256 + math.cos(a1) * 400) * S, (256 + math.sin(a1) * 400) * S)], fill=(255, 255, 255, 255))
im = im.resize((512, 512), Image.LANCZOS)
mask = Image.new("L", (512, 512), 0); md = ImageDraw.Draw(mask)
for r in range(256, 0, -2): md.ellipse([256 - r, 256 - r, 256 + r, 256 + r], fill=int(255 * (1 - r / 256) ** 0.8))
im.putalpha(Image.composite(im.split()[3], Image.new("L", (512, 512), 0), mask).point(lambda v: v) if False else Image.eval(Image.merge("L", [im.split()[3]]), lambda v: v))
a = im.split()[3]; from PIL import ImageChops
im.putalpha(ImageChops.multiply(a, mask))
im.save(os.path.join(OUT, "rays.png")); print("rays")
