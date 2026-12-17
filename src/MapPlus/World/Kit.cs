using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// The game's own building materials, looked up by name. Its buildings use flat-colour
    /// "Shader Graphs/WorldspaceUV_New" materials (UVs from world position), so boxes built with them look like
    /// the game's walls, decks and trim without any UV work.
    /// </summary>
    internal static class Materials
    {
        private static Dictionary<string, Material> _byName;

        public static Material White => Get("wood white", new Color(0.86f, 0.86f, 0.86f));
        public static Material OffWhite => Get("concrete light beige (Instance)", new Color(0.61f, 0.58f, 0.52f));
        public static Material Sand => Get("concrete_browngrey light", new Color(0.57f, 0.53f, 0.49f));
        public static Material Concrete => Get("concrete_grey5", new Color(0.51f, 0.51f, 0.51f));
        public static Material DarkConcrete => Get("concrete_grey2", new Color(0.43f, 0.43f, 0.43f));
        public static Material Roof => Get("concrete_grey1", new Color(0.35f, 0.35f, 0.35f));
        public static Material Deck => Get("wood planks medium brown mat", new Color(0.28f, 0.23f, 0.19f));
        public static Material Cladding => Get("mansion_brownwood_mat", new Color(0.39f, 0.29f, 0.21f));
        public static Material Trim => Get("wood light black", new Color(0.16f, 0.16f, 0.16f));
        public static Material Metal => Get("metal light black", new Color(0.08f, 0.08f, 0.08f));
        public static Material Glass => Get("window_glass_material", new Color(0.6f, 0.7f, 0.75f, 0.35f));
        public static Material Interior => Get("concrete washed navy", new Color(0.27f, 0.3f, 0.34f));
        public static Material PoolWater => Get("StylizedWater2_Clear", new Color(0.3f, 0.6f, 0.8f));
        public static Material Hedge => Get("StylizedGrass", new Color(0.21f, 0.26f, 0.17f));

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
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var made = new Material(shader) { name = "MapPlus " + name, color = fallback };
            _byName[name] = made;
            return made;
        }
    }

    /// <summary>
    /// Builds a structure out of boxes: one mesh per structure (a submesh per material) and a box collider per solid
    /// box, so a house is a handful of objects instead of hundreds.
    /// </summary>
    internal sealed class BoxBuilder
    {
        private readonly Dictionary<Material, (List<Vector3> V, List<Vector3> N, List<Vector2> U, List<int> T)> _parts = new();
        private readonly List<(Vector3 Center, Vector3 Size, Quaternion Rotation)> _colliders = new();

        /// <summary>Adds a box (local space of the structure). <paramref name="solid"/> gives it a collider.</summary>
        public void Box(Vector3 center, Vector3 size, Material material, bool solid = true, float yaw = 0f)
        {
            if (!_parts.TryGetValue(material, out var p))
            {
                p = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                _parts[material] = p;
            }
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var h = size * 0.5f;
            // 6 faces: normal, then two axes spanning the face
            var faces = new[]
            {
                (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.back),
                (Vector3.forward, Vector3.left, Vector3.up), (Vector3.back, Vector3.right, Vector3.up),
                (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.back, Vector3.up),
            };
            foreach (var (n, a, b) in faces)
            {
                var start = p.V.Count;
                var c = Vector3.Scale(n, h);
                var ax = Vector3.Scale(a, h);
                var bx = Vector3.Scale(b, h);
                foreach (var (sa, sb) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    var local = c + ax * sa + bx * sb;
                    p.V.Add(center + rotation * local);
                    p.N.Add(rotation * n);
                    p.U.Add(new Vector2((sa + 1f) * 0.5f, (sb + 1f) * 0.5f));
                }
                p.T.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            if (solid)
                _colliders.Add((center, size, rotation));
        }

        /// <summary>A box given by its min and max corners (axis-aligned in structure space).</summary>
        public void Block(Vector3 min, Vector3 max, Material material, bool solid = true) =>
            Box((min + max) * 0.5f, max - min, material, solid);

        /// <summary>Creates the structure under <paramref name="parent"/>.</summary>
        public GameObject Build(string name, Transform parent, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var mesh = new Mesh { name = name + " mesh" };
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var materials = new List<Material>();
            var submeshes = new List<int[]>();
            foreach (var (material, p) in _parts)
            {
                var offset = vertices.Count;
                vertices.AddRange(p.V);
                normals.AddRange(p.N);
                uvs.AddRange(p.U);
                submeshes.Add(p.T.Select(t => t + offset).ToArray());
                materials.Add(material);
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

            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials.ToArray();

            var colliders = new GameObject("Colliders");
            colliders.transform.SetParent(go.transform, false);
            foreach (var (center, size, rotation) in _colliders)
            {
                var c = new GameObject("Box");
                c.transform.SetParent(colliders.transform, false);
                c.transform.localPosition = center;
                c.transform.localRotation = rotation;
                c.AddComponent<BoxCollider>().size = size;
            }
            return go;
        }

        private static Il2CppSystem.Collections.Generic.List<T> Il2Cpp<T>(List<T> list) where T : unmanaged
        {
            var result = new Il2CppSystem.Collections.Generic.List<T>(list.Count);
            foreach (var item in list)
                result.Add(item);
            return result;
        }
    }
}
