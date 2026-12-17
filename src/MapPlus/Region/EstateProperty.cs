using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using Grid = Il2CppScheduleOne.Tiles.Grid;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// The Shore Drive Estate as a property the player buys from Ray for $500,000 (code
    /// <see cref="Code"/>): made from a copy of the game's Barn (a plain <see cref="Property"/>), so ownership,
    /// saving, employees, building, the property list and Ray's dialogue all treat it as one of the game's.
    ///
    /// - Six of the game's loading docks along the motor court (the Barn's kind, where a van pulls in nose first and
    ///   workers load it from the back): three each side of the front steps. Handlers move goods to and from a van
    ///   parked in one.
    /// - Building grids on every floor of every room (stairs, chimneys and the strips along the inner walls left out,
    ///   so nothing is built through a wall or a doorway).
    /// - 16 employees, idling on the east end of the veranda; the skip bin by the west gate; the save intercom inside
    ///   the front door; a for-sale sign at the court's west gate.
    /// </summary>
    internal static class EstateProperty
    {
        public const string Code = "shoredriveestate";
        public const string Name = "Shore Drive Estate";
        public const float Price = 500000f;
        public const int EmployeeCapacity = 16;

        /// <summary>The spawned property (this load), or null.</summary>
        public static Property Property { get; private set; }

        /// <summary>Where each dock's kerb end is (the bay runs south from it, towards the road).</summary>
        public static readonly Vector3[] DockKerbs = new[] { 69.6f, 73f, 76.4f, 85.6f, 89f, 92.4f }
            .Select(x => new Vector3(x, Layout.GroundY + 0.02f, KerbZ)).ToArray();

        /// <summary>The veranda's front edge is at z 181.58; vans stop just short of it.</summary>
        public const float KerbZ = 181.3f;

        private static GameObject _template;

        // the house's local frame (World/Estate.cs): origin at its south-west corner, floors at B, L1, L2
        private static Vector3 O => new(Town.Estate.xMin, Layout.GroundY, Town.Estate.yMin);
        private const float B = 0.6f, L1 = 3.9f, L2 = 7.2f;

        /// <summary>While the scene initializes: the template (once a session).</summary>
        public static void Prepare(MelonLogger.Instance log)
        {
            Property = null;
            if (_template == null)
            {
                var barn = PropertyKit.Find("barn") ?? throw new InvalidOperationException("the game has no Barn");
                var started = Time.realtimeSinceStartup;
                _template = MakeTemplate(barn, log);
                var p = _template.GetComponent<Property>();
                log.Msg($"{Name}: template made from the Barn in {(Time.realtimeSinceStartup - started) * 1000f:0} ms ({p.LoadingDocks.Length} loading docks, {p.Grids.Count} grids, {p.Grids.ToArray().Sum(g => g.Tiles.Count)} tiles).");
            }
        }

        /// <summary>Once the player is in (or the save starts loading properties): the property itself.</summary>
        public static void Spawn(MelonLogger.Instance log)
        {
            Property = PropertyKit.Spawn<Property>(_template, PropertyKit.Find("barn")?.gameObject.scene ?? default, log);
            if (Property != null)
                log.Msg($"{Name}: spawned in scene '{Property.gameObject.scene.name}', {(Property.IsOwned ? "owned" : "for sale")} at {MoneyManager.FormatAmount(Price, false, false)}.");
        }

        public static void Reset() => Property = null;

        private static GameObject MakeTemplate(Property barn, MelonLogger.Instance log)
        {
            var dockPath = barn.LoadingDocks[0].transform;
            var gridPath = barn.Grids[0].transform;
            var go = PropertyKit.Template(barn, Name,
                new[] { "Content", "Employees", "SleepCamera", "ForSaleSign", "CameraBounds", "BoundingBox", "PoI", "SpawnPoint", "NPCSpawn", "EmployeeIdlePoints", "AudioZoneModifier", "Skip bin" },
                RelativePath(barn.transform, dockPath), RelativePath(barn.transform, gridPath));
            var root = go.transform;
            var p = go.GetComponent<Property>();
            p.propertyName = Name;
            p.propertyCode = Code;
            p.Price = Price;
            p.EmployeeCapacity = EmployeeCapacity;
            p.DefaultRotation = 0f;
            p.ContentCullingEnabled = true;

            var g = Layout.GroundY;
            root.position = new Vector3(81f, g, 195f);
            PropertyKit.Place(root.Find("SpawnPoint"), new Vector3(81f, g, 179.4f), 0f);
            p.SpawnPoint = root.Find("SpawnPoint");
            p.InteriorSpawnPoint = PropertyKit.Point(root, "InteriorSpawnPoint", O + new Vector3(23f, B + 0.02f, 3f), 0f);
            p.NPCSpawnPoint = PropertyKit.Place(root.Find("NPCSpawn"), new Vector3(60.5f, g, 177.5f), 90f);
            PropertyKit.Place(root.Find("PoI"), new Vector3(81f, g, 195f));
            PropertyKit.Place(root.Find("SleepCamera"), new Vector3(70f, g + 7f, 168f));
            root.Find("SleepCamera").LookAt(new Vector3(81f, g + 5f, 192f));
            PropertyKit.Place(root.Find("CameraBounds/Min"), new Vector3(57f, g + 0.5f, 175f));
            PropertyKit.Place(root.Find("CameraBounds/Max"), new Vector3(105f, g + 20f, 212f));

            // The save intercom on the vestibule's west wall, inside the front door (its face is its local -x)
            PropertyKit.Place(root.Find("Content").GetChild(0), O + new Vector3(18.3f, B + 1.5f, -1f), 180f);

            // For-sale sign at the court's west gate, facing the road
            var sign = root.Find("ForSaleSign");
            PropertyKit.Place(sign, new Vector3(61.2f, g, 176.9f), 270f);
            sign.gameObject.SetActive(true);
            PropertyKit.SetText(sign, "Name", Name);
            PropertyKit.SetText(sign, "Price", MoneyManager.FormatAmount(Price, false, false));

            // The skip bin by the west gate; whoever empties it stands south of it
            p.DisposalArea = PropertyKit.Place(root.Find("Skip bin"), new Vector3(61.4f, g, 184.4f), 180f).GetComponent<PropertyDisposalArea>();

            // Employees idle on the veranda's east end, two rows facing the court
            var idle = root.Find("EmployeeIdlePoints");
            PropertyKit.Place(idle, new Vector3(90f, g + B + 0.05f, 183.8f));
            for (var i = idle.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(idle.GetChild(i).gameObject);
            var points = new List<Transform>();
            for (var i = 0; i < EmployeeCapacity; i++)
                points.Add(PropertyKit.Point(idle, $"Idle point {i + 1}", new Vector3(84.5f + (i % 8) * 1.8f, g + B + 0.05f, i < 8 ? 183f : 184.6f), 180f));
            p.EmployeeIdlePoints = new Il2CppReferenceArray<Transform>(points.ToArray());

            // Bounds: centre block (with the cross gable), west wing, east wing and turret
            var bounds = root.Find("BoundingBox");
            PropertyKit.Place(bounds, new Vector3(81f, g, 195f));
            var boxTemplate = bounds.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault()?.gameObject;
            var boxes = new[]
            {
                PropertyKit.Box(boxTemplate, bounds, "Centre", O + new Vector3(23f, 8.25f, 7.5f), new Vector3(22f, 16.5f, 19f)),
                PropertyKit.Box(boxTemplate, bounds, "West wing", O + new Vector3(6f, 6.5f, 8.5f), new Vector3(12f, 13f, 15f)),
                PropertyKit.Box(boxTemplate, bounds, "East wing", O + new Vector3(40f, 8.5f, 9f), new Vector3(12f, 17f, 16f)),
            };
            for (var i = bounds.childCount - 1; i >= 0; i--)
                if (!boxes.Any(b => b.transform == bounds.GetChild(i)))
                    Object.DestroyImmediate(bounds.GetChild(i).gameObject);
            p.propertyBoundsColliders = new Il2CppReferenceArray<BoxCollider>(boxes);
            PropertyKit.RelinkEnclosures(bounds);
            var audio = root.Find("AudioZoneModifier");
            PropertyKit.Place(audio, O + new Vector3(23f, 8f, 8.5f));
            var audioBox = audio.GetComponent<BoxCollider>();
            audioBox.center = Vector3.zero;
            audioBox.size = new Vector3(46f, 16f, 19f);

            // Six loading docks along the court, nose to the veranda (the bay runs from the kerb towards the road)
            var dockTemplate = root.Find(dockPath.name).gameObject;
            var docks = new List<LoadingDock>();
            for (var i = 0; i < DockKerbs.Length; i++)
            {
                var dock = PropertyKit.Dock(dockTemplate, root, $"Loading Dock {i + 1}", DockKerbs[i], 180f);
                // its number painted in the bay, as the game's are (the game has paint for 1 to 3 only)
                var paint = DockPaint.For(i + 1, log);
                foreach (var projector in dock.GetComponentsInChildren<UnityEngine.Rendering.Universal.DecalProjector>(true))
                    if (paint != null)
                        projector.material = paint;
                docks.Add(dock);
            }
            Object.DestroyImmediate(dockTemplate);
            p.LoadingDocks = new Il2CppReferenceArray<LoadingDock>(docks.ToArray());

            // Building grids on every floor
            var gridTemplate = root.Find(gridPath.name).gameObject;
            var grids = new Transform[] { new GameObject("Grids").transform };
            grids[0].SetParent(root, false);
            p.Grids.Clear();
            foreach (var spec in Floors())
                p.Grids.Add(MakeGrid(gridTemplate, grids[0], spec));
            Object.DestroyImmediate(gridTemplate);
            log.Msg($"{Name}: {PropertyKit.Rebatch(go)} static-batched parts given batch roots.");
            return go;
        }

        // ------------------------------------------------------------------------------------------ grids

        private sealed class FloorSpec
        {
            public string Name;
            public float Level;
            public Rect[] Rooms;      // house-local x, z: where tiles may go
            public Rect[] Obstacles;  // stairs, chimneys, wall strips
        }

        /// <summary>
        /// The house's floors (World/Estate.cs): the rooms with 0.3 m kept clear of every wall line, minus stairs,
        /// stairwells, chimney breasts and a strip along each inner wall (so nothing stands in a wall or a doorway).
        /// </summary>
        private static IEnumerable<FloorSpec> Floors()
        {
            Rect R(float x0, float z0, float x1, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);
            var chimneyW = R(10.45f, 8.85f, 11.95f, 10.75f);
            var chimneyE = R(44.45f, 10.85f, 45.95f, 12.75f);
            var stair1 = R(12.15f, 5.85f, 13.8f, 11f);
            var stair2 = R(32.2f, 5.85f, 33.85f, 11f);
            var stair3 = R(40.1f, 1.35f, 41.6f, 6.5f);
            var westWing = R(0.3f, 1.3f, 11.7f, 15.7f);
            var centre = R(12.3f, 0.3f, 33.7f, 16.7f);
            var vestibule = R(18.3f, -1.7f, 27.7f, 0.3f);
            var eastWing = R(34.3f, 2.3f, 45.7f, 16.7f);
            var turretBay = R(40.3f, 1.3f, 45.7f, 2.3f);

            yield return new FloorSpec { Name = "Ground floor west wing", Level = B + 0.02f, Rooms = new[] { westWing }, Obstacles = new[] { chimneyW } };
            yield return new FloorSpec { Name = "Ground floor hall", Level = B + 0.02f, Rooms = new[] { centre, vestibule }, Obstacles = new[] { stair1 } };
            yield return new FloorSpec { Name = "Ground floor east wing", Level = B + 0.02f, Rooms = new[] { eastWing, turretBay }, Obstacles = new[] { chimneyE } };
            yield return new FloorSpec { Name = "First floor west wing", Level = L1, Rooms = new[] { westWing }, Obstacles = new[] { chimneyW, R(0f, 8.2f, 12f, 8.8f) } };
            yield return new FloorSpec { Name = "First floor centre", Level = L1, Rooms = new[] { centre, vestibule }, Obstacles = new[] { stair1, stair2, R(12f, 11.9f, 34f, 12.5f), R(23.2f, 12.2f, 23.8f, 17f) } };
            yield return new FloorSpec { Name = "First floor east wing", Level = L1, Rooms = new[] { eastWing, turretBay }, Obstacles = new[] { chimneyE, stair3, R(34f, 9.2f, 46f, 9.8f) } };
            yield return new FloorSpec { Name = "Top floor", Level = L2, Rooms = new[] { centre, vestibule }, Obstacles = new[] { stair2 } };
            yield return new FloorSpec { Name = "Turret room", Level = L2, Rooms = new[] { R(40.3f, 1.3f, 45.7f, 6.7f) }, Obstacles = new[] { stair3 } };
        }

        private static Grid MakeGrid(GameObject template, Transform parent, FloorSpec spec)
        {
            const float step = 0.5f;
            var xMin = spec.Rooms.Min(r => r.xMin);
            var zMin = spec.Rooms.Min(r => r.yMin);
            var xMax = spec.Rooms.Max(r => r.xMax);
            var zMax = spec.Rooms.Max(r => r.yMax);
            var width = (int)Math.Floor((xMax - xMin) / step);
            var height = (int)Math.Floor((zMax - zMin) / step);
            // tile (x, y) covers [x0 + x * step, x0 + (x + 1) * step] (its centre is the grid's local (x / 2, y / 2))
            bool Include(int x, int y)
            {
                var tile = Rect.MinMaxRect(xMin + x * step, zMin + y * step, xMin + (x + 1) * step, zMin + (y + 1) * step);
                if (!spec.Rooms.Any(r => tile.xMin >= r.xMin - 0.001f && tile.xMax <= r.xMax + 0.001f && tile.yMin >= r.yMin - 0.001f && tile.yMax <= r.yMax + 0.001f))
                    return false;
                return !spec.Obstacles.Any(o => tile.Overlaps(o));
            }
            var origin = O + new Vector3(xMin + step / 2f, spec.Level, zMin + step / 2f);
            return PropertyKit.Grid(template, parent, spec.Name, Code + "/grid/" + spec.Name, origin, 0f, width, height, Include);
        }

        private static string RelativePath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
