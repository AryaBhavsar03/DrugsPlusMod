"""
Shared helpers for the DrugsPlus model generators. Runs inside Blender (tested with 5.2, works on 4.2+).

Conventions (see README.md):
  * 1 Blender unit = 1 m. Every model's origin is its bottom centre.
  * Each model is one root mesh object named after the prefab (DP_...), with all static parts joined into it
    (one material slot per colour). Anchors are EMPTY children named Anchor_*. Parts the code moves (station
    tools, the press lever) are separate mesh children of their anchor.
  * Blender -> Unity: the FBX settings in tools/blender/export_fbx.py map Blender (x, y, z) to Unity (-x, z, -y).
    Stations are authored with their front (player side) at -Y like Blender's front view, then turned 180 degrees
    (flip_front) so the front ends up at Blender +Y = Unity -Z, matching the station code.
    After the flip, a point authored at (x, y, z) lands at Unity (x, z, y).
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BLEND_DIR = os.path.join(REPO, "blender", "DrugsPlus")
UNITY_MOD_DIR = os.path.join(REPO, "unity", "S1ModAssets", "Assets", "Mods", "DrugsPlus")
ICON_DIR = os.path.join(UNITY_MOD_DIR, "Icons")


# --------------------------------------------------------------------------------------------- materials

def _srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_color(value):
    value = value.lstrip("#")
    return tuple(_srgb_to_linear(int(value[i:i + 2], 16) / 255.0) for i in (0, 2, 4))


# name: (sRGB colour, roughness[, alpha]). Unity's FBX import maps roughness to smoothness = 1 - roughness;
# metallic is not carried over, so metals are just smooth greys. Alpha < 1 imports as a transparent URP/Lit.
PALETTE = {
    # wood and metal
    "DP_Wood": ("#9C6B3F", 0.75),
    "DP_WoodDark": ("#5E3D22", 0.8),
    "DP_WoodLight": ("#C9A06B", 0.7),
    "DP_Steel": ("#A9AFB5", 0.35),
    "DP_SteelDark": ("#4B5056", 0.45),
    "DP_Iron": ("#2A2B2D", 0.6),
    "DP_Copper": ("#B9743F", 0.35),
    "DP_PaintGreen": ("#3E7A66", 0.5),
    "DP_Red": ("#C23A2B", 0.45),
    "DP_Rubber": ("#1D1D1F", 0.85),
    "DP_GaugeFace": ("#F2F0E8", 0.4),
    "DP_Black": ("#161616", 0.5),
    "DP_Enamel": ("#E8E5DC", 0.35),
    "DP_Green": ("#3FA34D", 0.5),
    "DP_Brass": ("#B8954E", 0.4),
    "DP_Flame": ("#FF8A1E", 0.9),  # the code makes it glow
    "DP_PaintGrey": ("#6F777D", 0.55),
    # plant
    # plant colours follow the game's own plants (ogkush/coca mats: muted greens, smoothness 0)
    "DP_Stem": ("#5A7836", 1.0),
    "DP_Leaf": ("#557F38", 1.0),  # deep and matte: paler/shinier greens read as white in the game's light
    "DP_LeafOld": ("#8E9046", 1.0),
    "DP_Petal": ("#D8343F", 0.55),
    "DP_PetalBase": ("#2A1530", 0.6),
    "DP_Pod": ("#86A653", 0.85),
    "DP_PodCrown": ("#666B3C", 1.0),
    "DP_PodCured": ("#A39A58", 0.9),
    "DP_PodHusk": ("#B8AB78", 0.95),
    "DP_PodScraped": ("#8C7A4E", 1.0),
    "DP_Latex": ("#F1ECD6", 0.3),
    "DP_GumCured": ("#6A3F1E", 0.35),
    "DP_Gum": ("#3B2414", 0.3),
    "DP_Film": ("#E8EEF2", 0.15, 0.32),
    "DP_Twine": ("#B99B6B", 0.9),
    # packaging and products
    "DP_WaxPaper": ("#EEE6CF", 0.35),
    "DP_Powder": ("#EBDFC4", 0.9),
    "DP_BagPlastic": ("#E8F0F5", 0.15, 0.35),
    "DP_ZipBlue": ("#3A6FB8", 0.4),
    "DP_PillBlue": ("#7DB4E2", 0.45),
    "DP_PillScore": ("#4F82B4", 0.5),
    "DP_PillWhite": ("#E9E5D9", 0.5),
    "DP_PillWhiteScore": ("#A9A497", 0.55),
    "DP_Paper": ("#F4EFE4", 0.85),
    "DP_PaperSeal": ("#D9D2C3", 0.85),
    "DP_LabelGreen": ("#4E8B4A", 0.7),
}


def get_material(name):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    spec = PALETTE[name]
    color, roughness = hex_color(spec[0]), spec[1]
    alpha = spec[2] if len(spec) > 2 else 1.0

    mat = bpy.data.materials.new(name)
    if mat.node_tree is None:
        # Blender 4.x needs use_nodes; in 5.x it is deprecated and always on.
        try:
            mat.use_nodes = True
        except (AttributeError, TypeError):
            pass
    nodes = mat.node_tree.nodes
    bsdf = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        bsdf = nodes.new("ShaderNodeBsdfPrincipled")
        out = next((n for n in nodes if n.type == "OUTPUT_MATERIAL"), None) or nodes.new("ShaderNodeOutputMaterial")
        mat.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Alpha"].default_value = alpha
    mat.diffuse_color = (*color, alpha)
    mat.roughness = roughness
    if alpha < 1.0:
        if hasattr(mat, "surface_render_method"):
            mat.surface_render_method = "BLENDED"
        elif hasattr(mat, "blend_method"):
            mat.blend_method = "BLEND"
    return mat


# --------------------------------------------------------------------------------------------- transforms

def xf(loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), scale=1.0):
    """Matrix from a location, an XYZ Euler rotation in degrees and a uniform or per-axis scale."""
    from mathutils import Euler
    if isinstance(scale, (int, float)):
        scale = (scale, scale, scale)
    r = Euler(tuple(math.radians(a) for a in rot), "XYZ").to_matrix().to_4x4()
    return Matrix.Translation(Vector(loc)) @ r @ Matrix.Diagonal((*scale, 1.0))


def frame_matrix(origin, direction, up=(0.0, 0.0, 1.0)):
    """Matrix whose local +Z points along direction (local X stays as horizontal as possible)."""
    z = Vector(direction).normalized()
    upv = Vector(up)
    if abs(z.dot(upv)) > 0.999:
        upv = Vector((1.0, 0.0, 0.0))
    x = upv.cross(z).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def leaf_matrix(origin, heading_deg, elevation_deg, roll_deg=0.0):
    """Matrix whose local +X points along the heading (degrees around Z from +X), raised by elevation."""
    return (Matrix.Translation(Vector(origin))
            @ Matrix.Rotation(math.radians(heading_deg), 4, "Z")
            @ Matrix.Rotation(math.radians(-elevation_deg), 4, "Y")
            @ Matrix.Rotation(math.radians(roll_deg), 4, "X"))


# --------------------------------------------------------------------------------------------- mesh builder

class MeshBuilder:
    """Accumulates primitives into one bmesh, each with a material and a smoothing angle (0 = flat)."""

    def __init__(self):
        self.bm = bmesh.new()
        self.materials = []
        self._smooth = self.bm.faces.layers.int.new("dp_smooth")
        self._done = self.bm.faces.layers.int.new("dp_done")

    # -- bookkeeping
    def _claim(self, mat, smooth):
        if mat not in self.materials:
            self.materials.append(mat)
        index = self.materials.index(mat)
        new_faces = []
        for f in self.bm.faces:
            if not f[self._done]:
                f[self._done] = 1
                f.material_index = index
                f[self._smooth] = int(smooth)
                new_faces.append(f)
        return new_faces

    def _orient_outward(self, faces, center):
        """Flips a closed primitive whose faces point inwards (signed volume test)."""
        center = Vector(center)
        volume = sum((f.calc_center_median() - center).dot(f.normal) * f.calc_area() for f in faces)
        if volume < 0.0:
            bmesh.ops.reverse_faces(self.bm, faces=faces)

    # -- primitives
    def box(self, size, m=None, mat="DP_Wood", bevel=0.0, smooth=0):
        """Box of the given size centred on m's origin."""
        m = (m or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1.0))
        verts = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)["verts"]
        if bevel > 0.0:
            edges = list({e for v in verts for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=list(verts) + edges, offset=bevel, segments=1, affect="EDGES",
                            profile=0.5, clamp_overlap=True)
        return self._claim(mat, smooth)

    def box_between(self, lo, hi, mat="DP_Wood", bevel=0.0, m=None):
        """Axis-aligned box from corner lo to corner hi (optionally transformed by m)."""
        lo, hi = Vector(lo), Vector(hi)
        center = (lo + hi) / 2.0
        size = tuple(abs(c) for c in (hi - lo))
        base = (m or Matrix.Identity(4)) @ Matrix.Translation(center)
        return self.box(size, base, mat, bevel)

    def cylinder(self, radius, height, m=None, mat="DP_Steel", segments=16, radius_top=None, caps=True,
                 smooth=40):
        """Cylinder or frustum along m's local +Z, from z=0 to z=height."""
        m = (m or Matrix.Identity(4)) @ Matrix.Translation((0.0, 0.0, height / 2.0))
        bmesh.ops.create_cone(self.bm, cap_ends=caps, cap_tris=False, segments=segments, radius1=radius,
                              radius2=radius if radius_top is None else radius_top, depth=height, matrix=m)
        return self._claim(mat, smooth)

    def sphere(self, radii, m=None, mat="DP_Pod", segments=10, rings=6, smooth=80):
        m = (m or Matrix.Identity(4)) @ Matrix.Diagonal((*radii, 1.0))
        bmesh.ops.create_uvsphere(self.bm, u_segments=segments, v_segments=rings, radius=1.0, matrix=m)
        return self._claim(mat, smooth)

    def ico(self, radii, m=None, mat="DP_Gum", subdivisions=2, smooth=80, jitter=0.0, seed=0, floor=None):
        """Icosphere; jitter displaces vertices radially by up to +/-jitter; floor clamps local z from below."""
        rng = random.Random(seed)
        verts = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=1.0)["verts"]
        for v in verts:
            co = v.co.normalized() * (1.0 + rng.uniform(-jitter, jitter))
            co = Vector((co.x * radii[0], co.y * radii[1], co.z * radii[2]))
            if floor is not None and co.z < floor:
                co.z = floor
            v.co = (m or Matrix.Identity(4)) @ co
        return self._claim(mat, smooth)

    def octahedron(self, radii, m=None, mat="DP_Latex", smooth=80):
        m = m or Matrix.Identity(4)
        pts = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]
        verts = [self.bm.verts.new(m @ Vector((p[0] * radii[0], p[1] * radii[1], p[2] * radii[2]))) for p in pts]
        tris = [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)]
        for t in tris:
            self.bm.faces.new([verts[i] for i in t])
        return self._claim(mat, smooth)

    def lathe(self, profile, m=None, mat="DP_Pod", segments=12, smooth=60, phase=0.0):
        """Surface of revolution around local Z. profile = [(radius, z), ...] from bottom to top; r=0 is a pole.
        Faces point to the right of the profile direction, i.e. outwards for an outline drawn upwards."""
        m = m or Matrix.Identity(4)
        rings = []
        for r, z in profile:
            if r <= 1e-9:
                rings.append([self.bm.verts.new(m @ Vector((0.0, 0.0, z)))])
            else:
                rings.append([self.bm.verts.new(m @ Vector((r * math.cos(phase + 2 * math.pi * k / segments),
                                                             r * math.sin(phase + 2 * math.pi * k / segments), z)))
                              for k in range(segments)])
        for a, b in zip(rings, rings[1:]):
            for k in range(segments):
                k1 = (k + 1) % segments
                if len(a) == 1 and len(b) == 1:
                    continue
                if len(a) == 1:
                    self.bm.faces.new((a[0], b[k1], b[k]))
                elif len(b) == 1:
                    self.bm.faces.new((a[k], a[k1], b[0]))
                else:
                    self.bm.faces.new((a[k], a[k1], b[k1], b[k]))
        return self._claim(mat, smooth)

    def tube(self, points, radius, mat="DP_Stem", sides=6, smooth=60, cap_start=True, cap_end=True):
        """Tube along a polyline with parallel-transport frames. radius = float or one value per point."""
        pts = [Vector(p) for p in points]
        radii = radius if isinstance(radius, (list, tuple)) else [radius] * len(pts)
        tangents = []
        for i in range(len(pts)):
            a = pts[max(i - 1, 0)]
            b = pts[min(i + 1, len(pts) - 1)]
            tangents.append((b - a).normalized())
        ref = Vector((0.0, 0.0, 1.0)) if abs(tangents[0].z) < 0.9 else Vector((1.0, 0.0, 0.0))
        normal = tangents[0].cross(ref).normalized()
        rings = []
        for i, (p, t) in enumerate(zip(pts, tangents)):
            if i > 0:
                normal = tangents[i - 1].rotation_difference(t) @ normal
                normal = (normal - t * normal.dot(t)).normalized()
            binormal = t.cross(normal)
            ring = []
            for k in range(sides):
                ang = 2 * math.pi * k / sides
                ring.append(self.bm.verts.new(p + radii[i] * (math.cos(ang) * normal + math.sin(ang) * binormal)))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                k1 = (k + 1) % sides
                self.bm.faces.new((a[k], a[k1], b[k1], b[k]))
        if cap_start:
            self.bm.faces.new(list(reversed(rings[0])))
        if cap_end:
            self.bm.faces.new(rings[-1])
        return self._claim(mat, smooth)

    def torus(self, major, minor, m=None, mat="DP_Iron", segments=12, sides=6, smooth=60):
        m = m or Matrix.Identity(4)
        grid = []
        for i in range(segments):
            u = 2 * math.pi * i / segments
            row = []
            for j in range(sides):
                v = 2 * math.pi * j / sides
                rr = major + minor * math.cos(v)
                row.append(self.bm.verts.new(m @ Vector((rr * math.cos(u), rr * math.sin(u), minor * math.sin(v)))))
            grid.append(row)
        for i in range(segments):
            i1 = (i + 1) % segments
            for j in range(sides):
                j1 = (j + 1) % sides
                self.bm.faces.new((grid[i][j], grid[i1][j], grid[i1][j1], grid[i][j1]))
        return self._claim(mat, smooth)

    def prism(self, outline, thickness, m=None, mat="DP_Steel", smooth=0):
        """Closed prism from a 2D outline [(a, b), ...] in local XZ (a = x, b = z), extruded along local Y."""
        m = m or Matrix.Identity(4)
        h = thickness / 2.0
        front = [self.bm.verts.new(m @ Vector((a, -h, b))) for a, b in outline]
        back = [self.bm.verts.new(m @ Vector((a, h, b))) for a, b in outline]
        faces = [self.bm.faces.new(front), self.bm.faces.new(list(reversed(back)))]
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new((front[i], back[i], back[j], front[j])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        center = m @ Vector((sum(a for a, _ in outline) / n, 0.0, sum(b for _, b in outline) / n))
        self._orient_outward(faces, center)
        return self._claim(mat, smooth)

    def sheet(self, verts, faces, m=None, mat="DP_Leaf", smooth=50, double_sided=True, face_mats=None):
        """Open surface from local vertices and faces (counter-clockwise seen from the front).
        double_sided adds a back copy with flipped faces (Unity culls back faces)."""
        m = m or Matrix.Identity(4)
        sides = [False, True] if double_sided else [False]
        groups = {}
        # The back copy sits a hair behind the front (along the averaged front normal): Unity culls it from the front
        # either way, but renderers that draw both sides (Cycles, for the icons) would otherwise z-fight.
        world = [m @ Vector(v) for v in verts]
        normals = [Vector((0.0, 0.0, 0.0)) for _ in verts]
        for f in faces:
            a, b2, c = world[f[0]], world[f[1]], world[f[2]]
            n = (b2 - a).cross(c - a)
            for i in f:
                normals[i] += n
        offset = [(-n.normalized() * 0.0002) if n.length > 1e-12 else Vector((0.0, 0.0, 0.0)) for n in normals]
        for back in sides:
            vs = [self.bm.verts.new(world[i] + (offset[i] if back else Vector((0.0, 0.0, 0.0)))) for i in range(len(verts))]
            for fi, f in enumerate(faces):
                loop = [vs[i] for i in f]
                if back:
                    loop.reverse()
                face = self.bm.faces.new(loop)
                groups.setdefault(face_mats[fi] if face_mats else mat, []).append(face)
        # claim per material: mark everything first, then assign
        claimed = []
        for f in self.bm.faces:
            if not f[self._done]:
                claimed.append(f)
        for name, fs in groups.items():
            if name not in self.materials:
                self.materials.append(name)
            index = self.materials.index(name)
            for f in fs:
                f[self._done] = 1
                f.material_index = index
                f[self._smooth] = int(smooth)
        return claimed

    # -- output
    def to_object(self, name, parent=None, matrix=None):
        bm = self.bm
        bm.normal_update()
        for f in bm.faces:
            f.smooth = f[self._smooth] > 0
        for e in bm.edges:
            if len(e.link_faces) == 2:
                a, b = e.link_faces
                limit = min(a[self._smooth], b[self._smooth])
                e.smooth = limit > 0 and e.calc_face_angle(math.pi) < math.radians(limit)
            else:
                e.smooth = True
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            n = f.normal
            axis = max(range(3), key=lambda i: abs(n[i]))
            for loop in f.loops:
                co = loop.vert.co
                loop[uv].uv = (co.y, co.z) if axis == 0 else (co.x, co.z) if axis == 1 else (co.x, co.y)
        bm.faces.layers.int.remove(self._smooth)
        bm.faces.layers.int.remove(self._done)

        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        for mat in self.materials:
            mesh.materials.append(get_material(mat))
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        if parent is not None:
            obj.parent = parent
        if matrix is not None:
            obj.matrix_basis = matrix
        return obj


# --------------------------------------------------------------------------------------------- scene helpers

def reset_scene():
    for collection in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.cameras,
                       bpy.data.lights, bpy.data.images, bpy.data.curves):
        for block in list(collection):
            collection.remove(block)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def add_anchor(name, parent, location, rotation=None, size=0.05):
    """Empty child (an anchor for the code). rotation: Quaternion/Matrix or None for identity."""
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type = "PLAIN_AXES"
    obj.empty_display_size = size
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    rot = Matrix.Identity(4) if rotation is None else (
        rotation.to_matrix().to_4x4() if hasattr(rotation, "to_matrix") else rotation.to_4x4())
    obj.matrix_basis = Matrix.Translation(Vector(location)) @ rot
    return obj


