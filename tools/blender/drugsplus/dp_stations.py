"""Station models: DP_CuttingTable, DP_Refinery, DP_PillPress.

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


# ------------------------------------------------------------------------------------------------ cutting table

# Cutting Table layout (Unity space, front = +z like the game's own stations). The table and the two trays are the
# game's own meshes, added in code (Stations/GameParts.cs): its 2 x 1 m metal table narrowed to 1.5 x 0.5 m (top at
# y 0.97) and its tray, turned sideways, at x = +0.48 (input, the player's left) and -0.48 (output, right). This model is only what sits in the
# middle: a wooden tool rest with the lancing tool and the flat scraper, plus the anchors the code uses.
TABLE_TOP = 0.97
TRAY_X = 0.48


def cutting_table():
    b = MeshBuilder()
    # tool rest: a small wooden block with two shallow grooves the tools lie in
    ubox(b, (0, TABLE_TOP + 0.012, -0.03), (0.2, 0.024, 0.15), "DP_WoodLight", bevel=0.004)
    for x in (-0.05, 0.05):
        ubox(b, (x, TABLE_TOP + 0.0245, -0.03), (0.032, 0.002, 0.14), "DP_WoodDark")
    root = b.to_object("DP_CuttingTable")

    # The tools are mesh children of the root (pivot at their origin), so the code can pick them up and animate them.
    # Lying on the rest, handles toward the player and blades pointing away.
    toward_back = Matrix.Rotation(math.radians(-90), 4, "Z")
    tool = MeshBuilder()
    add_lancing_tool(tool, toward_back)
    tool.to_object("Tool_Lance", parent=root, matrix=Matrix.Translation(U(-0.05, TABLE_TOP + 0.025, -0.01)))
    tool = MeshBuilder()
    add_flat_scraper(tool, toward_back)
    tool.to_object("Tool_Scraper", parent=root, matrix=Matrix.Translation(U(0.05, TABLE_TOP + 0.025, 0.0)))

    anchors(root, {
        # seen from the front (the camera looks along -z), the player's left is +x: input on the left, output on the right
        "Anchor_InTray": (TRAY_X, TABLE_TOP, 0.0),
        "Anchor_OutTray": (-TRAY_X, TABLE_TOP, 0.0),
        "Anchor_ToolReady": (0.0, TABLE_TOP + 0.06, 0.1),
        "Anchor_UI": (0.0, 1.35, 0.0),
    })
    add_camera_anchor(root, U(0, 1.47, 0.6), U(0, 0.95, -0.02))
    flip_front(root)
    return root

# ------------------------------------------------------------------------------------------------ refinery

# Refinery: on the game's metal table narrowed to 1.5 x 1.0 m (added in code). Seen from the front (+z) the player's
# left is +x: fuel tank and gasoline on the left, burner and pot in the middle, output tray (the game's, added in
# code) on the right at x = -0.45. Separate parts the code animates: Pot_Lid (hinged at the back of the rim),
# Burner_Knob, Gauge_Needle (both turn about their local z) and Flame (shown while cooking).
FACE_PLAYER = Matrix.Rotation(math.radians(-90), 4, "X")  # local +Z -> Unity +z (towards the player)
BX, BZ = 0.1, -0.08  # burner centre

# Temperature gauge: 0-500 C over 250 degrees of dial, clockwise from about 7 o'clock to 5 o'clock as the player sees
# it, so 250 C (the cook temperature) is straight up. Its needle (Gauge_Needle) turns about its local z by the same
# angle (positive = clockwise for the player); RefineryVisuals.Animate does that.
GAUGE_SWEEP = 250.0
GAUGE_MAX_C = 500.0


def gauge_angle(celsius):
    """Clockwise angle from 12 o'clock, as the player sees the dial."""
    return -GAUGE_SWEEP / 2 + GAUGE_SWEEP * celsius / GAUGE_MAX_C


def dial_mark(b, centre, face_z, r, phi, length, width, mat):
    """A mark on the dial: radial, `length` long, centred `r` from the centre, at angle phi (see gauge_angle)."""
    a = math.radians(phi)
    cx, cy = centre
    m = Matrix.Translation(U(cx - math.sin(a) * r, cy + math.cos(a) * r, face_z + 0.0005)) @ Matrix.Rotation(-a, 4, "Y")
    b.box(usize(width, length, 0.001), m, mat)


