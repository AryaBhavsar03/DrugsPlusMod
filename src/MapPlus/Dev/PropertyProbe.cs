using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Tiles;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-props": how the game's properties and businesses are made (network object, spawn points, loading
    /// docks and their parking, grids, bounds, listing sign), how Ray sells them (his conversation), the laundering
    /// station, the Casino building, and when the network starts against MapPlus building the region. Writes
    /// properties.txt and props_*.png.
    /// </summary>
    internal static class PropertyProbe
    {
        /// <summary>Timing notes from the patches below (only while a self-test runs).</summary>
        internal static readonly List<string> Events = new();

        internal static void Note(string what)
        {
            if (!DevHarness.Active)
                return;
            var server = false;
            try { server = InstanceFinder.IsServer; } catch { }
            Events.Add($"{Time.realtimeSinceStartup:0.00}s frame {Time.frameCount} server {server}: {what}");
        }

        [HarmonyPatch(typeof(Property), nameof(Property.OnStartServer))]
        private static class StartServer
        {
            private static void Prefix(Property __instance) => Note($"OnStartServer {__instance.PropertyCode}");
        }

        [HarmonyPatch(typeof(PropertyManager), nameof(PropertyManager.LoadProperty))]
        private static class LoadProperty
        {
            private static void Prefix(PropertyData propertyData) => Note($"PropertyManager.LoadProperty {propertyData?.PropertyCode}");
        }

        [HarmonyPatch(typeof(BusinessManager), nameof(BusinessManager.LoadBusiness))]
        private static class LoadBusiness
        {
            private static void Prefix(BusinessData businessData) => Note($"BusinessManager.LoadBusiness {businessData?.PropertyCode}");
        }

        public static IEnumerator Run(HarnessContext ctx)
        {
            if (ctx.Suite.Contains("props2"))
            {
                var e = Run2(ctx);
                while (e.MoveNext())
                    yield return e.Current;
                yield break;
            }
            var sb = new StringBuilder();
            sb.AppendLine("Timing:");
            foreach (var e in Events)
                sb.AppendLine("  " + e);

            sb.AppendLine().AppendLine("Properties:");
            foreach (var p in Property.Properties)
                DumpProperty(sb, p);

            sb.AppendLine().AppendLine("Laundering stations:");
            foreach (var ls in Object.FindObjectsOfType<LaunderingStation>(true))
            {
                sb.AppendLine($"  {Path(ls.transform)} pos {V(ls.transform.position)} rot {ls.transform.eulerAngles.y:0} item {ls.ItemInstance?.ID} grid {ls.OwnerGrid?.name} parentProperty {ls.ParentProperty?.PropertyCode} footprint {ls.FootprintX}x{ls.FootprintY} interface {(ls.Interface != null ? Path(ls.Interface.transform) : "-")} netobj {Net(ls.gameObject)}");
                Tree(sb, ls.transform, 2, 2);
            }

            Realtor(sb);
            Casino(sb);
            ctx.WriteFile("properties.txt", sb.ToString());

            // Pictures: every loading dock from above and the side, the laundering stations, the Casino
            var n = 0;
            foreach (var p in Property.Properties)
            {
                if (p.LoadingDocks == null)
                    continue;
                foreach (var dock in p.LoadingDocks)
                {
                    if (dock == null)
                        continue;
                    var c = dock.transform.position;
                    yield return BayProbe.Shot(ctx, c + dock.transform.forward * -9f + Vector3.up * 7f + dock.transform.right * 4f, c, $"props_dock_{p.PropertyCode}_{n++}");
                }
            }
            foreach (var ls in Object.FindObjectsOfType<LaunderingStation>(true).Take(3))
            {
                var c = ls.transform.position + Vector3.up * 1f;
                yield return BayProbe.Shot(ctx, c + ls.transform.forward * 2.5f + Vector3.up * 1.2f, c, $"props_launder_{ls.ParentProperty?.PropertyCode}");
            }
            if (_casino != null)
            {
                var b = BoundsOf(_casino);
                if (b != null)
                {
                    var c = b.Value.center;
                    var r = b.Value.extents.magnitude;
                    yield return BayProbe.Shot(ctx, c + new Vector3(r, r * 0.8f, -r), c, "props_casino_a");
                    yield return BayProbe.Shot(ctx, c + new Vector3(-r, r * 0.8f, r), c, "props_casino_b");
                    yield return BayProbe.Shot(ctx, c + Vector3.up * 2f, c + Vector3.up * 1.5f + Vector3.forward * 5f, "props_casino_in_n");
                    yield return BayProbe.Shot(ctx, c + Vector3.up * 2f, c + Vector3.up * 1.5f + Vector3.back * 5f, "props_casino_in_s");
                }
            }
        }

        private static Transform _casino;

        /// <summary>
        /// "-Suite probe-props2": the Casino building (its parts, games, doors, a floor and ceiling map), the realtor's
        /// whiteboard and listing posters, and Hyland Medical's laundering office. Writes casino.txt and casino_*.png.
        /// </summary>
        private static IEnumerator Run2(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            // the Casino's insides switch on only with the player nearby
            Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Teleport(new Vector3(31f, 0.3f, 88f), true);
            yield return new WaitForSeconds(4f);
            var casino = GameObject.Find("Map/Hyland Point/Region_Downtown/Casino")?.transform;
            if (casino == null)
            {
                ctx.Check("casino.found", false, "no Casino");
                yield break;
            }
            sb.AppendLine($"Casino {Path(casino)} pos {V(casino.position)} rot {casino.eulerAngles.y:0} comps [{Comps(casino.gameObject)}]");
            foreach (var c in casino.GetComponents<Component>())
                if (c.GetIl2CppType().Name == "TimedAccessZone")
                    sb.AppendLine("  TimedAccessZone present");
            for (var i = 0; i < casino.childCount; i++)
            {
                var c = casino.GetChild(i);
                sb.AppendLine($"  - {c.name} local {V(c.localPosition)} world {V(c.position)} rot {c.eulerAngles.y:0} active {c.gameObject.activeSelf} [{Comps(c.gameObject)}] children {c.childCount} bounds {BoundsOf(c)}");
                for (var j = 0; j < c.childCount && j < 80; j++)
                {
                    var g = c.GetChild(j);
                    sb.AppendLine($"    - {g.name} world {V(g.position)} rot {g.eulerAngles.y:0} active {g.gameObject.activeSelf} [{Comps(g.gameObject)}] children {g.childCount} bounds {BoundsOf(g)}");
                }
            }

            sb.AppendLine().AppendLine("Games and interactions within 30 m:");
            var centre = new Vector3(17.5f, 1f, 90f);
            foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                var n = mb.GetIl2CppType().Name;
                if (!(n.Contains("Slot") || n.Contains("Blackjack") || n.Contains("RTB") || n.Contains("CasinoGame") || n.Contains("Door") || n.Contains("Cashier") || n.Contains("NPCEnterable") || n.Contains("TimedAccess")))
                    continue;
                if (Vector3.Distance(mb.transform.position, centre) > 30f)
                    continue;
                sb.AppendLine($"  {n} {Path(mb.transform)} pos {V(mb.transform.position)} rot {mb.transform.eulerAngles.y:0} active {mb.gameObject.activeInHierarchy}");
            }

            // Floor and ceiling map: from 1.2 m above the street, rays down and up every 0.5 m
            sb.AppendLine().AppendLine("Floor map (x 4..31, z 78..103, 0.5 m): floor height above y 0 in dm ('.' none, '#' wall at 1.2 m), ceiling in m");
            var mask = ~LayerMask.GetMask("Invisible", "Tile", "Ignore Raycast");
            for (var z = 103f; z >= 78f; z -= 0.5f)
            {
                var line = new StringBuilder($"{z,6:0.0} ");
                var ceil = new StringBuilder("   ");
                for (var x = 4f; x <= 31f; x += 0.5f)
                {
                    var p = new Vector3(x, 1.2f, z);
                    if (Physics.CheckSphere(p, 0.2f, mask, QueryTriggerInteraction.Ignore))
                    {
                        line.Append('#');
                        ceil.Append('#');
                        continue;
                    }
                    line.Append(Physics.Raycast(p, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore) ? Digit(hit.point.y * 10f) : '.');
                    ceil.Append(Physics.Raycast(p, Vector3.up, out var up, 20f, mask, QueryTriggerInteraction.Ignore) ? Digit(up.point.y) : '^');
                }
                sb.AppendLine(line.ToString() + ceil);
            }

            // The realtor's whiteboards and listing posters
            sb.AppendLine().AppendLine("Listing posters:");
            foreach (var p in Property.Properties)
            {
                if (p.ListingPoster == null)
                    continue;
                var lp = p.ListingPoster;
                sb.AppendLine($"  {p.PropertyCode}: {Path(lp)} pos {V(lp.position)} rot {lp.eulerAngles} scale {lp.lossyScale} active {lp.gameObject.activeSelf} [{Comps(lp.gameObject)}]");
                Tree(sb, lp, 3, 2);
            }
            var board = Property.Properties.ToArray().FirstOrDefault(p => p.ListingPoster != null)?.ListingPoster?.parent;
            if (board != null)
            {
                sb.AppendLine($"  board {Path(board)} pos {V(board.position)} rot {board.eulerAngles.y:0}");
                Tree(sb, board.parent != null ? board.parent : board, 2, 1);
            }

            // Hyland Medical's office
            var hm = GameObject.Find("@Businesses/Hyland Medical/Player Office");
            if (hm != null)
            {
                sb.AppendLine().AppendLine($"Hyland Medical office {Path(hm.transform)} pos {V(hm.transform.position)} bounds {BoundsOf(hm.transform)}");
                Tree(sb, hm.transform, 2, 2);
            }
            ctx.WriteFile("casino.txt", sb.ToString());

            // Pictures: outside from the four sides, inside from the middle, the whiteboard, Hyland Medical's office
            var cb = BoundsOf(casino.Find("casino") ?? casino) ?? new Bounds(new Vector3(17.3f, 4.3f, 90f), new Vector3(20f, 8.7f, 16f));
            var cc = cb.center;
            yield return BayProbe.Shot(ctx, cc + new Vector3(24f, 6f, -8f), cc, "casino_out_east");
            yield return BayProbe.Shot(ctx, cc + new Vector3(-24f, 8f, 6f), cc, "casino_out_west");
            yield return BayProbe.Shot(ctx, cc + new Vector3(4f, 30f, -2f), cc, "casino_top");
            var inside = new Vector3(cc.x, 1.7f, cc.z);
            foreach (var (dir, name) in new[] { (Vector3.forward, "n"), (Vector3.back, "s"), (Vector3.left, "w"), (Vector3.right, "e") })
                yield return BayProbe.Shot(ctx, inside - dir * 2f, inside + dir * 6f, $"casino_in_{name}");
            if (board != null)
                yield return BayProbe.Shot(ctx, board.position + board.forward * -3f + Vector3.up * 0.3f, board.position, "casino_whiteboard");
            if (hm != null)
            {
                var hb = BoundsOf(hm.transform);
                if (hb != null)
                    yield return BayProbe.Shot(ctx, hb.Value.center + Vector3.up * 0.4f + new Vector3(-1.5f, 0f, -1.5f), new Vector3(103.25f, 1.1f, 67.75f), "casino_hm_office");
            }
        }

        private static char Digit(float v)
        {
            var i = (int)Math.Round(v);
            if (i < 0)
                return '-';
            return i < 10 ? (char)('0' + i) : i < 36 ? (char)('a' + i - 10) : '+';
        }

        private static void DumpProperty(StringBuilder sb, Property p)
        {
            sb.AppendLine();
            sb.AppendLine($"== '{p.PropertyName}' code {p.PropertyCode} {p.GetIl2CppType().Name} price {p.Price} owned {p.IsOwned} ownedByDefault {p.OwnedByDefault} var '{p.IsOwnedVariable}' employees {p.EmployeeCapacity} defaultRot {p.DefaultRotation} demo {p.AvailableInDemo} canBuy {Try(() => p.CanBePurchased().ToString())}");
            sb.AppendLine($"   go {Path(p.transform)} pos {V(p.transform.position)} rot {p.transform.eulerAngles.y:0} active {p.gameObject.activeInHierarchy} comps [{Comps(p.gameObject)}] net {Net(p.gameObject)}");
            sb.AppendLine($"   culling {p.ContentCullingEnabled} minDist {p.MinimumCullingDistance} cullObjects {p.ObjectsToCull?.Length} [{(p.ObjectsToCull == null ? "" : string.Join(", ", p.ObjectsToCull.Select(o => o != null ? o.name : "null")))}]");
            sb.AppendLine($"   SpawnPoint {T(p.SpawnPoint)} Interior {T(p.InteriorSpawnPoint)} NPCSpawn {T(p.NPCSpawnPoint)} ListingPoster {T(p.ListingPoster)}");
            sb.AppendLine($"   ForSaleSign {(p.ForSaleSign != null ? Path(p.ForSaleSign.transform) + " " + V(p.ForSaleSign.transform.position) + " active " + p.ForSaleSign.activeSelf + " [" + Comps(p.ForSaleSign) + "]" : "-")}");
            sb.AppendLine($"   BoundingBox {(p.BoundingBox != null ? Path(p.BoundingBox.transform) + " " + V(p.BoundingBox.transform.position) + " scale " + p.BoundingBox.transform.lossyScale + " [" + Comps(p.BoundingBox) + "]" : "-")}");
            if (p.propertyBoundsColliders != null)
                foreach (var bc in p.propertyBoundsColliders)
                    sb.AppendLine($"     boundsCollider {(bc != null ? Path(bc.transform) + " center " + bc.center + " size " + bc.size + " pos " + V(bc.transform.position) + " rot " + bc.transform.eulerAngles.y.ToString("0") + " trigger " + bc.isTrigger + " layer " + LayerMask.LayerToName(bc.gameObject.layer) : "null")}");
            sb.AppendLine($"   PoI {(p.PoI != null ? Path(p.PoI.transform) + " '" + p.PoI.MainText + "' " + p.PoI.GetIl2CppType().Name : "-")} Disposal {(p.DisposalArea != null ? Path(p.DisposalArea.transform) : "-")} Container {(p.Container != null ? Path(p.Container.transform) : "-")} WorldspaceUI {(p.WorldspaceUIContainer != null ? Path(p.WorldspaceUIContainer) : "-")}");
            sb.AppendLine($"   switches {p.Switches?.Count} toggleables {p.Toggleables?.Count} buildables {p.BuildableItems?.Count} configurables {p.Configurables?.Count} employeesNow {p.Employees?.Count}");
            if (p.EmployeeIdlePoints != null)
                sb.AppendLine($"   idlePoints {p.EmployeeIdlePoints.Length}: {string.Join(" ", p.EmployeeIdlePoints.Take(4).Select(t => t != null ? V(t.position) : "null"))}");
            if (p.LoadingDocks != null)
                foreach (var d in p.LoadingDocks)
                    DumpDock(sb, d);
            if (p.Grids != null)
                foreach (var g in p.Grids)
                {
                    if (g == null)
                        continue;
                    sb.AppendLine($"   grid {Path(g.transform)} guid {g._guid} pos {V(g.transform.position)} rot {g.transform.eulerAngles} tileSize {Il2CppScheduleOne.Tiles.Grid.TileSize} tiles {g.Tiles?.Count} size {g.Width}x{g.Height} container {(g.Container != null ? g.Container.name : "-")} comps [{Comps(g.gameObject)}]");
                    var first = g.Tiles != null && g.Tiles.Count > 0 ? g.Tiles[0] : null;
                    if (first != null)
                        sb.AppendLine($"      tile0 {Path(first.transform)} pos {V(first.transform.position)} comps [{Comps(first.gameObject)}] children {first.transform.childCount} layer {LayerMask.LayerToName(first.gameObject.layer)}");
                    foreach (var c in first != null ? first.GetComponentsInChildren<Collider>(true) : new Collider[0])
                        sb.AppendLine($"        collider {c.GetIl2CppType().Name} {c.name} bounds {c.bounds} trigger {c.isTrigger} layer {LayerMask.LayerToName(c.gameObject.layer)}");
                }
            if (p is Business b)
                sb.AppendLine($"   business: launderCapacity {b.LaunderCapacity} operations {b.LaunderingOperations?.Count}");
            if (p.BuildableItems != null)
                foreach (var item in p.BuildableItems)
                    sb.AppendLine($"   buildable {item.GetIl2CppType().Name} {item.name} item {item.ItemInstance?.ID} pos {V(item.transform.position)}");
            sb.AppendLine("   tree:");
            Tree(sb, p.transform, 2, 3);
        }

        private static void DumpDock(StringBuilder sb, LoadingDock d)
        {
            if (d == null)
            {
                sb.AppendLine("   dock null");
                return;
            }
            sb.AppendLine($"   dock {Path(d.transform)} '{d.Name}' guid {d.BakedGUID} pos {V(d.transform.position)} rot {d.transform.eulerAngles.y:0} parent {d.ParentProperty?.PropertyCode} comps [{Comps(d.gameObject)}] uiPoint {T(d.uiPoint)} linkOrigin {T(d.LinkOrigin)}");
            if (d.accessPoints != null)
                sb.AppendLine($"     access {string.Join(" ", d.accessPoints.Select(a => a != null ? V(a.position) : "null"))}");
            if (d.OutlineRenderers != null)
                sb.AppendLine($"     outline {string.Join(", ", d.OutlineRenderers.Select(r => r != null ? r.name : "null"))}");
            var vd = d.VehicleDetector;
            if (vd != null)
            {
                sb.AppendLine($"     detector {Path(vd.transform)} colliders {vd.detectionColliders?.Length}");
                foreach (var c in vd.GetComponentsInChildren<Collider>(true))
                    sb.AppendLine($"       {c.GetIl2CppType().Name} {c.name} bounds {c.bounds} trigger {c.isTrigger} layer {LayerMask.LayerToName(c.gameObject.layer)}");
            }
            var lot = d.Parking;
            if (lot != null)
            {
                sb.AppendLine($"     parking {Path(lot.transform)} guid {lot.BakedGUID} entry {T(lot.EntryPoint)} exit {T(lot.ExitPoint)} useExit {lot.UseExitPoint} hidden {T(lot.HiddenVehicleAccessPoint)} spots {lot.ParkingSpots?.Count}");
                if (lot.ParkingSpots != null)
                    foreach (var s in lot.ParkingSpots)
                        sb.AppendLine($"       spot {Path(s.transform)} pos {V(s.transform.position)} rot {s.transform.eulerAngles.y:0} align {s.Alignment} alignPoint {T(s.AlignmentPoint)}");
            }
            Tree(sb, d.transform, 3, 3);
        }

        private static void Realtor(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("Realtor:");
            var ray = Object.FindObjectOfType<Il2CppScheduleOne.NPCs.CharacterClasses.Ray>(true);
            if (ray == null)
            {
                sb.AppendLine("  no Ray");
                return;
            }
            sb.AppendLine($"  Ray {Path(ray.transform)} id {ray.ID} pos {V(ray.transform.position)}");
            foreach (var h in ray.GetComponentsInChildren<DialogueHandler>(true))
            {
                sb.AppendLine($"  handler {h.GetIl2CppType().Name} on {h.name} containers {h.dialogueContainers?.Count}");
                if (h.dialogueContainers != null)
                    foreach (var conv in h.dialogueContainers)
                        DumpConversation(sb, conv);
            }
            foreach (var c in Resources.FindObjectsOfTypeAll<Conversation>())
                if (c.name.ToLowerInvariant().Contains("estate") || c.name.ToLowerInvariant().Contains("ray") || c.name.ToLowerInvariant().Contains("property") || c.name.ToLowerInvariant().Contains("real"))
                    DumpConversation(sb, c);

            var office = GameObject.Find("Map/Container/RE Office");
            sb.AppendLine($"  RE Office {(office != null ? V(office.transform.position) : "not found")}");
            if (office != null)
                foreach (var t in office.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("PropertyListing") || t.name.StartsWith("Whiteboard"))
                    {
                        sb.AppendLine($"    {Path(t)} pos {V(t.position)} rot {t.eulerAngles.y:0} scale {t.lossyScale} comps [{Comps(t.gameObject)}]");
                        if (t.name.StartsWith("PropertyListing"))
                            Tree(sb, t, 6, 2);
                    }
        }

        private static readonly HashSet<string> Dumped = new();

        private static void DumpConversation(StringBuilder sb, Conversation c)
        {
            if (c == null || !Dumped.Add(c.name))
                return;
            sb.AppendLine($"  conversation '{c.name}' nodes {c.DialogueNodeData?.Count} branches {c.BranchNodeData?.Count} links {c.NodeLinks?.Count}");
            if (c.DialogueNodeData != null)
                foreach (var node in c.DialogueNodeData)
                {
                    sb.AppendLine($"    node {node.Guid} label '{node.DialogueNodeLabel}' text '{Short(node.DialogueText)}'");
                    if (node.choices != null)
                        foreach (var ch in node.choices)
                        {
                            var link = c.GetLink(ch.Guid);
                            sb.AppendLine($"      choice {ch.Guid} label '{ch.ChoiceLabel}' text '{Short(ch.ChoiceText)}' -> {(link != null ? link.TargetNodeGuid : "-")}");
                        }
                }
            if (c.BranchNodeData != null)
                foreach (var b in c.BranchNodeData)
                    sb.AppendLine($"    branch {b.Guid} label '{b.BranchLabel}'");
        }

        private static void Casino(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("Casino (GameObjects named casino, top levels):");
            var seen = new HashSet<string>();
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (!t.name.ToLowerInvariant().Contains("casino"))
                    continue;
                var path = Path(t);
                if (!seen.Add(path))
                    continue;
                sb.AppendLine($"  {path} pos {V(t.position)} rot {t.eulerAngles.y:0} active {t.gameObject.activeInHierarchy} comps [{Comps(t.gameObject)}] bounds {BoundsOf(t)}");
                if (_casino == null || Path(t).Length < Path(_casino).Length)
                    _casino = t;
            }
            if (_casino != null)
            {
                sb.AppendLine($"  chosen {Path(_casino)}; region {Map.Instance.GetRegionFromPosition(_casino.position)}");
                Tree(sb, _casino, 2, 3);
                foreach (var b in Object.FindObjectsOfType<NPCEnterableBuilding>(true))
                    if (Vector3.Distance(b.transform.position, _casino.position) < 40f)
                        sb.AppendLine($"  building '{b.BuildingName}' {Path(b.transform)} doors {b.Doors?.Length}");
            }
        }

        private static void Tree(StringBuilder sb, Transform t, int indent, int depth)
        {
            if (depth < 0)
                return;
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                sb.AppendLine($"{new string(' ', indent * 2)}- {c.name} local {V(c.localPosition)} rot {c.localEulerAngles.y:0} scale {c.localScale} active {c.gameObject.activeSelf} [{Comps(c.gameObject)}] children {c.childCount}");
                if (c.childCount < 40)
                    Tree(sb, c, indent + 1, depth - 1);
            }
        }

        private static string Net(GameObject go)
        {
            var no = go.GetComponentInParent<NetworkObject>(true);
            if (no == null)
                return "none";
            return $"{no.name} sceneId {no.SceneId} objectId {no.ObjectId} prefabId {no.PrefabId} spawned {no.IsSpawned} sceneObj {no.IsSceneObject}";
        }

        private static string Try(Func<string> f)
        {
            try { return f(); } catch (Exception e) { return e.GetType().Name; }
        }

        private static string Short(string s) => s == null ? "" : (s.Length > 70 ? s.Substring(0, 70) + "..." : s).Replace("\n", " ");

        private static Bounds? BoundsOf(Transform t)
        {
            Bounds? b = null;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (b == null)
                    b = r.bounds;
                else
                {
                    var bb = b.Value;
                    bb.Encapsulate(r.bounds);
                    b = bb;
                }
            }
            return b;
        }

        private static string T(Transform t) => t != null ? $"{t.name}{V(t.position)} rot {t.eulerAngles.y:0}" : "-";

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Comps(GameObject go) =>
            string.Join(",", go.GetComponents<Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform"));

        private static string V(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";
    }
}
