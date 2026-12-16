"""Station models: DP_CuringTable, DP_Refinery, DP_PillPress.

Authored in UNITY coordinates (x right, y up, front of the station at -z) through U()/usize(), then turned with
flip_front(); after the FBX export every point lands at exactly the Unity position written here. The Anchor_*
positions match src/DrugsPlus/Stations/StationModels.cs (the placeholder stations), so code works with either.
Origin = bottom centre of the footprint.
"""
import math

from mathutils import Matrix, Vector

from dp_common import MeshBuilder, add_anchor, add_camera_anchor, flip_front
from dp_parts import add_flat_scraper, add_lancing_tool


def U(x, y, z):
    """Unity (x, y, z) -> authoring frame (Blender x, Unity z, Unity y)."""
    return Vector((x, z, y))


def usize(sx, sy, sz):
    return (sx, sz, sy)


def ubox(b, center, size, mat, bevel=0.0):
    b.box(usize(*size), Matrix.Translation(U(*center)), mat, bevel)


def ucyl(b, base, radius, height, mat, segments=16, radius_top=None, smooth=40):
    """Vertical cylinder (along Unity +y) standing on base."""
    b.cylinder(radius, height, Matrix.Translation(U(*base)), mat, segments, radius_top, smooth=smooth)


def utube(b, points, radius, mat, sides=8):
    b.tube([U(*p) for p in points], radius, mat, sides=sides)


FACE_FRONT = Matrix.Rotation(math.radians(90), 4, "X")  # local +Z -> authoring -Y = Unity -z (towards the player)
ALONG_X = Matrix.Rotation(math.radians(90), 4, "Y")     # local +Z -> +X


def anchors(root, entries):
    for name, pos in entries.items():
        add_anchor(name, root, U(*pos))


# ------------------------------------------------------------------------------------------------ curing table

def curing_table():
    b = MeshBuilder()
    # table
    ubox(b, (0, 0.87, 0), (1.6, 0.06, 0.8), "DP_Wood", bevel=0.006)
    for x in (-0.74, 0.74):
        for z in (-0.34, 0.34):
            ubox(b, (x, 0.42, z), (0.07, 0.84, 0.07), "DP_WoodDark")
    for z in (-0.355, 0.355):
        ubox(b, (0, 0.79, z), (1.41, 0.08, 0.03), "DP_WoodDark")
    for x in (-0.755, 0.755):
        ubox(b, (x, 0.79, 0), (0.03, 0.08, 0.62), "DP_WoodDark")
    ubox(b, (0, 0.25, 0), (1.5, 0.03, 0.7), "DP_Wood")
    # crate and twine on the shelf
    ubox(b, (-0.42, 0.33, 0.05), (0.34, 0.13, 0.26), "DP_WoodLight", bevel=0.004)
    b.torus(0.045, 0.018, Matrix.Translation(U(0.32, 0.285, 0.1)), "DP_Twine", segments=12, sides=6)

    # slatted curing tray with a steel rim, offset to the right like the placeholder
    cx, top = 0.1, 0.9
    for z in (-0.3, 0.3):
        ubox(b, (cx, top + 0.018, z), (1.15, 0.035, 0.025), "DP_SteelDark")
    for x in (cx - 0.565, cx + 0.565):
        ubox(b, (x, top + 0.018, 0), (0.025, 0.035, 0.62), "DP_SteelDark")
    for i in range(7):
        ubox(b, (-0.42 + i * 0.17, top + 0.006, 0), (0.05, 0.012, 0.58), "DP_WoodLight")
    # a stained rag beside the tools
    ubox(b, (-0.62, top + 0.003, 0.3), (0.2, 0.006, 0.14), "DP_WaxPaper")

    root = b.to_object("DP_CuringTable")

    # Built-in tools. Each tool IS its anchor: a mesh child of the root, pivot at the anchor point. (Meshes parented
    # under EMPTY anchors come out of the FBX "Apply Transform" export with scrambled transforms.)
    tool = MeshBuilder()
    add_lancing_tool(tool, Matrix.Rotation(math.radians(15), 4, "Z"))
    tool.to_object("Anchor_LancingTool", parent=root, matrix=Matrix.Translation(U(-0.68, 0.91, -0.22)))
    tool = MeshBuilder()
    add_flat_scraper(tool, Matrix.Rotation(math.radians(-10), 4, "Z"))
    tool.to_object("Anchor_Scraper", parent=root, matrix=Matrix.Translation(U(-0.68, 0.905, 0.12)))

    # 10 pod slots: 01-05 front row (z = -0.13), left to right from the player's view; 06-10 back row
    for row in range(2):
        for col in range(5):
            add_anchor(f"Anchor_PodSlot_{row * 5 + col + 1:02}", root, U(-0.35 + col * 0.22, 0.96, -0.13 + row * 0.26))
    anchors(root, {"Anchor_Input": (-0.55, 0.95, 0), "Anchor_Output": (0.7, 0.95, 0), "Anchor_UI": (0, 1.3, 0)})
    add_camera_anchor(root, U(0, 1.72, -0.95), U(0.05, 0.92, 0.02))
    flip_front(root)
    return root


