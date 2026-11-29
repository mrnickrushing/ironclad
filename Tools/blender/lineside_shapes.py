"""Builds the few models Ironclad makes itself, as GLBs in art-src/free/made/ for Tools/art/models.py to convert:

  blender -b --factory-startup -P Tools/blender/lineside_shapes.py

pole          a telegraph pole: a tapered cedar post, a crossarm across the track with a glass insulator at each end
              (where Consist hangs the wires: PoleTop 0.93 of the height, PoleArm 0.7 m either side at 6.6 m)
grass         a prairie tuft: a dozen broad blades leaning out from the root, two greens, for scattering by the thousand
sledgehammer  the big raider's hammer: an ash handle and a squared iron head with bevelled faces
"""
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "art-src", "free", "made")


def material(name, rgb, rough=0.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = m.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = rgb + (1.0,)
    shader.inputs["Roughness"].default_value = rough
    return m


def solid(name, bm, mat):
    data = bpy.data.meshes.new(name)
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(mat)
    return obj


def post(name, radius_low, radius_high, height, sides, mat, at=Vector((0, 0, 0)), axis=Matrix()):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius_low, radius2=radius_high, depth=height)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ axis @ Matrix.Translation((0, 0, height / 2)), verts=bm.verts)
    return solid(name, bm, mat)


def block(name, size, at, mat, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES")
    bmesh.ops.translate(bm, vec=at, verts=bm.verts)
    return solid(name, bm, mat)


def save(name):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB", use_selection=False)
    print("[made]", name)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def telegraph_pole():
    clear()
    h, arm, arm_y = 6.6, 0.7, 6.6 * 0.93
    cedar = material("cedar", (0.78, 0.66, 0.52))      # the game tints it a weathered brown
    oak = material("arm", (0.72, 0.6, 0.47))
    glass = material("glass", (0.18, 0.42, 0.38), 0.2)
    iron = material("iron", (0.12, 0.12, 0.13))
    post("Post", 0.15, 0.11, h, 8, cedar)
    block("Crossarm", (0.12, arm * 2 + 0.4, 0.12), (0, 0, arm_y - 0.1), oak)
    for side in (-1, 1):
        y = side * arm
        post("Pin", 0.025, 0.025, 0.12, 6, iron, Vector((0, y, arm_y - 0.04)))
        post("Insulator", 0.07, 0.04, 0.12, 8, glass, Vector((0, y, arm_y + 0.02)))
        # A diagonal brace from the post up to the arm.
        lean = Matrix.Rotation(side * math.radians(-42), 4, "X")
        post("Brace", 0.025, 0.025, 0.75, 4, iron, Vector((0, 0, arm_y - 0.65)), lean)
    block("Cap", (0.2, 0.2, 0.05), (0, 0, h + 0.02), iron)
    save("pole")


def sledgehammer():
    clear()
    ash = material("ash", (0.55, 0.40, 0.24))
    iron = material("iron", (0.26, 0.27, 0.29), 0.5)
    grip = material("grip", (0.16, 0.10, 0.07))
    post("Handle", 0.035, 0.03, 1.0, 8, ash)
    post("Grip", 0.042, 0.042, 0.22, 8, grip, Vector((0, 0, 0.04)))
    block("Head", (0.34, 0.15, 0.15), (0, 0, 1.0), iron, bevel=0.025)
    block("Collar", (0.09, 0.17, 0.17), (0, 0, 1.0), iron)
    save("sledgehammer")


def grass_tuft():
    clear()
    import random
    dice = random.Random(7)
    light = material("blade", (0.36, 0.74, 0.6))      # bluish: the prairie tint (1.35, 1, 0.5) turns it a fresh green
    dark = material("blade_dark", (0.25, 0.56, 0.45))
    bm = bmesh.new()
    for i in range(16):
        turn = i / 16 * math.tau + dice.uniform(-0.25, 0.25)
        lean = dice.uniform(0.5, 0.85)
        tall = dice.uniform(0.45, 1.0)
        wide = dice.uniform(0.16, 0.24)
        out = Vector((math.cos(turn), math.sin(turn), 0))
        side = Vector((-out.y, out.x, 0)) * wide
        root = out * 0.06
        tip = root + out * lean * tall + Vector((0, 0, tall))
        for front in (True, False):      # a face each way, so a blade shows from both sides
            a, b, c = bm.verts.new(root - side), bm.verts.new(root + side), bm.verts.new(tip)
            bm.faces.new((a, b, c) if front else (c, b, a)).material_index = i % 2
    obj = solid("Grass", bm, light)
    obj.data.materials.append(dark)
    save("grass")


telegraph_pole()
sledgehammer()
grass_tuft()
