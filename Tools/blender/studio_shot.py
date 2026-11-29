# blender -b --factory-startup -P Tools/blender/studio_shot.py -- scene.json
# Ironclad's picture renderer: lays several glTF models out in one scene, as the scene file says, and renders them
# together on a clear background (Cycles, perspective camera), so a train and its wagons share one light and one
# point of view. The scene file:
#   {"out": "x.png", "width": 1600, "height": 1600, "samples": 64,
#    "camera": {"at": [x, y, z], "look": [x, y, z], "lens": 50},
#    "parts": [{"file": "a.glb", "at": [x, y, z], "turn": degrees about up, "size": longest side in metres, or "scale": the kit's own size times this (keeps parts in proportion),
#               "swaps": [{"hue", "width", "to"}] (optional; see repaint), "shade": x (optional; darkens it all)}],
#    "lights": [{"from": [x, y, z], "power": watts per m^2 (sun), "colour": [r, g, b], "soft": degrees}],
#    "ambient": [r, g, b, strength], "shadow_floor": true}
# A part with "tip": true reports where its farthest-reaching vertex (a gun's muzzle) lands in the picture, as
# "[tip] name x y cx cy" in pixels from the top left (cx, cy: the part's middle, for the direction it points).
# Blender's axes: z is up; a glTF model's front (its -Z) arrives facing Blender +Y, before it is turned.
import json
import math
import sys

import bpy
from mathutils import Vector

scene_file = json.load(open(sys.argv[sys.argv.index("--") + 1]))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = scene_file.get("samples", 64)
sc.cycles.use_denoising = True
sc.render.film_transparent = True
sc.render.resolution_x = scene_file.get("width", 1600)
sc.render.resolution_y = scene_file.get("height", 1600)
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGBA"
sc.view_settings.view_transform = "Standard"

world = bpy.data.worlds.new("ambient")
sc.world = world
world.use_nodes = True
amb = scene_file.get("ambient", [0.5, 0.55, 0.7, 0.4])
world.node_tree.nodes["Background"].inputs[0].default_value = (amb[0], amb[1], amb[2], 1)
world.node_tree.nodes["Background"].inputs[1].default_value = amb[3]


def extent(objs):
    corners = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    return (Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners))),
            Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners))))


def repaint(objs, swaps):
    """Recolours parts of the kit's colour atlas: each swap {"hue": 0..1, "width": hue distance, "to": [r, g, b]}
    replaces saturated texels near that hue with the new colour, keeping their light and shade. Greys stay grey."""
    done = set()
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if not m or not m.use_nodes or m.name in done:
                continue
            done.add(m.name)
            tree, nodes, links = m.node_tree, m.node_tree.nodes, m.node_tree.links
            for bsdf in [n for n in nodes if n.type == "BSDF_PRINCIPLED" and n.inputs["Base Color"].is_linked]:
                colour = bsdf.inputs["Base Color"].links[0].from_socket
                hsv = nodes.new("ShaderNodeSeparateColor")
                hsv.mode = "HSV"
                links.new(colour, hsv.inputs["Color"])

                def maths(op, a, b=None, clamp=False):
                    n = nodes.new("ShaderNodeMath")
                    n.operation = op
                    n.use_clamp = clamp
                    for socket, v in zip(n.inputs, (a, b)):
                        if v is None:
                            continue
                        if isinstance(v, (int, float)):
                            socket.default_value = v
                        else:
                            links.new(v, socket)
                    return n.outputs[0]

                for swap in swaps:
                    gap = maths("ABSOLUTE", maths("SUBTRACT", hsv.outputs[0], swap["hue"]))
                    gap = maths("MINIMUM", gap, maths("SUBTRACT", 1.0, gap))
                    near = maths("MULTIPLY", maths("SUBTRACT", 1.0, maths("DIVIDE", gap, swap.get("width", 0.08))), 4.0, clamp=True)
                    vivid = maths("MULTIPLY", maths("SUBTRACT", hsv.outputs[1], 0.2), 6.0, clamp=True)
                    amount = maths("MULTIPLY", near, vivid, clamp=True)
                    target = nodes.new("ShaderNodeMix")
                    target.data_type = "RGBA"
                    target.blend_type = "MULTIPLY"
                    target.inputs["Factor"].default_value = 1.0
                    target.inputs[7].default_value = tuple(swap["to"]) + (1,)
                    value = nodes.new("ShaderNodeCombineColor")
                    value.mode = "RGB"
                    links.new(maths("MULTIPLY", hsv.outputs[2], 1.25), value.inputs[0])
                    links.new(maths("MULTIPLY", hsv.outputs[2], 1.25), value.inputs[1])
                    links.new(maths("MULTIPLY", hsv.outputs[2], 1.25), value.inputs[2])
                    links.new(value.outputs[0], target.inputs[6])
                    blend = nodes.new("ShaderNodeMix")
                    blend.data_type = "RGBA"
                    links.new(amount, blend.inputs["Factor"])
                    links.new(colour, blend.inputs[6])
                    links.new(target.outputs[2], blend.inputs[7])
                    colour = blend.outputs[2]
                links.new(colour, bsdf.inputs["Base Color"])


