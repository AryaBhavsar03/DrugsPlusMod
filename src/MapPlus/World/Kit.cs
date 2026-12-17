using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// The game's own materials, looked up by name, and plain or tinted variants of them. Most of the game's
    /// buildings use flat-colour "Shader Graphs/WorldspaceUV_New" materials (UVs from world position), so boxes
    /// built with them look like the game's walls, decks and trim without any UV work; its houses use URP Lit
    /// siding and shingle materials whose colour is a tint (the game's "Walls3 Blue" is "Walls3" tinted blue).
    /// </summary>
    internal static class Materials
    {
        private static Dictionary<string, Material> _byName;
        private static readonly Dictionary<string, Material> Made = new();

        public static Material White => Get("wood white", new Color(0.86f, 0.86f, 0.86f));
        public static Material OffWhite => Get("concrete light beige (Instance)", new Color(0.61f, 0.58f, 0.52f));
        public static Material Sand => Get("concrete_browngrey light", new Color(0.57f, 0.53f, 0.49f));
        public static Material Concrete => Get("concrete_grey5", new Color(0.51f, 0.51f, 0.51f));
        public static Material DarkConcrete => Get("concrete_grey2", new Color(0.43f, 0.43f, 0.43f));
        public static Material Asphalt => Get("concrete_grey1", new Color(0.35f, 0.35f, 0.35f));
        public static Material Deck => Get("wood planks medium brown mat", new Color(0.28f, 0.23f, 0.19f));
        public static Material Trim => Get("wood light black", new Color(0.16f, 0.16f, 0.16f));
        public static Material Metal => Get("metal light black", new Color(0.08f, 0.08f, 0.08f));
        public static Material Glass => Get("window_glass_material", new Color(0.6f, 0.7f, 0.75f, 0.35f));
        public static Material Brick => Get("brick reddish salmon", new Color(0.72f, 0.53f, 0.46f));
        public static Material Tile => Get("small tile dirty white", new Color(0.83f, 0.79f, 0.72f));
        public static Material PoolWater => Get("StylizedWater2_Clear", new Color(0.3f, 0.6f, 0.8f));
        public static Material Hedge => Get("StylizedGrass", new Color(0.21f, 0.26f, 0.17f));

        /// <summary>The game's house siding and roof shingles (URP Lit with normal maps; tinted per house).</summary>
        public static Material Siding => Get("Walls1", new Color(0.76f, 0.76f, 0.76f));
        public static Material Shingles => Get("Roofs1", new Color(0.64f, 0.64f, 0.64f));

        public static Material Get(string name, Color fallback)
        {
            if (_byName == null || _byName.Values.Any(m => m == null))
            {
                _byName = new Dictionary<string, Material>();
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                    if (m != null && !_byName.ContainsKey(m.name))
                        _byName[m.name] = m;
            }
            if (_byName.TryGetValue(name, out var found))
                return found;
            return Flat("missing " + name, fallback);
        }

        /// <summary>A plain URP Lit colour, matte like the game's stylized surfaces.</summary>
        public static Material Flat(string name, Color color, float smoothness = 0.15f)
        {
            var key = "flat:" + name;
            if (Made.TryGetValue(key, out var made) && made != null)
                return made;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            made = new Material(shader) { name = "MapPlus " + name };
            made.SetColor("_BaseColor", color);
            made.SetFloat("_Smoothness", smoothness);
            Made[key] = made;
            return made;
        }

        /// <summary>
        /// A copy of a material in another colour: URP Lit's base colour, the world-space shader's colour, or the
        /// house-pack blend shader's first layer colour.
        /// </summary>
        public static Material Tinted(Material source, Color color)
        {
            if (source == null)
                return null;
            var key = $"tint:{source.name}:{color.r:0.00},{color.g:0.00},{color.b:0.00}";
            if (Made.TryGetValue(key, out var made) && made != null)
                return made;
            made = new Material(source) { name = source.name + " (MapPlus tint)" };
            if (made.HasProperty("_BaseColor"))
                made.SetColor("_BaseColor", color);
            else if (made.HasProperty("_Mat1_Color"))
            {
                made.SetFloat("_UseColor", 1f);
                made.SetColor("_Mat1_Color", new Color(color.r, color.g, color.b, 0f));
            }
            else if (made.HasProperty("_Color"))
                made.SetColor("_Color", color);
            Made[key] = made;
            return made;
        }

        public static void Reset() => Made.Clear();
    }

    /// <summary>
    /// Builds a structure out of primitives (boxes, gable roofs, cylinders, cones, spheres, loose triangles): one
    /// mesh per structure with a submesh per material, plus colliders for the solid parts. UVs are planar in metres
    /// (<see cref="UvMetres"/> per repeat), so tiling materials like the game's siding and shingles line up.
    /// </summary>
    internal sealed class MeshBuilder
    {
        private sealed class Part
        {
            public readonly List<Vector3> V = new();
            public readonly List<Vector3> N = new();
            public readonly List<Vector2> U = new();
            public readonly List<int> T = new();
        }

        private readonly Dictionary<Material, Part> _parts = new();
        private readonly List<Material> _order = new();
        private readonly List<(Vector3 Center, Vector3 Size, Quaternion Rotation)> _boxes = new();
        private readonly List<(Vector3 Center, float Radius, float Height)> _capsules = new();

        /// <summary>Metres per UV repeat.</summary>
        public float UvMetres = 2f;

        public int VertexCount => _parts.Values.Sum(p => p.V.Count);

        private Part P(Material m)
        {
            if (!_parts.TryGetValue(m, out var p))
            {
                p = new Part();
                _parts[m] = p;
                _order.Add(m);
            }
            return p;
        }

        private Vector2 Uv(Vector3 v, Vector3 n)
        {
            var ax = Math.Abs(n.x);
            var ay = Math.Abs(n.y);
            var az = Math.Abs(n.z);
            if (ay >= ax && ay >= az)
                return new Vector2(v.x / UvMetres, v.z / UvMetres);
            if (ax >= az)
                return new Vector2(v.z / UvMetres, v.y / UvMetres);
            return new Vector2(v.x / UvMetres, v.y / UvMetres);
        }

        /// <summary>
        /// A flat triangle facing <paramref name="outward"/> (its winding is chosen from that, so callers never
        /// have to get it right). Zero <paramref name="outward"/> keeps the order given (clockwise seen from the front).
        /// </summary>
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, bool doubleSided = false)
        {
            var n = Cross(b - a, c - a);
            if (Dot(n, outward) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            n = Normalized(n);
            var p = P(m);
            var s = p.V.Count;
            p.V.Add(a);
            p.V.Add(b);
            p.V.Add(c);
            p.N.Add(n);
            p.N.Add(n);
            p.N.Add(n);
            p.U.Add(Uv(a, n));
            p.U.Add(Uv(b, n));
            p.U.Add(Uv(c, n));
            p.T.Add(s);
            p.T.Add(s + 1);
            p.T.Add(s + 2);
            if (doubleSided)
                Tri(m, a, b, c, -n);
        }

        /// <summary>A flat quad a-b-c-d (a loop) facing <paramref name="outward"/>.</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, bool doubleSided = false)
        {
            Tri(m, a, b, c, outward, doubleSided);
            Tri(m, a, c, d, outward, doubleSided);
        }

        /// <summary>A smooth-shaded vertex (for trunks, fronds and other curved parts).</summary>
        public int Vertex(Material m, Vector3 v, Vector3 n, Vector2 uv)
        {
            var p = P(m);
            p.V.Add(v);
            p.N.Add(n);
            p.U.Add(uv);
            return p.V.Count - 1;
        }

        /// <summary>A triangle of smooth vertices, wound to face <paramref name="outward"/>.</summary>
        public void Index(Material m, int a, int b, int c, Vector3 outward)
        {
            var p = P(m);
            var n = Cross(p.V[b] - p.V[a], p.V[c] - p.V[a]);
            if (Dot(n, outward) < 0f)
                (b, c) = (c, b);
            p.T.Add(a);
            p.T.Add(b);
            p.T.Add(c);
        }

        // Plain C# vector maths (the Unity struct operators and methods are interop calls under IL2CPP)
        private static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        private static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        private static Vector3 Normalized(Vector3 v)
        {
            var l = MathF.Sqrt(Dot(v, v));
            return l > 1e-8f ? new Vector3(v.x / l, v.y / l, v.z / l) : Vector3.up;
        }

        public void Box(Vector3 center, Vector3 size, Material material, bool solid = true, float yaw = 0f) =>
            Box(center, size, material, solid, Quaternion.Euler(0f, yaw, 0f));

        public void Box(Vector3 center, Vector3 size, Material material, bool solid, Quaternion rotation)
        {
            var h = size * 0.5f;
            Vector3 C(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
            var c = new[]
            {
                C(-1, -1, -1), C(1, -1, -1), C(1, -1, 1), C(-1, -1, 1),
                C(-1, 1, -1), C(1, 1, -1), C(1, 1, 1), C(-1, 1, 1),
            };
            Quad(material, c[4], c[5], c[6], c[7], rotation * Vector3.up);
            Quad(material, c[0], c[1], c[2], c[3], rotation * Vector3.down);
            Quad(material, c[0], c[1], c[5], c[4], rotation * Vector3.back);
            Quad(material, c[3], c[2], c[6], c[7], rotation * Vector3.forward);
            Quad(material, c[1], c[2], c[6], c[5], rotation * Vector3.right);
            Quad(material, c[0], c[3], c[7], c[4], rotation * Vector3.left);
            if (solid)
                _boxes.Add((center, size, rotation));
        }

        /// <summary>An axis-aligned box from its min and max corners.</summary>
        public void Block(Vector3 min, Vector3 max, Material material, bool solid = true) =>
            Box((min + max) * 0.5f, max - min, material, solid);

        /// <summary>
        /// A gable roof over a rectangle: <paramref name="width"/> across the ridge, <paramref name="length"/> along it,
        /// its eaves at <paramref name="baseCenter"/>.y. The triangular ends are walls (<paramref name="gableWall"/>);
        /// the slopes overhang by <paramref name="overhang"/>.
        /// </summary>
        public void Gable(Vector3 baseCenter, float width, float length, float height, float yaw, Material roof, Material gableWall, float overhang = 0.45f, bool solid = true)
        {
            var r = Quaternion.Euler(0f, yaw, 0f);
            Vector3 L(float x, float y, float z) => baseCenter + r * new Vector3(x, y, z);
            var hw = width / 2f;
            var hl = length / 2f;
            var slope = height / hw;
            var ow = hw + overhang;
            var drop = overhang * slope;
            var ol = hl + overhang * 0.6f;
            const float t = 0.12f;
            // slopes (top and underside)
            var ridgeA = L(0f, height, -ol);
            var ridgeB = L(0f, height, ol);
            var eaveLA = L(-ow, -drop, -ol);
            var eaveLB = L(-ow, -drop, ol);
            var eaveRA = L(ow, -drop, -ol);
            var eaveRB = L(ow, -drop, ol);
            var leftUp = r * new Vector3(-height, hw, 0f);
            var rightUp = r * new Vector3(height, hw, 0f);
            var down = r * Vector3.down * t;
            Quad(roof, eaveLA, ridgeA, ridgeB, eaveLB, leftUp);
            Quad(roof, eaveRB, ridgeB, ridgeA, eaveRA, rightUp);
            Quad(roof, eaveLA + down, ridgeA + down, ridgeB + down, eaveLB + down, -leftUp);
            Quad(roof, eaveRB + down, ridgeB + down, ridgeA + down, eaveRA + down, -rightUp);
            Quad(roof, eaveLA, eaveLB, eaveLB + down, eaveLA + down, r * Vector3.left); // eave edges
            Quad(roof, eaveRB, eaveRA, eaveRA + down, eaveRB + down, r * Vector3.right);
            Quad(roof, eaveLA, ridgeA, ridgeA + down, eaveLA + down, r * Vector3.back); // verge edges
            Quad(roof, eaveRA, ridgeA, ridgeA + down, eaveRA + down, r * Vector3.back);
            Quad(roof, eaveLB, ridgeB, ridgeB + down, eaveLB + down, r * Vector3.forward);
            Quad(roof, eaveRB, ridgeB, ridgeB + down, eaveRB + down, r * Vector3.forward);
            // gable walls, seen from outside and in
            var topA = L(0f, height - 0.05f, -hl);
            var topB = L(0f, height - 0.05f, hl);
            Tri(gableWall, topA, L(-hw, 0f, -hl), L(hw, 0f, -hl), r * Vector3.back, true);
            Tri(gableWall, topB, L(-hw, 0f, hl), L(hw, 0f, hl), r * Vector3.forward, true);
            if (solid)
            {
                var angle = Mathf.Atan2(height, hw) * Mathf.Rad2Deg;
                var len = Mathf.Sqrt(hw * hw + height * height) + overhang;
                _boxes.Add((L(-hw / 2f, height / 2f, 0f), new Vector3(len, t, length), r * Quaternion.Euler(0f, 0f, angle)));
                _boxes.Add((L(hw / 2f, height / 2f, 0f), new Vector3(len, t, length), r * Quaternion.Euler(0f, 0f, -angle)));
            }
        }

        /// <summary>A cylinder or cone frustum from a to b (radii ra, rb).</summary>
        public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int sides, Material m, bool caps = true, bool smooth = true)
        {
            var axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Math.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            var up = Vector3.Cross(side, axis);
            var length = (b - a).magnitude;
            var ringA = new Vector3[sides];
            var ringB = new Vector3[sides];
            var normals = new Vector3[sides];
            for (var i = 0; i < sides; i++)
            {
                var ang = i * MathF.PI * 2f / sides;
                var dir = side * MathF.Cos(ang) + up * MathF.Sin(ang);
                ringA[i] = a + dir * ra;
                ringB[i] = b + dir * rb;
                normals[i] = (dir * length + axis * (ra - rb)).normalized;
            }
            for (var i = 0; i < sides; i++)
            {
                var j = (i + 1) % sides;
                var outward = normals[i] + normals[j];
                if (smooth)
                {
                    var u0 = i / (float)sides;
                    var u1 = (i + 1) / (float)sides;
                    var s0 = Vertex(m, ringA[i], normals[i], new Vector2(u0, 0f));
                    var s1 = Vertex(m, ringA[j], normals[j], new Vector2(u1, 0f));
                    var s2 = Vertex(m, ringB[j], normals[j], new Vector2(u1, length / UvMetres));
                    var s3 = Vertex(m, ringB[i], normals[i], new Vector2(u0, length / UvMetres));
                    Index(m, s0, s1, s2, outward);
                    Index(m, s0, s2, s3, outward);
                }
                else
                    Quad(m, ringA[i], ringA[j], ringB[j], ringB[i], outward);
            }
            if (caps)
            {
                for (var i = 1; i < sides - 1; i++)
                {
                    if (rb > 0.001f)
                        Tri(m, ringB[0], ringB[i], ringB[i + 1], axis);
                    if (ra > 0.001f)
                        Tri(m, ringA[0], ringA[i + 1], ringA[i], -axis);
                }
            }
        }

        /// <summary>A low-poly ellipsoid (flat-shaded facets, like the game's stylized props).</summary>
        public void Sphere(Vector3 center, Vector3 radii, int rings, int segments, Material m, Quaternion? rotation = null)
        {
            var rot = rotation ?? Quaternion.identity;
            Vector3 P(int ring, int seg)
            {
                var th = ring * MathF.PI / rings;
                var ph = seg * MathF.PI * 2f / segments;
                var v = new Vector3(MathF.Sin(th) * MathF.Cos(ph) * radii.x, MathF.Cos(th) * radii.y, MathF.Sin(th) * MathF.Sin(ph) * radii.z);
                return center + rot * v;
            }
            for (var r = 0; r < rings; r++)
            {
                for (var s = 0; s < segments; s++)
                {
                    var a = P(r, s);
                    var b = P(r, s + 1);
                    var c = P(r + 1, s + 1);
                    var d = P(r + 1, s);
                    var outward = (a + b + c + d) * 0.25f - center;
                    if (r == 0)
                        Tri(m, a, c, d, outward);
                    else if (r == rings - 1)
                        Tri(m, a, b, d, outward);
                    else
                        Quad(m, a, b, c, d, outward);
                }
            }
        }

        /// <summary>A collider only (a box), for parts drawn some other way.</summary>
        public void ColliderBox(Vector3 center, Vector3 size, Quaternion rotation) => _boxes.Add((center, size, rotation));

        /// <summary>A vertical capsule collider.</summary>
        public void ColliderCapsule(Vector3 center, float radius, float height) => _capsules.Add((center, radius, height));

        /// <summary>The mesh alone (no colliders), for drawing many copies of the same thing.</summary>
        public (Mesh Mesh, Material[] Materials) BuildMesh(string name)
        {
            var mesh = new Mesh { name = name };
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var submeshes = new List<int[]>();
            foreach (var material in _order)
            {
                var p = _parts[material];
                var offset = vertices.Count;
                vertices.AddRange(p.V);
                normals.AddRange(p.N);
                uvs.AddRange(p.U);
                submeshes.Add(p.T.Select(t => t + offset).ToArray());
            }
            if (vertices.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Il2Cpp(vertices));
            mesh.SetNormals(Il2Cpp(normals));
            mesh.SetUVs(0, Il2Cpp(uvs));
            mesh.subMeshCount = submeshes.Count;
            for (var i = 0; i < submeshes.Count; i++)
                mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return (mesh, _order.ToArray());
        }

        /// <summary>Creates the structure under <paramref name="parent"/>: a model and its colliders.</summary>
        public GameObject Build(string name, Transform parent, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (_order.Count > 0)
            {
                var (mesh, materials) = BuildMesh(name + " mesh");
                var model = new GameObject("Model");
                model.transform.SetParent(go.transform, false);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }
            if (_boxes.Count + _capsules.Count > 0)
            {
                var colliders = new GameObject("Colliders");
                colliders.transform.SetParent(go.transform, false);
                foreach (var (center, size, rotation) in _boxes)
                {
                    var c = new GameObject("Box");
                    c.transform.SetParent(colliders.transform, false);
                    c.transform.localPosition = center;
                    c.transform.localRotation = rotation;
                    c.AddComponent<BoxCollider>().size = size;
                }
                foreach (var (center, radius, height) in _capsules)
                {
                    var c = new GameObject("Capsule");
                    c.transform.SetParent(colliders.transform, false);
                    c.transform.localPosition = center;
                    var capsule = c.AddComponent<CapsuleCollider>();
                    capsule.radius = radius;
                    capsule.height = height;
                }
            }
            return go;
        }

        /// <summary>Draws a prebuilt mesh at a pose (no colliders unless given).</summary>
        public static GameObject Instance(string name, Transform parent, Mesh mesh, Material[] materials, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        internal static Il2CppSystem.Collections.Generic.List<T> Il2Cpp<T>(List<T> list) where T : unmanaged
        {
            var result = new Il2CppSystem.Collections.Generic.List<T>(list.Count);
            foreach (var item in list)
                result.Add(item);
            return result;
        }
    }
}
