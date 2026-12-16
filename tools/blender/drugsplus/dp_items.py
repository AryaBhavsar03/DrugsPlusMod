"""Item models: seed packet, pod bunches, raw gum, base powder, pills and the two hand tools.

Each builder returns the root object (one joined mesh named after the prefab). Real-world scale, origin bottom centre
(build_models.py centres item models on their bottom after building).
"""
import math
import random

from mathutils import Matrix, Vector

from dp_common import MeshBuilder, xf
from dp_parts import add_flat_scraper, add_lancing_tool, add_lying_pod

POD_HEIGHT = 0.06  # pods match the plant's (exaggerated like the game's own produce)


def seed_packet():
    """Paper seed packet standing upright, with a green label and a printed red poppy on the front (-Y)."""
    b = MeshBuilder()
    w, t, h = 0.085, 0.012, 0.12
    b.box((w, t, h), xf((0, 0, h / 2)), "DP_Paper", bevel=0.002)
    # folded top: slightly larger than the packet on every side so no faces are coplanar (no z-fighting)
    b.box((w + 0.002, t + 0.002, 0.016), xf((0, 0, h - 0.007)), "DP_PaperSeal")
    front = -t / 2
    b.box((0.07, 0.0015, 0.055), xf((0, front - 0.00075, 0.052)), "DP_LabelGreen")
    # printed poppy: four petal discs around a dark centre, facing the front
    face_front = Matrix.Rotation(math.radians(90), 4, "X")  # local +Z -> -Y
    for k in range(4):
        a = math.radians(45 + 90 * k)
        cx, cz = 0.009 * math.cos(a), 0.009 * math.sin(a)
        b.cylinder(0.0095, 0.0008, xf((cx, front - 0.0016, 0.058 + cz)) @ face_front, "DP_Petal", segments=10,
                   smooth=0)
    b.cylinder(0.0045, 0.0009, xf((0, front - 0.0024, 0.058)) @ face_front, "DP_PetalBase", segments=8, smooth=0)
    # stem printed below the flower
    b.box((0.002, 0.0006, 0.02), xf((0, front - 0.0017, 0.04)), "DP_Stem")
    return b.to_object("DP_PoppySeedPacket")


def _pod_bunch(name, state):
    """Three cut pods lying in a loose fan."""
    b = MeshBuilder()
    for k, (heading, x, y) in enumerate(((0.0, 0.0, 0.0), (28.0, -0.004, 0.034), (-24.0, 0.006, -0.032))):
        m = xf((x, y, 0.0), (0, 0, heading)) @ Matrix.Translation((-0.02, 0, 0))
        add_lying_pod(b, m, POD_HEIGHT * (1.0 - 0.06 * k), state, stem=0.7)
    return b.to_object(name)


def fresh_pods():
    return _pod_bunch("DP_FreshPods", "fresh")


def scored_pods():
    return _pod_bunch("DP_ScoredPods", "scored")


def cured_pods():
    return _pod_bunch("DP_CuredPods", "cured")


def _gum_lump(b, m, scale=1.0, seed=7):
    """A smooth, slightly flattened lump of dark gum resting on m's origin."""
    b.ico((0.026 * scale, 0.023 * scale, 0.017 * scale), m @ Matrix.Translation((0, 0, 0.0145 * scale)), "DP_Gum",
          subdivisions=3, jitter=0.05, seed=seed, floor=-0.0145)


