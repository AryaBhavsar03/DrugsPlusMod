using System.Collections;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.PlayerScripts;
using MapPlus.Region;
using MapPlus.World;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// In-game checks run by tools/Run-SelfTest.ps1 -Mod MapPlus (see src/Shared/DevHarness.cs).
    /// "-Suite probe..." runs the read-only probes instead (Dev/Probe.cs).
    /// </summary>
    internal static class SelfTests
    {

        /// <summary>A path between the navmesh points nearest to a and b (logged with its corners).</summary>
        private static bool PathBetween(Vector3 a, Vector3 b, UnityEngine.AI.NavMeshPath path, StringBuilder sb)
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 4f, UnityEngine.AI.NavMesh.AllAreas) || !UnityEngine.AI.NavMesh.SamplePosition(b, out var hb, 4f, UnityEngine.AI.NavMesh.AllAreas))
            {
                sb.AppendLine($"path {a} -> {b}: an end is off the navmesh");
                return false;
            }
            var found = UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path);
            sb.AppendLine($"path {ha.position} -> {hb.position}: {path.status}: {string.Join(" ", path.corners.Select(c => $"({c.x:0},{c.y:0.0},{c.z:0})"))}");
            return found;
        }
        public static IEnumerator Run(HarnessContext ctx)
        {
            if (ctx.Suite.StartsWith("probe"))
            {
                yield return Probe.Run(ctx);
                yield break;
            }

            ctx.Check("player", Player.Local != null);
            if (ctx.Suite != "property")
            {
                yield return WorldTests(ctx);
                yield return NpcTests.Run(ctx);
            }
            yield return PropertyTests.Run(ctx);

            // "-Stages 2" (test copy only): save with Sunset Shores in it, then stage 2 loads that save and runs the same checks.
            if (ctx.Stage == 1 && ctx.AllowSave)
                yield return ctx.SaveGame();
        }

        private static IEnumerator WorldTests(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            ctx.Check("region.built", SunsetShores.Root != null);
            if (SunsetShores.Root == null)
                yield break;

            // Land: solid ground at road level inland, sand going into the water at the beach, water in the channel
            var northBeach = Layout.BeachPoint(0.42f, 6f);
            var eastBeach = Layout.BeachPoint(0.75f, 6f);
            foreach (var (x, z, low, high, name) in new[]
                     {
                         (79f, 131f, Layout.GroundY - 0.3f, Layout.GroundY + 0.6f, "park"), (54.5f, 192f, Layout.GroundY - 0.3f, Layout.GroundY + 0.6f, "north"),
                         (northBeach.x, northBeach.z, Layout.WaterY, Layout.GroundY - 1f, "north_beach"), (eastBeach.x, eastBeach.z, Layout.WaterY, Layout.GroundY - 1f, "east_beach"),
                         (8f, 142f, -30f, -5f, "channel_is_water"),
                     })
            {
                var hit = Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out var rh, 120f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"ground {name} ({x:0.0},{z:0.0}): {(hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss")}");
                ctx.Check($"land.{name}", hit ? rh.point.y > low && rh.point.y < high : name.EndsWith("water"), hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss");
            }

            // Roads
            ctx.Check("roads.pieces", SunsetShores.Roads.Placed.Count >= 22, $"{SunsetShores.Roads.Placed.Count} pieces");
            ctx.Check("roads.bends", SunsetShores.Roads.Placed.Count(p => p.Kind == RoadBuilder.Piece.Bend) == 3, $"{SunsetShores.Roads.Placed.Count(p => p.Kind == RoadBuilder.Piece.Bend)}");
            var roadRoot = SunsetShores.Root.transform.Find("Roads");
            for (var i = 0; i < roadRoot.childCount; i++)
            {
                var piece = roadRoot.GetChild(i);
                var renderers = piece.GetComponentsInChildren<Renderer>(true);
                sb.AppendLine($"road '{piece.name}' at {piece.position} yaw {piece.eulerAngles.y:0}: {renderers.Length} renderers, {renderers.Count(r => r.enabled && r.gameObject.activeInHierarchy)} on");
                // every straight has both its sidewalks (one of them gives way to the dock driveway) and nothing extra
                if (piece.name.StartsWith("Straight"))
                {
                    var sidewalks = renderers.Count(r => (r.enabled || CopyDrawer.Draws(r.gameObject)) && r.gameObject.activeInHierarchy && r.name.StartsWith("SideWalk", System.StringComparison.OrdinalIgnoreCase));
                    var dock = Mathf.Abs(piece.position.z - Town.SouthZ) < 0.5f && piece.position.x > Town.DockApron.xMin && piece.position.x < Town.DockApron.xMax;
                    var extras = renderers.Count(r => r.gameObject.activeInHierarchy && (r.name.Contains("Sidewalk single") || r.name.Contains("sidewalk ramp") || r.name.Contains("ParkingLine")));
                    ctx.Check($"roads.whole.{piece.name}", sidewalks == (dock ? 1 : 2) && extras == 0, $"{sidewalks} sidewalks, {extras} extras");
                }
            }

            // The ground meets every sidewalk: level verges, nothing hanging over the beach (sampled half a metre out)
            var terrainMask = 1 << LayerMask.NameToLayer("Terrain");
            var worstVerge = 0f;
            var worstAt = Vector3.zero;
            foreach (var (a, b) in Town.RoadLines)
            {
                var along = (b - a).normalized;
                var across = new Vector2(along.y, -along.x);
                for (var s = 0f; s <= (b - a).magnitude; s += 2f)
                {
                    foreach (var sign in new[] { -1f, 1f })
                    {
                        var p = a + along * s + across * sign * (Town.RoadHalf + 0.5f);
                        // (a point on another road, or under the wharf's remaining floor, is skipped)
                        if (Town.RoadEdgeDistance(p.x, p.y) < 0.3f || p.y < 102.5f)
                            continue;
                        if (!Physics.Raycast(new Vector3(p.x, 30f, p.y), Vector3.down, out var th, 60f, terrainMask, QueryTriggerInteraction.Ignore))
                            continue;
                        var off = Mathf.Abs(th.point.y - Layout.GroundY);
                        if (off > worstVerge)
                        {
                            worstVerge = off;
                            worstAt = th.point;
                        }
                    }
                }
            }
            ctx.Check("roads.verges_level", worstVerge < 0.12f, $"worst {worstVerge:0.00} m off at {worstAt}");

            // Sunset Drive crosses the wharf on its own surface (the deck's floor is cut away round it)
            foreach (var z in new[] { 97f, 99.5f, 101.5f })
            {
                var onRoad = Physics.Raycast(new Vector3(Town.WestX + 1.5f, 5f, z), Vector3.down, out var wh, 10f, ~0, QueryTriggerInteraction.Ignore) && wh.collider.transform.IsChildOf(roadRoot);
                ctx.Check($"roads.wharf_crossing.z{z:0.0}", onRoad, wh.collider != null ? $"{wh.collider.name} at {wh.point.y:0.00}" : "miss");
            }

            // Houses: the game's own, each a building with its door, none on top of another or on a road
            ctx.Check("houses.count", SunsetShores.Houses.Count == Town.Lots.Length, $"{SunsetShores.Houses.Count} of {Town.Lots.Length}");
            foreach (var h in HouseCopier.Houses)
            {
                var doors = h.Building.Doors?.Length ?? 0;
                sb.AppendLine($"house '{h.Lot.Name}' ({h.Lot.Template.Substring(h.Lot.Template.LastIndexOf('/') + 1)}) centre {h.Center} size {h.Size} yaw {h.Yaw:0} door {h.Door} doors {doors}");
                ctx.Check($"house.{h.Lot.Name}.door", doors >= 1 && h.Building.Doors[0].Building == h.Building, $"{doors} doors, door at {h.Door}");
                foreach (var other in HouseCopier.Houses.Where(o => o != h && string.CompareOrdinal(o.Lot.Name, h.Lot.Name) > 0))
                    if (Overlap(h.Center, h.Size, h.Yaw, other.Center, other.Size, other.Yaw, 0.3f))
                        ctx.Check($"house.{h.Lot.Name}.clear_of.{other.Lot.Name}", false, "footprints overlap");
            }

            // The Shore Stop, its ATM, the Estate, the beach
            // Copies of the game's objects are drawn by MapPlus, none of them through static batching any more
            var stillBatched = SunsetShores.Root.GetComponentsInChildren<MeshRenderer>(false).Count(r => r.enabled && r.isPartOfStaticBatch);
            ctx.Check("copies.drawn_by_mapplus", CopyDrawer.Count > 300 && stillBatched == 0, $"{CopyDrawer.Count} parts ({CopyDrawer.SubMeshCount} sub-meshes), {stillBatched} still static-batched");
            ctx.Check("shorestop.built", ShoreStop.Root != null && ShoreStop.Root.transform.childCount >= 8, $"{ShoreStop.Root?.transform.childCount} parts");
            ctx.Check("shorestop.atm", ShoreStop.Atm != null, ShoreStop.Atm != null ? ShoreStop.Atm.transform.position.ToString() : "missing");
            for (var i = 0; ShoreStop.Root != null && i < ShoreStop.Root.transform.childCount; i++)
            {
                var part = ShoreStop.Root.transform.GetChild(i);
                var rs = part.GetComponentsInChildren<Renderer>(true);
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds(part.position, Vector3.zero);
                foreach (var r in rs)
                    b.Encapsulate(r.bounds);
                sb.AppendLine($"shore stop part '{part.name}' at {part.position} rot {part.eulerAngles.y:0} scale {part.lossyScale.x:0.00}: {rs.Length} renderers, bounds {b.center} size {b.size}, batched {rs.Count(r => r.isPartOfStaticBatch)}");
            }
            ctx.Check("estate.built", Estate.Root != null);
            // The Estate inside: floors on every storey, a way in through the front door, stairs between the floors
            var estateOrigin = new Vector3(Town.Estate.xMin, Layout.GroundY, Town.Estate.yMin);
            foreach (var (local, floorY, name) in new[]
                     {
                         (new Vector3(23f, 0f, 8.5f), 0.62f, "hall"), (new Vector3(17f, 0f, 4f), 3.9f, "first_floor"), (new Vector3(23f, 0f, 4f), 7.2f, "top_floor"),
                         (new Vector3(6f, 0f, 12f), 3.9f, "west_wing_upstairs"), (new Vector3(43.5f, 0f, 4f), 7.2f, "turret_room"),
                     })
            {
                var top = estateOrigin + local + Vector3.up * (floorY + 1.5f);
                var hitFloor = Physics.Raycast(top, Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore);
                ctx.Check($"estate.floor.{name}", hitFloor && Mathf.Abs(fh.point.y - (estateOrigin.y + floorY)) < 0.15f, hitFloor ? $"{fh.point.y:0.00} on {fh.collider.name}" : "no floor");
            }
            var doorRay = estateOrigin + new Vector3(23f, 1.8f, -3.5f);
            var doorBlocked = Physics.Raycast(doorRay, Vector3.forward, out var dh, 4f, ~0, QueryTriggerInteraction.Ignore);
            ctx.Check("estate.front_door_open", !doorBlocked, doorBlocked ? $"blocked by {dh.collider.name} at {dh.point}" : "clear into the hall");
            var stairsUp = Physics.Raycast(estateOrigin + new Vector3(12.95f, 4f, 8.4f), Vector3.down, out var sh, 4f, ~0, QueryTriggerInteraction.Ignore);
            // the veranda stands on a base, not in the air: just under its deck, a little in from the edge, it is solid
            foreach (var x in new[] { 8f, 15f, 31f, 38f })
            {
                var under = Physics.Raycast(estateOrigin + new Vector3(x, 0.25f, -5.5f), Vector3.forward, out var uh, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                ctx.Check($"estate.porch_base.x{x:0}", under && uh.point.z - estateOrigin.z < -4.3f, under ? $"{uh.collider.name} at z {uh.point.z - estateOrigin.z:0.00}" : "nothing under the deck");
            }
            ctx.Check("estate.stairs", stairsUp && sh.point.y > estateOrigin.y + 1.5f && sh.point.y < estateOrigin.y + 3f, stairsUp ? $"{sh.point.y:0.00}" : "none");

            // Houses stand on level ground: the lowest ground under each one's outline is the town's level
            var terrainOnly = 1 << LayerMask.NameToLayer("Terrain");
            foreach (var h in HouseCopier.Houses)
            {
                var lowest = float.MaxValue;
                var turn = Quaternion.Euler(0f, h.Yaw, 0f);
                for (var u = -0.5f; u <= 0.51f; u += 0.1f)
                    foreach (var v in new[] { -0.5f, 0.5f })
                        foreach (var p in new[] { new Vector3(u * h.Size.x, 0f, v * h.Size.y), new Vector3(v * h.Size.x, 0f, u * h.Size.y) })
                        {
                            var w = turn * p + new Vector3(h.Center.x, 0f, h.Center.y);
                            if (Physics.Raycast(new Vector3(w.x, 40f, w.z), Vector3.down, out var gh, 80f, terrainOnly, QueryTriggerInteraction.Ignore))
                                lowest = Mathf.Min(lowest, gh.point.y);
                        }
                ctx.Check($"house.{h.Lot.Name}.level", lowest > Layout.GroundY - 0.1f, $"lowest ground {lowest:0.00}");
            }

            // The loading bays: the game's own, four of them, one detector that both shops load into
            var bays = ShoreStop.Root != null ? ShoreStop.Root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Loading bay ")) : 0;
            ctx.Check("shorestop.loading_bays", bays == 4 && ShoreStop.LoadingBayDetector != null, $"{bays} bays, detector {(ShoreStop.LoadingBayDetector != null ? "ready" : "missing")}");
            ctx.Check("shorestop.shops_load_here", StoreShops.Hardware.Shop != null && StoreShops.Hardware.Shop.LoadingBayDetector != null && ShoreStop.LoadingBayDetector != null &&
                StoreShops.Hardware.Shop.LoadingBayDetector.Pointer == ShoreStop.LoadingBayDetector.Pointer, "Handy Hank's (Beach) loads into the Shore Stop's bays");
            var sideDoor = Physics.Raycast(new Vector3(Town.Store.xMax + 1.5f, 1.2f, Town.Store.yMin + 7.4f), Vector3.left, out var sd, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            ctx.Check("shorestop.side_door_clear", !sideDoor, sideDoor ? $"blocked by {sd.collider.name}" : "clear");
            ctx.Check("beach.palms", Palms.Planted.Count >= 35, $"{Palms.Planted.Count} palms");
            ctx.Check("beach.props", BeachProps.Count >= 25, $"{BeachProps.Count}");

            // Region: registered as the 7th region, found by position, locked below Kingpin I, cartel influence tracked
            var map = Il2CppScheduleOne.Map.Map.Instance;
            var data = map.GetRegionData(RegionRegistration.RegionId);
            ctx.Check("region.registered", data != null && map.Regions.Length == 7, $"{map.Regions.Length} regions, name '{data?.Name}', rank {data?.RankRequirement.ToString()}");
            foreach (var (x, z, inside) in new[] { (80f, 156f, true), (60f, 195f, true), (130f, 168f, true), (66f, 128f, true), (40f, 60f, false), (128f, 114f, false) })
            {
                var region = map.GetRegionFromPosition(new Vector3(x, 0f, z));
                ctx.Check($"region.at_{x}_{z}", (region == RegionRegistration.RegionId) == inside, region.ToString());
            }
            var rank = Il2CppScheduleOne.Levelling.LevelManager.Instance.GetFullRank();
            ctx.Check("region.locked_below_rank", data != null && data.IsUnlocked == (rank >= RegionRegistration.RankRequirement), $"rank {rank.ToString()}, unlocked {data?.IsUnlocked}");
            var influence = Object.FindObjectOfType<Il2CppScheduleOne.Cartel.CartelInfluence>();
            ctx.Check("region.influence", influence != null && influence.GetInfluence(RegionRegistration.RegionId) > 0f, $"{influence?.GetInfluence(RegionRegistration.RegionId):0.00}");

            // Navmesh: the land is walkable, and Downtown connects to the beach through the wharf link
            ctx.Check("nav.agent_types", RegionNavMesh.AgentTypes == UnityEngine.AI.NavMesh.GetSettingsCount(), $"{RegionNavMesh.AgentTypes}");
            foreach (var (p, name) in new[]
                     {
                         (new Vector3(Town.WestX, 0f, 120f), "sunset_drive"), (new Vector3(81.5f, 0f, Town.NorthZ), "shore_drive_north"), (new Vector3(62f, 0f, 150f), "forecourt"),
                         (new Vector3(72f, 0.1f, 156f), "inside_shore_stop"), (northBeach, "north_beach"), (new Vector3(70f, 0f, 180f), "estate_court"),
                     })
            {
                var ok = UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                ctx.Check($"nav.walkable.{name}", ok, ok ? hit.position.ToString() : "no navmesh");
            }
            foreach (var (from, to, width) in RegionNavMesh.Connections)
            {
                var a = UnityEngine.AI.NavMesh.SamplePosition(from, out var ha, 3f, UnityEngine.AI.NavMesh.AllAreas);
                var b = UnityEngine.AI.NavMesh.SamplePosition(to, out var hb, 3f, UnityEngine.AI.NavMesh.AllAreas);
                sb.AppendLine($"link {from} -> {to}: game end {(a ? ha.position.ToString() : "none")}, region end {(b ? hb.position.ToString() : "none")}");
            }
            var path = new UnityEngine.AI.NavMeshPath();
            var found = PathBetween(new Vector3(51.5f, 0f, 84f), northBeach, path, sb);
            ctx.Check("nav.path_downtown_to_beach", found && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, $"{path.status}, {path.corners.Length} corners");
            foreach (var h in HouseCopier.Houses)
            {
                var toDoor = new UnityEngine.AI.NavMeshPath();
                var reached = PathBetween(new Vector3(Town.WestX, 0f, 120f), h.Lot.Walk, toDoor, sb);
                var end = toDoor.corners.Length > 0 ? toDoor.corners[toDoor.corners.Length - 1] : Vector3.zero;
                ctx.Check($"nav.path_to.{h.Lot.Name}", reached && (end - h.Lot.Walk).magnitude < 2.5f, $"{toDoor.status}, ends {end}");
            }

            // Deal locations belong to the region
            ctx.Check("deals.region", data != null && data.RegionDeliveryLocations.Length == DealSpots.Spots.Length, $"{data?.RegionDeliveryLocations.Length}");
            foreach (var spot in DealSpots.Spots)
                ctx.Check($"deals.inside.{spot.Name}", map.GetRegionFromPosition(spot.StandPoint) == RegionRegistration.RegionId, map.GetRegionFromPosition(spot.StandPoint).ToString());

            // Phone map
            var app = Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance;
            ctx.Check("map.painted", app != null && app.MainMapSprite != null && app.MainMapSprite.texture.name.EndsWith("(MapPlus)"), app?.MainMapSprite?.texture?.name);
            ctx.Check("region.picture", data != null && data.RegionSprite != null && data.RegionSprite.name == "Region_SunsetShores", data?.RegionSprite?.name);
            if (data?.RegionSprite != null)
                ctx.SaveSprite(data.RegionSprite, "region_picture");
            if (app != null)
                ctx.SaveSprite(app.MainMapSprite, "phone_map");

            ctx.WriteFile("world.txt", sb.ToString());
            yield return new WaitForSeconds(2f);

            var tower = Layout.BeachPoint(0.6f, 6f);
            var westBeach = Layout.BeachPoint(0.16f, 4f);
            var shots = new (Vector3 From, Vector3 To, string Name)[]
            {
                (new Vector3(118f, 85f, 70f), new Vector3(85f, -1f, 165f), "region_overview"),
                (new Vector3(85f, 150f, 162f), new Vector3(85.5f, -1f, 163f), "region_topdown"),
                (new Vector3(35f, 28f, 62f), new Vector3(82f, 0f, 165f), "from_downtown"),
                (new Vector3(47f, 4f, 139f), new Vector3(76f, 2f, 157f), "shore_stop_front"),
                (new Vector3(90f, 4f, 136.8f), new Vector3(96f, 2f, 156f), "shore_stop_docks"),
                (new Vector3(95f, 4.5f, 177f), new Vector3(94f, 3.5f, 163f), "shore_stop_north"),
                (new Vector3(71.2f, 1.7f, 156f), new Vector3(82f, 1.2f, 154f), "shore_stop_inside"),
                (new Vector3(86f, 1.7f, 158f), new Vector3(100f, 1.4f, 160f), "hardware_inside"),
                (new Vector3(81f, 6f, 165.5f), new Vector3(81f, 6.5f, 194f), "estate_front"),
                (new Vector3(70f, 7f, 174f), new Vector3(68f, 0f, 183f), "estate_parking"),
                (new Vector3(84f, 9f, 236f), new Vector3(81f, 4f, 200f), "estate_from_beach"),
                (new Vector3(62f, 6f, 152f), new Vector3(38f, 3f, 152f), "houses_west"),
                (new Vector3(108.8f, 6f, 158f), new Vector3(124f, 3f, 160f), "houses_east"),
                (new Vector3(69f, 5f, 108f), new Vector3(80f, 1.5f, 120f), "park"),
                (new Vector3(72f, 5f, 186f), new Vector3(120f, 3f, 192f), "houses_north_east"),
                (new Vector3(westBeach.x + 6f, westBeach.y + 2.5f, westBeach.z - 10f), new Vector3(westBeach.x - 2f, westBeach.y, westBeach.z + 18f), "beach_west"),
                (new Vector3(tower.x - 8f, tower.y + 3f, tower.z - 10f), tower + Vector3.up * 2f, "lifeguard_tower"),
                (new Vector3(northBeach.x - 14f, northBeach.y + 2f, northBeach.z - 2f), new Vector3(northBeach.x + 10f, northBeach.y, northBeach.z + 2f), "beach_north"),
                (new Vector3(Town.WestX, 2.5f, 96f), new Vector3(Town.WestX, 0.5f, 140f), "sunset_drive"),
            };
            CopyDrawer.TakeTiming();
            foreach (var shot in shots)
                yield return BayProbe.Shot(ctx, shot.From, shot.To, shot.Name);
            var (drawMs, frames) = CopyDrawer.TakeTiming();
            ctx.Check("copies.draw_time", frames > 0 && drawMs < 2.5, $"{drawMs:0.00} ms a frame over {frames} frames");
        }

        /// <summary>Whether two rotated rectangles overlap (by more than <paramref name="slack"/> metres), by their corners.</summary>
        private static bool Overlap(Vector2 ca, Vector2 sa, float ya, Vector2 cb, Vector2 sb, float yb, float slack)
        {
            bool Inside(Vector2 p, Vector2 c, Vector2 s, float yaw)
            {
                var rad = -yaw * Mathf.Deg2Rad;
                var d = p - c;
                var lx = d.x * Mathf.Cos(rad) + d.y * Mathf.Sin(rad);
                var lz = -d.x * Mathf.Sin(rad) + d.y * Mathf.Cos(rad);
                return Mathf.Abs(lx) < s.x / 2f - slack && Mathf.Abs(lz) < s.y / 2f - slack;
            }
            Vector2[] Corners(Vector2 c, Vector2 s, float yaw)
            {
                var r = Quaternion.Euler(0f, yaw, 0f);
                return new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f), (0f, 0f) }.Select(k =>
                {
                    var v = r * new Vector3(k.Item1 * s.x / 2f, 0f, k.Item2 * s.y / 2f);
                    return c + new Vector2(v.x, v.z);
                }).ToArray();
            }
            return Corners(ca, sa, ya).Any(p => Inside(p, cb, sb, yb)) || Corners(cb, sb, yb).Any(p => Inside(p, ca, sa, ya));
        }
    }
}
