"""Poppy plant growth stages (DP_PoppyPlant_Stage1..4), sized to sit in the game's grow pots.

The plant grows along +Z from the origin. The mod puts these under the coca plant's growth stages
(Growing/PoppyPlant.cs: 11 stages onto 4 models), whose origin sits below the pot's soil: measured in-game, the soil
surface is 0.024 m above it (0.02 in model units, the stage is scaled 1.2) with a dirt mound to 0.032. So everything
is lifted by SOIL_Z and the stems reach down from there into the soil.
"""
import math
import random

from mathutils import Matrix, Vector

from dp_common import MeshBuilder, add_anchor, frame_matrix, leaf_matrix
from dp_parts import add_bud, add_flower, add_leaf, add_pod

# Slightly larger than life so pods and flowers read at game viewing distance (the game's style exaggerates).
POD_HEIGHT = 0.064
FLOWER_SIZE = 1.35
BUD_SIZE = 1.4
SOIL_Z = 0.03  # model units above the origin where the visible plant starts (just above the game's soil surface)


def _lift(root):
    """Moves the whole plant (mesh and anchors) up by SOIL_Z. Stems are built starting at -SOIL_Z, so they now start at the origin, inside the soil."""
    root.data.transform(Matrix.Translation((0.0, 0.0, SOIL_Z)))
    for child in root.children:
        child.location.z += SOIL_Z
    return root


def _rosette(b, rng, count, length, width, elevation, droop=0.3, old=0):
    """Basal leaves spread around the stem base; `old` of them use the yellowing leaf colour."""
    for i in range(count):
        heading = i * 360.0 / count + rng.uniform(-14, 14)
        mat = "DP_LeafOld" if i < old else "DP_Leaf"
        add_leaf(b, leaf_matrix((0.0, 0.0, 0.006), heading, elevation + rng.uniform(-6, 6), rng.uniform(-10, 10)),
                 length * rng.uniform(0.85, 1.1), width * rng.uniform(0.9, 1.1), droop=droop, mat=mat)


def _stem(b, rng, height, heading, lean, radius=0.0068, nod=False):
    """A slightly curved stem from the soil. Returns (top point, tip direction). nod=True hooks the top over."""
    lean_dir = Vector((math.cos(math.radians(heading)), math.sin(math.radians(heading)), 0.0))
    pts = []
    for t in (0.0, 0.25, 0.5, 0.75, 1.0):
        bow = lean * height * (t ** 1.6) + 0.012 * math.sin(math.pi * t) * rng.uniform(-1, 1)
        pts.append(Vector((0.0, 0.0, height * t - SOIL_Z * (1 - t))) + lean_dir * bow)
    direction = (pts[-1] - pts[-2]).normalized()
    if nod:
        hook = pts[-1] + lean_dir * 0.025 + Vector((0.0, 0.0, 0.012))
        drop = hook + lean_dir * 0.012 + Vector((0.0, 0.0, -0.02))
        pts += [hook, drop]
        direction = (drop - hook).normalized()
    radii = [radius * (1.25 - 0.45 * i / (len(pts) - 1)) for i in range(len(pts))]
    b.tube(pts, radii, "DP_Stem", sides=5)
    return pts[-1], direction, pts


def _stem_leaves(b, rng, pts, count, length):
    """Small clasping leaves along a stem."""
    for k in range(count):
        p = pts[1 + k % (len(pts) - 2)]
        heading = rng.uniform(0, 360)
        add_leaf(b, leaf_matrix(tuple(p), heading, rng.uniform(20, 40)), length * rng.uniform(0.8, 1.1), length * 0.35,
                 droop=0.4)


def stage1():
    """Sprout: a small rosette of young leaves."""
    rng = random.Random(1)
    b = MeshBuilder()
    _rosette(b, rng, 5, 0.05, 0.022, 38, droop=0.15)
    b.cylinder(0.004, 0.02 + SOIL_Z, Matrix.Translation((0.0, 0.0, -SOIL_Z)), "DP_Stem", segments=5, radius_top=0.002)
    return _lift(b.to_object("DP_PoppyPlant_Stage1"))


def stage2():
    """Leafy stalk: a full rosette and one stem with a nodding bud."""
    rng = random.Random(2)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.11, 0.042, 22, droop=0.3)
    top, direction, pts = _stem(b, rng, 0.30, 40, 0.06, radius=0.0045, nod=True)
    _stem_leaves(b, rng, pts, 2, 0.06)
    add_bud(b, frame_matrix(tuple(top), tuple(direction)), size=BUD_SIZE)
    return _lift(b.to_object("DP_PoppyPlant_Stage2"))


def stage3():
    """Flowering: three tall stems, two open red flowers and a bud."""
    rng = random.Random(3)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.13, 0.048, 18, droop=0.35, old=1)
    for heading, height, lean, kind in ((20, 0.66, 0.08, "flower"), (150, 0.76, 0.06, "flower"), (265, 0.6, 0.1, "bud")):
        top, direction, pts = _stem(b, rng, height, heading, lean, nod=(kind == "bud"))
        _stem_leaves(b, rng, pts, 2, 0.07)
        if kind == "flower":
            add_flower(b, frame_matrix(tuple(top), tuple(direction)), size=FLOWER_SIZE)
        else:
            add_bud(b, frame_matrix(tuple(top), tuple(direction)), size=BUD_SIZE)
    return _lift(b.to_object("DP_PoppyPlant_Stage3"))


def stage4():
    """Mature: petals gone, four stems topped with green pods ready to harvest. Anchor_Pod_01..04 mark the pods."""
    rng = random.Random(4)
    b = MeshBuilder()
    _rosette(b, rng, 6, 0.12, 0.045, 14, droop=0.45, old=3)
    tops = []
    for heading, height, lean in ((10, 0.82, 0.07), (100, 0.92, 0.05), (200, 0.86, 0.08), (290, 0.76, 0.09)):
        top, direction, pts = _stem(b, rng, height, heading, lean)
        _stem_leaves(b, rng, pts, 1, 0.065)
        add_pod(b, frame_matrix(tuple(top - direction * 0.004), tuple(direction)), POD_HEIGHT * rng.uniform(0.92, 1.08))
        tops.append(top)
    root = b.to_object("DP_PoppyPlant_Stage4")
    for i, top in enumerate(tops, start=1):
        add_anchor(f"Anchor_Pod_{i:02}", root, tuple(top + Vector((0.0, 0.0, POD_HEIGHT * 0.5))))
    return _lift(root)


BUILDERS = {
    "DP_PoppyPlant_Stage1": stage1,
    "DP_PoppyPlant_Stage2": stage2,
    "DP_PoppyPlant_Stage3": stage3,
    "DP_PoppyPlant_Stage4": stage4,
}
