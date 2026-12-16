"""
Export the open .blend to FBX with settings Unity imports cleanly:
1 Blender unit = 1 Unity metre, no 90-degree X rotation, Y up.

Command line (what tools/Export-BlenderModels.ps1 runs):
    blender MyModel.blend --background --python tools/blender/export_fbx.py -- C:/path/to/MyModel.fbx

Inside Blender: open this file in the Text Editor and press Run Script. It writes the FBX
next to the .blend unless you pass a path on the command line.

Model tips for Schedule I:
  * Real-world scale (a door is about 2 m tall). Apply scale (Ctrl+A > Scale) before exporting.
  * Put the object's origin where it should touch the ground (usually bottom centre).
  * Name objects and materials clearly; the names carry into Unity.
"""
import os
import sys

import bpy


def output_path() -> str:
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        if args:
            return os.path.abspath(args[0])
    if not bpy.data.filepath:
        raise SystemExit("Save the .blend first, or pass an output path after --")
    return os.path.splitext(bpy.data.filepath)[0] + ".fbx"


def main() -> None:
    out = output_path()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=False,
        object_types={"MESH", "ARMATURE", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=True,
        path_mode="AUTO",
    )
    print(f"[export_fbx] Wrote {out}")


main()
