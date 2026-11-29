"""Ironclad's model converter: one free GLB in, one FBX for Assets/Resources/Models out.

  blender -b --factory-startup -P Tools/blender/glb_to_fbx.py -- <in.glb> <out.fbx> (--size S | --height H)
          [--autopose POSE --outfit N] [--maxfaces N] [--swap r,g,b=r,g,b;...] [--stone] [--turn DEG] [--colours]

The game draws every model with its own Frontier shader from vertex colours alone, so each corner's colour is baked
in here: a material's flat base colour, or the texel under the corner's UV when the base colour is a texture (Kenney
kits paint from one small palette image). Then the model is scaled (longest side S, or height H), stood on the
ground, centred, turned to face +Z in Unity, its parts merged into one mesh and its materials dropped.

  --autopose   pose a figure without a skeleton with autorig.py (raiders); --outfit dresses it
  --maxfaces   decimate to about that many faces
  --swap       repaint baked colours that match (linear rgb, small tolerance)
  --stone      grey every colour out to a light stone, so the game can tint rocks per region
  --colours    print the most common baked colours (to find --swap values)
"""
import math
import os
import sys
from collections import Counter

import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
SOURCE, TARGET = ARGS[0], ARGS[1]


def option(name, default=None, kind=float):
    if name not in ARGS:
        return default
    return kind(ARGS[ARGS.index(name) + 1])


def flag(name):
    return name in ARGS


def srgb_to_linear(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


class Palette:
    """Reads a material's base colour, from its flat value or from the image wired into it."""

    def __init__(self):
        self.images = {}

    @staticmethod
    def source(material):
        if material is None or not material.use_nodes:
            return None, (0.8, 0.8, 0.8)
        shader = next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if shader is None:
            return None, (0.8, 0.8, 0.8)
        socket = shader.inputs["Base Color"]
        node = socket.links[0].from_node if socket.is_linked else None
        # Follow the chain back (through mix or colour nodes) to an image, if there is one.
        while node is not None and node.type != "TEX_IMAGE":
            upstream = [i for i in node.inputs if i.is_linked]
            node = upstream[0].links[0].from_node if upstream else None
        if node is not None and node.image is not None:
            return node.image, None
        r, g, b, _ = socket.default_value
        return None, (r, g, b)

    def texel(self, image, uv):
        if image.name not in self.images:
            self.images[image.name] = (image.size[0], image.size[1], list(image.pixels[:]))
        w, h, px = self.images[image.name]
        u, v = uv
        if u != u or v != v:          # a NaN UV
            u = v = 0.0
        if w <= 4 and h <= 4:
            # A 2x2 swatch is meant to be filtered between its texels, the way the GPU would show it.
            fx = min(w - 1.0, max(0.0, (u % 1.0) * w - 0.5))
            fy = min(h - 1.0, max(0.0, (v % 1.0) * h - 0.5))
            x0, y0 = int(fx), int(fy)
            x1, y1 = min(w - 1, x0 + 1), min(h - 1, y0 + 1)
            tx, ty = fx - x0, fy - y0
            out = []
            for c in range(3):
                top = px[(y0 * w + x0) * 4 + c] * (1 - tx) + px[(y0 * w + x1) * 4 + c] * tx
                bottom = px[(y1 * w + x0) * 4 + c] * (1 - tx) + px[(y1 * w + x1) * 4 + c] * tx
                out.append(srgb_to_linear(top * (1 - ty) + bottom * ty))
            return tuple(out)
        x = min(w - 1, max(0, int((u % 1.0) * w)))
        y = min(h - 1, max(0, int((v % 1.0) * h)))
        i = (y * w + x) * 4
        return tuple(srgb_to_linear(px[i + c]) for c in range(3))


def soften(rgb):
    """Holds the brightest channel to 0.9 (linear): kit whites otherwise bloom in the prairie sun."""
    peak = max(rgb)
    k = 0.9 / peak if peak > 0.9 else 1.0
    return tuple(c * k for c in rgb)


def stone(rgb):
    """A light, faintly warm grey at the colour's own brightness, for rocks the game tints per region."""
    lum = 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]
    v = 0.18 + 0.55 * min(1.0, lum / 0.35)
    return (v * 1.02, v, v * 0.97)


