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
            yield return WorldTests(ctx);
            yield return NpcTests.Run(ctx);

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

            // Land: solid ground at road level inland, sand going into the water at the beach
            foreach (var (x, z, expect, name) in new[]
                     {
                         (60f, 125f, Layout.GroundY, "inland"), (20f, 150f, Layout.GroundY, "west"), (150f, 137f, Layout.GroundY, "estate"),
                         (80f, 185f, -4.5f, "beach"), (5f, 140f, -3f, "ramp"),
                     })
            {
                var hit = Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out var rh, 120f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"ground {name} ({x},{z}): {(hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss")}");
                ctx.Check($"land.{name}", hit && rh.point.y > expect - 1.5f && rh.point.y < Layout.GroundY + 0.6f, hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss");
            }

            // Roads, houses and doors
            ctx.Check("roads.pieces", SunsetShores.Roads.Placed.Count >= 18, $"{SunsetShores.Roads.Placed.Count} pieces");
            var roadRoot = SunsetShores.Root.transform.Find("Roads");
            for (var i = 0; i < roadRoot.childCount; i++)
            {
                var piece = roadRoot.GetChild(i);
                var renderers = piece.GetComponentsInChildren<Renderer>(true);
                sb.AppendLine($"road '{piece.name}' active {piece.gameObject.activeInHierarchy} at {piece.position} yaw {piece.eulerAngles.y:0}: {renderers.Length} renderers, {renderers.Count(r => r.enabled && r.gameObject.activeInHierarchy)} on, {renderers.Count(r => r.isPartOfStaticBatch)} batched; comps [{string.Join(",", piece.GetComponents<Component>().Select(c => c.GetIl2CppType().Name))}]");
                if (i < 3)
                    foreach (var r in renderers.Take(8))
                        sb.AppendLine($"    {r.name} enabled {r.enabled} active {r.gameObject.activeInHierarchy} batched {r.isPartOfStaticBatch} root {r.staticBatchRootTransform?.name} bounds {r.bounds.center} {r.bounds.size} mesh {r.GetComponent<MeshFilter>()?.sharedMesh?.name}");
            }
            ctx.Check("houses.count", SunsetShores.Houses.Count == 10, $"{SunsetShores.Houses.Count}");
            foreach (var house in SunsetShores.Houses)
            {
                var doors = house.Doors?.Length ?? 0;
                sb.AppendLine($"house '{house.BuildingName}' at {house.transform.position} doors {doors} guid {house.GUID}");
                ctx.Check($"house.{house.BuildingName}.door", doors == 1 && house.Doors[0].Building == house, $"{doors} doors");
            }
            var gas = SunsetShores.Root.transform.Find("Gas-Mart (Sunset Shores)");
            ctx.Check("gasmart.placed", gas != null);
            // Region: registered as the 7th region, found by position, locked below Kingpin I, cartel influence tracked
            var map = Il2CppScheduleOne.Map.Map.Instance;
            var data = map.GetRegionData(RegionRegistration.RegionId);
            ctx.Check("region.registered", data != null && map.Regions.Length == 7, $"{map.Regions.Length} regions, name '{data?.Name}', rank {data?.RankRequirement.ToString()}");
            foreach (var (x, z, inside) in new[] { (80f, 150f, true), (28f, 122f, true), (150f, 185f, true), (40f, 60f, false), (128f, 114f, false) })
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
            foreach (var (p, name) in new[] { (new Vector3(31f, 0f, 141f), "shore_drive"), (new Vector3(62f, -2.6f, 178f), "beach"), (new Vector3(51.5f, 0f, 120f), "sunset_drive"), (new Vector3(58f, 0f, 148f), "house_front") })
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
            var found = PathBetween(new Vector3(51.5f, 0f, 84f), new Vector3(62f, -2.6f, 178f), path, sb);
            ctx.Check("nav.path_downtown_to_beach", found && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, $"{path.status}, {path.corners.Length} corners");
            var pathWest = new UnityEngine.AI.NavMeshPath();
            var foundWest = PathBetween(new Vector3(-25f, -4f, 128f), new Vector3(8.5f, 0f, 155f), pathWest, sb);
            var westEnd = pathWest.corners.Length > 0 ? pathWest.corners[pathWest.corners.Length - 1] : Vector3.zero;
            ctx.Check("nav.path_northtown_to_shore_drive", foundWest && (westEnd - new Vector3(8.5f, 0f, 155f)).magnitude < 1.5f, $"{pathWest.status}, {pathWest.corners.Length} corners, ends at {westEnd}");

            // Deal locations belong to the region
            ctx.Check("deals.region", data != null && data.RegionDeliveryLocations.Length == DealSpots.Spots.Length, $"{data?.RegionDeliveryLocations.Length}");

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

            var shots = new (Vector3 From, Vector3 To, string Name)[]
            {
                (new Vector3(80f, 70f, 70f), new Vector3(95f, -1f, 160f), "region_overview"),
                (new Vector3(95f, 120f, 150f), new Vector3(95.5f, -1f, 151f), "region_topdown"),
                (new Vector3(30f, 12f, 128f), new Vector3(55f, 3f, 155f), "houses_west"),
                (new Vector3(110f, 10f, 128f), new Vector3(90f, 3f, 155f), "houses_middle"),
                (new Vector3(60f, 9f, 205f), new Vector3(60f, 2f, 160f), "houses_from_beach"),
                (new Vector3(150f, 14f, 205f), new Vector3(166f, 5f, 165f), "estate_from_beach"),
                (new Vector3(150f, 10f, 125f), new Vector3(166f, 4f, 155f), "estate_front"),
                (new Vector3(51.5f, 2.5f, 96f), new Vector3(51.5f, 0.5f, 140f), "sunset_drive"),
                (new Vector3(52f, 4f, 172f), new Vector3(62f, 1f, 181f), "lifeguard_tower"),
                (new Vector3(14f, 3f, 150f), new Vector3(8.5f, -1f, 170f), "beach_steps"),
                (new Vector3(24f, 2f, 141f), new Vector3(90f, 0.5f, 141f), "shore_drive"),
                (new Vector3(82f, 8f, 100f), new Vector3(68f, 2f, 116f), "gasmart"),
                (new Vector3(54f, 2.2f, 141f), new Vector3(62f, 1.6f, 152f), "door_close"),
            };
            foreach (var shot in shots)
                yield return BayProbe.Shot(ctx, shot.From, shot.To, shot.Name);
        }
    }
}
