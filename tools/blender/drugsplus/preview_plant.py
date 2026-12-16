"""
Dev helper: renders the mature poppy as the game assembles it, the final stage plus a DP_PodHarvestable on the first
N growth sites (8 = base yield, 12 = with PGR). Nothing is saved or exported.

    blender --background --factory-startup --python tools/blender/drugsplus/preview_plant.py -- --out DIR [--size N] [8 12 ...]
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dp_common  # noqa: E402
import dp_plants  # noqa: E402
import render_icons  # noqa: E402


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out, size, counts = None, 512, []
    i = 0
    while i < len(args):
        if args[i] == "--out":
            out, i = args[i + 1], i + 2
        elif args[i] == "--size":
            size, i = int(args[i + 1]), i + 2
        else:
            counts.append(int(args[i]))
            i += 1
    out = out or os.path.join(dp_common.BLEND_DIR, "..", "..", "test-output")
    os.makedirs(out, exist_ok=True)

    for count in counts or [8, 12]:
        dp_common.reset_scene()
        root = dp_plants.final()
        sites = sorted((c for c in root.children if c.name.startswith("Anchor_Pod_")), key=lambda c: c.name)
        # The game picks random sites; spread the preview's picks evenly instead.
        picks = [sites[round(k * len(sites) / count) % len(sites)] for k in range(count)]
        for site in picks:
            pod = dp_plants.pod_harvestable()
            pod.parent = site
            pod.matrix_parent_inverse.identity()
            pod.matrix_basis.identity()
        render_icons.setup_scene(size)
        render_icons.frame_camera(bpy.context.scene)
        target = os.path.join(out, f"poppy_{count}_pods.png")
        bpy.context.scene.render.filepath = target
        bpy.ops.render.render(write_still=True)
        print(f"[preview_plant] {count} pods -> {target}")


main()
