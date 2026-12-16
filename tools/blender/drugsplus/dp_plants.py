"""Poppy plant: growth-stage models and the harvestable pod.

The mod puts the stage models under the coca plant's 11 growth stages (Growing/PoppyPlant.cs), whose origin sits below
the pot's soil: measured in-game, the soil surface is 0.024 m above it (0.02 in model units; the stage is scaled 1.2)
with a dirt mound to 0.032. Everything visible is lifted by SOIL_Z and stems reach down from there into the soil.

How harvesting works (the game's own system, same as coca and weed): the final stage's GrowthSites get one harvestable
each, and the game shows BaseYield x YieldMultiplier of them (8 pods, 12 with PGR). So:
- DP_PoppyPlant_Final is only the leafy base plus 16 growth sites (Anchor_Pod_01..16) at the soil, each turned to lean
  its stalk a different way and scaled for a different height;
- DP_PodHarvestable is one whole stalk with its pod (origin at the stalk base). Trimmers snip it like a weed branch,
  and unused sites show nothing.
The earlier stages show the same 8 stalks growing: buds, then flowers, then young pods.
"""
import math
import random

from mathutils import Euler, Matrix, Vector

from dp_common import MeshBuilder, add_anchor, frame_matrix, leaf_matrix
from dp_parts import add_bud, add_flower, add_leaf, add_pod

# Slightly larger than life so pods and flowers read at game viewing distance (the game's style exaggerates).
POD_HEIGHT = 0.064
FLOWER_SIZE = 1.35
BUD_SIZE = 1.4
SOIL_Z = 0.03          # model units above the origin where the visible plant starts (just above the game's soil)
STALK_LENGTH = 0.8     # harvestable stalk, base to pod, before the site's height scale
SITES = 16             # growth sites on the final stage: base yield 8 x PGR 1.5 = 12, with room to spare
STALKS = 8             # stalks shown while growing (the base yield)


def _lift(root):
    """Moves the whole plant (mesh and anchors) up by SOIL_Z. Stems are built from -SOIL_Z, so they start in the soil."""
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


def _stalk_points(height, lean_deg, heading_deg, wobble, base=(0.0, 0.0)):
    """A gently curving stalk from below the soil to `height`, leaning lean_deg toward heading_deg."""
    lean = math.radians(lean_deg)
    d = Vector((math.cos(math.radians(heading_deg)), math.sin(math.radians(heading_deg)), 0.0))
    side = Vector((-d.y, d.x, 0.0))
    pts = []
    for t in (0.0, 0.2, 0.45, 0.7, 0.88, 1.0):
        z = height * t - SOIL_Z * (1 - t)
        bow = math.sin(lean) * height * (t ** 1.5) + wobble * math.sin(math.pi * t)
        pts.append(Vector((base[0], base[1], z)) + d * bow + side * (wobble * 0.5 * math.sin(2 * math.pi * t)))
    return pts


def _stalk(b, pts, radius=0.0062, nod=False):
    """Tube along pts (thinning upwards). nod=True hooks the top over for a nodding bud. Returns (tip, direction)."""
    pts = list(pts)
    direction = (pts[-1] - pts[-2]).normalized()
    if nod:
        horizontal = Vector((direction.x, direction.y, 0.0))
        horizontal = horizontal.normalized() if horizontal.length > 1e-4 else Vector((1.0, 0.0, 0.0))
        hook = pts[-1] + horizontal * 0.022 + Vector((0.0, 0.0, 0.012))
        drop = hook + horizontal * 0.01 + Vector((0.0, 0.0, -0.022))
        pts += [hook, drop]
        direction = (drop - hook).normalized()
    radii = [radius * (1.2 - 0.4 * i / (len(pts) - 1)) for i in range(len(pts))]
    b.tube(pts, radii, "DP_Stem", sides=6)
    return pts[-1], direction


def _stalk_leaf(b, rng, pts, length=0.07):
    """One clasping leaf low on a stalk, like a real poppy's."""
    p = pts[1].lerp(pts[2], rng.uniform(0.2, 0.7))
    add_leaf(b, leaf_matrix(tuple(p), rng.uniform(0, 360), rng.uniform(25, 45)), length * rng.uniform(0.8, 1.1),
             length * 0.38, droop=0.45)


def _layout(seed, count, radius=0.03):
    """Stalk bases, headings, leans and heights for `count` stalks (shared by the growing stages)."""
    rng = random.Random(seed)
    out = []
    for i in range(count):
        heading = i * 360.0 / count + rng.uniform(-15, 15)
        r = radius * rng.uniform(0.3, 1.0)
        base = (r * math.cos(math.radians(heading)), r * math.sin(math.radians(heading)))
        out.append((base, heading, rng.uniform(4, 14), rng.uniform(0.85, 1.1)))
    return out


# ------------------------------------------------------------------------------------------------ stages

def stage1():
    """Sprout: a small rosette of young leaves."""
    rng = random.Random(1)
    b = MeshBuilder()
    _rosette(b, rng, 5, 0.05, 0.022, 38, droop=0.15)
    b.cylinder(0.004, 0.02 + SOIL_Z, Matrix.Translation((0.0, 0.0, -SOIL_Z)), "DP_Stem", segments=5, radius_top=0.002)
    return _lift(b.to_object("DP_PoppyPlant_Stage1"))