def bake(meshes):
    palette = Palette()
    for obj in meshes:
        data = obj.data
        uv = [tuple(d.uv) for d in data.uv_layers.active.data] if data.uv_layers.active else None   # before adding a layer
        corner = {}
        for poly in data.polygons:
            material = obj.material_slots[poly.material_index].material if obj.material_slots else None
            image, flat = palette.source(material)
            for li in poly.loop_indices:
                rgb = palette.texel(image, uv[li]) if image is not None and uv is not None else flat
                rgb = stone(rgb) if flag("--stone") else soften(rgb)
                corner[li] = rgb
        layer = data.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        for li, rgb in corner.items():
            layer.data[li].color = rgb + (1.0,)
        data.color_attributes.active_color = layer


def repaint(meshes, spec):
    pairs = []
    for part in spec.split(";"):
        old, new = part.split("=")
        pairs.append((tuple(float(x) for x in old.split(",")), tuple(float(x) for x in new.split(","))))
    for obj in meshes:
        for d in obj.data.color_attributes["Col"].data:
            for old, new in pairs:
                if sum((a - b) ** 2 for a, b in zip(d.color[:3], old)) < 0.003:
                    d.color = new + (1.0,)


def decimate(meshes, budget):
    total = sum(len(o.data.polygons) for o in meshes)
    if not budget or total <= budget:
        return
    for obj in meshes:
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new("budget", "DECIMATE")
        mod.ratio = budget / total
        bpy.ops.object.modifier_apply(modifier=mod.name)


def bounds(meshes):
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in corners), min(p.y for p in corners), min(p.z for p in corners)))
    hi = Vector((max(p.x for p in corners), max(p.y for p in corners), max(p.z for p in corners)))
    return lo, hi


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SOURCE)
    # Helper spheres and hand-held weapons that come with some characters are not part of the figure.
    for obj in list(bpy.context.scene.objects):
        if obj.type == "MESH" and obj.name.lower().startswith(("icosphere", "weapon")):
            bpy.data.objects.remove(obj)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]

    posed_bounds = None
    pose = option("--autopose", None, str)
    if pose:
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        import autorig
        posed_bounds = autorig.pose(meshes, pose)
    else:
        decimate(meshes, option("--maxfaces", 0.0))

    bake(meshes)
    if flag("--swap"):
        repaint(meshes, option("--swap", "", str))
    if flag("--colours"):
        tally = Counter(tuple(round(x, 2) for x in d.color[:3]) for o in meshes for d in o.data.color_attributes["Col"].data)
        print("[colours]", tally.most_common(20))
    if pose:
        outfit = option("--outfit", -1, int)
        if outfit >= 0:
            autorig.recolour(meshes, outfit)
        decimate(meshes, option("--maxfaces", 0.0))

    lo, hi = posed_bounds if posed_bounds is not None else bounds(meshes)
    extent = hi - lo
    if option("--height"):
        scale = option("--height") / extent.z
    elif option("--size"):
        scale = option("--size") / max(extent)
    else:
        scale = 1.0
    base = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    # Blender's -Y front becomes Unity's +Z once the FBX axes are converted; a further turn is optional.
    place = Matrix.Rotation(math.radians(180.0 + option("--turn", 0.0)), 4, "Z") @ Matrix.Scale(scale, 4) @ Matrix.Translation(-base)
    for obj in [o for o in bpy.context.scene.objects if o.parent is None]:
        obj.matrix_world = place @ obj.matrix_world

    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for obj in list(bpy.context.scene.objects):
        if obj.type != "MESH":
            bpy.data.objects.remove(obj)
        else:
            obj.data.materials.clear()

    os.makedirs(os.path.dirname(TARGET), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=TARGET, use_selection=False, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
                             colors_type="SRGB", add_leaf_bones=False, bake_anim=False)
    faces = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == "MESH")
    print("[model] wrote", TARGET, "faces", faces, "size", tuple(round(v * scale, 2) for v in extent))


main()
