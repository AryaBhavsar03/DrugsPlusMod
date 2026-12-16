"""
Builds DrugsPlus models procedurally and saves each to blender/DrugsPlus/<Name>.blend.

    blender --background --factory-startup --python tools/blender/drugsplus/build_models.py -- [Name ...]

With no names every model is built. Prints triangle count, size and anchors per model.
Use tools/Build-DrugsPlusModels.ps1 for the whole pipeline (models, icons, FBX export).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import dp_common  # noqa: E402
import dp_items  # noqa: E402

BUILDERS = dict(dp_items.BUILDERS)
CENTRE_ON_BOTTOM = set(dp_items.BUILDERS)  # items are re-centred; plants and stations are authored around their origin

for module_name in ("dp_plants", "dp_stations"):
    try:
        module = __import__(module_name)
    except ImportError:
        continue
    BUILDERS.update(module.BUILDERS)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = args or list(BUILDERS)
    unknown = [n for n in names if n not in BUILDERS]
    if unknown:
        raise SystemExit(f"Unknown model(s): {', '.join(unknown)}. Known: {', '.join(BUILDERS)}")

    for name in names:
        dp_common.reset_scene()
        root = BUILDERS[name]()
        if name in CENTRE_ON_BOTTOM:
            dp_common.center_on_bottom(root)
        lo, hi = dp_common.world_bounds(root)
        size = hi - lo
        anchors = sorted(o.name for o in root.children_recursive if o.type == "EMPTY")
        path = dp_common.save_blend(name)
        print(f"[build_models] {name}: {dp_common.triangle_count(root)} tris, "
              f"size {size.x:.3f} x {size.y:.3f} x {size.z:.3f} m (Blender XYZ), "
              f"{len(anchors)} anchors{': ' + ', '.join(anchors) if anchors else ''} -> {path}")


main()