def _paper_cup(b, m, half=0.05, inner=0.026, lift=0.016):
    """A square of parchment with its edges folded up around whatever sits in the middle (double-sided)."""
    i, o = inner, half
    verts = [(-i, -i, 0), (i, -i, 0), (i, i, 0), (-i, i, 0),                       # flat middle
             (-o, -o * 0.92, lift), (o, -o, lift * 0.8), (o * 0.95, o, lift * 1.1), (-o, o, lift * 0.9)]  # raised rim
    faces = [(0, 1, 2, 3), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    b.sheet(verts, faces, m, "DP_WaxPaper", smooth=30)


def raw_opium_gum():
    """A glossy ball of dark gum sitting in a square of parchment folded up around it, chunky like the game's lumps."""
    b = MeshBuilder()
    _paper_cup(b, xf((0, 0, 0.0005), (0, 0, 10)))
    _gum_lump(b, Matrix.Translation((0, 0, 0.001)), 1.0)
    return b.to_object("DP_RawOpiumGum")

def gum_lump():
    """The bare lump growing on the Cutting Table's output tray while pods are scraped (scaled by progress in code),
    on a square of wax paper."""
    b = MeshBuilder()
    b.box((0.085, 0.085, 0.0015), xf((0, 0, 0.00075), (0, 0, 9)), "DP_WaxPaper")
    _gum_lump(b, Matrix.Translation((0, 0, 0.0015)), 1.0, seed=21)
    return b.to_object("DP_GumLump")


def _single_pod(name, state):
    """One cut pod lying on its side (crown toward +X), for the Cutting Table's trays."""
    b = MeshBuilder()
    add_lying_pod(b, Matrix.Translation((-0.02, 0, 0)), POD_HEIGHT, state, stem=0.6)
    return b.to_object(name)


def pod_fresh():
    return _single_pod("DP_Pod_Fresh", "fresh")


def pod_scored():
    return _single_pod("DP_Pod_Scored", "scored")


def pod_dried():
    return _single_pod("DP_Pod_Dried", "cured")


def pod_husk():
    return _single_pod("DP_Pod_Husk", "husk")


def base_powder():
    """A heap of refined cream powder with a few loose clumps: faceted and flat-shaded like the game's cocaine base,
    a soft powder mound rather than its rocks (and creamier than cocaine's white)."""
    b = MeshBuilder()
    # a pile: a wide foot, a narrower middle and a peak, each flat underneath, so it rises like poured powder
    b.ico((0.042, 0.039, 0.016), Matrix.Identity(4), "DP_Powder", subdivisions=2, smooth=0, jitter=0.08, seed=4,
          floor=0.0)
    b.ico((0.028, 0.026, 0.017), xf((0.002, -0.001, 0.008)), "DP_Powder", subdivisions=2, smooth=0, jitter=0.1, seed=9,
          floor=-0.008)
    b.ico((0.014, 0.013, 0.013), xf((0.004, -0.002, 0.02)), "DP_Powder", subdivisions=1, smooth=0, jitter=0.12, seed=13,
          floor=-0.02)
    # loose clumps around the foot
    for k, (x, y, s) in enumerate(((0.046, 0.012, 0.0075), (-0.043, -0.017, 0.0065), (0.015, 0.042, 0.0055),
                                   (-0.022, 0.039, 0.005), (0.031, -0.034, 0.005))):
        b.ico((s, s * 0.9, s * 0.75), xf((x, y, 0.0), (0, 0, 37 * k)), "DP_Powder", subdivisions=1, smooth=0,
              jitter=0.2, seed=20 + k, floor=0.0)
    return b.to_object("DP_BasePowder")


def _pill(b, m, mat="DP_PillWhite", score_mat="DP_PillWhiteScore"):
    """Round 9 mm tablet with bevelled edges and a score line, resting on m's origin."""
    r, h = 0.0045, 0.0035
    profile = [(0.0, 0.0), (r * 0.78, 0.0), (r, h * 0.28), (r, h * 0.72), (r * 0.78, h), (0.0, h)]
    b.lathe(profile, m, mat, segments=14, smooth=40)
    b.box((r * 1.5, 0.0004, 0.0003), m @ Matrix.Translation((0, 0, h + 0.00005)), score_mat)


def perc_pill():
    b = MeshBuilder()
    _pill(b, Matrix.Identity(4))
    return b.to_object("DP_PercPill")


def perc_tablet():
    """One Percocet: a single round tablet, chunky like the game's produce (22 mm), bevelled, with a score line. The
    product's loose, held and packaged look (a baggie holds one, a jar five) and its generated icon."""
    b = MeshBuilder()
    r, h = 0.011, 0.0072
    profile = [(0.0, 0.0), (r * 0.82, 0.0), (r, h * 0.3), (r, h * 0.7), (r * 0.82, h), (0.0, h)]
    b.lathe(profile, Matrix.Identity(4), "DP_PillWhite", segments=24, smooth=40)
    b.box((r * 1.45, 0.0012, 0.0005), Matrix.Translation((0, 0, h + 0.0001)), "DP_PillWhiteScore")
    return b.to_object("DP_PercTablet")


def perc_pill_pile():
    """A loose heap of about a dozen tablets, for loose/held visuals and packaging contents."""
    b = MeshBuilder()
    rng = random.Random(11)
    placed = 0
    layers = [(7, 0.0, 0.009), (4, 0.003, 0.006), (1, 0.0058, 0.0)]  # (count, height, ring radius)
    for count, z, ring in layers:
        for i in range(count):
            a = 2 * math.pi * i / max(1, count) + rng.uniform(-0.3, 0.3)
            x, y = ring * math.cos(a), ring * math.sin(a)
            tilt = (rng.uniform(-14, 14), rng.uniform(-14, 14), rng.uniform(0, 180)) if z > 0 else (0, 0, rng.uniform(0, 180))
            _pill(b, xf((x, y, z), tilt))
            placed += 1
    return b.to_object("DP_PercPillPile")


def lancing_tool():
    b = MeshBuilder()
    add_lancing_tool(b)
    return b.to_object("DP_LancingTool")


def flat_scraper():
    b = MeshBuilder()
    add_flat_scraper(b)
    return b.to_object("DP_FlatScraper")


BUILDERS = {
    "DP_PoppySeedPacket": seed_packet,
    "DP_FreshPods": fresh_pods,
    "DP_ScoredPods": scored_pods,
    "DP_CuredPods": cured_pods,
    "DP_RawOpiumGum": raw_opium_gum,
    "DP_BasePowder": base_powder,
    "DP_PercPill": perc_pill,
    "DP_PercTablet": perc_tablet,
    "DP_PercPillPile": perc_pill_pile,
    "DP_LancingTool": lancing_tool,
    "DP_FlatScraper": flat_scraper,
    "DP_GumLump": gum_lump,
    "DP_Pod_Fresh": pod_fresh,
    "DP_Pod_Scored": pod_scored,
    "DP_Pod_Dried": pod_dried,
    "DP_Pod_Husk": pod_husk,
}