def add_camera_anchor(parent, position, look_at):
    """Anchor_Camera: Unity's transform.forward (= Blender local -Y) looks at look_at, Unity up = local +Z."""
    obj = add_anchor("Anchor_Camera", parent, position, size=0.1)
    obj["dp_look_at"] = list(look_at)
    aim_camera(obj)
    return obj


def aim_camera(obj):
    target = Vector(obj["dp_look_at"])
    direction = target - obj.location
    quat = direction.to_track_quat("-Y", "Z")
    obj.matrix_basis = Matrix.Translation(obj.location) @ quat.to_matrix().to_4x4()


def flip_front(root):
    """Turns a station 180 degrees about Z: authored front (-Y) -> Blender +Y = Unity -Z.
    Anchor rotations stay as authored (they only rotate about Z, which commutes); cameras are re-aimed."""
    rot = Matrix.Rotation(math.pi, 4, "Z")
    rot3 = rot.to_3x3()
    for obj in [root] + list(root.children_recursive):
        if obj.type == "MESH":
            obj.data.transform(rot)
        loc = rot3 @ obj.location
        obj.matrix_basis = Matrix.Translation(loc) @ obj.matrix_basis.to_3x3().to_4x4()
        if "dp_look_at" in obj:
            obj["dp_look_at"] = list(rot3 @ Vector(obj["dp_look_at"]))
            aim_camera(obj)


def world_bounds(root):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    bpy.context.view_layer.update()
    for obj in [root] + list(root.children_recursive):
        if obj.type != "MESH":
            continue
        mw = obj.matrix_world
        for v in obj.data.vertices:
            co = mw @ v.co
            lo = Vector(map(min, lo, co))
            hi = Vector(map(max, hi, co))
    return lo, hi


def center_on_bottom(root):
    """Moves the geometry (and the root's children) so the bounding box's bottom centre is the origin."""
    lo, hi = world_bounds(root)
    offset = Vector((-(lo.x + hi.x) / 2.0, -(lo.y + hi.y) / 2.0, -lo.z))
    root.data.transform(Matrix.Translation(offset))
    for child in root.children:
        child.location += offset
    return offset


def triangle_count(root):
    total = 0
    for obj in [root] + list(root.children_recursive):
        if obj.type == "MESH":
            total += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    return total


def to_unity(v):
    """Blender (x, y, z) -> Unity (x, y, z) under the project's FBX export settings."""
    return (-v[0], v[2], -v[1])


def save_blend(name):
    os.makedirs(BLEND_DIR, exist_ok=True)
    path = os.path.join(BLEND_DIR, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, compress=True)
    return path
