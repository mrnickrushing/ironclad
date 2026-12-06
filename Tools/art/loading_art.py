#!/usr/bin/env python3
"""Superseded by Tools/art/key_art.py (2026-12-06): running this overwrites the painted art. Kept as the reference render.

The loading screen's picture, Assets/Resources/UI/Loading/hero.jpg (1920x1080): the armoured train running
through the night with its guns firing, painted the same way as the app icon (Tools/art/night.py).

    python3 -I Tools/art/loading_art.py          (DRAFT=1 for a quick small trial)
"""
import os
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from night import Night, train_scene  # noqa: E402

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Resources", "UI", "Loading", "hero.jpg")
DRAFT = os.environ.get("DRAFT") == "1"
W, H = (1280, 720) if DRAFT else (2880, 1620)


def main():
    tmp = tempfile.mkdtemp()
    scene = train_scene(os.path.join(tmp, "train.png"), W, H, wagons=5, samples=24 if DRAFT else 96,
                        camera={"at": [30.0, -11.0, 9.5], "look": [0, 15.0, 1.0], "lens": 30})
    shot = Night.render(scene, tmp)
    night = Night(W, H, horizon=0.5, moon=(0.86, 0.17, 0.09), seed=9)
    night.paint_sky()
    night.paint_country()
    night.add_train(shot["image"], (0, 0))
    night.headlamp(shot["image"], reach=0.6, angle=196)
    for name, tip in sorted(shot["tips"].items()):
        night.muzzle_flash(tip, size=0.035)
    night.vignette(0.4)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    night.finish(1920, 1080).convert("RGB").save(OUT, quality=90)
    print("loading picture", OUT)


if __name__ == "__main__":
    main()
