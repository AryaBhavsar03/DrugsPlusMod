"""Poppy plant parts. The plant itself is the game's own coca plant, turned into a poppy in code
(Growing/PoppyPlant.cs): its stems recoloured green, its leaves tinted poppy grey-green, and these sprigs added at the
tips of its branches as it grows:

- DP_PoppyBud: a nodding flower bud (young plant);
- DP_PoppyFlower: an open red poppy flower (flowering);
- DP_PoppyPodYoung: a small green pod swelling after the petals drop;
- DP_PodHarvestable: a ripe pod on its stalk, the harvestable on the ripe plant's growth sites. The game shows
  BaseYield x YieldMultiplier of them (8 pods, 12 with PGR) and the trimmers snip each one, like coca leaves or weed.

Each sprig's origin is the base of its stalk (where it joins the branch) and it grows along +Z.
"""
import math

from mathutils import Vector

from dp_common import MeshBuilder, add_anchor, frame_matrix
from dp_parts import add_bud, add_flower, add_pod

# Slightly larger than life so pods and flowers read at game viewing distance (the game's style exaggerates).
POD_HEIGHT = 0.064
FLOWER_SIZE = 1.35
BUD_SIZE = 1.4
SPRIG = 0.09   # stalk length from the branch to the flower or pod


def _sprig_points(length, lean_deg=6.0):
    """A short, gently curving stalk from the origin up to `length`, leaning toward +X."""
    lean = math.sin(math.radians(lean_deg))
    return [Vector((lean * length * t ** 1.5, 0.0, length * t)) for t in (0.0, 0.35, 0.7, 1.0)]


def _stalk(b, pts, radius=0.0045, nod=False):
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


def poppy_bud():
    b = MeshBuilder()
    tip, direction = _stalk(b, _sprig_points(SPRIG * 0.85, 8.0), nod=True)
    add_bud(b, frame_matrix(tuple(tip), tuple(direction)), size=BUD_SIZE)
    return b.to_object("DP_PoppyBud")


def poppy_flower():
    b = MeshBuilder()
    tip, direction = _stalk(b, _sprig_points(SPRIG, 5.0))
    add_flower(b, frame_matrix(tuple(tip), tuple(direction)), size=FLOWER_SIZE)
    return b.to_object("DP_PoppyFlower")


def poppy_pod_young():
    b = MeshBuilder()
    tip, direction = _stalk(b, _sprig_points(SPRIG, 5.0))
    add_pod(b, frame_matrix(tuple(tip - direction * 0.003), tuple(direction)), POD_HEIGHT * 0.65)
    return b.to_object("DP_PoppyPodYoung")


def pod_harvestable():
    """A ripe green pod on its stalk, as the trimmers cut it. Anchor_PodCenter marks the pod for the click collider."""
    b = MeshBuilder()
    tip, direction = _stalk(b, _sprig_points(SPRIG * 1.1, 4.0), radius=0.005)
    pod_base = tip - direction * 0.004
    add_pod(b, frame_matrix(tuple(pod_base), tuple(direction)), POD_HEIGHT)
    root = b.to_object("DP_PodHarvestable")
    add_anchor("Anchor_PodCenter", root, tuple(pod_base + direction * POD_HEIGHT * 0.5))
    return root


BUILDERS = {
    "DP_PoppyBud": poppy_bud,
    "DP_PoppyFlower": poppy_flower,
    "DP_PoppyPodYoung": poppy_pod_young,
    "DP_PodHarvestable": pod_harvestable,
}
