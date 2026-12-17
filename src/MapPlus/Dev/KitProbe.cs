using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Money;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-kit": what the game has to build a beach town from: road pieces, houses, the gas stations and
    /// hardware stores, ATMs, parking lots, loading docks and small props. Writes kit.txt and kit_*.png.
    /// </summary>
    internal static class KitProbe
    {
        private static readonly string[] PropWords =
        {
            "bench", "umbrella", "parasol", "chair", "table", "rock", "boulder", "stone", "log", "barrel", "crate", "lamp",
            "bin", "trash", "dumpster", "sign", "flag", "boat", "kayak", "canoe", "cooler", "buoy", "fence", "bush", "shrub",
            "tree", "flower", "plant", "hedge", "pallet", "truck", "van", "dock", "bollard", "bumper", "shutter", "garage",
            "pump", "canopy", "shelf", "shelves", "rack", "counter", "register", "fridge", "freezer", "pier", "rope", "towel",
            "surf", "grill", "bbq", "mailbox", "hydrant", "cone", "awning", "porch", "deck", "rail", "column", "pillar",
            "chimney", "car", "bike", "tire", "hose", "ladder", "post", "lantern", "light", "pot", "vase", "picnic", "sand",
        };

        /// <summary>"-Suite probe-kit2": the gas station and hardware store insides, house material properties, Uptown cliff rocks.</summary>
        public static IEnumerator Run2(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var path in new[] { "Map/Hyland Point/Region_Downtown/Gas Station/gas station", "Map/Hyland Point/Region_Downtown/HardwardStore" })
            {
                var go = GameObject.Find(path);
                sb.AppendLine($"-- {path} {(go == null ? "not found" : $"rotY {go.transform.eulerAngles.y:0} pos {V(go.transform.position)}")}");
                if (go != null)
                    Node(sb, go.transform, 0, 3);
            }
            yield return null;
            sb.AppendLine().AppendLine("== Materials");
            var wanted = new HashSet<string> { "Walls1", "Walls2", "Walls3", "Walls3 Blue", "Roofs1", "Roofs1 Black", "Miscellaneous_E", "Doors", "Planks_A", "Roof_A_Blue", "Wood_Shutters", "Bricks_Blue1", "Roof_Line_A", "Wood1", "Roofs1", "wood planks medium brown mat", "Terrain_Sand" };
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || !wanted.Remove(m.name))
                    continue;
                var shader = m.shader;
                var props = new List<string>();
                for (var i = 0; shader != null && i < shader.GetPropertyCount(); i++)
                {
                    var n = shader.GetPropertyName(i);
                    var type = shader.GetPropertyType(i);
                    var value = type switch
                    {
                        UnityEngine.Rendering.ShaderPropertyType.Color => m.GetColor(n).ToString(),
                        UnityEngine.Rendering.ShaderPropertyType.Texture => (m.GetTexture(n)?.name ?? "-") + " " + m.GetTextureScale(n),
                        UnityEngine.Rendering.ShaderPropertyType.Float or UnityEngine.Rendering.ShaderPropertyType.Range => m.GetFloat(n).ToString("0.##"),
                        _ => "",
                    };
                    if (type != UnityEngine.Rendering.ShaderPropertyType.Texture || value[0] != '-')
                        props.Add($"{n}={value}");
                }
                sb.AppendLine($"  {m.name} [{shader?.name}] {string.Join("; ", props.Take(30))}");
            }
            yield return null;
            sb.AppendLine().AppendLine("== Renderers above y -1 in x 40..160, z 105..145 (Uptown north shore)");
            var area = new Bounds(new Vector3(100f, 0f, 125f), new Vector3(120f, 40f, 40f));
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                var b = r.bounds;
                if (!r.enabled || !b.Intersects(area) || b.max.y < -1f || b.size.magnitude > 80f)
                    continue;
                if (b.center.z < 105f)
                    continue;
                sb.AppendLine($"  {PathOf(r.transform)} bounds {V(b.min)}..{V(b.max)}{(r.isPartOfStaticBatch ? " S" : "")}");
            }
            ctx.WriteFile("kit2.txt", sb.ToString());
        }

        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            Roads(sb);
            yield return null;
            Houses(sb);
            yield return null;
            Stores(sb);
            yield return null;
            Atms(sb);
            Parking(sb);
            yield return null;
            Props(sb);
            ctx.WriteFile("kit.txt", sb.ToString());

            var shots = new List<(string Name, string Path)>
            {
                ("gas_central", "Map/Hyland Point/Region_Downtown/Gas Station"),
                ("gas_west", "Map/Hyland Point/Region_Westville/Slums Gas Station"),
                ("suburbia_thompson", "Map/Hyland Point/Region_Suburbia/Thompson house"),
                ("suburbia_kennedy", "Map/Hyland Point/Region_Suburbia/Kennedy House"),
                ("suburbia_carl", "Map/Hyland Point/Region_Suburbia/Carl's House"),
                ("suburbia_wei", "Map/Hyland Point/Region_Suburbia/Wei's Cabin"),
                ("westville_webster", "Map/Hyland Point/Region_Westville/Webster House"),
                ("westville_george", "Map/Hyland Point/Region_Westville/George and Molly's House"),
                ("westville_sherman", "Map/Hyland Point/Region_Westville/Sherman House"),
                ("westville_mick", "Map/Hyland Point/Region_Westville/Mick's house"),
                ("westville_charles", "Map/Hyland Point/Region_Westville/Charles' House"),
                ("westville_kyle", "Map/Hyland Point/Region_Westville/Kyle and Austin's House"),
            };
            foreach (var hw in Object.FindObjectsOfType<Transform>().Where(t => t.name.Contains("ardware store") || t.name.StartsWith("Hank")).Take(4))
                shots.Add(("store_" + Regex.Replace(hw.name.ToLowerInvariant(), "[^a-z0-9]+", "_"), PathOf(hw)));
            foreach (var bend in Object.FindObjectsOfType<Transform>().Where(t => t.name.StartsWith("Road bend") || t.name.StartsWith("45 Wedge")).Take(3))
                shots.Add(("road_" + Regex.Replace(bend.name.ToLowerInvariant(), "[^a-z0-9]+", "_"), PathOf(bend)));
            var atm = Object.FindObjectOfType<ATM>();
            if (atm != null)
                shots.Add(("atm", PathOf(atm.transform)));
            foreach (var (name, path) in shots)
            {
                var go = GameObject.Find(path);
                if (go == null)
                    continue;
                var b = BoundsOf(go.transform, out _);
                var size = Mathf.Max(b.size.x, b.size.z, 6f);
                if (size > 60f)
                    size = 30f;
                var center = size == 30f ? go.transform.position + Vector3.up * 3f : b.center;
                var dist = size * 0.9f + 4f;
                yield return BayProbe.Shot(ctx, center + new Vector3(-dist * 0.7f, dist * 0.45f, -dist * 0.7f), center, $"kit_{name}");
                yield return BayProbe.Shot(ctx, center + new Vector3(dist * 0.7f, dist * 0.45f, dist * 0.7f), center, $"kit_{name}_back");
            }
        }

        private static void Roads(StringBuilder sb)
        {
            sb.AppendLine("== Road pieces (Map/Hyland Point/Roads)");
            var roads = GameObject.Find("Map/Hyland Point/Roads");
            if (roads == null)
                return;
            var groups = Enumerable.Range(0, roads.transform.childCount).Select(i => roads.transform.GetChild(i)).GroupBy(t => Base(t.name));
            foreach (var g in groups.OrderByDescending(g => g.Count()))
            {
                var t = g.First();
                var b = BoundsOf(t, out var count);
                var r = t.GetComponentInChildren<Renderer>(true);
                sb.AppendLine($"  {g.Key} x{g.Count()} (active {g.Count(x => x.gameObject.activeInHierarchy)}) sample {V(t.position)} rotY {t.eulerAngles.y:0} scale {V(t.localScale)} bounds {V(b.center)} size {V(b.size)} renderers {count} static {r?.isPartOfStaticBatch} children [{string.Join(", ", Enumerable.Range(0, t.childCount).Select(i => t.GetChild(i).name))}]");
                foreach (var x in g.Skip(1).Take(3))
                    sb.AppendLine($"      also {V(x.position)} rotY {x.eulerAngles.y:0}");
            }
        }

        private static void Houses(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("== Houses (NPCEnterableBuildings in Suburbia, Westville, Uptown)");
            foreach (var building in Object.FindObjectsOfType<NPCEnterableBuilding>())
            {
                var path = PathOf(building.transform);
                if (!path.Contains("Region_Suburbia") && !path.Contains("Region_Westville") && !path.Contains("Mayor") && !path.Contains("mansion"))
                    continue;
                sb.AppendLine($"-- '{building.BuildingName}' {path} rotY {building.transform.eulerAngles.y:0}");
                Node(sb, building.transform, 0, 3);
                foreach (var door in building.GetComponentsInChildren<Component>(true).Where(c => c.GetIl2CppType().Name.Contains("Door")))
                    sb.AppendLine($"     door {door.GetIl2CppType().Name} at {V(door.transform.position)} rotY {door.transform.eulerAngles.y:0} {Rel(building.transform, door.transform)}");
            }
        }

        private static void Stores(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("== Stores");
            var paths = new List<string> { "Map/Hyland Point/Region_Downtown/Gas Station", "Map/Hyland Point/Region_Westville/Slums Gas Station" };
            paths.AddRange(Object.FindObjectsOfType<Transform>().Where(t => t.name.Contains("ardware store") || t.name.StartsWith("Hank") || t.name.Contains("Hardware Store")).Select(t => PathOf(t)).Distinct().Take(6));
            foreach (var path in paths)
            {
                var go = GameObject.Find(path);
                if (go == null)
                {
                    sb.AppendLine($"-- {path}: not found");
                    continue;
                }
                sb.AppendLine($"-- {path} rotY {go.transform.eulerAngles.y:0}");
                Node(sb, go.transform, 0, 3);
            }
        }

        private static void Atms(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("== ATMs");
            foreach (var atm in Object.FindObjectsOfType<ATM>().Take(3))
            {
                sb.AppendLine($"-- {PathOf(atm.transform)} guid {atm.BakedGUID} limit {ATM.DepositLimitEnabled}/{ATM.WeeklyDepositLimit}");
                NodeComps(sb, atm.transform, 0, 4);
                var no = atm.GetComponent<Il2CppFishNet.Object.NetworkObject>();
                if (no != null)
                    sb.AppendLine($"   NetworkObject prefabId {no.PrefabId} sceneId {no.SceneId} isSceneObject {no.IsSceneObject} spawnable {no.SpawnableCollectionId}");
            }
        }

        private static void Parking(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("== Parking lots and loading docks");
            foreach (var lot in Object.FindObjectsOfType<ParkingLot>().Take(12))
                sb.AppendLine($"  ParkingLot {PathOf(lot.transform)} spots {lot.ParkingSpots?.Count} entry {V(lot.EntryPoint ? lot.EntryPoint.position : Vector3.zero)}");
            foreach (var dock in Object.FindObjectsOfType<LoadingDock>().Take(6))
            {
                sb.AppendLine($"  LoadingDock {PathOf(dock.transform)}");
                NodeComps(sb, dock.transform, 1, 3);
            }
        }

        private static void Props(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("== Props by name (base name, count, sample, size, static, renderers)");
            var seen = new Dictionary<string, (int Count, Transform Sample)>();
            foreach (var t in Object.FindObjectsOfType<Transform>())
            {
                if (!t.gameObject.activeInHierarchy || t.GetComponent<Renderer>() == null && t.childCount == 0)
                    continue;
                var name = Base(t.name);
                var lower = name.ToLowerInvariant();
                if (!PropWords.Any(lower.Contains) || lower.Contains("lod") || lower.Contains("collider"))
                    continue;
                // count only the outermost object of a matching name chain
                if (t.parent != null && Base(t.parent.name) == name)
                    continue;
                seen[name] = seen.TryGetValue(name, out var e) ? (e.Count + 1, e.Sample) : (1, t);
            }
            foreach (var (name, (count, sample)) in seen.OrderBy(kv => kv.Key))
            {
                var b = BoundsOf(sample, out var renderers);
                if (renderers == 0 || b.size.magnitude > 45f)
                    continue;
                var r = sample.GetComponentInChildren<Renderer>(true);
                var mats = r == null ? "" : string.Join("|", r.sharedMaterials.Where(m => m != null).Select(m => m.name).Distinct().Take(4));
                var net = sample.GetComponentInParent<Il2CppFishNet.Object.NetworkObject>() != null ? " NET" : "";
                sb.AppendLine($"  {name} x{count} size {V(b.size)} static {r?.isPartOfStaticBatch} r{renderers}{net} mats [{mats}] at {PathOf(sample)}");
            }
        }

        // ------------------------------------------------------------------------------------------ helpers

        private static void Node(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            var b = BoundsOf(t, out var count);
            var r = t.GetComponent<Renderer>();
            var mats = r == null ? "" : " mats [" + string.Join("|", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) + "]";
            sb.AppendLine($"{new string(' ', 3 + depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} local {V(t.localPosition)} rotY {t.localEulerAngles.y:0} size {V(b.size)} at {V(b.center)} r{count}{(r != null && r.isPartOfStaticBatch ? " S" : "")}{mats}");
            if (depth >= maxDepth)
                return;
            var shown = Math.Min(t.childCount, 40);
            for (var i = 0; i < shown; i++)
                Node(sb, t.GetChild(i), depth + 1, maxDepth);
            if (t.childCount > shown)
                sb.AppendLine($"{new string(' ', 5 + depth * 2)}... {t.childCount - shown} more: {string.Join(", ", Enumerable.Range(shown, t.childCount - shown).Select(i => Base(t.GetChild(i).name)).Distinct().Take(20))}");
        }

        private static void NodeComps(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            var comps = string.Join(",", t.GetComponents<Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform" && n != "RectTransform"));
            sb.AppendLine($"{new string(' ', 3 + depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} local {V(t.localPosition)} [{comps}]");
            if (depth >= maxDepth)
                return;
            for (var i = 0; i < Math.Min(t.childCount, 30); i++)
                NodeComps(sb, t.GetChild(i), depth + 1, maxDepth);
        }

        private static Bounds BoundsOf(Transform t, out int count)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            count = renderers.Length;
            if (count == 0)
                return new Bounds(t.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers)
                b.Encapsulate(r.bounds);
            return b;
        }

        private static string Base(string name) => Regex.Replace(name, @"\s*\(\d+\)$", "");

        private static string V(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Rel(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
