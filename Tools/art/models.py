#!/usr/bin/env python3
"""Converts Ironclad's source models (art-src/free, from Tools/art/fetch_art.py and Tools/blender/lineside_shapes.py)
into Assets/Resources/Models/<id>.fbx: vertex-coloured, one unit on the longest side ("size") or one unit tall
("height"), through Tools/blender/glb_to_fbx.py.

  python3 -I Tools/art/models.py [id...]
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FREE = os.path.join(ROOT, "art-src", "free")
OUT = os.path.join(ROOT, "Assets", "Resources", "Models")
TRAIN = "train-kit/Models/GLB format/"
GUNS = "tower-defense-kit/Models/GLB format/"
PROP = "props/"
MADE = "made/"

# id: (source under art-src/free, "size" | "height", extra converter arguments...)
MODELS = {
    # Engines, wagons, rails and wagon guns (Kenney train and tower-defence kits).
    "loco": (TRAIN + "train-locomotive-a.glb", "size"), "loco_b": (TRAIN + "train-locomotive-b.glb", "size"),
    "loco_c": (TRAIN + "train-locomotive-c.glb", "size"), "flatbed": (TRAIN + "train-carriage-flatbed.glb", "size"),
    "flatbed_wood": (TRAIN + "train-carriage-flatbed-wood.glb", "size"), "boxcar": (TRAIN + "train-carriage-box.glb", "size"),
    "coalcar": (TRAIN + "train-carriage-coal.glb", "size"), "tankcar": (TRAIN + "train-carriage-tank.glb", "size"),
    "woodcar": (TRAIN + "train-carriage-wood.glb", "size"), "lumbercar": (TRAIN + "train-carriage-lumber.glb", "size"),
    "dirtcar": (TRAIN + "train-carriage-dirt.glb", "size"), "rail": (TRAIN + "railroad-straight.glb", "size"),
    "handcar_base": (TRAIN + "train-carriage-flatbed.glb", "size"),
    "turret": (GUNS + "weapon-turret.glb", "size"), "cannon": (GUNS + "weapon-cannon.glb", "size"),
    "ballista": (GUNS + "weapon-ballista.glb", "size"), "catapult": (GUNS + "weapon-catapult.glb", "size"),
    # The country (Quaternius, CC0). Rocks are greyed so each region can tint them.
    "tree_a": (PROP + "q_tree.glb", "height", "--maxfaces", "800"), "tree_oak": (PROP + "q_tree_broad.glb", "height", "--maxfaces", "900"),
    "tree_pine": (PROP + "q_pine.glb", "height", "--maxfaces", "800"), "tree_pine_b": (PROP + "q_pine_tall.glb", "height", "--maxfaces", "900"),
    "cactus_a": (PROP + "q_saguaro.glb", "height"), "cactus_b": (PROP + "q_prickly_pear.glb", "height"),
    "bush": (PROP + "q_bush.glb", "size", "--maxfaces", "400"), "grass": (MADE + "grass.glb", "size"),
    "flowers": (PROP + "q_flowers.glb", "size", "--maxfaces", "300"),
    "rock_a": (PROP + "q_rock_tall.glb", "size", "--stone"), "rock_b": (PROP + "q_rocks.glb", "size", "--stone", "--maxfaces", "160"),
    "rock_c": (PROP + "q_pillar.glb", "size", "--stone"), "rock_d": (PROP + "q_boulder.glb", "size", "--stone"),
    "rock_e": (PROP + "q_pillars.glb", "size", "--stone"), "cliff": (PROP + "q_bluff.glb", "size", "--stone"),
    "fence": (PROP + "q_fence.glb", "size"), "stump": (PROP + "q_stump.glb", "size"), "log_stack": (PROP + "q_logs.glb", "size", "--maxfaces", "400"),
    # Camps, stations and the lineside (Quaternius, CC0; the pole, the grass and the hammer are made by lineside_shapes.py).
    "tent": (PROP + "q_tent.glb", "size"), "campfire": (PROP + "q_bonfire.glb", "size"),
    "ship_cannon": (PROP + "q_cannon.glb", "size", "--maxfaces", "700"), "barrel": (PROP + "q_barrel.glb", "height", "--maxfaces", "360"),
    "crate": (PROP + "q_crate.glb", "size"), "chest": (PROP + "q_chest.glb", "size", "--maxfaces", "500"), "box": (PROP + "q_box.glb", "size", "--maxfaces", "300"),
    "tower": (PROP + "q_guard_tower.glb", "height"), "flag": (PROP + "q_flag.glb", "height"),
    "signpost": (PROP + "q_signpost.glb", "height"),
    "pole": (MADE + "pole.glb", "height"), "sledgehammer": (MADE + "sledgehammer.glb", "height"),
}

# The raiders: mastjie's Cowboy (CC0), posed by Tools/blender/autorig.py in six outfits (a bandana over each face).
STRIDES = (("idle", "idle"), ("w0", "walk0"), ("w1", "walk1"), ("w2", "walk2"), ("w3", "walk3"),
           ("ride", "ride"), ("drive", "drive"), ("pump", "pump"))
for outfit in range(6):
    for tag, pose in STRIDES:
        MODELS["man_%d_%s" % (outfit, tag)] = (PROP + "cowboy.glb", "height", "--autopose", pose, "--outfit", str(outfit), "--maxfaces", "1800")
for outfit in (1, 3):
    for frame in range(4):      # striding with the sledgehammer on his shoulder
        MODELS["man_%d_c%d" % (outfit, frame)] = (PROP + "cowboy.glb", "height", "--autopose", "carry%d" % frame, "--outfit", str(outfit), "--maxfaces", "1800")
MODELS["guard_aim"] = (PROP + "cowboy.glb", "height", "--autopose", "aim", "--outfit", "6", "--maxfaces", "1800")      # the rifle wagon's crew
# Bay horses with dark manes in place of the carriage's red ones.
MODELS["carriage"] = (PROP + "carriage.glb", "size", "--swap", "0.9,0.05,0.03=0.2,0.085,0.04;0.83,0.89,0.87=0.035,0.028,0.022")
for name, mode in (("horse_f", "size"), ("horse_e", "size"), ("west_cart", "size"), ("wagon_c", "size"), ("cart", "size"),
                   ("saloon", "size"), ("water_tower_c", "height"), ("windmill", "height"), ("dynamite", "height"),
                   ("gatling", "size"), ("big_cannon", "size"), ("minecart", "size")):
    MODELS.setdefault(name, (PROP + name + ".glb", mode))


def convert(mid):
    source, mode, *extra = MODELS[mid]
    command = ["blender", "-b", "--factory-startup", "-P", os.path.join(ROOT, "Tools", "blender", "glb_to_fbx.py"), "--",
               os.path.join(FREE, source), os.path.join(OUT, mid + ".fbx"), "--" + mode, "1"] + list(extra)
    run = subprocess.run(command, capture_output=True, text=True)
    done = [line for line in run.stdout.splitlines() if line.startswith("[model]")]
    print(mid, done[0].split("faces", 1)[1].strip() if done else "FAILED " + (run.stdout + run.stderr)[-400:])


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for mid in sys.argv[1:] or list(MODELS):
        convert(mid)
