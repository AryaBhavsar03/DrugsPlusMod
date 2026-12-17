using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-parts": can the game's own objects be reused? Most world meshes are static-batched (renderers
    /// point at a world-space "Combined Mesh"), so a copy would draw at the original spot. Checks batching and
    /// readability per renderer of the objects MapPlus wants (roads, the Gas-Mart, the Modern Mansion, the pier,
    /// street lights), looks for the original meshes in memory, tries to rebuild one batched mesh, and saves the
    /// road and sidewalk textures.
    /// </summary>
    internal static class PartsProbe
    {
        private static readonly string[] Roots =
        {
            "Map/Hyland Point/Region_Downtown/Gas Station",
            "Map/Hyland Point/Region_Westville/Slums Gas Station",
            "Map/Hyland Point/Roads/Road straight 10m",
            "Map/Hyland Point/Roads/X-Intersection",
            "Map/Hyland Point/Region_Uptown/Modern mansion",
            "Map/Hyland Point/Region_Uptown/Pier",
            "Map/Hyland Point/Street Lights/StreetLight",
            "Map/Hyland Point/Bushes/Shrub",
        };

        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            MeshRenderer batchedSample = null;
            foreach (var path in Roots)
            {
                var root = GameObject.Find(path);
                sb.AppendLine().AppendLine($"=== {path}: {(root == null ? "NOT FOUND" : $"pos {root.transform.position} rot {root.transform.eulerAngles.y:0} children {root.transform.childCount} active {root.activeInHierarchy}")}");
                if (root == null)
                    continue;
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                var batched = renderers.Count(r => r.isPartOfStaticBatch);
                sb.AppendLine($"  {renderers.Length} mesh renderers, {batched} static-batched; bounds {Bounds(root.transform)}");
                foreach (var r in renderers.Take(45))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    var mesh = mf != null ? mf.sharedMesh : null;
                    var start = TryInt(() => r.subMeshStartIndex);
                    var batchIndex = TryInt(() => r.staticBatchIndex);
                    sb.AppendLine($"  {Rel(root.transform, r.transform)}: mesh '{mesh?.name}' verts {mesh?.vertexCount} sub {mesh?.subMeshCount} readable {mesh?.isReadable} batched {r.isPartOfStaticBatch} start {start} batchIndex {batchIndex} mats [{string.Join(", ", r.sharedMaterials.Select(m => m?.name))}] col [{string.Join(",", r.GetComponents<Collider>().Select(c => c.GetIl2CppType().Name + (c.TryCast<MeshCollider>() is MeshCollider mc ? ":" + mc.sharedMesh?.name : "")))}]");
                    if (batchedSample == null && r.isPartOfStaticBatch && mesh != null && mesh.isReadable)
                        batchedSample = r;
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.GetComponents<Component>().Any(c => !(c.TryCast<Transform>() != null) && c.TryCast<Renderer>() == null && c.TryCast<MeshFilter>() == null && c.TryCast<Collider>() == null && c.TryCast<LODGroup>() == null)).Take(30))
                    sb.AppendLine($"  [comps] {Rel(root.transform, t)}: {string.Join(",", t.GetComponents<Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform"))}");
            }

            // Rebuild one static-batched renderer's piece of the combined mesh as its own mesh, 12 m east.
            sb.AppendLine().AppendLine("Rebuild test:");
            if (batchedSample == null)
            {
                sb.AppendLine("  no readable batched renderer found");
                ctx.Check("parts.rebuild", false, "combined meshes not readable");
            }
            else
            {
                GameObject copy = null;
                try
                {
                    copy = Rebuild(batchedSample, sb);
                    copy.transform.position += new Vector3(12f, 0f, 0f);
                    ctx.Check("parts.rebuild", true, batchedSample.name);
                }
                catch (Exception e)
                {
                    sb.AppendLine($"  failed: {e}");
                    ctx.Check("parts.rebuild", false, e.Message);
                }
                if (copy != null)
                    yield return Shot(ctx, copy.transform.position + new Vector3(-6f, 6f, -10f), copy.transform.position, "parts_rebuild");
            }

            // Original meshes still in memory?
            var meshes = Resources.FindObjectsOfTypeAll<Mesh>();
            sb.AppendLine().AppendLine($"Meshes in memory: {meshes.Length}, readable {meshes.Count(m => m.isReadable)}");
            var wanted = new[] { "road", "sidewalk", "intersection", "kerb", "curb", "gas", "pump", "canopy", "window", "door", "fence", "rail", "palm", "lamp", "pier", "plank", "deck", "pool", "umbrella", "lounger", "chair", "bench", "hedge", "planter" };
            foreach (var m in meshes.Where(m => m != null && wanted.Any(w => m.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)).OrderBy(m => m.name).Take(250))
                sb.AppendLine($"  '{m.name}' verts {m.vertexCount} sub {m.subMeshCount} readable {m.isReadable} bounds {m.bounds.size}");

            // Textures for procedural roads
            foreach (var name in new[] { "Straight road 10m tex", "Sidewalk_BaseColor", "StraightRoad_10x4_Sidewalk_AlbedoTransparency" })
            {
                var tex = Resources.FindObjectsOfTypeAll<Texture2D>().FirstOrDefault(t => t.name == name);
                sb.AppendLine($"texture '{name}': {(tex != null ? $"{tex.width}x{tex.height} {tex.format}" : "not found")}");
                if (tex != null)
                    SaveTexture(ctx, tex, "tex_" + name.Replace(' ', '_'));
            }
            foreach (var name in new[] { "straight road 10m mat", "Straightroad_10m_sidewalks", "Sidewalk_lowres_mat", "X-intersection 10m road mat", "road cap mat" })
            {
                var mat = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == name);
                if (mat == null)
                {
                    sb.AppendLine($"material '{name}': not found");
                    continue;
                }
                var props = new List<string>();
                foreach (var p in new[] { "_BaseMap", "_MainTex", "_BaseColor", "_Color", "_Tiling", "_Scale", "_WetnessAmount" })
                    if (mat.HasProperty(p))
                        props.Add(p);
                sb.AppendLine($"material '{name}': shader {mat.shader?.name} props [{string.Join(",", props)}] mainTex {mat.mainTexture?.name} scale {(mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap").ToString() : "-")}");
            }

            ctx.WriteFile("parts.txt", sb.ToString());
        }

        /// <summary>Copies the triangles a static-batched renderer draws out of the combined mesh into a mesh of its own.</summary>
        internal static GameObject Rebuild(MeshRenderer renderer, StringBuilder log)
        {
            var combined = renderer.GetComponent<MeshFilter>().sharedMesh;
            var start = renderer.subMeshStartIndex;
            var count = renderer.sharedMaterials.Length;
            var vertices = combined.vertices;
            var normals = combined.normals;
            var uvs = combined.uv;
            var toLocal = renderer.transform.worldToLocalMatrix;
            var map = new Dictionary<int, int>();
            var newVerts = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newUvs = new List<Vector2>();
            var subs = new List<int[]>();
            for (var s = 0; s < count; s++)
            {
                var tris = combined.GetTriangles(start + s);
                var remapped = new int[tris.Length];
                for (var k = 0; k < tris.Length; k++)
                {
                    var v = tris[k];
                    if (!map.TryGetValue(v, out var nv))
                    {
                        nv = newVerts.Count;
                        map[v] = nv;
                        newVerts.Add(toLocal.MultiplyPoint3x4(vertices[v]));
                        newNormals.Add(normals.Length > v ? toLocal.MultiplyVector(normals[v]).normalized : Vector3.up);
                        newUvs.Add(uvs.Length > v ? uvs[v] : Vector2.zero);
                    }
                    remapped[k] = nv;
                }
                subs.Add(remapped);
            }
            var mesh = new Mesh { name = renderer.name + "_Rebuilt" };
            mesh.SetVertices(ToIl2Cpp(newVerts));
            mesh.SetNormals(ToIl2Cpp(newNormals));
            mesh.SetUVs(0, ToIl2Cpp(newUvs));
            mesh.subMeshCount = subs.Count;
            for (var s = 0; s < subs.Count; s++)
                mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            log?.AppendLine($"  rebuilt '{renderer.name}' from submeshes {start}..{start + count - 1}: {newVerts.Count} verts, bounds {mesh.bounds.size}");

            var go = new GameObject(renderer.name + "_Rebuilt");
            go.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
            go.transform.localScale = renderer.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            return go;
        }

        private static Il2CppSystem.Collections.Generic.List<T> ToIl2Cpp<T>(List<T> list) where T : unmanaged
        {
            var result = new Il2CppSystem.Collections.Generic.List<T>(list.Count);
            foreach (var item in list)
                result.Add(item);
            return result;
        }

        private static string TryInt(Func<int> f)
        {
            try
            {
                return f().ToString();
            }
            catch (Exception e)
            {
                return "ERR " + e.GetType().Name;
            }
        }

        private static IEnumerator Shot(HarnessContext ctx, Vector3 from, Vector3 to, string name) => BayProbe.Shot(ctx, from, to, name);

        private static string Rel(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Bounds(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return "none";
            var b = renderers[0].bounds;
            foreach (var r in renderers)
                b.Encapsulate(r.bounds);
            return $"{b.center} size {b.size}";
        }

        private static void SaveTexture(HarnessContext ctx, Texture2D source, string name)
        {
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.ARGB32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, name + ".png"), UnityEngine.Il2CppImageConversionManager.EncodeToPNG(copy));
            Object.Destroy(copy);
        }
    }
}
