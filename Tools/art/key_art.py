#!/usr/bin/env python3
"""Ironclad's app icon (Assets/Icon/icon.png) and loading picture (Assets/Resources/UI/Loading/hero.jpg), painted from
the game's own low-poly train: the night line, the navy armoured engine, its guns firing at the Baron's riders.

The pictures were made with Higgsfield (GPT Image 2, 2k, high quality, 7 credits each, 2026-12-06), each with the
earlier Blender render of the game's train (Tools/art/app_icon.py, Tools/art/loading_art.py) as the reference image so
the trains keep the game's look. The prompts are below. The originals are kept in art-src/key/ (ignored by git):
icon.png and loading.png. Credits are the studio's money: check `higgsfield generate cost` before making more, and
`higgsfield account transactions` before retrying a job.

Kept apart from the studio's other games on purpose: night and moonlight, navy and iron, a gun firing, never a
locomotive seen head-on in a sunset.

    python3 -I Tools/art/key_art.py            installs both from art-src/key/, then run Tools/art/adaptive_icon.py
"""
import os
import sys

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "art-src", "key")
ICON = os.path.join(ROOT, "Assets", "Icon", "icon.png")
HERO = os.path.join(ROOT, "Assets", "Resources", "UI", "Loading", "hero.jpg")

ICON_PROMPT = (
    "Mobile game app icon in a stylised low-poly 3D look matching the reference image's chunky train models. A close "
    "three-quarter side view (not head-on) of a navy-blue armoured railway gun wagon on the rails at night: its bronze "
    "cannon turret fires toward the right with a big bright orange muzzle flash and a puff of smoke, iron armour plates "
    "with rivets, and just behind it the navy armoured steam locomotive with its headlamp glowing. A huge pale full moon "
    "fills the background behind the cannon, deep blue night sky with a few stars. Bold silhouette, high contrast, "
    "simple shapes that read clearly at small sizes, the wagon and cannon filling most of the square. No text, no "
    "letters, no border, no rounded corners, no frame.")      # 1:1, reference Assets/Icon/icon.png (the old render)

LOADING_PROMPT = (
    "Stylised low-poly 3D video game key art in exactly the chunky, clean low-poly look of the reference image and its "
    "train models: a navy-blue armoured steam locomotive with grey iron plating and a glowing headlamp, pulling flatcar "
    "wagons that carry a bronze cannon turret and a Gatling gun. Night on the Western frontier under a big full moon, "
    "deep blue starry sky, distant flat-topped mesa silhouettes. The armoured train races along a gently curving track "
    "across the middle of the picture, its guns firing: bright orange muzzle flashes, glowing tracer lines and shell "
    "bursts toward a band of masked bandit raiders on horseback galloping alongside in the foreground, kicking up dust "
    "lit orange by the gunfire; behind them a black armoured carriage with red trim, the villain's war carriage, gives "
    "chase. The top third is mostly open night sky with the moon (a title goes there); the bottom fifth is dark ground. "
    "Dramatic but friendly, soft rim light, cool blue palette with warm orange accents, sharp readable shapes. No text, "
    "no letters, no logos, no interface.")      # 16:9, reference the old hero.jpg


def main():
    icon = Image.open(os.path.join(SRC, "icon.png")).convert("RGB")      # the App Store wants it opaque, no alpha
    side = min(icon.size)
    icon = icon.crop(((icon.width - side) // 2, (icon.height - side) // 2, (icon.width + side) // 2, (icon.height + side) // 2))
    icon.resize((1024, 1024), Image.LANCZOS).save(ICON, optimize=True)

    # The loading screen covers the screen with it (envelope): a wide phone loses some of the top and bottom, an iPad
    # some of the sides. 2048 wide is the texture's import limit.
    hero = Image.open(os.path.join(SRC, "loading.png")).convert("RGB")
    w = 2048
    hero.resize((w, round(hero.height * w / hero.width)), Image.LANCZOS).save(HERO, quality=90, optimize=True, progressive=True)
    print("wrote", os.path.relpath(ICON, ROOT), "and", os.path.relpath(HERO, ROOT))


if __name__ == "__main__":
    sys.exit(main())
