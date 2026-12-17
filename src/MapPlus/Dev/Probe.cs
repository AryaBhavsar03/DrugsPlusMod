using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppScheduleOne.UI.Phone.Map;
using Il2CppScheduleOne.UI.Relations;
using Il2CppScheduleOne.UI.Shop;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe": read-only dumps of the game's world and map that the new region is designed against
    /// (map art and world-to-map mapping, regions, buildings, NPCs, navmesh, the contacts app, materials).
    /// "probe-map+nav" etc. run only those sections. Nothing is saved; output goes to test-output.
    /// </summary>
    internal static class Probe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            bool Wants(string section) => ctx.Suite == "probe" || ctx.Suite.Substring(6).Split('+').Contains(section);
            if (Wants("map")) yield return Step(ctx, "map", MapSection(ctx));
            if (Wants("regions")) yield return Step(ctx, "regions", Regions(ctx));
            if (Wants("world")) yield return Step(ctx, "world", World(ctx));
            if (Wants("buildings")) yield return Step(ctx, "buildings", Buildings(ctx));
            if (Wants("npcs")) yield return Step(ctx, "npcs", Npcs(ctx));
            if (Wants("nav")) yield return Step(ctx, "nav", Nav(ctx));
            if (Wants("contacts")) yield return Step(ctx, "contacts", Contacts(ctx));
            if (Wants("materials")) yield return Step(ctx, "materials", Materials(ctx));
            if (Wants("shots")) yield return Step(ctx, "shots", Shots(ctx));
            if (ctx.Suite.Contains("bay")) yield return Step(ctx, "bay", BayProbe.Run(ctx));
            if (ctx.Suite.Contains("terrainedit")) yield return Step(ctx, "terrainedit", TerrainEditProbe.Run(ctx));
            if (ctx.Suite.Contains("parts")) yield return Step(ctx, "parts", PartsProbe.Run(ctx));
            if (ctx.Suite.Contains("land")) yield return Step(ctx, "land", LandProbe.Run(ctx));
            if (ctx.Suite.Contains("avatars")) yield return Step(ctx, "avatars", AvatarProbe.Run(ctx));
            if (ctx.Suite.Contains("portraits")) yield return Step(ctx, "portraits", PortraitProbe.Run(ctx));
            if (ctx.Suite.Contains("seams")) yield return Step(ctx, "seams", SeamProbe.Run(ctx));
            if (ctx.Suite.Contains("contacts2")) yield return Step(ctx, "contacts2", ContactsProbe.Run(ctx));
            if (ctx.Suite.Contains("props")) yield return Step(ctx, "props", PropertyProbe.Run(ctx));
            if (ctx.Suite.Contains("kit2")) yield return Step(ctx, "kit2", KitProbe.Run2(ctx));
            else if (ctx.Suite.Contains("kit")) yield return Step(ctx, "kit", KitProbe.Run(ctx));
        }

        /// <summary>Runs a probe section; an exception ends only that section and is recorded.</summary>
        private static IEnumerator Step(HarnessContext ctx, string name, IEnumerator body)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext())
                        break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    ctx.Check($"probe.{name}", false, $"{e.GetType().Name}: {e.Message}");
                    ctx.WriteFile($"probe_{name}_error.txt", e.ToString());
                    yield break;
                }
                yield return current;
            }
            ctx.Check($"probe.{name}", true, "done");
        }

        // ------------------------------------------------------------------------------------------ map

        private static IEnumerator MapSection(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var mpu = MapPositionUtility.Instance;
            sb.AppendLine($"MapPositionUtility: origin {V(mpu.OriginPoint.position)} edge {V(mpu.EdgePoint.position)} dimensions {mpu.MapDimensions} conversionFactor {mpu.conversionFactor}");
            foreach (var probe in new[] { Vector3.zero, new Vector3(100, 0, 0), new Vector3(0, 0, 100), mpu.OriginPoint.position, mpu.EdgePoint.position })
                sb.AppendLine($"  GetMapPosition{V(probe)} = {mpu.GetMapPosition(probe)}");

            var app = MapApp.Instance;
            sb.AppendLine($"MapApp: KeyMoveSpeed {MapApp.KeyMoveSpeed} LabelScroll {app.LabelScrollMin}..{app.LabelScrollMax}");
            sb.AppendLine($"  ContentRect {Rt(app.ContentRect)} scale {app.ContentRect.localScale}");
            sb.AppendLine($"  PoIContainer {Rt(app.PoIContainer)}");
            sb.AppendLine($"  BackgroundImage {Rt(app.BackgroundImage.rectTransform)} sprite {app.BackgroundImage.sprite?.name} type {app.BackgroundImage.type} color {app.BackgroundImage.color}");
            var main = app.MainMapSprite;
            sb.AppendLine($"  MainMapSprite {main.name} tex {main.texture.name} {main.texture.width}x{main.texture.height} rect {main.rect} ppu {main.pixelsPerUnit} pivot {main.pivot} format {main.texture.format} readable {main.texture.isReadable} filter {main.texture.filterMode}");
            ctx.SaveSprite(main, "map_main");
            if (app.TutorialMapSprite != null)
                sb.AppendLine($"  TutorialMapSprite {app.TutorialMapSprite.name} {app.TutorialMapSprite.texture.width}x{app.TutorialMapSprite.texture.height}");
            sb.AppendLine($"  ContentRect children:");
            for (var i = 0; i < app.ContentRect.childCount; i++)
            {
                var child = app.ContentRect.GetChild(i).Cast<RectTransform>();
                sb.AppendLine($"    {child.name} {Rt(child)} comps [{Comps(child.gameObject)}]");
            }

            sb.AppendLine("  LabelGroup:");
            DumpUi(sb, app.LabelGroup.transform, 2, 3);

            // Every POI: world position, map position, UI position (ground truth for the world->map mapping)
            sb.AppendLine().AppendLine("POIs:");
            foreach (var poi in Object.FindObjectsOfType<POI>(true))
            {
                var ui = poi.UI;
                sb.AppendLine($"  {poi.GetIl2CppType().Name} '{poi.MainText}' go '{poi.name}' world {V(poi.transform.position)} map {mpu.GetMapPosition(poi.transform.position)} ui {(ui != null ? ui.anchoredPosition.ToString() : "-")} parent {(ui != null && ui.parent != null ? ui.parent.name : "-")} prefab {poi.UIPrefab?.name} vis {poi.MainTextVisibility} rotate {poi.Rotate}");
            }

            sb.AppendLine().AppendLine("Compass:");
            var compass = Il2CppScheduleOne.UI.Compass.CompassManager.Instance;
            sb.AppendLine($"  range {compass.CompassUIRange} fullAlpha {compass.FullAlphaRange} distanceLabelThreshold {Il2CppScheduleOne.UI.Compass.CompassManager.DISTANCE_LABEL_THRESHOLD} elements {compass.elements?.Count}");

            ctx.WriteFile("map.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ regions

        private static IEnumerator Regions(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var map = Map.Instance;
            var mpu = MapPositionUtility.Instance;
            sb.AppendLine($"FINAL_REGION {Map.FINAL_REGION}  UNLOCK_ALL_REGIONS {map.UNLOCK_ALL_REGIONS}  player region {Player.Local.CurrentRegion} at {V(Player.Local.transform.position)}");
            sb.AppendLine($"Map go '{map.name}' path {Path(map.transform)} PoliceStation {map.PoliceStation?.name} MedicalCentre {map.MedicalCentre?.name} TreeBounds {(map.TreeBounds != null ? V(map.TreeBounds.position) + " scale " + map.TreeBounds.lossyScale : "-")}");
            for (var i = 0; i < map.Regions.Length; i++)
            {
                var r = map.Regions[i];
                sb.AppendLine().AppendLine($"=== [{i}] {r.Region} '{r.Name}' default {r.UnlockedByDefault} rank {r.RankRequirement.ToString()} unlocked {r.IsUnlocked}");
                sb.AppendLine($"  sprite {r.RegionSprite?.name} {(r.RegionSprite != null ? r.RegionSprite.rect.ToString() : "")}");
                if (r.RegionSprite != null)
                    ctx.SaveSprite(r.RegionSprite, $"region_{r.Region}");
                sb.AppendLine($"  starting NPCs: {string.Join(", ", ToList(r.StartingNPCs).Select(n => n.ID))}");
                sb.AppendLine($"  adjacent: {string.Join(", ", ToList(r.AdjacentRegions).Select(a => a.Region.ToString()))}");
                sb.AppendLine($"  delivery locations ({r.RegionDeliveryLocations.Length}):");
                foreach (var d in ToList(r.RegionDeliveryLocations))
                    sb.AppendLine($"    '{d.LocationName}' '{d.LocationDescription}' {V(d.transform.position)} stand {(d.CustomerStandPoint != null ? V(d.CustomerStandPoint.position) : "-")} go {Path(d.transform)}");
                var zone = r.RegionBounds;
                if (zone != null)
                {
                    var pts = zone.GetPoints();
                    sb.AppendLine($"  bounds zone '{zone.name}' path {Path(zone.transform)} closed {zone.IsClosed} vertical {zone.VerticalSize} points {pts.Length}:");
                    sb.AppendLine("    " + string.Join(" ", Enumerable.Range(0, pts.Length).Select(k => $"({pts[k].x:0.#},{pts[k].y:0.#},{pts[k].z:0.#})")));
                    sb.AppendLine("    map: " + string.Join(" ", Enumerable.Range(0, pts.Length).Select(k => { var m = mpu.GetMapPosition(pts[k]); return $"({m.x:0.#},{m.y:0.#})"; })));
                }
                sb.AppendLine($"  NPCs in region: {NPCManager.GetNPCsInRegion(r.Region).Count}");
            }

            var influence = Object.FindObjectOfType<CartelInfluence>();
            sb.AppendLine().AppendLine($"CartelInfluence: INFLUENCE_TO_UNLOCK_NEXT_REGION {CartelInfluence.INFLUENCE_TO_UNLOCK_NEXT_REGION} WESTVILLE_MAX {CartelInfluence.WESTVILLE_MAX_INFLUENCE}");
            if (influence != null)
            {
                foreach (var d in ToList(influence.DefaultRegionInfluence))
                    sb.AppendLine($"  default {d.Region} '{d.name}' {d.Influence}");
                foreach (var d in influence.regionInfluence)
                    sb.AppendLine($"  current {d.Region} '{d.name}' {d.Influence}");
            }

            var level = Il2CppScheduleOne.Levelling.LevelManager.Instance;
            sb.AppendLine($"Rank: {level.GetFullRank().ToString()} xp {level.XP} total {level.TotalXP} rankCount {level.rankCount}");
            var canvas = Il2CppScheduleOne.UI.RegionUnlockedCanvas.Instance;
            if (canvas != null)
                sb.AppendLine($"RegionUnlockedCanvas: label '{canvas.RegionLabel?.text}' desc '{canvas.RegionDescription?.text}' image {canvas.RegionImage?.sprite?.name} path {Path(canvas.transform)}");

            ctx.WriteFile("regions.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ world

        private static IEnumerator World(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            sb.AppendLine($"Scene {scene.name}, roots:");
            foreach (var root in scene.GetRootGameObjects())
                sb.AppendLine($"  {root.name} children {root.transform.childCount} active {root.activeSelf} pos {V(root.transform.position)}");

            var mapRoot = GameObject.Find("Map");
            if (mapRoot != null)
            {
                var hb = new StringBuilder();
                DumpHierarchy(hb, mapRoot.transform, 0, 4);
                ctx.WriteFile("hierarchy.txt", hb.ToString());
            }

            sb.AppendLine().AppendLine("Terrains:");
            foreach (var t in Terrain.activeTerrains)
            {
                var data = t.terrainData;
                sb.AppendLine($"  {Path(t.transform)} pos {V(t.transform.position)} size {data.size} heightRes {data.heightmapResolution} material {t.materialTemplate?.name}/{t.materialTemplate?.shader?.name}");
                foreach (var layer in data.terrainLayers)
                    sb.AppendLine($"    layer {layer.name} diffuse {layer.diffuseTexture?.name} tile {layer.tileSize} normal {layer.normalMapTexture?.name}");
            }

            sb.AppendLine().AppendLine("Water renderers:");
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                var mat = r.sharedMaterial;
                if (mat == null || mat.shader == null)
                    continue;
                var shader = mat.shader.name;
                if (shader.IndexOf("water", StringComparison.OrdinalIgnoreCase) < 0 && mat.name.IndexOf("water", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                sb.AppendLine($"  {Path(r.transform)} mat {mat.name} shader {shader} bounds {r.bounds.center} size {r.bounds.size} layer {LayerMask.LayerToName(r.gameObject.layer)}");
            }
            foreach (var w in Object.FindObjectsOfType<WaterCollider>())
                sb.AppendLine($"  WaterCollider {Path(w.transform)} pos {V(w.transform.position)} comps [{Comps(w.gameObject)}]");

            // Top-down raycast image over all regions (+300 m), coloured by the hit collider's layer, shaded by height.
            var map = Map.Instance;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var polys = new List<Vector3[]>();
            for (var i = 0; i < map.Regions.Length; i++)
            {
                var zone = map.Regions[i].RegionBounds;
                if (zone == null)
                    continue;
                var pts = zone.GetPoints();
                var poly = new Vector3[pts.Length];
                for (var k = 0; k < pts.Length; k++)
                {
                    poly[k] = pts[k];
                    min = Vector2.Min(min, new Vector2(pts[k].x, pts[k].z));
                    max = Vector2.Max(max, new Vector2(pts[k].x, pts[k].z));
                }
                polys.Add(poly);
            }
            min -= Vector2.one * 300f;
            max += Vector2.one * 300f;
            const float step = 2f;
            var w0 = (int)((max.x - min.x) / step);
            var h0 = (int)((max.y - min.y) / step);
            sb.AppendLine().AppendLine($"Top-down image: x {min.x}..{max.x}, z {min.y}..{max.y}, {step} m per pixel, {w0}x{h0} (pixel (0,0) = bottom-left = min x, min z)");
            var tex = new Texture2D(w0, h0, TextureFormat.RGBA32, false);
            var layerStats = new Dictionary<int, (int Count, HashSet<string> Names, float MinY, float MaxY)>();
            var palette = new[]
            {
                new Color(0.9f, 0.3f, 0.3f), new Color(0.3f, 0.8f, 0.3f), new Color(0.3f, 0.4f, 0.9f), new Color(0.9f, 0.8f, 0.3f),
                new Color(0.8f, 0.4f, 0.9f), new Color(0.3f, 0.9f, 0.9f), new Color(0.9f, 0.6f, 0.3f), new Color(0.6f, 0.6f, 0.6f),
                new Color(0.5f, 0.9f, 0.5f), new Color(0.9f, 0.5f, 0.7f), new Color(0.5f, 0.6f, 0.3f), new Color(0.4f, 0.3f, 0.2f),
            };
            for (var y = 0; y < h0; y++)
            {
                for (var x = 0; x < w0; x++)
                {
                    var origin = new Vector3(min.x + (x + 0.5f) * step, 400f, min.y + (y + 0.5f) * step);
                    Color c;
                    if (Physics.Raycast(origin, Vector3.down, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var layer = hit.collider.gameObject.layer;
                        if (!layerStats.TryGetValue(layer, out var st))
                            st = (0, new HashSet<string>(), float.MaxValue, float.MinValue);
                        if (st.Names.Count < 12)
                            st.Names.Add(hit.collider.name);
                        layerStats[layer] = (st.Count + 1, st.Names, Mathf.Min(st.MinY, hit.point.y), Mathf.Max(st.MaxY, hit.point.y));
                        var shade = Mathf.Clamp01(0.45f + hit.point.y / 40f);
                        c = palette[layer % palette.Length] * shade;
                        c.a = 1f;
                    }
                    else
                    {
                        c = Color.black;
                    }
                    tex.SetPixel(x, y, c);
                }
                if (y % 50 == 0)
                    yield return null;
            }
            foreach (var poly in polys)
                for (var k = 0; k < poly.Length; k++)
                    DrawLine(tex, ToPx(poly[k], min, step), ToPx(poly[(k + 1) % poly.Length], min, step), Color.white);
            foreach (var b in Object.FindObjectsOfType<NPCEnterableBuilding>())
                DrawDot(tex, ToPx(b.transform.position, min, step), 2, Color.red);
            foreach (var p in Property.Properties)
                DrawDot(tex, ToPx(p.transform.position, min, step), 3, Color.yellow);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, "topdown.png"), UnityEngine.Il2CppImageConversionManager.EncodeToPNG(tex));

            sb.AppendLine("Layers hit (layer: count, y range, sample colliders):");
            foreach (var kv in layerStats.OrderByDescending(k => k.Value.Count))
                sb.AppendLine($"  {kv.Key} {LayerMask.LayerToName(kv.Key)} colour#{kv.Key % palette.Length}: {kv.Value.Count} px, y {kv.Value.MinY:0.0}..{kv.Value.MaxY:0.0}: {string.Join(", ", kv.Value.Names)}");

            ctx.WriteFile("world.txt", sb.ToString());
        }

        // ------------------------------------------------------------------------------------------ buildings

        private static IEnumerator Buildings(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine("NPCEnterableBuildings:");
            foreach (var b in Object.FindObjectsOfType<NPCEnterableBuilding>(true).OrderBy(b => b.BuildingName))
            {
                var region = Map.Instance.GetRegionFromPosition(b.transform.position);
                sb.AppendLine($"  [{region}] '{b.BuildingName}' {b.GetIl2CppType().Name} go {Path(b.transform)} pos {V(b.transform.position)} rot {b.transform.eulerAngles.y:0} self-bounds {BoundsOf(b.transform)} parent-bounds {(b.transform.parent != null ? BoundsOf(b.transform.parent) : "-")}");
                var doors = b.Doors;
                if (doors != null)
                    for (var i = 0; i < doors.Length; i++)
                        sb.AppendLine($"      door {i} '{doors[i].name}' pos {V(doors[i].transform.position)} access {(doors[i].AccessPoint != null ? V(doors[i].AccessPoint.position) : "-")} usable {doors[i].Usable} knock {doors[i].CanKnock} comps [{Comps(doors[i].gameObject)}]");
            }

            sb.AppendLine().AppendLine("Properties:");
            foreach (var p in Property.Properties)
                sb.AppendLine($"  '{p.PropertyName}' code {p.PropertyCode} {p.GetIl2CppType().Name} price {p.Price} owned {p.IsOwned} pos {V(p.transform.position)} bbox {(p.BoundingBox != null ? V(p.BoundingBox.transform.position) + " scale " + p.BoundingBox.transform.lossyScale : "-")} bounds {BoundsOf(p.transform)} path {Path(p.transform)}");

            sb.AppendLine().AppendLine("Shops:");
            foreach (var s in ShopInterface.AllShops)
                sb.AppendLine($"  '{s.ShopName}' code {s.ShopCode} pay {s.PaymentType} listings {s.Listings.Count} go {Path(s.transform)} pos {V(s.transform.position)}");

            sb.AppendLine().AppendLine("GameObjects named like gas/manor/mansion/house/beach/pier (top 3 levels under Map):");
            var mapRoot = GameObject.Find("Map");
            foreach (var t in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (!(n.Contains("gas") || n.Contains("manor") || n.Contains("mansion") || n.Contains("house") || n.Contains("beach") || n.Contains("pier") || n.Contains("palm") || n.Contains("sand")))
                    continue;
                if (Depth(t) > 6)
                    continue;
                sb.AppendLine($"  {Path(t)} pos {V(t.position)} children {t.childCount} bounds {BoundsOf(t)}");
            }

            ctx.WriteFile("buildings.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ npcs

        private static IEnumerator Npcs(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var npcs = NPCManager.NPCRegistry.ToArray().Where(n => n != null).OrderBy(n => n.Region).ThenBy(n => n.ID).ToList();
            sb.AppendLine($"NPCs: {npcs.Count}");
            foreach (var group in npcs.GroupBy(n => n.Region))
                sb.AppendLine($"  {group.Key}: {group.Count()} total, {group.Count(n => n.GetComponent<Customer>() != null)} customers, {group.Count(n => n.TryCast<Dealer>() != null)} dealers");

            foreach (var npc in npcs)
            {
                var customer = npc.GetComponent<Customer>();
                var dealer = npc.TryCast<Dealer>();
                var kind = dealer != null ? "DEALER" : customer != null ? "customer" : npc.GetIl2CppType().Name;
                sb.AppendLine().AppendLine($"[{npc.Region}] {npc.ID} '{npc.FullName}' {kind} gender {npc.Gender} scale {npc.Scale:0.00} pos {V(npc.transform.position)} mugshot {npc.MugshotSprite?.name}");
                var rel = npc.RelationData;
                if (rel != null)
                    sb.AppendLine($"  relation unlocked {rel.Unlocked} type {rel.UnlockType} delta {rel.RelationDelta:0.00} connections: {string.Join(", ", rel.Connections.ToArray().Where(c => c != null).Select(c => c.ID))}");
                if (customer != null)
                {
                    var d = customer.CustomerData;
                    sb.AppendLine($"  customer: spend {d.MinWeeklySpend}-{d.MaxWeeklySpend} orders {d.MinOrdersPerWeek}-{d.MaxOrdersPerWeek} time {d.OrderTime} day {d.PreferredOrderDay} standards {d.Standards} approach {d.CanBeDirectlyApproached} guarantee {d.GuaranteeFirstSampleSuccess} mutual {d.MinMutualRelationRequirement}-{d.MaxMutualRelationRequirement} police {d.CallPoliceChance} dependence {d.DependenceMultiplier} addiction {d.BaseAddiction}");
                    sb.AppendLine($"    affinities: {string.Join(", ", d.DefaultAffinityData.ProductAffinities.ToArray().Select(a => $"{a.DrugType} {a.Affinity:0.00}"))}; preferred properties: {string.Join(", ", d.PreferredProperties.ToArray().Select(p => p?.name))}");
                }
                if (dealer != null)
                {
                    var dd = dealer.DealerData;
                    sb.AppendLine($"  dealer: home {dealer.Home?.BuildingName} type {dd?.DealerType} fee {dd?.SigningFee} cut {dd?.SalesCutPercentage} recruited {dealer.IsRecruited} customers {dealer.AssignedCustomers.Count}");
                }
                var schedule = npc.GetComponentInChildren<NPCScheduleManager>(true);
                if (schedule != null)
                    sb.AppendLine($"  schedule: {string.Join(" | ", schedule.ActionList.ToArray().Where(a => a != null).OrderBy(a => a.StartTime).Select(a => $"{a.StartTime:0000} {a.GetIl2CppType().Name} '{a.name}'"))}");
            }

            ctx.WriteFile("npcs.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ nav

        private static IEnumerator Nav(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"NavMesh settings: {NavMesh.GetSettingsCount()}");
            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var s = NavMesh.GetSettingsByIndex(i);
                sb.AppendLine($"  id {s.agentTypeID} name {NavMesh.GetSettingsNameFromID(s.agentTypeID)} radius {s.agentRadius} height {s.agentHeight} climb {s.agentClimb} slope {s.agentSlope} voxel {s.voxelSize} (override {s.overrideVoxelSize}) tile {s.tileSize} (override {s.overrideTileSize}) minRegion {s.minRegionArea}");
            }
            foreach (var surface in Object.FindObjectsOfType<Unity.AI.Navigation.NavMeshSurface>(true))
                sb.AppendLine($"  NavMeshSurface {Path(surface.transform)} agent {surface.agentTypeID} collect {surface.collectObjects} geometry {surface.useGeometry} layers {surface.layerMask.value} defaultArea {surface.defaultArea} voxel {surface.voxelSize} tile {surface.tileSize} center {surface.center} size {surface.size} data {(surface.navMeshData != null ? surface.navMeshData.sourceBounds.ToString() : "none")}");
            foreach (var link in Object.FindObjectsOfType<Unity.AI.Navigation.NavMeshLink>(true).Take(5))
                sb.AppendLine($"  NavMeshLink {Path(link.transform)} width {link.width} bidirectional {link.bidirectional}");
            sb.AppendLine($"  NavMeshLinks in scene: {Object.FindObjectsOfType<Unity.AI.Navigation.NavMeshLink>(true).Length}, NavMeshModifiers: {Object.FindObjectsOfType<Unity.AI.Navigation.NavMeshModifier>(true).Length}, NavMeshObstacles: {Object.FindObjectsOfType<NavMeshObstacle>(true).Length}");
            sb.AppendLine($"Areas: Walkable={NavMesh.GetAreaFromName("Walkable")} NotWalkable={NavMesh.GetAreaFromName("Not Walkable")} Jump={NavMesh.GetAreaFromName("Jump")} Road={NavMesh.GetAreaFromName("Road")} Sidewalk={NavMesh.GetAreaFromName("Sidewalk")} Grass={NavMesh.GetAreaFromName("Grass")}");

            // (NavMesh.Triangulate is stripped from the game build: "Method unstripping failed".)

            // Can we build a navmesh at runtime (IL2CPP: the native builder may be stripped)?
            var testPos = Player.Local.transform.position + new Vector3(0f, 60f, 0f);
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "MapPlus_NavTest";
            plane.transform.position = testPos;
            plane.transform.localScale = new Vector3(3f, 1f, 3f);
            yield return new WaitForFixedUpdate();
            try
            {
                var bounds = new Bounds(testPos, new Vector3(40f, 10f, 40f));
                var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
                var markups = new Il2CppSystem.Collections.Generic.List<NavMeshBuildMarkup>();
                NavMeshBuilder.CollectSources(bounds, 1 << plane.layer, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                sb.AppendLine($"Runtime build: collected {sources.Count} sources");
                var settings = NavMesh.GetSettingsByID(0);
                var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                sb.AppendLine($"  BuildNavMeshData -> {(data != null ? "data, bounds " + data.sourceBounds : "null")}");
                if (data != null)
                {
                    var instance = NavMesh.AddNavMeshData(data);
                    var found = NavMesh.SamplePosition(testPos + Vector3.up, out var hit, 3f, NavMesh.AllAreas);
                    sb.AppendLine($"  AddNavMeshData valid {instance.valid}; SamplePosition on the test plane: {found} {(found ? V(hit.position) : "")}");
                    ctx.Check("nav.runtime_build", found, found ? "runtime navmesh works" : "built but not sampleable");
                    NavMesh.RemoveNavMeshData(instance);
                }
                else
                {
                    ctx.Check("nav.runtime_build", false, "BuildNavMeshData returned null");
                }
            }
            catch (Exception e)
            {
                sb.AppendLine($"  runtime build failed: {e}");
                ctx.Check("nav.runtime_build", false, e.Message);
            }
            Object.Destroy(plane);

            // Terrain as a source (the region's ground will be the game's terrain, raised).
            try
            {
                var terrainLayer = LayerMask.NameToLayer("Terrain");
                var center = new Vector3(60f, -8f, 150f);
                var bounds = new Bounds(center, new Vector3(30f, 20f, 30f));
                var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
                var markups = new Il2CppSystem.Collections.Generic.List<NavMeshBuildMarkup>();
                NavMeshBuilder.CollectSources(bounds, 1 << terrainLayer, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                var shapes = new List<string>();
                for (var i = 0; i < sources.Count; i++)
                    shapes.Add(sources[i].shape.ToString());
                sb.AppendLine($"Terrain build at {V(center)}: {sources.Count} sources [{string.Join(",", shapes)}]");
                var started = Time.realtimeSinceStartup;
                var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, bounds, Vector3.zero, Quaternion.identity);
                sb.AppendLine($"  built in {(Time.realtimeSinceStartup - started) * 1000f:0} ms -> {(data != null ? data.sourceBounds.ToString() : "null")}");
                if (data != null)
                {
                    var instance = NavMesh.AddNavMeshData(data);
                    var ground = Terrain.activeTerrains.First(t => t.name == "Main Terrain");
                    var y = ground.SampleHeight(center) + ground.transform.position.y;
                    var found = NavMesh.SamplePosition(new Vector3(center.x, y, center.z), out var hit, 2f, NavMesh.AllAreas);
                    sb.AppendLine($"  seabed y {y:0.00}; SamplePosition: {found} {(found ? V(hit.position) : "")}");
                    ctx.Check("nav.runtime_terrain", found, found ? "terrain navmesh works" : "not sampleable");
                    NavMesh.RemoveNavMeshData(instance);
                }
            }
            catch (Exception e)
            {
                sb.AppendLine($"  terrain build failed: {e}");
                ctx.Check("nav.runtime_terrain", false, e.Message);
            }

            ctx.WriteFile("nav.txt", sb.ToString());
        }

        // ------------------------------------------------------------------------------------------ contacts

        private static IEnumerator Contacts(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var app = ContactsApp.Instance;
            sb.AppendLine($"ContactsApp go {Path(app.transform)} selected {app.SelectedRegion}");
            sb.AppendLine($"  ContentRect {Rt(app.ContentRect)}; CirclesContainer {Rt(app.CirclesContainer)}; ConnectionsContainer {Rt(app.ConnectionsContainer)}");
            sb.AppendLine($"  RegionSelectionContainer {Rt(app.RegionSelectionContainer)} indicator {Rt(app.RegionSelectionIndicator)}");
            DumpUi(sb, app.RegionSelectionContainer, 2, 3);
            foreach (var regionUi in app.RegionUIs)
            {
                sb.AppendLine().AppendLine($"  RegionUI {regionUi.Region}: button {Path(regionUi.Button?.transform)} container {Path(regionUi.Container)} {Rt(regionUi.Container)} connections {Path(regionUi.ConnectionsContainer)}");
                if (regionUi.Container == null)
                    continue;
                foreach (var circle in regionUi.Container.GetComponentsInChildren<RelationCircle>(true))
                    sb.AppendLine($"    circle '{circle.name}' npc {circle.NPCId} pos {circle.Rect.anchoredPosition}");
            }
            sb.AppendLine().AppendLine("  Locked containers:");
            DumpUi(sb, app.RegionLockedContainer, 2, 3);
            ctx.WriteFile("contacts.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ materials

        private static IEnumerator Materials(HarnessContext ctx)
        {
            var stats = new Dictionary<string, (int Count, string Shader, string Texture, string Color, string Sample)>();
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null)
                        continue;
                    if (stats.TryGetValue(m.name, out var s))
                    {
                        stats[m.name] = (s.Count + 1, s.Shader, s.Texture, s.Color, s.Sample);
                        continue;
                    }
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                    var color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "";
                    stats[m.name] = (1, m.shader?.name, tex?.name, color, Path(r.transform));
                }
            }
            var sb = new StringBuilder();
            sb.AppendLine($"{stats.Count} materials on MeshRenderers (count, shader, texture, colour, sample object):");
            foreach (var kv in stats.OrderByDescending(k => k.Value.Count))
                sb.AppendLine($"  {kv.Value.Count,5} {kv.Key} | {kv.Value.Shader} | {kv.Value.Texture} | {kv.Value.Color} | {kv.Value.Sample}");
            ctx.WriteFile("materials.txt", sb.ToString());
            yield break;
        }

        // ------------------------------------------------------------------------------------------ shots

        private static IEnumerator Shots(HarnessContext ctx)
        {
            var map = Map.Instance;
            for (var i = 0; i < map.Regions.Length; i++)
            {
                var zone = map.Regions[i].RegionBounds;
                if (zone == null)
                    continue;
                var pts = zone.GetPoints();
                var c = Vector3.zero;
                for (var k = 0; k < pts.Length; k++)
                    c += pts[k];
                c /= pts.Length;
                c.y = 0f;
                yield return ctx.ScreenshotFrom(c + new Vector3(0f, 180f, -140f), c, $"shot_{map.Regions[i].Region}");
            }
        }

        // ------------------------------------------------------------------------------------------ helpers

        private static List<T> ToList<T>(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<T> array) where T : Il2CppSystem.Object
        {
            var list = new List<T>();
            if (array == null)
                return list;
            for (var i = 0; i < array.Length; i++)
                if (array[i] != null)
                    list.Add(array[i]);
            return list;
        }

        private static string V(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";

        private static string Rt(RectTransform rt) =>
            rt == null ? "-" : $"[anchored {rt.anchoredPosition} size {rt.sizeDelta} rect {rt.rect.size} pivot {rt.pivot} anchors {rt.anchorMin}-{rt.anchorMax} scale {rt.localScale.x:0.###}]";

        private static string Path(Transform t)
        {
            if (t == null)
                return "-";
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static int Depth(Transform t)
        {
            var d = 0;
            for (var p = t.parent; p != null; p = p.parent)
                d++;
            return d;
        }

        private static string Comps(GameObject go) =>
            string.Join(",", go.GetComponents<Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform" && n != "RectTransform"));

        private static string BoundsOf(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return "none";
            var b = renderers[0].bounds;
            foreach (var r in renderers)
                b.Encapsulate(r.bounds);
            return $"{V(b.center)} size {V(b.size)} ({renderers.Length} renderers)";
        }

        private static void DumpHierarchy(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name} [{t.childCount}] pos {V(t.position)}{(t.gameObject.activeSelf ? "" : " (inactive)")} {Comps(t.gameObject)}");
            if (depth >= maxDepth)
                return;
            var shown = Math.Min(t.childCount, 80);
            for (var i = 0; i < shown; i++)
                DumpHierarchy(sb, t.GetChild(i), depth + 1, maxDepth);
            if (t.childCount > shown)
                sb.AppendLine($"{new string(' ', (depth + 1) * 2)}... {t.childCount - shown} more");
        }

        private static void DumpUi(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            if (t == null)
                return;
            var rt = t.TryCast<RectTransform>();
            var text = t.GetComponent<Text>();
            var tmp = t.GetComponent<Il2CppTMPro.TMP_Text>();
            var image = t.GetComponent<Image>();
            var extra = text != null ? $" Text '{text.text}' font {text.font?.name} size {text.fontSize} color {text.color} align {text.alignment}"
                : tmp != null ? $" TMP '{tmp.text}' font {tmp.font?.name} size {tmp.fontSize} color {tmp.color}"
                : image != null ? $" Image {image.sprite?.name} color {image.color}" : "";
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name} {Rt(rt)}{(t.gameObject.activeSelf ? "" : " (inactive)")}{extra}");
            if (depth >= maxDepth + 2)
                return;
            for (var i = 0; i < Math.Min(t.childCount, 40); i++)
                DumpUi(sb, t.GetChild(i), depth + 1, maxDepth);
        }

        private static Vector2Int ToPx(Vector3 world, Vector2 min, float step) =>
            new((int)((world.x - min.x) / step), (int)((world.z - min.y) / step));

        private static void DrawDot(Texture2D tex, Vector2Int p, int r, Color c)
        {
            for (var dy = -r; dy <= r; dy++)
                for (var dx = -r; dx <= r; dx++)
                    if (p.x + dx >= 0 && p.y + dy >= 0 && p.x + dx < tex.width && p.y + dy < tex.height)
                        tex.SetPixel(p.x + dx, p.y + dy, c);
        }

        private static void DrawLine(Texture2D tex, Vector2Int a, Vector2Int b, Color c)
        {
            var steps = Math.Max(Math.Abs(b.x - a.x), Math.Abs(b.y - a.y));
            for (var i = 0; i <= steps; i++)
            {
                var t = steps == 0 ? 0f : i / (float)steps;
                var x = (int)Mathf.Lerp(a.x, b.x, t);
                var y = (int)Mathf.Lerp(a.y, b.y, t);
                if (x >= 0 && y >= 0 && x < tex.width && y < tex.height)
                    tex.SetPixel(x, y, c);
            }
        }
    }
}