# ------------------------------------------------------------------------------------------------ refinery

def refinery():
    b = MeshBuilder()
    # base and frame
    ubox(b, (0, 0.04, 0), (1.1, 0.08, 0.9), "DP_Iron", bevel=0.004)
    for x in (-0.47, 0.47):
        for z in (-0.37, 0.37):
            ubox(b, (x, 0.5, z), (0.06, 0.92, 0.06), "DP_SteelDark")
    for z in (-0.37, 0.37):
        ubox(b, (0, 0.95, z), (1.0, 0.05, 0.05), "DP_SteelDark")
    for x in (-0.47, 0.47):
        ubox(b, (x, 0.95, 0), (0.05, 0.05, 0.8), "DP_SteelDark")

    # burner
    ubox(b, (0, 0.2, 0), (0.5, 0.24, 0.5), "DP_Iron", bevel=0.01)
    b.torus(0.15, 0.016, Matrix.Translation(U(0, 0.335, 0)), "DP_SteelDark", segments=16, sides=6)
    for k in range(8):
        a = 2 * math.pi * k / 8
        ucyl(b, (0.15 * math.cos(a), 0.34, 0.15 * math.sin(a)), 0.012, 0.035, "DP_Copper", segments=6, radius_top=0.0)

    # copper vat with a lid and a chimney
    vat = [(0.0, 0.0), (0.3, 0.0), (0.355, 0.05), (0.37, 0.36), (0.36, 0.66), (0.33, 0.74), (0.0, 0.75)]
    b.lathe(vat, Matrix.Translation(U(0, 0.38, 0)), "DP_Copper", segments=20, smooth=50)
    b.torus(0.362, 0.014, Matrix.Translation(U(0, 0.98, 0)), "DP_SteelDark", segments=20, sides=6)
    lid = [(0.0, 0.0), (0.31, 0.0), (0.24, 0.07), (0.1, 0.11), (0.0, 0.115)]
    b.lathe(lid, Matrix.Translation(U(0, 1.12, 0)), "DP_SteelDark", segments=20, smooth=50)
    utube(b, [(0.14, 1.2, 0.12), (0.14, 1.3, 0.12), (0.16, 1.38, 0.14), (0.16, 1.46, 0.14)], 0.035, "DP_SteelDark")

    # fuel inlet: a red jerry-can style tank feeding the burner
    ubox(b, (0.5, 0.36, -0.1), (0.1, 0.2, 0.16), "DP_Red", bevel=0.01)
    ucyl(b, (0.5, 0.46, -0.13), 0.02, 0.04, "DP_Black", segments=8)
    utube(b, [(0.47, 0.3, -0.1), (0.4, 0.28, -0.06), (0.25, 0.24, -0.02)], 0.012, "DP_Rubber", sides=6)

    # gauge on the front, piped to the vat
    b.cylinder(0.072, 0.03, Matrix.Translation(U(0, 0.85, -0.37)) @ FACE_FRONT, "DP_SteelDark", segments=16)
    b.cylinder(0.062, 0.004, Matrix.Translation(U(0, 0.85, -0.4)) @ FACE_FRONT, "DP_GaugeFace", segments=16)
    needle = Matrix.Translation(U(0.0, 0.85, -0.405)) @ Matrix.Rotation(math.radians(35), 4, "Y")
    b.box((0.05, 0.003, 0.006), needle @ Matrix.Translation((0.025, 0, 0)), "DP_Red")
    utube(b, [(0, 0.85, -0.36), (0, 0.85, -0.33)], 0.012, "DP_SteelDark", sides=6)

    # output tray with a spout from the vat
    ubox(b, (-0.35, 0.5, -0.48), (0.3, 0.04, 0.22), "DP_Steel", bevel=0.004)
    for z in (-0.585, -0.375):
        ubox(b, (-0.35, 0.53, z), (0.3, 0.03, 0.012), "DP_Steel")
    utube(b, [(-0.25, 0.62, -0.24), (-0.3, 0.6, -0.36), (-0.33, 0.57, -0.43)], 0.018, "DP_Copper", sides=6)

    root = b.to_object("DP_Refinery")
    anchors(root, {
        "Anchor_Burner": (0, 0.25, 0),
        "Anchor_FuelInlet": (0.5, 0.35, -0.1),
        "Anchor_Gauge": (0, 0.85, -0.4),
        "Anchor_Input": (0, 1.25, 0),
        "Anchor_Output": (-0.35, 0.53, -0.48),
        "Anchor_UI": (0, 1.5, 0),
    })
    add_camera_anchor(root, U(0, 1.55, -1.25), U(0, 0.8, 0))
    flip_front(root)
    return root


