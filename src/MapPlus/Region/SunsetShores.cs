using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Doors;
using Il2CppScheduleOne.Map;
using MapPlus.World;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// Builds Sunset Shores into the loaded Main scene: the land, the roads (Sunset Drive from the Downtown waterfront,
    /// Shore Drive along the beach), the ten houses, the Gas-Mart and the opening in the wharf railing.
    /// </summary>
    internal static class SunsetShores
    {
        public const string RootName = "MapPlus Sunset Shores";

        /// <summary>Shore Drive runs east-west along the backs of the beach lots.</summary>
        public const float ShoreDriveZ = 141f;
        /// <summary>Sunset Drive runs north from the Downtown waterfront road (z 91) to Shore Drive.</summary>
        public const float SunsetDriveX = 51.5f;
        public const float DowntownRoadZ = 91f;
        /// <summary>Road surface height (the Downtown roads are at 0).</summary>
        public const float RoadY = 0f;
        /// <summary>Street edge of the beach lots (Shore Drive's north sidewalk).</summary>
        public const float LotFrontZ = ShoreDriveZ + 5f;

        public sealed class Lot
        {
            public string Name;
            public HouseDesign.Kind Kind;
            public float MinX, MaxX;
            public int Variant;
            public float CenterX => (MinX + MaxX) / 2f;
            public float Width => MaxX - MinX;
        }

        /// <summary>The ten beachfront lots, west to east. House numbers follow Shore Drive.</summary>
        public static readonly Lot[] Lots =
        {
            new() { Name = "1 Shore Drive", Kind = HouseDesign.Kind.Single, MinX = 12f, MaxX = 23f, Variant = 0 },
            new() { Name = "3 Shore Drive", Kind = HouseDesign.Kind.Couple, MinX = 24f, MaxX = 38f, Variant = 0 },
            new() { Name = "5 Shore Drive", Kind = HouseDesign.Kind.Single, MinX = 39f, MaxX = 50f, Variant = 1 },
            new() { Name = "7 Shore Drive", Kind = HouseDesign.Kind.Couple, MinX = 52f, MaxX = 66f, Variant = 1 },
            new() { Name = "9 Shore Drive", Kind = HouseDesign.Kind.Couple, MinX = 67f, MaxX = 81f, Variant = 2 },
            new() { Name = "11 Shore Drive", Kind = HouseDesign.Kind.Single, MinX = 82f, MaxX = 93f, Variant = 2 },
            new() { Name = "13 Shore Drive", Kind = HouseDesign.Kind.Couple, MinX = 94f, MaxX = 108f, Variant = 3 },
            new() { Name = "15 Shore Drive", Kind = HouseDesign.Kind.Single, MinX = 109f, MaxX = 120f, Variant = 3 },
            new() { Name = "17 Shore Drive", Kind = HouseDesign.Kind.Couple, MinX = 121f, MaxX = 135f, Variant = 4 },
            new() { Name = "Shore Drive Estate", Kind = HouseDesign.Kind.Mansion, MinX = 138f, MaxX = 194f, Variant = 0 },
        };

        /// <summary>The Gas-Mart: west of Sunset Drive, its pumps facing the road (outside Uptown's region bounds).</summary>
        public static readonly Vector3 GasMartPosition = new(28f, Layout.GroundY, 122f);
        public const float GasMartYaw = 180f;

        public static GameObject Root { get; private set; }
        public static readonly List<NPCEnterableBuilding> Houses = new();
        public static RoadBuilder Roads { get; private set; }

        /// <summary>Builds everything. Safe to call once per Main scene load.</summary>
        public static bool Build(MelonLogger.Instance log)
        {
            if (Root != null)
                return true;
            var started = Time.realtimeSinceStartup;
            Houses.Clear();
            Root = new GameObject(RootName);

            var ok = LandBuilder.Build(log);
            BuildRoads(log);
            OpenWharf(log);
            BuildHouses(log);
            BuildGasMart(log);
            GasMartShop.Build(log);
            DealSpots.Build(Root.transform, log);
            Props.Build(Root.transform);
            Physics.SyncTransforms();
            RegionNavMesh.Build(log);

            log.Msg($"Sunset Shores built in {(Time.realtimeSinceStartup - started) * 1000f:0} ms: {Houses.Count} houses, {Roads.Placed.Count} road pieces.");
            return ok;
        }

        public static void Reset()
        {
            RegionNavMesh.Clear();
            GasMartShop.Reset();
            Root = null;
            Roads = null;
            Houses.Clear();
        }

        // ------------------------------------------------------------------------------------------ roads

        private static void BuildRoads(MelonLogger.Instance log)
        {
            var parent = new GameObject("Roads").transform;
            parent.SetParent(Root.transform, false);
            Roads = new RoadBuilder(parent, log);

            // Sunset Drive: the Downtown waterfront road gets a T where Sunset Drive leaves it northward. The game's
            // straight piece there is switched off.
            foreach (var original in FindRoadPiecesAt(new Vector3(SunsetDriveX, 0f, DowntownRoadZ), 2f))
                original.SetActive(false);
            Roads.Place(RoadBuilder.Piece.T, new Vector3(SunsetDriveX, 0f, DowntownRoadZ), 180f);
            Roads.Run(new Vector3(SunsetDriveX, RoadY + 0.02f, DowntownRoadZ + 10f), new Vector3(SunsetDriveX, RoadY, ShoreDriveZ - 10f));
            Roads.Place(RoadBuilder.Piece.T, new Vector3(SunsetDriveX, RoadY, ShoreDriveZ), 0f);

            // Shore Drive: west from the T to a cap at x 9, east to a cap at x 159 (the estate gate).
            Roads.Run(new Vector3(SunsetDriveX - 10f, RoadY, ShoreDriveZ), new Vector3(21.5f, RoadY, ShoreDriveZ));
            Roads.Place(RoadBuilder.Piece.Cap, new Vector3(14f, RoadY, ShoreDriveZ), 270f);
            Roads.Run(new Vector3(SunsetDriveX + 10f, RoadY, ShoreDriveZ), new Vector3(151.5f, RoadY, ShoreDriveZ));
            Roads.Place(RoadBuilder.Piece.Cap, new Vector3(159f, RoadY, ShoreDriveZ), 90f);
        }

        private static IEnumerable<GameObject> FindRoadPiecesAt(Vector3 center, float tolerance)
        {
            var roads = GameObject.Find("Map/Hyland Point/Roads");
            if (roads == null)
                yield break;
            for (var i = 0; i < roads.transform.childCount; i++)
            {
                var t = roads.transform.GetChild(i);
                var p = t.position;
                if (Mathf.Abs(p.x - center.x) < tolerance && Mathf.Abs(p.z - center.z) < tolerance)
                    yield return t.gameObject;
            }
        }

        /// <summary>Opens the Downtown wharf where Sunset Drive crosses it: railings, barriers, lamps and seats in the way go.</summary>
        private static void OpenWharf(MelonLogger.Instance log)
        {
            var pier = GameObject.Find("Map/Hyland Point/Region_Uptown/Pier");
            if (pier == null)
                return;
            var corridor = new Bounds(new Vector3(SunsetDriveX, 0f, 99f), new Vector3(11f, 20f, 18f));
            var hidden = 0;
            foreach (var group in new[] { "Fence", "Road barriers", "Lamps", "Planters", "Seats" })
            {
                var g = pier.transform.Find(group);
                if (g == null)
                    continue;
                for (var i = 0; i < g.childCount; i++)
                {
                    var child = g.GetChild(i);
                    var renderers = child.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0)
                        continue;
                    var b = renderers[0].bounds;
                    foreach (var r in renderers)
                        b.Encapsulate(r.bounds);
                    if (b.Intersects(corridor))
                    {
                        child.gameObject.SetActive(false);
                        hidden++;
                    }
                }
            }
            log.Msg($"Wharf opened for Sunset Drive ({hidden} objects hidden).");
        }

        // ------------------------------------------------------------------------------------------ houses

        private static void BuildHouses(MelonLogger.Instance log)
        {
            var parent = new GameObject("Houses").transform;
            parent.SetParent(Root.transform, false);
            var doorTemplate = FindDoorTemplate();
            if (doorTemplate == null)
                log.Warning("No door template found; houses get no front doors.");

            foreach (var lot in Lots)
            {
                var design = HouseDesign.Build(lot.Kind, lot.Width, lot.Variant);
                var origin = new Vector3(lot.CenterX, Layout.GroundY, LotFrontZ);
                var house = design.Boxes.Build(lot.Name, ObjectCloner.StagingRoot, origin, 0f);

                StaticDoor door = null;
                if (doorTemplate != null)
                {
                    var doorPos = house.transform.TransformPoint(design.Door) + new Vector3(0f, 0.1f, -0.02f);
                    var copy = ObjectCloner.Clone(doorTemplate.gameObject, doorPos, doorTemplate.transform.rotation, house.transform, "Front door");
                    door = copy.GetComponent<StaticDoor>();
                }

                var building = house.AddComponent<NPCEnterableBuilding>();
                building.BuildingName = lot.Name;
                building.BakedGUID = StableGuid("mapplus:building:" + lot.Name).ToString();
                if (door != null)
                {
                    building.Doors = new Il2CppReferenceArray<StaticDoor>(new[] { door });
                    door.Building = building;
                }
                house.transform.SetParent(parent, true); // wakes it up
                Houses.Add(building);
            }
        }

        /// <summary>The Modern Mansion's glass front door: a modern StaticDoor (knock, enter and exit sounds).</summary>
        private static StaticDoor FindDoorTemplate()
        {
            var mansion = GameObject.Find("Map/Hyland Point/Region_Uptown/Modern mansion");
            return mansion?.GetComponentsInChildren<StaticDoor>(true).FirstOrDefault(d => d.name.StartsWith("Metal Glass Door"));
        }

        // ------------------------------------------------------------------------------------------ gas station

        private static void BuildGasMart(MelonLogger.Instance log)
        {
            var original = GameObject.Find("Map/Hyland Point/Region_Westville/Slums Gas Station");
            if (original == null)
            {
                log.Warning("Westville Gas-Mart not found; Sunset Shores gets no gas station.");
                return;
            }
            ObjectCloner.Clone(original, GasMartPosition, Quaternion.Euler(0f, GasMartYaw, 0f), Root.transform, "Gas-Mart (Sunset Shores)", StripGasMart);
        }

        /// <summary>
        /// Before the copy wakes: it must not be a second "Slums Gas Station" for NPCs, and loose props and storage
        /// (draggable bottles, drums, pallets, crates) carry baked GUIDs that would clash with the originals.
        /// Graffiti and grime belong to Westville, not the beach.
        /// </summary>
        private static void StripGasMart(GameObject copy)
        {
            foreach (var b in copy.GetComponentsInChildren<NPCEnterableBuilding>(true).ToArray())
                Object.DestroyImmediate(b);
            var gameplay = new[] { "SceneDraggable", "StorageEntity", "StorageEntityInteractable", "StorageEntityVisualizer", "PhysicsDamageable" };
            foreach (var t in copy.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (t == null || t == copy.transform)
                    continue;
                if (t.GetComponents<Component>().Any(c => c != null && gameplay.Contains(c.GetIl2CppType().Name)))
                    Object.DestroyImmediate(t.gameObject);
            }
            foreach (var t in copy.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Graffiti") || t.name == "Grime").ToArray())
                t.gameObject.SetActive(false);
        }

        /// <summary>A GUID derived from a name, so a building keeps its identity across loads.</summary>
        public static Guid StableGuid(string name)
        {
            using var md5 = MD5.Create();
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(name)));
        }
    }
}
