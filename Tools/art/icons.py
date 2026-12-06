#!/usr/bin/env python3
"""Ironclad's interface glyphs, Assets/Resources/UI/Ic/<name>.png: Phosphor Icons, fill weight (MIT licence,
phosphoricons.com; credited in CREDITS.md and in the game), drawn white on clear at 128x128 for Plates.Ic to tint.
Also the first-run pointer, UI/Fx/hand.png: Phosphor's pointing hand in cream with a dark iron edge and a soft shadow.

    ~/.cache/ironclad-svg/bin/python Tools/art/icons.py      # a venv with cairosvg and pillow
"""
import io
import os
import re
import urllib.request

import cairosvg
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "UI", "Ic")
SOURCE = "https://unpkg.com/@phosphor-icons/core@2.1.1/assets/fill/{}-fill.svg"
SIZE, MARGIN = 128, 6

# the game's name for a glyph: the Phosphor icon drawn for it
GLYPHS = {
    "archway": "bridge", "bell": "bell-simple", "bolt": "lightning", "box": "package", "calendar": "calendar-dots",
    "camp": "tent", "cart": "shopping-cart-simple", "chart": "chart-bar", "climb": "trend-up", "clock": "clock",
    "coins": "coins", "compass": "compass", "crates": "shipping-container", "crosshairs": "crosshair-simple",
    "crown": "crown-simple", "drop": "drop", "gear": "gear-six", "gift": "gift", "globe": "globe-hemisphere-west",
    "hammer": "hammer", "lock": "lock-simple", "manager": "user-gear", "medal": "medal", "money": "money",
    "mountain": "mountains", "sack": "hand-coins", "shop": "storefront", "signout": "sign-out",
    "sound": "speaker-simple-high", "star": "star", "sun": "sun", "target": "target", "tasks": "list-checks",
    "tower": "broadcast", "trash": "trash-simple", "trophy": "trophy", "user": "user", "vibrate": "vibrate",
    "waves": "waves", "wrench": "wrench", "snow": "snowflake", "tree": "tree-evergreen",
}


def glyph(icon):
    svg = urllib.request.urlopen(urllib.request.Request(SOURCE.format(icon), headers={"User-Agent": "ironclad-icons"}), timeout=60).read().decode()
    svg = re.sub(r'fill="currentColor"', 'fill="#ffffff"', svg)
    if 'fill="#ffffff"' not in svg:
        svg = svg.replace("<svg ", '<svg fill="#ffffff" ', 1)
    big = Image.open(io.BytesIO(cairosvg.svg2png(bytestring=svg.encode(), output_width=512, output_height=512))).convert("RGBA")
    shape = big.crop(big.getchannel("A").getbbox())
    scale = (SIZE - 2 * MARGIN) / max(shape.size)
    shape = shape.resize((max(1, round(shape.width * scale)), max(1, round(shape.height * scale))), Image.LANCZOS)
    out = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    out.alpha_composite(shape, ((SIZE - shape.width) // 2, (SIZE - shape.height) // 2))
    return out


def pointer():
    """The tutorial hand: 256x256, cream fill, a 10 px dark edge, a shadow dropped down and right."""
    size = 256
    shape = glyph_mask("hand-pointing", 196)
    edge = shape.filter(ImageFilter.MaxFilter(21))
    shadow = edge.filter(ImageFilter.GaussianBlur(8))
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ox, oy = (size - shape.width) // 2, (size - shape.height) // 2
    out.paste((20, 12, 6, 120), (ox + 8, oy + 10), shadow)
    out.paste((38, 26, 18, 255), (ox, oy), edge)
    out.paste((250, 238, 214, 255), (ox, oy), shape)
    out.save(os.path.join(OUT, "..", "Fx", "hand.png"), optimize=True)
    print("hand <- hand-pointing")


def glyph_mask(icon, fit):
    svg = urllib.request.urlopen(urllib.request.Request(SOURCE.format(icon), headers={"User-Agent": "ironclad-icons"}), timeout=60).read().decode()
    if 'fill="currentColor"' not in svg:
        svg = svg.replace("<svg ", '<svg fill="currentColor" ', 1)
    big = Image.open(io.BytesIO(cairosvg.svg2png(bytestring=svg.replace("currentColor", "#ffffff").encode(), output_width=640, output_height=640))).getchannel("A")
    big = big.crop(big.getbbox())
    scale = fit / max(big.size)
    big = big.resize((round(big.width * scale), round(big.height * scale)), Image.LANCZOS)
    pad = Image.new("L", (big.width + 30, big.height + 30), 0)
    pad.paste(big, (15, 15))
    return pad


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, icon in GLYPHS.items():
        try:
            glyph(icon).save(os.path.join(OUT, name + ".png"), optimize=True)
            print(name, "<-", icon)
        except Exception as e:
            print("FAILED", name, icon, e)
    pointer()


if __name__ == "__main__":
    main()