def darken(objs, k):
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if not m or not m.use_nodes:
                continue
            for bsdf in [n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED" and n.inputs["Base Color"].is_linked]:
                src = bsdf.inputs["Base Color"].links[0].from_socket
                mix = m.node_tree.nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs["Factor"].default_value = 1.0
                mix.inputs[7].default_value = (k, k, k, 1)
                m.node_tree.links.new(src, mix.inputs[6])
                m.node_tree.links.new(mix.outputs[2], bsdf.inputs["Base Color"])


tips = []
for part in scene_file["parts"]:
    had = set(sc.objects)
    bpy.ops.import_scene.gltf(filepath=part["file"])
    fresh = [o for o in sc.objects if o not in had]
    pivot = bpy.data.objects.new("pivot", None)
    sc.collection.objects.link(pivot)
    for o in fresh:
        if o.type in ("CAMERA", "LIGHT"):
            o.hide_render = True
        if o.parent is None:
            o.parent = pivot
    meshes = [o for o in fresh if o.type == "MESH"]
    bpy.context.view_layer.update()
    lo, hi = extent(meshes)
    k = part["scale"] if "scale" in part else part.get("size", 1.0) / max(1e-6, max(hi - lo))
    pivot.scale = (k, k, k)
    pivot.rotation_euler = (0, 0, math.radians(part.get("turn", 0)))
    bpy.context.view_layer.update()
    lo, hi = extent(meshes)
    at = Vector(part.get("at", [0, 0, 0]))
    pivot.location += at - Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    bpy.context.view_layer.update()
    lo, hi = extent(meshes)
    print("[part]", part["file"].split("/")[-1], "x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (lo.x, hi.x, lo.y, hi.y, lo.z, hi.z))
    if part.get("tip"):
        tips.append((part["file"].split("/")[-1], meshes, (lo + hi) / 2))
    if part.get("swaps") or part.get("shade"):
        for o in meshes:                                   # each part its own materials, so each can be recoloured
            for i, mat in enumerate(o.data.materials):
                if mat:
                    o.data.materials[i] = mat.copy()
        if part.get("swaps"):
            repaint(meshes, part["swaps"])
        if part.get("shade"):
            darken(meshes, part["shade"])

if scene_file.get("shadow_floor", True):
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
    bpy.context.object.is_shadow_catcher = True

cam_spec = scene_file["camera"]
cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.lens = cam_spec.get("lens", 50)
cam.data.clip_end = 500
cam.location = Vector(cam_spec["at"])
cam.rotation_euler = (Vector(cam_spec["look"]) - cam.location).to_track_quat("-Z", "Y").to_euler()

for n, spec in enumerate(scene_file.get("lights", [])):
    lamp = bpy.data.lights.new("light%d" % n, "SUN")
    lamp.energy = spec.get("power", 3)
    lamp.color = spec.get("colour", [1, 1, 1])
    lamp.angle = math.radians(spec.get("soft", 10))
    holder = bpy.data.objects.new("light%d" % n, lamp)
    sc.collection.objects.link(holder)
    holder.rotation_euler = Vector(spec["from"]).to_track_quat("Z", "Y").to_euler()

from bpy_extras.object_utils import world_to_camera_view  # noqa: E402

bpy.context.view_layer.update()
for name, meshes, centre in tips:
    best, far = None, -1.0
    for o in meshes:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            reach = (w.x - centre.x) ** 2 + (w.y - centre.y) ** 2 + 0.3 * max(0.0, w.z - centre.z) ** 2
            if reach > far:
                best, far = w, reach
    uv = world_to_camera_view(sc, cam, best)
    mid = world_to_camera_view(sc, cam, centre)
    w_, h_ = sc.render.resolution_x, sc.render.resolution_y
    print("[tip] %s %.1f %.1f %.1f %.1f" % (name, uv.x * w_, (1 - uv.y) * h_, mid.x * w_, (1 - mid.y) * h_))

sc.render.filepath = scene_file["out"]
bpy.ops.render.render(write_still=True)
print("[shot]", scene_file["out"])