# ------------------------------------------------------------------------------------------------ pill press

def pill_press():
    b = MeshBuilder()
    # cabinet with drawers and a wooden benchtop
    ubox(b, (0, 0.375, 0), (0.9, 0.75, 0.7), "DP_PaintGreen", bevel=0.01)
    for y in (0.58, 0.36, 0.14):
        ubox(b, (0, y, -0.352), (0.8, 0.18, 0.008), "DP_SteelDark")
        ubox(b, (0, y + 0.03, -0.362), (0.14, 0.025, 0.02), "DP_Steel")
    ubox(b, (0, 0.765, 0), (0.95, 0.03, 0.75), "DP_Wood", bevel=0.004)

    # press frame: base plate, column, head
    ubox(b, (0, 0.79, 0.05), (0.42, 0.02, 0.42), "DP_SteelDark")
    ubox(b, (0, 1.12, 0.18), (0.22, 0.68, 0.22), "DP_Steel", bevel=0.008)
    ubox(b, (0, 1.38, 0.08), (0.38, 0.24, 0.36), "DP_PaintGreen", bevel=0.015)
    ucyl(b, (0, 0.9, 0), 0.04, 0.36, "DP_Steel", segments=12)  # ram
    ucyl(b, (0, 0.88, 0), 0.05, 0.03, "DP_SteelDark", segments=12)  # punch

    # die plate with cavities
    ubox(b, (0, 0.81, 0), (0.3, 0.03, 0.3), "DP_SteelDark")
    for i in range(3):
        for j in range(3):
            ucyl(b, (-0.07 + i * 0.07, 0.825, -0.07 + j * 0.07), 0.012, 0.002, "DP_Black", segments=8, smooth=0)

    # hopper above the head: a closed funnel with a dark disc for the opening (Unity culls back faces, so an
    # open, single-sided funnel would look see-through from above)
    ucyl(b, (0, 1.5, 0.1), 0.045, 0.19, "DP_Steel", segments=16, radius_top=0.145)
    ucyl(b, (0, 1.6905, 0.1), 0.128, 0.002, "DP_Black", segments=16, smooth=0)

    # output tray
    ubox(b, (-0.28, 0.795, -0.18), (0.28, 0.03, 0.22), "DP_Steel", bevel=0.004)
    for z in (-0.285, -0.075):
        ubox(b, (-0.28, 0.815, z), (0.28, 0.02, 0.01), "DP_Steel")

    root = b.to_object("DP_PillPress")

    # Lever: the lever mesh IS Anchor_Lever (mesh child of the root, pivot at the hinge; see the tools above).
    # The arm points to the front, 25 degrees up; pulling down = rotating about local X.
    lever = MeshBuilder()
    lever.cylinder(0.035, 0.05, ALONG_X @ Matrix.Translation((0, 0, -0.01)), "DP_SteelDark", segments=12)
    up = math.radians(25)
    tip = U(0.03, 0.5 * math.sin(up), -0.5 * math.cos(up))
    lever.tube([U(0.02, 0.0, 0.0), tip], [0.016, 0.013], "DP_Steel", sides=8)
    lever.sphere((0.034, 0.034, 0.034), Matrix.Translation(tip), "DP_Red", segments=10, rings=6)
    lever.to_object("Anchor_Lever", parent=root, matrix=Matrix.Translation(U(0.2, 1.38, 0.08)))

    anchors(root, {
        "Anchor_Hopper": (0, 1.6, 0.1),
        "Anchor_DiePlate": (0, 0.8, 0),
        "Anchor_Input": (0, 1.65, 0.1),
        "Anchor_Output": (-0.28, 0.83, -0.18),
        "Anchor_UI": (0, 1.8, 0),
    })
    add_camera_anchor(root, U(0.05, 1.55, -1.05), U(0.05, 1.05, 0.05))
    flip_front(root)
    return root


BUILDERS = {
    "DP_CuringTable": curing_table,
    "DP_Refinery": refinery,
    "DP_PillPress": pill_press,
}