def refinery():
    b = MeshBuilder()
    top = TABLE_TOP
    # burner: cast-iron base, burner body, flame ring, three legs and the pot ring
    ucyl(b, (BX, top, BZ), 0.13, 0.012, "DP_Iron", segments=20)
    ucyl(b, (BX, top + 0.012, BZ), 0.07, 0.05, "DP_Iron", segments=16, radius_top=0.062)
    b.torus(0.075, 0.009, Matrix.Translation(U(BX, top + 0.068, BZ)), "DP_SteelDark", segments=20, sides=6)
    for k in range(3):
        a = math.radians(90 + k * 120)
        x0, z0 = BX + 0.125 * math.cos(a), BZ + 0.125 * math.sin(a)
        utube(b, [(x0, top + 0.012, z0), (BX + 0.15 * math.cos(a), top + 0.105, BZ + 0.15 * math.sin(a))], 0.008, "DP_Iron", sides=6)
    b.torus(0.15, 0.008, Matrix.Translation(U(BX, top + 0.105, BZ)), "DP_Iron", segments=24, sides=6)
    # stainless stock pot on the ring, two handles
    pot = [(0.0, 0.0), (0.125, 0.0), (0.138, 0.012), (0.14, 0.2), (0.146, 0.205), (0.146, 0.212), (0.13, 0.212), (0.13, 0.03), (0.0, 0.03)]
    b.lathe(pot, Matrix.Translation(U(BX, top + 0.11, BZ)), "DP_Steel", segments=24, smooth=50)
    for side in (-1, 1):
        utube(b, [(BX + side * 0.14, top + 0.29, BZ), (BX + side * 0.175, top + 0.295, BZ), (BX + side * 0.175, top + 0.27, BZ),
                  (BX + side * 0.14, top + 0.265, BZ)], 0.008, "DP_SteelDark", sides=6)
    # fuel tank (back left) with filler cap and the hose to the burner
    tx, tz = 0.52, -0.28
    ucyl(b, (tx, top, tz), 0.075, 0.17, "DP_Red", segments=16)
    b.torus(0.075, 0.006, Matrix.Translation(U(tx, top + 0.17, tz)), "DP_Red", segments=16, sides=5)
    ucyl(b, (tx, top + 0.17, tz), 0.06, 0.012, "DP_Red", segments=16, radius_top=0.035)
    ucyl(b, (tx + 0.02, top + 0.182, tz), 0.018, 0.02, "DP_Black", segments=10)
    utube(b, [(tx - 0.06, top + 0.04, tz), (0.36, top + 0.02, -0.2), (0.24, top + 0.02, -0.12), (BX + 0.065, top + 0.03, BZ)], 0.009, "DP_Rubber", sides=6)
    # temperature gauge on a small stand, front left of the burner, facing the player; a capillary tube runs from its
    # case to the burner. Dial: ticks every 50 C, a green band at 225-275 C (straight up) and red above 300 C.
    gx, gy, gz = 0.36, top + 0.165, 0.1
    face_z = gz - 0.002  # front of the dial
    case_z = gz - 0.017  # middle of the case
    ubox(b, (gx, top + 0.006, case_z), (0.075, 0.012, 0.06), "DP_SteelDark", bevel=0.003)
    ucyl(b, (gx, top + 0.012, case_z), 0.009, gy - top - 0.06, "DP_SteelDark", segments=10)
    b.cylinder(0.058, 0.026, Matrix.Translation(U(gx, gy, gz - 0.03)) @ FACE_PLAYER, "DP_SteelDark", segments=24)
    b.torus(0.055, 0.004, Matrix.Translation(U(gx, gy, gz - 0.003)) @ FACE_PLAYER, "DP_Steel", segments=24, sides=6)
    b.cylinder(0.052, 0.002, Matrix.Translation(U(gx, gy, face_z - 0.002)) @ FACE_PLAYER, "DP_GaugeFace", segments=24)
    for c in range(0, int(GAUGE_MAX_C) + 1, 50):
        major = c % 100 == 0
        length = 0.008 if major else 0.005
        dial_mark(b, (gx, gy), face_z, 0.047 - length / 2, gauge_angle(c), length, 0.0024 if major else 0.0015, "DP_Black")
    for c in range(225, 276, 5):
        dial_mark(b, (gx, gy), face_z, 0.035, gauge_angle(c), 0.01, 0.0035, "DP_Green")
    for c in range(300, int(GAUGE_MAX_C) + 1, 5):
        dial_mark(b, (gx, gy), face_z, 0.037, gauge_angle(c), 0.006, 0.0035, "DP_Red")
    utube(b, [(gx - 0.012, gy - 0.04, gz - 0.03), (gx - 0.03, top + 0.012, case_z - 0.04), (0.25, top + 0.004, -0.02),
              (BX + 0.11, top + 0.006, BZ + 0.06)], 0.0025, "DP_Copper", sides=6)
    # timer: a little box with a dark screen, front left corner
    ubox(b, (0.6, top + 0.035, 0.3), (0.14, 0.07, 0.06), "DP_SteelDark", bevel=0.004)
    ubox(b, (0.6, top + 0.037, 0.3305), (0.11, 0.045, 0.002), "DP_Black")
    # enamel dish for the gum, front middle
    dish = [(0.0, 0.0), (0.06, 0.0), (0.078, 0.012), (0.085, 0.022), (0.079, 0.022), (0.072, 0.014), (0.056, 0.006), (0.0, 0.006)]
    b.lathe(dish, Matrix.Translation(U(-0.12, top, 0.24)), "DP_Enamel", segments=20, smooth=50)
    root = b.to_object("DP_Refinery")

    # moving parts (mesh children, pivot at their own origin)
    lid = MeshBuilder()
    lid_profile = [(0.0, 0.03), (0.06, 0.028), (0.13, 0.012), (0.152, 0.0), (0.152, -0.008), (0.0, -0.008)]
    lid.lathe(lid_profile, Matrix.Translation(U(0, 0, 0.15)), "DP_Steel", segments=24, smooth=50)
    lid.cylinder(0.016, 0.022, Matrix.Translation(U(0, 0.028, 0.15)), "DP_Black", segments=10)
    lid.to_object("Pot_Lid", parent=root, matrix=Matrix.Translation(U(BX, top + 0.33, BZ - 0.15)))

    knob = MeshBuilder()
    knob.cylinder(0.02, 0.016, FACE_PLAYER, "DP_Black", segments=12)
    knob.box(usize(0.0035, 0.014, 0.002), Matrix.Translation(U(0, 0.009, 0.0165)), "DP_GaugeFace")  # pointer line on its face
    knob.to_object("Burner_Knob", parent=root, matrix=Matrix.Translation(U(BX, top + 0.035, BZ + 0.072)))

    # needle: from 7 mm behind the pivot to 3.7 cm out, flat on the dial, pointing up at rest (250 C); hub cap on top
    needle = MeshBuilder()
    needle.box(usize(0.0034, 0.044, 0.0015), Matrix.Translation(U(0, 0.015, 0)), "DP_Red")
    needle.cylinder(0.0055, 0.004, Matrix.Translation(U(0, 0, -0.0025)) @ FACE_PLAYER, "DP_Black", segments=12)
    needle.to_object("Gauge_Needle", parent=root, matrix=Matrix.Translation(U(gx, gy, face_z + 0.0025)))

    flame = MeshBuilder()
    for k in range(12):
        a = 2 * math.pi * k / 12
        flame.cylinder(0.008, 0.03, Matrix.Translation(U(0.072 * math.cos(a), 0, 0.072 * math.sin(a))), "DP_Flame", segments=6,
                       radius_top=0.0)
    flame.to_object("Flame", parent=root, matrix=Matrix.Translation(U(BX, top + 0.07, BZ)))

    anchors(root, {
        "Anchor_PotCenter": (BX, top + 0.15, BZ),
        "Anchor_GumDish": (-0.12, top + 0.006, 0.24),
        "Anchor_AcidSpot": (-0.22, top, -0.2),
        "Anchor_FuelSpot": (0.62, top, 0.0),  # left of the gauge, in front of the tank
        "Anchor_FuelCap": (tx + 0.02, top + 0.2, tz),
        "Anchor_Timer": (0.6, top + 0.037, 0.333),
        "Anchor_OutTray": (-0.45, top, 0.08),
    })
    add_camera_anchor(root, U(0.02, 1.66, 0.98), U(0.02, 1.02, -0.06))
    flip_front(root)
    return root