def stage2():
    """Young plant: a full rosette and four short stalks with small nodding buds."""
    rng = random.Random(2)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.11, 0.042, 22, droop=0.3)
    for base, heading, lean, h in _layout(22, STALKS)[::2]:
        pts = _stalk_points(0.26 * h, lean, heading, 0.008, base)
        tip, direction = _stalk(b, pts, radius=0.0045, nod=True)
        add_bud(b, frame_matrix(tuple(tip), tuple(direction)), size=BUD_SIZE * 0.75)
    return _lift(b.to_object("DP_PoppyPlant_Stage2"))


def stage3():
    """Flowering: eight tall stalks, three open red flowers and five nodding buds."""
    rng = random.Random(3)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.13, 0.048, 18, droop=0.35, old=1)
    for i, (base, heading, lean, h) in enumerate(_layout(22, STALKS)):
        flower = i in (1, 4, 6)
        pts = _stalk_points(STALK_LENGTH * 0.82 * h, lean, heading, 0.012, base)
        tip, direction = _stalk(b, pts, nod=not flower)
        _stalk_leaf(b, rng, pts)
        if flower:
            add_flower(b, frame_matrix(tuple(tip), tuple(direction)), size=FLOWER_SIZE)
        else:
            add_bud(b, frame_matrix(tuple(tip), tuple(direction)), size=BUD_SIZE)
    return _lift(b.to_object("DP_PoppyPlant_Stage3"))


def stage4():
    """Pods forming: the petals have dropped and eight young green pods are swelling."""
    rng = random.Random(4)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.12, 0.045, 14, droop=0.42, old=2)
    for base, heading, lean, h in _layout(22, STALKS):
        pts = _stalk_points(STALK_LENGTH * 0.95 * h, lean, heading, 0.012, base)
        tip, direction = _stalk(b, pts)
        _stalk_leaf(b, rng, pts)
        add_pod(b, frame_matrix(tuple(tip - direction * 0.004), tuple(direction)), POD_HEIGHT * 0.72 * rng.uniform(0.9, 1.1))
    return _lift(b.to_object("DP_PoppyPlant_Stage4"))


def final():
    """Ready to harvest: the leafy base and 16 growth sites; the game hangs a DP_PodHarvestable on yield-many of them."""
    rng = random.Random(5)
    b = MeshBuilder()
    _rosette(b, rng, 7, 0.12, 0.045, 12, droop=0.45, old=3)
    # A tuft of cut-off stalk bases in the middle so the plant never looks bare between pods.
    for base, heading, lean, h in _layout(51, 5, radius=0.02):
        pts = _stalk_points(0.05 * h, lean, heading, 0.002, base)
        _stalk(b, pts, radius=0.0055)
    root = b.to_object("DP_PoppyPlant_Final")

    site_rng = random.Random(16)
    for i in range(SITES):
        heading = i * 360.0 / SITES + site_rng.uniform(-10, 10)
        r = 0.035 * site_rng.uniform(0.35, 1.0)
        location = (r * math.cos(math.radians(heading)), r * math.sin(math.radians(heading)), 0.0)
        lean = site_rng.uniform(3, 15)
        # Turn the site so its local +Z (the stalk) leans toward `heading`, and spin it so each stalk curves its own way.
        rotation = (Euler((0.0, 0.0, math.radians(heading)), "XYZ").to_matrix().to_4x4()
                    @ Euler((0.0, math.radians(lean), 0.0), "XYZ").to_matrix().to_4x4()
                    @ Euler((0.0, 0.0, math.radians(site_rng.uniform(0, 360))), "XYZ").to_matrix().to_4x4())
        site = add_anchor(f"Anchor_Pod_{i + 1:02}", root, location, rotation)
        site.scale = Vector((1.0, 1.0, 1.0)) * site_rng.uniform(0.84, 1.12)
    return _lift(root)


def pod_harvestable():
    """One stalk with a ripe green pod, as the trimmers cut it. Origin = stalk base (it starts SOIL_Z below that, in the
    soil). Anchor_PodCenter marks the pod for the click collider."""
    rng = random.Random(6)
    b = MeshBuilder()
    pts = _stalk_points(STALK_LENGTH, 0.0, 0.0, 0.014)
    tip, direction = _stalk(b, pts)
    _stalk_leaf(b, rng, pts)
    pod_base = tip - direction * 0.004
    add_pod(b, frame_matrix(tuple(pod_base), tuple(direction)), POD_HEIGHT)
    root = b.to_object("DP_PodHarvestable")
    add_anchor("Anchor_PodCenter", root, tuple(pod_base + direction * POD_HEIGHT * 0.5))
    return root


BUILDERS = {
    "DP_PoppyPlant_Stage1": stage1,
    "DP_PoppyPlant_Stage2": stage2,
    "DP_PoppyPlant_Stage3": stage3,
    "DP_PoppyPlant_Stage4": stage4,
    "DP_PoppyPlant_Final": final,
    "DP_PodHarvestable": pod_harvestable,
}
