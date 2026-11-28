#!/usr/bin/env python3
"""The in-game glyphs in Assets/Resources/UI/Ic: white Font Awesome Free solid icons (CC BY 4.0, credited in CREDITS.md),
128x128 on clear. Draws the ones named below (the branches' and the boss's grounds' signs); existing files are kept.

    python3 -I Tools/art/icons.py            # FA_SOLID can point at the solid .ttf
"""
import os, sys
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "UI", "Ic")
FONT = os.environ.get("FA_SOLID", "/usr/share/fonts/truetype/font-awesome/fa-5.15.4-solid-900.ttf")
GLYPHS = {
    "mountain": 0xf6fc,      # the deep cutting: rock either side
    "archway": 0xf557,       # the high trestle
    "climb": 0xf102,         # the grade (angle-double-up)
    "drop": 0xf043,          # the water stop (tint)
    "tower": 0xf519,         # the telegraph office (broadcast-tower)
    "crates": 0xf468,        # the freight siding (boxes)
    "camp": 0xf6bb,          # the fitters' camp (campground)
    "crosshairs": 0xf05b,    # the box canyon: the boss pinned
    "waves": 0xf773,         # the river ford (water)
    "sun": 0xf185,           # the dry lake
}
N = 128


def draw(code):
    font = ImageFont.truetype(FONT, 200)
    m = Image.new("L", (400, 400), 0)
    ImageDraw.Draw(m).text((200, 200), chr(code), font=font, fill=255, anchor="mm")
    g = m.crop(m.getbbox())
    s = (N - 12) / max(g.size)
    g = g.resize((max(1, int(g.width * s)), max(1, int(g.height * s))), Image.LANCZOS)
    im = Image.new("RGBA", (N, N), (255, 255, 255, 0))
    im.paste((255, 255, 255, 255), ((N - g.width) // 2, (N - g.height) // 2), g)
    return im


def main():
    for name, code in GLYPHS.items():
        out = os.path.join(OUT, name + ".png")
        if os.path.exists(out) and "--all" not in sys.argv:
            continue
        draw(code).save(out, optimize=True)
        print(out)


if __name__ == "__main__":
    main()
