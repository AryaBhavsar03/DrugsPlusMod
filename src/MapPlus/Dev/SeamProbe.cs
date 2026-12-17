using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapPlus.Region;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-seams": where Sunset Shores does not join up. Lists what draws around the road ends (the wharf
    /// crossing, the loop's south side, the sea east and north), every MapPlus renderer that draws far from its own
    /// transform (a batch root gone wrong), and photographs every junction. Writes seams.txt and seam_*.png.
    /// </summary>
    internal static class SeamProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var root = GameObject.Find(SunsetShores.RootName);
            var boxes = new (string Name, Bounds Box)[]
            {
                ("wharf crossing", new Bounds(new Vector3(51.5f, 0f, 98f), new Vector3(28f, 30f, 28f))),
                ("south of the loop", new Bounds(new Vector3(90f, 0f, 132f), new Vector3(30f, 30f, 18f))),
                ("sea east", new Bounds(new Vector3(200f, 0f, 200f), new Vector3(90f, 40f, 160f))),
                ("sea north", new Bounds(new Vector3(80f, 0f, 260f), new Vector3(180f, 40f, 60f))),
                ("apron east", new Bounds(new Vector3(102f, 0f, 148.5f), new Vector3(12f, 1f, 7f))),
            };
            var all = Object.FindObjectsOfType<Renderer>();
            foreach (var (name, box) in boxes)
            {
                sb.AppendLine($"== {name} {V(box.min)}..{V(box.max)}");
                foreach (var r in all)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                        continue;
                    var b = r.bounds;
                    if (!box.Contains(b.center) || b.size.magnitude > 120f)
                        continue;
                    var ours = root != null && r.transform.IsChildOf(root.transform);
                    sb.AppendLine($"  {(ours ? "[ours] " : "")}{PathOf(r.transform)} at {V(r.transform.position)} draws {V(b.min)}..{V(b.max)}{(r.isPartOfStaticBatch ? " S" : "")}");
                }
                yield return null;
            }

            sb.AppendLine().AppendLine("== MapPlus renderers drawing far from their transform");
            if (root != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled)
                        continue;
                    var b = r.bounds;
                    var p = r.transform.position;
                    var off = new Vector2(b.center.x - p.x, b.center.z - p.z).magnitude;
                    var reach = new Vector2(b.extents.x, b.extents.z).magnitude + 4f;
                    if (off > reach)
                        sb.AppendLine($"  {PathOf(r.transform)} at {V(p)} draws {V(b.min)}..{V(b.max)} ({off:0.0} m off){(r.isPartOfStaticBatch ? " S root " + r.staticBatchRootTransform?.name : "")}");
                }
            }

            sb.AppendLine().AppendLine("== Road pieces");
            if (SunsetShores.Roads != null)
            {
                var roads = root != null ? root.transform.Find("Roads") : null;
                for (var i = 0; roads != null && i < roads.childCount; i++)
                {
                    var t = roads.GetChild(i);
                    var renderers = t.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                    var b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(t.position, Vector3.zero);
                    foreach (var r in renderers)
                        b.Encapsulate(r.bounds);
                    sb.AppendLine($"  {t.name} at {V(t.position)} yaw {t.eulerAngles.y:0}: {renderers.Length} renderers, draws {V(b.min)}..{V(b.max)}");
                }
            }

            sb.AppendLine().AppendLine("== Wharf floor and the VMS board");
            var floor = GameObject.Find("Map/Hyland Point/Region_Uptown/Pier/Floor");
            foreach (var r in floor != null ? floor.GetComponentsInChildren<Renderer>(true) : new Renderer[0])
            {
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                var m = r.sharedMaterial;
                sb.AppendLine($"  {PathOf(r.transform)} pos {V(r.transform.position)} rot {r.transform.eulerAngles} scale {r.transform.lossyScale} static {r.isPartOfStaticBatch} mesh {mesh?.name} readable {mesh?.isReadable} verts {mesh?.vertexCount}");
                sb.AppendLine($"    material {m?.name} shader {m?.shader?.name} tiling {(m != null && m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap").ToString() : "-")} colliders {string.Join(",", r.GetComponents<Collider>().Select(c => c.GetIl2CppType().Name))}");
                if (mesh != null && mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    var uvs = mesh.uv;
                    var normals = mesh.normals;
                    for (var i = 0; i < verts.Length; i++)
                        if (normals[i].y > 0.9f)
                            sb.AppendLine($"    top v {verts[i]} uv {uvs[i]}");
                }
            }
            var vms = GameObject.Find("Map/Hyland Point/VMS Boards/VMS Board (7)");
            if (vms != null)
                sb.AppendLine($"  VMS Board (7) pos {V(vms.transform.position)} rot {vms.transform.eulerAngles.y:0} comps {string.Join(",", vms.GetComponents<Component>().Select(c => c.GetIl2CppType().Name))} static {vms.isStatic}");

            sb.AppendLine().AppendLine("== Road piece signatures (enabled renderers, cracks and LODs left out)");
            var roadsRoot = GameObject.Find("Map/Hyland Point/Roads");
            if (roadsRoot != null)
            {
                var groups = new Dictionary<string, List<string>>();
                for (var i = 0; i < roadsRoot.transform.childCount; i++)
                {
                    var t = roadsRoot.transform.GetChild(i);
                    if (!t.gameObject.activeInHierarchy)
                        continue;
                    var kind = t.name.Split(" (")[0];
                    var sig = kind + ": " + string.Join(" | ", t.GetComponentsInChildren<Renderer>(false)
                        .Where(r => r.enabled)
                        .Select(r => Rel(t, r.transform))
                        .Where(p => !p.Contains("/Cracks/") && !p.Contains("_lowres") && !p.Contains("_LOD"))
                        .OrderBy(p => p));
                    if (!groups.TryGetValue(sig, out var list))
                        groups[sig] = list = new List<string>();
                    list.Add(t.name);
                }
                foreach (var (sig, list) in groups.OrderBy(g => g.Key.Split(':')[0]).ThenByDescending(g => g.Value.Count))
                    sb.AppendLine($"  {list.Count} x {sig}   [{string.Join(", ", list.Take(4))}]");
            }

            sb.AppendLine().AppendLine("== Ground height along Sunset Drive and the loop (terrain at the road edges)");
            foreach (var z in new[] { 92f, 96f, 100f, 104f, 108f, 112f, 116f, 120f, 126f, 132f, 136f })
                sb.AppendLine($"  z {z}: x 44 {Ground(44f, z)}, x 46 {Ground(46f, z)}, road {Ground(Town.WestX, z)}, x 57 {Ground(57f, z)}, x 59 {Ground(59f, z)}");
            ctx.WriteFile("seams.txt", sb.ToString());
            yield return null;

            var shots = new (Vector3 From, Vector3 To, string Name)[]
            {
                (new Vector3(28f, 34f, 70f), new Vector3(62f, 0f, 128f), "seam_user_west"),
                (new Vector3(80f, 30f, 100f), new Vector3(90f, 0f, 150f), "seam_user_south"),
                (new Vector3(51.5f, 14f, 76f), new Vector3(51.5f, 0f, 104f), "seam_wharf"),
                (new Vector3(36f, 9f, 104f), new Vector3(52f, 0f, 98f), "seam_wharf_side"),
                (new Vector3(38f, 10f, 128f), new Vector3(53f, 0f, 142f), "seam_sw_t"),
                (new Vector3(40f, 10f, 184f), new Vector3(53f, 0f, 170f), "seam_nw_bend"),
                (new Vector3(124f, 10f, 184f), new Vector3(110f, 0f, 170f), "seam_ne_bend"),
                (new Vector3(124f, 10f, 128f), new Vector3(110f, 0f, 142f), "seam_se_bend"),
                (new Vector3(90f, 12f, 122f), new Vector3(90f, 0f, 138f), "seam_south_side"),
                (new Vector3(64f, 9f, 118f), new Vector3(52f, 0f, 108f), "seam_drive_east"),
            };
            foreach (var shot in shots)
                yield return BayProbe.Shot(ctx, shot.From, shot.To, shot.Name);
        }

        private static string Ground(float x, float z)
        {
            return Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)
                ? $"{hit.point.y:0.00} ({hit.collider.name})"
                : "-";
        }

        private static string V(Vector3 v) => $"({v.x:0.0},{v.y:0.0},{v.z:0.0})";

        private static string Rel(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
