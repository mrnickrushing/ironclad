#!/usr/bin/env python3
"""Superseded by Tools/art/key_art.py (2026-12-06): running this overwrites the painted art. Kept as the reference render.

Ironclad's app icon, Assets/Icon/icon.png (1024x1024, opaque): the armoured engine and a gun wagon on a moonlit
line, the headlamp throwing its beam down the track and the cannon firing. The train is the game's own Kenney
train-kit and tower-defence models (CC0), recoloured to the game's navy engine and rendered in Blender by
Tools/blender/studio_shot.py; the night around it is painted here.

    python3 -I Tools/art/app_icon.py [out.png]
"""
import json
import os
import re
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from night import Night, train_scene  # noqa: E402

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Icon", "icon.png")
SIZE = 1024
DRAFT = os.environ.get("DRAFT") == "1"           # quick, small trial renders
WORK = 1024 if DRAFT else 2048


def main():
    tmp = tempfile.mkdtemp()
    scene = train_scene(os.path.join(tmp, "train.png"), WORK, WORK, wagons=1, samples=24 if DRAFT else 96,
                        camera={"at": [14.5, -10.5, 2.0], "look": [0, 1.9, 3.7], "lens": 47})
    shot = Night.render(scene, tmp)
    night = Night(WORK, WORK, horizon=0.7, moon=(0.77, 0.19, 0.13), seed=4)
    night.paint_sky()
    night.paint_country()
    night.add_train(shot["image"], (0, 0))
    night.headlamp(shot["image"], reach=1.1, angle=214)
    for name, tip in shot["tips"].items():
        if "cannon" in name:
            night.muzzle_flash(tip, size=0.09)
    night.vignette(0.35)
    night.finish(SIZE, SIZE).save(OUT)
    print("icon", OUT)


if __name__ == "__main__":
    main()
