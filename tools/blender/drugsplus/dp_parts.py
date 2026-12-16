"""Reusable parts: poppy pods (fresh/scored/cured), leaves, petals, flowers, and the two hand tools."""
import math

from mathutils import Matrix, Vector

from dp_common import xf

# ------------------------------------------------------------------------------------------------ pods

# Pod outline for a pod 1 unit tall: (radius, z). Narrow neck at the stem, globular body, flat top under the crown.
POD_PROFILE = [(0.0, 0.0), (0.09, 0.015), (0.20, 0.08), (0.34, 0.24), (0.42, 0.45), (0.41, 0.64),
               (0.34, 0.80), (0.24, 0.90), (0.0, 0.93)]
POD_RADIUS = 0.42  # widest radius, per unit of height


def _pod_radius_at(z):
    for (r0, z0), (r1, z1) in zip(POD_PROFILE, POD_PROFILE[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0) if z1 > z0 else 0.0
            return r0 + (r1 - r0) * t
    return 0.0


def add_pod(b, m, height, state="fresh", segments=8, cuts=4):
    """A poppy pod standing on m's origin along local +Z. state: fresh | scored | cured | husk (scraped clean)."""
    s = m @ Matrix.Scale(height, 4)
    phase = 0.0
    body = {"cured": "DP_PodCured", "husk": "DP_PodHusk"}.get(state, "DP_Pod")
    b.lathe(POD_PROFILE, s, body, segments=segments, smooth=60,
            phase=phase)

    # Stigmatic crown: a low star-shaped disc with 8 rays and a small knob.
    rays = 8
    ring = []
    for j in range(rays * 2):
        a = math.pi * j / rays
        r = 0.27 if j % 2 == 0 else 0.17
        z = 0.945 if j % 2 == 0 else 0.925
        ring.append((r * math.cos(a), r * math.sin(a), z))
    verts = [(0.0, 0.0, 0.985)] + ring + [(0.0, 0.0, 0.90)]
    n = len(ring)
    faces = [(0, 1 + j, 1 + (j + 1) % n) for j in range(n)]
    faces += [(n + 1, 1 + (j + 1) % n, 1 + j) for j in range(n)]
    b.sheet(verts, faces, s, "DP_PodCrown", smooth=0, double_sided=False)

    if state == "fresh":
        return
    streak_mat = {"scored": "DP_Latex", "husk": "DP_PodScraped"}.get(state, "DP_GumCured")
    facet = math.cos(math.pi / segments)
    for k in range(cuts):
        theta = phase + (k * segments // cuts + 0.5) * 2 * math.pi / segments
        radial = Vector((math.cos(theta), math.sin(theta), 0.0))
        tangent = Vector((-math.sin(theta), math.cos(theta), 0.0))
        zs = [0.24, 0.38, 0.52, 0.66, 0.80]
        width = 0.045 if state == "scored" else 0.055
        verts, faces = [], []
        for i, z in enumerate(zs):
            p = radial * (_pod_radius_at(z) * facet + 0.012) + Vector((0.0, 0.0, z))
            verts += [tuple(p - tangent * width / 2), tuple(p + tangent * width / 2)]
            if i:
                faces.append((2 * i - 2, 2 * i - 1, 2 * i + 1, 2 * i))
        b.sheet(verts, faces, s, streak_mat, smooth=60, double_sided=False)
        if state == "husk":
            continue  # scraped clean: only the pale cut lines are left
        # Beads of latex (scored) or blobs of hardened gum (cured) along the cut.
        for z, size in ((0.50, 1.0), (0.70, 0.8)) if state == "scored" else ((0.46, 1.0), (0.66, 0.9)):
            p = radial * (_pod_radius_at(z) * facet + 0.03) + Vector((0.0, 0.0, z))
            if state == "scored":
                radii = (0.032 * size, 0.032 * size, 0.05 * size)
                mat = "DP_Latex"
            else:
                radii = (0.03 * size, 0.05 * size, 0.08 * size)
                mat = "DP_GumCured"
            rot = Matrix.Rotation(theta, 4, "Z")
            b.octahedron(radii, s @ Matrix.Translation(p) @ rot, mat)


def add_cut_stem(b, m, height, length=0.6):
    """Short cut stem below a pod (pod-height units), flared at the top like the receptacle."""
    s = m @ Matrix.Scale(height, 4)
    pts = [s @ Vector(p) for p in ((0, 0, 0.03), (0, 0, -0.05), (0, 0.01, -length * 0.5), (0, 0.02, -length))]
    b.tube(pts, [0.10 * height, 0.065 * height, 0.055 * height, 0.05 * height], "DP_Stem", sides=6)


def add_lying_pod(b, m, height, state, stem=0.6):
    """Pod lying on its side along local +X (crown at +X), resting on z=0 at m's origin."""
    lying = m @ Matrix.Translation((0.0, 0.0, POD_RADIUS * height)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
    add_pod(b, lying, height, state)
    add_cut_stem(b, lying, height, stem)


# ------------------------------------------------------------------------------------------------ foliage

def add_leaf(b, m, length, width, droop=0.35, fold=0.25, lobes=0.25, mat="DP_Leaf", segments=5):
    """Double-sided leaf from m's origin along local +X, edges folded up, drooping at the tip."""
    n = segments
    mid, left, right = [], [], []
    for i in range(n + 1):
        u = i / n
        x = length * u
        z = -droop * length * u * u
        mid.append((x, 0.0, z))
        if 0 < i < n:
            w = width * 0.5 * math.sin(math.pi * u ** 0.85) ** 0.8
            w *= 1.0 - lobes * (i % 2)
            left.append((x, w, z + fold * w))
            right.append((x, -w, z + fold * w))
    verts = mid + left + right
    L = lambda i: n + 1 + (i - 1)          # left[i], i in 1..n-1
    R = lambda i: n + 1 + (n - 1) + (i - 1)
    faces = [(0, 1, L(1)), (0, R(1), 1)]
    for i in range(1, n - 1):
        faces.append((i, i + 1, L(i + 1), L(i)))
        faces.append((i, R(i), R(i + 1), i + 1))
    faces += [(n - 1, n, L(n - 1)), (n - 1, R(n - 1), n)]
    b.sheet(verts, faces, m, mat, smooth=50)


def add_petal(b, m, length, width, cup=0.6, mat="DP_Petal"):
    """Broad, cupped petal from m's origin along local +X, curving up."""
    rows = [0.0, 0.3, 0.65, 1.0]
    verts, faces = [], []
    for i, u in enumerate(rows):
        x = length * u * (1.0 - 0.25 * u)
        z = cup * length * u * u
        if i == 0:
            verts.append((0.0, 0.0, 0.0))
            continue
        w = width * 0.5 * (0.45 + 0.55 * math.sin(math.pi * min(u, 0.95) * 0.75)) if u < 1.0 else width * 0.3
        verts += [(x, w, z + 0.25 * w), (x + 0.04 * length, 0.0, z - 0.02 * length), (x, -w, z + 0.25 * w)]
    # verts: 0 base, rows i>=1 -> [left, mid, right] at 1 + 3*(i-1)
    row = lambda i: (1 + 3 * (i - 1), 2 + 3 * (i - 1), 3 + 3 * (i - 1))
    l1, m1, r1 = row(1)
    faces += [(0, m1, l1), (0, r1, m1)]
    for i in range(1, len(rows) - 1):
        la, ma, ra = row(i)
        lb, mb, rb = row(i + 1)
        faces += [(la, ma, mb, lb), (ma, ra, rb, mb)]
    b.sheet(verts, faces, m, mat, smooth=55)


def add_flower(b, m, size=1.0):
    """Open poppy flower facing up along local +Z: 4 cupped petals, a dark centre and a young pod."""
    for k in range(4):
        heading = 45 + 90 * k
        pm = m @ Matrix.Rotation(math.radians(heading), 4, "Z") @ Matrix.Rotation(math.radians(-28), 4, "Y")
        add_petal(b, pm @ Matrix.Translation((0.004 * size, 0.0, 0.0)), 0.058 * size, 0.06 * size, cup=0.55)
    b.cylinder(0.016 * size, 0.004 * size, m, "DP_PetalBase", segments=8, radius_top=0.012 * size, smooth=0)
    add_pod(b, m @ Matrix.Translation((0, 0, 0.003 * size)), 0.02 * size)


def add_bud(b, m, size=1.0):
    """Nodding flower bud hanging along m's local +Z."""
    b.sphere((0.011 * size, 0.011 * size, 0.017 * size), m @ Matrix.Translation((0, 0, 0.014 * size)),
             "DP_Pod", segments=8, rings=5)


# ------------------------------------------------------------------------------------------------ tools

def add_lancing_tool(b, m=None):
    """Multi-blade scoring tool lying along +X, resting on z=0: wooden handle, ferrule, 4 parallel blades."""
    m = m or Matrix.Identity(4)
    r = 0.0085
    along_x = Matrix.Rotation(math.pi / 2, 4, "Y")
    b.cylinder(r, 0.085, m @ Matrix.Translation((-0.06, 0, r)) @ along_x, "DP_WoodLight", segments=8, smooth=50)
    b.cylinder(r * 1.12, 0.009, m @ Matrix.Translation((0.024, 0, r)) @ along_x, "DP_Steel", segments=8,
               smooth=50)
    b.box((0.012, 0.016, 0.011), m @ Matrix.Translation((0.039, 0, r)), "DP_SteelDark")
    outline = [(0.044, -0.0035), (0.058, -0.0025), (0.067, 0.0), (0.058, 0.0025), (0.044, 0.0035)]
    for k in range(4):
        y = (k - 1.5) * 0.0038
        b.prism(outline, 0.0007, m @ Matrix.Translation((0, y, r)), "DP_Steel")


def add_flat_scraper(b, m=None):
    """Flat scraper lying along +X: wooden handle, bent shank and a wide flat blade on z=0."""
    m = m or Matrix.Identity(4)
    r = 0.0095
    along_x = Matrix.Rotation(math.pi / 2, 4, "Y")
    b.cylinder(r, 0.075, m @ Matrix.Translation((-0.085, 0, r)) @ along_x, "DP_WoodLight", segments=8, smooth=50)
    b.cylinder(r * 1.1, 0.008, m @ Matrix.Translation((-0.011, 0, r)) @ along_x, "DP_Steel", segments=8,
               smooth=50)
    # shank: slopes from the ferrule down to the blade
    b.sheet([(-0.004, -0.004, r), (-0.004, 0.004, r), (0.02, 0.006, 0.0012), (0.02, -0.006, 0.0012)],
            [(0, 3, 2, 1)], m, "DP_Steel", smooth=0)
    blade = [(0.018, -0.010), (0.058, -0.024), (0.068, -0.020), (0.071, 0.0), (0.068, 0.020), (0.058, 0.024),
             (0.018, 0.010)]
    # prism() extrudes an XZ outline along Y; rotate so the outline lies in XY and the thickness is along Z
    flat = m @ Matrix.Translation((0, 0, 0.0006)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    b.prism(blade, 0.0012, flat, "DP_Steel")
