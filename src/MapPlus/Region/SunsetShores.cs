using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Il2CppScheduleOne.Map;
using MapPlus.World;
using MelonLoader;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// Builds Sunset Shores into the loaded Main scene: the peninsula, Sunset Drive and the Shore Drive loop, the
    /// ten beach houses, the Shore Stop (Gas-Mart and Handy Hank's), the Shore Drive Estate, the beach, the deal
    /// spots and the navmesh. See <see cref="Layout"/> for the land and <see cref="Town"/> for where things stand.
    /// </summary>
    internal static class SunsetShores
    {
        public const string RootName = "MapPlus Sunset Shores";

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
            Site.Reset();
            Root = new GameObject(RootName);

            var ok = Step(log, "land", () => LandBuilder.Build(log));
            Step(log, "roads", () => BuildRoads(log));
            Step(log, "wharf", () => OpenWharf(log));
            Site.TakeRoads();
            Site.Take(Expand(Town.Store, 1f));
            Site.Take(Town.Forecourt);
            Site.Take(Expand(Town.DockApron, 1f));
            Site.Take(Rect.MinMaxRect(Town.Estate.xMin - 1f, Town.Estate.yMin - 6f, Town.Estate.xMax + 1f, Town.Estate.yMax + 9f));
            Site.Take(Town.EstateCourt);

            Step(log, "houses", () =>
            {
                var parent = new GameObject("Houses").transform;
                parent.SetParent(Root.transform, false);
                HouseCopier.Build(parent, log);
                foreach (var h in HouseCopier.Houses)
                {
                    Houses.Add(h.Building);
                    Site.Take(h.Center, h.Size + new Vector2(2f, 2f), h.Yaw);
                }
            });
            Step(log, "shore stop", () => ShoreStop.Build(Root.transform, log));
            Step(log, "shops", () => StoreShops.Build(log));
            Step(log, "estate", () => Estate.Build(Root.transform, log));
            Step(log, "deal spots", () => DealSpots.Build(Root.transform, log));
            Physics.SyncTransforms();
            Step(log, "beach", () => BeachProps.Build(Root.transform, log));
            Physics.SyncTransforms();
            Step(log, "navmesh", () => RegionNavMesh.Build(log));

            log.Msg($"Sunset Shores built in {(Time.realtimeSinceStartup - started) * 1000f:0} ms: {Houses.Count} houses, {Roads?.Placed.Count ?? 0} road pieces, {Palms.Planted.Count} palms.");
            return ok;
        }

        /// <summary>Runs one stage; a failure is logged and the rest still gets built.</summary>
        private static bool Step(MelonLogger.Instance log, string name, Func<bool> body)
        {
            try
            {
                return body();
            }
            catch (Exception e)
            {
                log.Error($"Sunset Shores {name}: {e}");
                return false;
            }
        }

        private static void Step(MelonLogger.Instance log, string name, Action body) => Step(log, name, () =>
        {
            body();
            return true;
        });

        public static void Reset()
        {
            RegionNavMesh.Clear();
            StoreShops.Reset();
            ShoreStop.Reset();
            Estate.Reset();
            HouseCopier.Reset();
            Palms.Reset();
            Site.Reset();
            Root = null;
            Roads = null;
            Houses.Clear();
        }

        private static Rect Expand(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        // ------------------------------------------------------------------------------------------ roads

        /// <summary>
        /// Sunset Drive leaves the Downtown waterfront road northward (a T replaces the game's straight there),
        /// crosses the wharf and becomes the west side of Shore Drive, a loop round the Shore Stop: a T where the
        /// loop's south side turns off, bends at the other three corners.
        /// </summary>
        private static void BuildRoads(MelonLogger.Instance log)
        {
            var parent = new GameObject("Roads").transform;
            parent.SetParent(Root.transform, false);
            Roads = new RoadBuilder(parent, log);
            const float y = Town.RoadY;

            foreach (var original in FindRoadPiecesAt(new Vector3(Town.WestX, 0f, Town.DowntownRoadZ), 2f))
                original.SetActive(false);
            Roads.Place(RoadBuilder.Piece.T, new Vector3(Town.WestX, 0f, Town.DowntownRoadZ), 180f);
            // across the wharf (just above its deck), then on north
            Roads.Run(new Vector3(Town.WestX, y + 0.02f, Town.DowntownRoadZ + 10f), new Vector3(Town.WestX, y + 0.02f, Town.DowntownRoadZ + 20f));
            Roads.Run(new Vector3(Town.WestX, y, Town.DowntownRoadZ + 30f), new Vector3(Town.WestX, y, Town.SouthZ - 10f));
            Roads.Place(RoadBuilder.Piece.T, new Vector3(Town.WestX, y, Town.SouthZ), 270f);
            Roads.Run(new Vector3(Town.WestX, y, Town.SouthZ + 10f), new Vector3(Town.WestX, y, Town.NorthZ - 10f));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.WestX, y, Town.NorthZ), 0f);
            Roads.Run(new Vector3(Town.WestX + 10f, y, Town.NorthZ), new Vector3(Town.EastX - 10f, y, Town.NorthZ));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.EastX, y, Town.NorthZ), 90f);
            Roads.Run(new Vector3(Town.EastX, y, Town.NorthZ - 10f), new Vector3(Town.EastX, y, Town.SouthZ + 10f));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.EastX, y, Town.SouthZ), 180f);
            Roads.Run(new Vector3(Town.EastX - 10f, y, Town.SouthZ), new Vector3(Town.WestX + 10f, y, Town.SouthZ));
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
            var corridor = new Bounds(new Vector3(Town.WestX, 0f, 99f), new Vector3(11f, 20f, 18f));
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

        /// <summary>A GUID derived from a name, so a building keeps its identity across loads.</summary>
        public static Guid StableGuid(string name)
        {
            using var md5 = MD5.Create();
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(name)));
        }
    }
}