# ------------------------------------------------------------------------------------------------ pill press

# Pill Press: a benchtop press on the game's metal table narrowed to 1.0 x 0.5 m (added in code), output tray (the
# game's) at the player's right (x = -0.32). Moving parts: Lever (hinged on the right of the head, arm toward the
# player, 25 degrees up; pulling it down turns it about its local x), Ram (slides down) and Hopper_Fill (shown when
# the press is loaded).
PX = 0.06  # press centre


def pill_press():
    b = MeshBuilder()
    top = TABLE_TOP
    ubox(b, (PX, top + 0.012, -0.02), (0.26, 0.024, 0.26), "DP_PaintGrey", bevel=0.004)          # base
    ubox(b, (PX, top + 0.27, -0.13), (0.09, 0.5, 0.08), "DP_PaintGrey", bevel=0.006)             # column
    ubox(b, (PX, top + 0.44, -0.06), (0.2, 0.13, 0.2), "DP_PaintGreen", bevel=0.012)             # head
    ucyl(b, (PX, top + 0.024, -0.0), 0.075, 0.03, "DP_SteelDark", segments=20)                   # die table
    ucyl(b, (PX, top + 0.054, 0.0), 0.06, 0.004, "DP_Steel", segments=20)                        # die plate
    for k in range(4):
        a = math.radians(45 + k * 90)
        ucyl(b, (PX + 0.028 * math.cos(a), top + 0.058, 0.028 * math.sin(a)), 0.009, 0.0008, "DP_Black", segments=10, smooth=0)
    # hopper: an open funnel on the head with a dark mouth
    ucyl(b, (PX, top + 0.505, -0.06), 0.03, 0.1, "DP_Steel", segments=16, radius_top=0.085)
    ucyl(b, (PX, top + 0.6045, -0.06), 0.075, 0.001, "DP_Black", segments=16, smooth=0)
    ubox(b, (PX - 0.1, top + 0.44, -0.06), (0.02, 0.06, 0.06), "DP_SteelDark")                    # lever boss
    root = b.to_object("DP_PillPress")

    # Ram: pivot at its top; the code slides it down to the die
    ram = MeshBuilder()
    ram.cylinder(0.022, 0.19, Matrix.Translation(U(0, -0.19, 0)), "DP_Steel", segments=12)
    ram.cylinder(0.03, 0.02, Matrix.Translation(U(0, -0.21, 0)), "DP_SteelDark", segments=12)
    ram.to_object("Ram", parent=root, matrix=Matrix.Translation(U(PX, top + 0.375, 0.0)))

    # Lever: hinge on the player's right of the head; arm toward the player, 25 degrees up, red ball grip
    lever = MeshBuilder()
    lever.cylinder(0.026, 0.03, ALONG_X @ Matrix.Translation((0, 0, -0.015)), "DP_SteelDark", segments=12)
    up = math.radians(25)
    tip = U(-0.02, 0.3 * math.sin(up), 0.3 * math.cos(up))
    lever.tube([U(-0.012, 0.0, 0.0), tip], [0.011, 0.009], "DP_Steel", sides=8)
    lever.sphere((0.026, 0.026, 0.026), Matrix.Translation(tip), "DP_Red", segments=10, rings=6)
    lever.to_object("Lever", parent=root, matrix=Matrix.Translation(U(PX - 0.12, top + 0.44, -0.06)))

    fill = MeshBuilder()
    fill.ico((0.06, 0.06, 0.02), Matrix.Translation(U(0, 0.0, 0)), "DP_Powder", subdivisions=2, jitter=0.08, seed=5)
    fill.to_object("Hopper_Fill", parent=root, matrix=Matrix.Translation(U(PX, top + 0.59, -0.06)))

    anchors(root, {
        "Anchor_Die": (PX, top + 0.059, 0.0),
        "Anchor_PowderSpot": (0.36, top, 0.1),
        "Anchor_FillerSpot": (0.36, top, -0.12),
        "Anchor_OutTray": (-0.3, top, 0.04),
    })
    add_camera_anchor(root, U(0.0, 1.74, 0.86), U(0.0, 1.13, -0.03))
    flip_front(root)
    return root

BUILDERS = {
    "DP_CuttingTable": cutting_table,
    "DP_Refinery": refinery,
    "DP_PillPress": pill_press,
}
