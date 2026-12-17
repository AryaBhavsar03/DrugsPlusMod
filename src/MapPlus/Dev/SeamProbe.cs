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
            // Loose things of the copied houses (furniture, planters, bins) and how far above or below the ground they sit
            sb.AppendLine().AppendLine("== House parts off the ground (bottom of the part against the terrain under it)");
            var terrainMask = 1 << LayerMask.NameToLayer("Terrain");
            foreach (var h in MapPlus.World.HouseCopier.Houses)
            {
                foreach (var t in h.Root.GetComponentsInChildren<Transform>(false))
                {
                    if (t == h.Root.transform || t.parent == null)
                        continue;
                    var rs = t.GetComponentsInChildren<Renderer>(false);
                    if (rs.Length == 0)
                        continue;
                    var b = rs[0].bounds;
                    foreach (var r in rs)
                        b.Encapsulate(r.bounds);
                    if (b.extents.x > 2.5f || b.extents.z > 2.5f || b.extents.y > 2.5f)
                        continue;
                    if (!Physics.Raycast(new Vector3(b.center.x, 40f, b.center.z), Vector3.down, out var hit, 80f, terrainMask, QueryTriggerInteraction.Ignore))
                        continue;
                    var gap = b.min.y - hit.point.y;
                    if (gap > 0.15f && t.parent.GetComponentsInChildren<Renderer>(false).Length != rs.Length)
                        sb.AppendLine($"  {h.Lot.Name}: {PathOf(t).Replace(SunsetShores.RootName + "/Houses/", "")} bottom {b.min.y:0.00}, ground {hit.point.y:0.00} ({gap:0.00} m up)");
                }
                // the footprint against the ground: the lowest terrain under the house's outline
                var lowest = float.MaxValue;
                var rot = Quaternion.Euler(0f, h.Yaw, 0f);
                for (var u = -0.5f; u <= 0.5f; u += 0.1f)
                    foreach (var v in new[] { -0.5f, 0.5f })
                        foreach (var p in new[] { new Vector3(u * h.Size.x, 0f, v * h.Size.y), new Vector3(v * h.Size.x, 0f, u * h.Size.y) })
                        {
                            var w = rot * p + new Vector3(h.Center.x, 0f, h.Center.y);
                            if (Physics.Raycast(new Vector3(w.x, 40f, w.z), Vector3.down, out var gh, 80f, terrainMask, QueryTriggerInteraction.Ignore))
                                lowest = Mathf.Min(lowest, gh.point.y);
                        }
                sb.AppendLine($"  {h.Lot.Name} outline: lowest ground {lowest:0.00}");
            }

            // The game's trees in and around the region, and whether the raised ground buries them
            sb.AppendLine().AppendLine("== The game's trees in the region area (base against the terrain)");
            var area = new Bounds(new Vector3(90f, 0f, 160f), new Vector3(200f, 60f, 170f));
            foreach (var lod in Object.FindObjectsOfType<LODGroup>())
            {
                var t = lod.transform;
                var n = t.name.ToLowerInvariant();
                if (!area.Contains(new Vector3(t.position.x, 0f, t.position.z)) || !(n.Contains("tree") || n.Contains("pine") || n.Contains("fir") || n.Contains("spruce")))
                    continue;
                var ground = Physics.Raycast(new Vector3(t.position.x, 60f, t.position.z), Vector3.down, out var th, 120f, terrainMask, QueryTriggerInteraction.Ignore) ? th.point.y : float.NaN;
                var lods = lod.GetLODs();
                sb.AppendLine($"  {PathOf(t)} at {V(t.position)} ground {ground:0.00} ({t.position.y - ground:0.00} m) lods {lods.Length} size {lod.size:0.0}");
            }
            foreach (var palm in MapPlus.World.Palms.Planted.Take(1))
                sb.AppendLine($"  first palm at {V(palm)}");

            ctx.WriteFile("seams.txt", sb.ToString());

            // A palm close up: is it drawn at 2.5, 8 and 25 m?
            if (MapPlus.World.Palms.Planted.Count > 0)
            {
                var p0 = MapPlus.World.Palms.Planted[MapPlus.World.Palms.Planted.Count / 2];
                foreach (var d in new[] { 2.5f, 8f, 25f })
                    yield return BayProbe.Shot(ctx, p0 + new Vector3(d, 1.7f, -d * 0.3f), p0 + Vector3.up * 3f, $"palm_at_{d:0.0}m");
            }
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
                (new Vector3(81f, 2.3f, 188.5f), new Vector3(81f, 2f, 200f), "estate_inside_hall"),
                (new Vector3(66f, 2.3f, 190f), new Vector3(66f, 2f, 200f), "estate_inside_west_wing"),
                (new Vector3(81f, 5.6f, 195f), new Vector3(70f, 5f, 195f), "estate_inside_upstairs"),
                (new Vector3(118f, 3f, 176f), new Vector3(119f, 1f, 190f), "house9_front"),
                (new Vector3(59f, 1.1f, 178.5f), new Vector3(67f, 0.4f, 182.5f), "estate_porch_west_end"),
                (new Vector3(75f, 0.9f, 177.5f), new Vector3(75f, 0.5f, 182f), "estate_porch_front"),
                (new Vector3(100f, 1.1f, 178.5f), new Vector3(96f, 0.4f, 183f), "estate_porch_east_end"),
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
