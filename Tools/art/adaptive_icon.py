#!/usr/bin/env python3
"""Android's adaptive app icon layers from the app icon (Assets/Icon/icon.png, Tools/art/app_icon.py): launchers mask
the background layer into their own shape and show only its centre two thirds, which would cut off the engine's stack
and headlamp. So the background is the icon art at 85% over a blurred, darkened fill of itself (the edges fade into
the night instead of a hard frame), and the foreground layer is fully transparent. Free; Shipyard.ReadyForPlay
assigns them.

    python3 -I Tools/art/adaptive_icon.py
"""
import os

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
ICON = os.path.join(ROOT, "Assets", "Icon", "icon.png")
BACK = os.path.join(ROOT, "Assets", "Icon", "adaptive_back.png")
FRONT = os.path.join(ROOT, "Assets", "Icon", "adaptive_front.png")
SIZE = 1024
SCALE = 0.85


def main():
    art = Image.open(ICON).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    fill = art.resize((SIZE * 5 // 4, SIZE * 5 // 4), Image.LANCZOS).filter(ImageFilter.GaussianBlur(SIZE // 24))
    off = (fill.width - SIZE) // 2
    back = ImageEnhance.Brightness(fill.crop((off, off, off + SIZE, off + SIZE))).enhance(0.8)

    inner = int(SIZE * SCALE)
    small = art.resize((inner, inner), Image.LANCZOS)
    feather = inner // 14
    mask = Image.new("L", (inner, inner), 0)
    ImageDraw.Draw(mask).rectangle((feather, feather, inner - feather, inner - feather), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(feather / 2))
    at = (SIZE - inner) // 2
    back.paste(small, (at, at), mask)
    back.save(BACK)
    Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0)).save(FRONT)
    print(BACK)
    print(FRONT)


if __name__ == "__main__":
    main()
