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
            Layout.ClearPads();
            CopyDrawer.Clear();
            Root = new GameObject(RootName);

            // Buildings first: the land is raised round them (level pads under every house and the Estate)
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
                    Layout.AddPad(h.PlotCenter, h.PlotSize + new Vector2(1f, 1f), h.Yaw);
                }
            });
            Step(log, "shore stop", () => ShoreStop.Build(Root.transform, log));
            Step(log, "shops", () => StoreShops.Build(log));
            Step(log, "estate", () => Estate.Build(Root.transform, log));
            Layout.AddPad(Estate.Pad.center, Estate.Pad.size, 0f);
            var ok = Step(log, "land", () => LandBuilder.Build(log));
            Physics.SyncTransforms();
            Step(log, "yards", () => HouseCopier.SettleYards(log));
            Step(log, "deal spots", () => DealSpots.Build(Root.transform, log));
            Physics.SyncTransforms();
            Step(log, "beach", () => BeachProps.Build(Root.transform, log));
            Physics.SyncTransforms();
            // MapPlus's own objects (palms, buildings) are not in the game's baked occlusion data, which was baked when
            // this was open water: it must not cull them (palms vanished as the player walked up to them)
            foreach (var r in Root.GetComponentsInChildren<MeshRenderer>(true))
                r.allowOcclusionWhenDynamic = false;
            Step(log, "copies", () => log.Msg($"Sunset Shores: {CopyDrawer.Adopt(Root.transform)} copied parts of the game's drawn by MapPlus ({CopyDrawer.SubMeshCount} sub-meshes)."));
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
            Layout.ClearPads();
            CopyDrawer.Clear();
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
            // across the wharf (its floor is cut away round the road) and on north
            Roads.Run(new Vector3(Town.WestX, y, Town.DowntownRoadZ + 10f), new Vector3(Town.WestX, y, Town.SouthZ - 10f));
            Roads.Place(RoadBuilder.Piece.T, new Vector3(Town.WestX, y, Town.SouthZ), 270f);
            Roads.Run(new Vector3(Town.WestX, y, Town.SouthZ + 10f), new Vector3(Town.WestX, y, Town.NorthZ - 10f));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.WestX, y, Town.NorthZ), 0f);
            Roads.Run(new Vector3(Town.WestX + 10f, y, Town.NorthZ), new Vector3(Town.EastX - 10f, y, Town.NorthZ));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.EastX, y, Town.NorthZ), 90f);
            Roads.Run(new Vector3(Town.EastX, y, Town.NorthZ - 10f), new Vector3(Town.EastX, y, Town.SouthZ + 10f));
            Roads.Place(RoadBuilder.Piece.Bend, new Vector3(Town.EastX, y, Town.SouthZ), 180f);
            Roads.Run(new Vector3(Town.EastX - 10f, y, Town.SouthZ), new Vector3(Town.WestX + 10f, y, Town.SouthZ));

            // The loading docks' driveway: the loop's north sidewalk gives way to the dock apron in front of the docks
            var cut = 0;
            for (var i = 0; i < parent.childCount; i++)
            {
                var piece = parent.GetChild(i);
                var p = piece.position;
                if (Mathf.Abs(p.z - Town.SouthZ) < 0.5f && p.x > Town.DockApron.xMin && p.x < Town.DockApron.xMax)
                    cut += Roads.RemoveSidewalk(piece.gameObject, c => c.z > Town.SouthZ);
            }
            log.Msg($"Sunset Shores roads: {Roads.Placed.Count} pieces, {cut} sidewalks cut for the dock driveway.");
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
            float roadWest = Town.WestX - Town.RoadHalf, roadEast = Town.WestX + Town.RoadHalf;

            // The deck: its long plank floor is cut in two either side of the road (it is a plain box with a
            // world-space material, so the halves need no new UVs); the steps up onto it from the road go.
            var floor = pier.transform.Find("Floor");
            var parts = new List<Transform>();
            for (var i = 0; floor != null && i < floor.childCount; i++)
                parts.Add(floor.GetChild(i));
            foreach (var part in parts)
            {
                var renderer = part.GetComponent<Renderer>();
                if (renderer == null || !part.gameObject.activeSelf)
                    continue;
                var b = renderer.bounds;
                if (b.max.x <= roadWest || b.min.x >= roadEast || b.max.z < 94f || b.min.z > 106f)
                    continue;
                var turned = Mathf.Abs(Mathf.DeltaAngle(part.eulerAngles.y, 0f)) > 1f;
                if (renderer.isPartOfStaticBatch || turned || b.size.x < 15f)
                {
                    part.gameObject.SetActive(false);
                    hidden++;
                    continue;
                }
                var scale = part.localScale;
                var unit = b.size.x / scale.x; // world metres per unit of x scale
                var east = UnityEngine.Object.Instantiate(part.gameObject, part.parent);
                east.name = part.name + " (MapPlus east of Sunset Drive)";
                SetSpan(east.transform, roadEast, b.max.x, unit);
                SetSpan(part, b.min.x, roadWest, unit);
                part.name += " (MapPlus west of Sunset Drive)";
                log.Msg($"Wharf floor cut round Sunset Drive: x {b.min.x:0.0}..{roadWest:0.0} and {roadEast:0.0}..{b.max.x:0.0}.");
            }

            // The curfew sign stood in the new junction: it moves onto the deck beside the road, still facing traffic
            var vms = GameObject.Find("Map/Hyland Point/VMS Boards/VMS Board (7)");
            if (vms != null && Mathf.Abs(vms.transform.position.x - Town.WestX) < Town.RoadHalf + 1f && Mathf.Abs(vms.transform.position.z - 96f) < 3f)
                vms.transform.position = new Vector3(roadEast + 1.9f, vms.transform.position.y, 99.6f);

            foreach (var group in new[] { "Fence", "Road barriers", "Lamps", "Planters", "Seats", "Supports" })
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

        /// <summary>Stretches a plain box (unturned) along x to run from <paramref name="xMin"/> to <paramref name="xMax"/>.</summary>
        private static void SetSpan(Transform box, float xMin, float xMax, float metresPerUnit)
        {
            var s = box.localScale;
            box.localScale = new Vector3((xMax - xMin) / metresPerUnit, s.y, s.z);
            var p = box.position;
            box.position = new Vector3((xMin + xMax) / 2f, p.y, p.z);
        }

        /// <summary>A GUID derived from a name, so a building keeps its identity across loads.</summary>
        public static Guid StableGuid(string name)
        {
            using var md5 = MD5.Create();
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(name)));
        }
    }
}
