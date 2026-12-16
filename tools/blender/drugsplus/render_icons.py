"""
Renders inventory icons (or previews) from the saved models in blender/DrugsPlus/*.blend.

    blender --background --factory-startup --python tools/blender/drugsplus/render_icons.py -- [--out DIR] [--size N] [--suffix S] [Name ...]

Defaults: the six item icons the mod loads, written as DP_<Name>_Icon.png (256 px, transparent) into
unity/S1ModAssets/Assets/Mods/DrugsPlus/Icons. Pass --out and names to preview any model (plants, stations).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dp_common  # noqa: E402

ICON_MODELS = {
    # model name -> icon file stem the mod loads (Content/ModVisuals.cs)
    "DP_PoppySeedPacket": "DP_PoppySeedPacket_Icon",
    "DP_FreshPods": "DP_FreshPods_Icon",
    "DP_ScoredPods": "DP_ScoredPods_Icon",
    "DP_CuredPods": "DP_CuredPods_Icon",
    "DP_RawOpiumGum": "DP_RawOpiumGum_Icon",
    "DP_BasePowder": "DP_BasePowder_Icon",
}

VIEW_DIRECTION = Vector((0.85, -1.0, 0.8)).normalized()  # from front-right, above (Blender front = -Y)


def parse_args():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out, size, suffix, names = dp_common.ICON_DIR, 256, None, []
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out, i = args[i + 1], i + 2
        elif args[i] == "--size":
            size, i = int(args[i + 1]), i + 2
        elif args[i] == "--suffix":
            suffix, i = args[i + 1], i + 2
        else:
            names.append(args[i])
            i += 1
    return out, size, suffix, names or list(ICON_MODELS)


def setup_scene(size):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = False
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"

    world = bpy.data.worlds.new("IconWorld")
    scene.world = world
    world.color = (0.55, 0.57, 0.6)
    if world.node_tree is not None:
        bg = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
        if bg is not None:
            bg.inputs["Color"].default_value = (0.55, 0.57, 0.6, 1.0)
            bg.inputs["Strength"].default_value = 0.9

    def add_light(name, kind, energy, direction):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        obj = bpy.data.objects.new(name, data)
        scene.collection.objects.link(obj)
        obj.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()
        return obj

    add_light("Key", "SUN", 3.2, (-0.5, 0.8, -1.0))
    add_light("Fill", "SUN", 1.2, (0.9, -0.3, -0.4))


def frame_camera(scene):
    meshes = [o for o in scene.objects if o.type == "MESH"]
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector(map(min, *corners)) if len(corners) > 1 else corners[0]
    hi = Vector(map(max, *corners)) if len(corners) > 1 else corners[0]
    centre = (lo + hi) / 2.0

    cam_data = bpy.data.cameras.new("IconCamera")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("IconCamera", cam_data)
    scene.collection.objects.link(cam)
    radius = max((hi - lo).length / 2.0, 0.001)
    cam.location = centre + VIEW_DIRECTION * radius * 4.0
    cam.rotation_euler = (-VIEW_DIRECTION).to_track_quat("-Z", "Y").to_euler()
    cam_data.clip_start = radius * 0.1
    cam_data.clip_end = radius * 10.0

    # Fit the ortho scale to the projected corners, with a small margin.
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    projected = [inv @ c for c in corners]
    extent = max(max(abs(p.x - (inv @ centre).x), abs(p.y - (inv @ centre).y)) for p in projected)
    cam_data.ortho_scale = extent * 2.0 * 1.12
    scene.camera = cam


def main():
    out, size, suffix, names = parse_args()
    os.makedirs(out, exist_ok=True)
    for name in names:
        path = os.path.join(dp_common.BLEND_DIR, name + ".blend")
        if not os.path.exists(path):
            print(f"[render_icons] missing {path}; build the model first")
            continue
        bpy.ops.wm.open_mainfile(filepath=path)
        setup_scene(size)
        frame_camera(bpy.context.scene)
        stem = ICON_MODELS.get(name, name) if suffix is None else name + suffix
        target = os.path.join(out, stem + ".png")
        bpy.context.scene.render.filepath = target
        bpy.ops.render.render(write_still=True)
        print(f"[render_icons] {name} -> {target}")


if __name__ == "__main__":
    main()
