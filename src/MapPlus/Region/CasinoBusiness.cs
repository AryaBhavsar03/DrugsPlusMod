using System;
using System.Linq;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Building;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using Grid = Il2CppScheduleOne.Tiles.Grid;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// The game's Casino (Downtown) as a business the player buys from Ray for $150,000 (code <see cref="Code"/>),
    /// laundering up to $25,000 a day like the game's businesses: made from a copy of the Laundromat (a plain
    /// <see cref="Business"/>), with the Casino's own upstairs office as the laundering office.
    ///
    /// The game built that office (over the back room, a window onto the floor, a stair up beside Ride the Bus) and
    /// barricaded it off: the barricade at the top of the stair and the office's dummy door stay until the Casino is
    /// bought, then go. The office gets a building grid and the game's laundering station (spawned once the save has
    /// loaded, if the save has none). Once owned, the Casino no longer closes on its owner at night.
    /// </summary>
    internal static class CasinoBusiness
    {
        public const string Code = "casino";
        public const string Name = "Casino";
        public const float Price = 150000f;
        public const float LaunderCapacity = 25000f;
        public const string RootPath = "Map/Hyland Point/Region_Downtown/Casino";

        /// <summary>Where the laundering station stands on the office grid (tile x, y) and how it is turned.</summary>
        public static readonly Vector2 StationOrigin = new(3f, 0f);
        public const int StationRotation = 0;

        public static Business Business { get; private set; }
        public static Grid OfficeGrid => Business != null && Business.Grids.Count > 0 ? Business.Grids[0] : null;
        public static GameObject Barricade { get; private set; }
        public static GameObject OfficeDoor { get; private set; }

        /// <summary>The office as measured in the scene (world): floor height and the faces of its four walls.</summary>
        public static Rect Office { get; private set; }
        public static float OfficeFloor { get; private set; }

        private static GameObject _template;
        private static GameObject _root;
        private static float _stationAt = -1f;
        private static BoxCollider _seal;
        private static GameObject _walls;

        /// <summary>While the scene initializes: the Casino's pieces, the office's walls, the template (once a session).</summary>
        public static void Prepare(MelonLogger.Instance log)
        {
            Business = null;
            _stationAt = -1f;
            _root = GameObject.Find(RootPath);
            if (_root == null)
            {
                log.Warning("The Casino was not found; it is not for sale.");
                return;
            }
            Barricade = _root.transform.Find("casino/Barricade")?.gameObject;
            OfficeDoor = _root.transform.Find("Interior/Classical Wood Door (Static) (2)")?.gameObject;
            _seal = _root.transform.Find("casino/OfficeWalls")?.GetComponent<BoxCollider>();
            MeasureOffice();
            _walls = BuildWalls(_root.transform);
            if (_template == null)
            {
                var laundromat = PropertyKit.Find("laundromat")?.TryCast<Business>() ?? throw new InvalidOperationException("the game has no Laundromat");
                _template = MakeTemplate(laundromat, log);
            }
        }

        /// <summary>Once the player is in (or the save starts loading businesses): the business itself.</summary>
        public static void Spawn(MelonLogger.Instance log)
        {
            if (_root == null || _template == null)
                return;
            Business = PropertyKit.Spawn<Business>(_template, PropertyKit.Find("laundromat")?.gameObject.scene ?? default, log);
            if (Business != null)
                log.Msg($"{Name}: spawned as a business in scene '{Business.gameObject.scene.name}', {(Business.IsOwned ? "owned" : "for sale")} at {MoneyManager.FormatAmount(Price, false, false)}, laundering {MoneyManager.FormatAmount(LaunderCapacity, false, false)} a day.");
        }

        public static void Reset()
        {
            Business = null;
            Barricade = null;
            OfficeDoor = null;
            _root = null;
            _seal = null;
            _walls = null;
        }

        /// <summary>
        /// Once a second: the barricade, the dummy door and the office's seal follow ownership (the game fills the
        /// unused office with one solid box; once bought it is walls with a doorway); the laundering station once loaded.
        /// </summary>
        public static void Tick(MelonLogger.Instance log)
        {
            if (Business == null)
                return;
            var owned = Business.IsOwned;
            if (Barricade != null && Barricade.activeSelf == owned)
                Barricade.SetActive(!owned);
            if (OfficeDoor != null && OfficeDoor.activeSelf == owned)
                OfficeDoor.SetActive(!owned);
            if (_seal != null && _seal.enabled == owned)
                _seal.enabled = !owned;
            if (_walls != null && _walls.activeSelf != owned)
                _walls.SetActive(owned);

            if (_stationAt == 0f || !InstanceFinder.IsServer)
                return;
            var load = Singleton<LoadManager>.Instance;
            if (load == null || load.IsLoading || !load.IsGameLoaded)
                return;
            if (_stationAt < 0f)
                _stationAt = Time.unscaledTime + 3f; // the save's objects settle first
            if (Time.unscaledTime < _stationAt)
                return;
            _stationAt = 0f;
            EnsureStation(log);
        }

        /// <summary>The laundering station in the office, if the business has none (a save made before it was bought).</summary>
        public static LaunderingStation EnsureStation(MelonLogger.Instance log)
        {
            foreach (var item in Business.BuildableItems)
            {
                var existing = item?.TryCast<LaunderingStation>();
                if (existing != null)
                    return existing;
            }
            var definition = Registry.GetItem("launderingstation");
            if (definition == null || OfficeGrid == null)
            {
                log.Warning($"{Name}: no laundering station to put in the office.");
                return null;
            }
            var built = NetworkSingleton<BuildManager>.Instance.CreateGridItem(definition.GetDefaultInstance(1), OfficeGrid, StationOrigin, StationRotation, PropertyKit.Guid(Code + "/launderingstation"), null);
            var station = built?.TryCast<LaunderingStation>();
            log.Msg($"{Name}: laundering station put in the office ({(station != null ? station.transform.position.ToString() : "failed")}).");
            return station;
        }

        private static GameObject MakeTemplate(Business laundromat, MelonLogger.Instance log)
        {
            var go = PropertyKit.Template(laundromat, Name,
                new[] { "BoundingBox", "ForSaleSign_Blue (1)", "SpawnPoint", "Grid", "Container", "Employees", "SleepCamera", "PoI" });
            var root = go.transform;
            root.position = new Vector3(17.5f, 0f, 91f);
            var b = go.GetComponent<Business>();
            b.propertyName = Name;
            b.propertyCode = Code;
            b.Price = Price;
            b.EmployeeCapacity = 0;
            b.LaunderCapacity = LaunderCapacity;
            b.LaunderingOperations?.Clear();

            // The entrance porch (raised, under the overhang, doors on its west side), the street east of it
            b.SpawnPoint = PropertyKit.Place(root.Find("SpawnPoint"), new Vector3(24.5f, 0.9f, 88f), 270f);
            b.InteriorSpawnPoint = PropertyKit.Point(root, "InteriorSpawnPoint", new Vector3(Office.center.x, OfficeFloor, Office.center.y), 180f);
            b.NPCSpawnPoint = b.SpawnPoint;
            PropertyKit.Place(root.Find("PoI"), new Vector3(17.5f, 0f, 91f));
            PropertyKit.Place(root.Find("SleepCamera"), new Vector3(34f, 7f, 78f));
            root.Find("SleepCamera").LookAt(new Vector3(17.5f, 3f, 91f));

            var sign = root.Find("ForSaleSign_Blue (1)");
            PropertyKit.Place(sign, new Vector3(28.3f, 0.1f, 84.3f), 180f); // facing the street
            sign.gameObject.SetActive(true);
            PropertyKit.SetText(sign, "Name", Name);
            PropertyKit.SetText(sign, "Title", Name);
            PropertyKit.SetText(sign, "Price", MoneyManager.FormatAmount(Price, false, false));

            // Bounds: the building (x 8.4..26.6, z 84.9..97.1, 8.6 m high)
            var bounds = root.Find("BoundingBox");
            for (var i = bounds.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(bounds.GetChild(i).gameObject);
            var box = PropertyKit.Box(bounds.gameObject, root, "BoundingBox", new Vector3(17.5f, 4.3f, 91f), new Vector3(18.2f, 8.6f, 12.2f));
            Object.DestroyImmediate(bounds.gameObject);
            bounds = box.transform;
            b.BoundingBox = box.gameObject;
            b.propertyBoundsColliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<BoxCollider>(new[] { box });
            PropertyKit.RelinkEnclosures(bounds);

            // The office's building grid: wall to wall, the tiles in front of its door left clear
            var gridTemplate = root.Find("Grid").gameObject;
            const float step = 0.5f;
            var width = (int)Math.Floor((Office.width - 0.3f) / step);
            var height = (int)Math.Floor((Office.height - 0.3f) / step);
            var x0 = Office.center.x - width * step / 2f + step / 2f;
            var z0 = Office.center.y - height * step / 2f + step / 2f;
            var doorX = (DoorGap.x + DoorGap.y) / 2f;
            var grid = PropertyKit.Grid(gridTemplate, root, "Office", Code + "/grid/office", new Vector3(x0, OfficeFloor, z0), 0f, width, height,
                (x, y) => !(Math.Abs(x0 + x * step - doorX) < 0.9f && z0 + y * step > Office.yMax - 1.1f));
            Object.DestroyImmediate(gridTemplate);
            b.Grids.Clear();
            b.Grids.Add(grid);
            log.Msg($"{Name}: office x {Office.xMin:0.00}..{Office.xMax:0.00}, z {Office.yMin:0.00}..{Office.yMax:0.00}, floor {OfficeFloor:0.00}; grid {width} x {height} ({grid.Tiles.Count} tiles).");
            log.Msg($"{Name}: {PropertyKit.Rebatch(go)} static-batched parts given batch roots.");
            return go;
        }

        /// <summary>
        /// The office's own walls, used once the Casino is bought in place of the game's seal: the north wall onto the
        /// landing with a doorway where the dummy door stands (its width), and the east wall with the window onto the
        /// floor. The south and west walls are the building's.
        /// </summary>
        private static GameObject BuildWalls(Transform root)
        {
            var go = new GameObject("MapPlus office walls");
            go.SetActive(false);
            go.transform.SetParent(root, true);
            var f = OfficeFloor;
            float gap0 = 12.98f, gap1 = 13.98f;
            var leaf = OfficeDoor != null ? OfficeDoor.GetComponentsInChildren<Renderer>(true) : null;
            if (leaf != null && leaf.Length > 0)
            {
                var b = leaf[0].bounds;
                foreach (var r in leaf)
                    b.Encapsulate(r.bounds);
                if (b.size.x > 0.6f && b.size.x < 1.6f)
                {
                    gap0 = b.min.x - 0.03f;
                    gap1 = b.max.x + 0.03f;
                }
            }
            void Wall(string name, Vector3 min, Vector3 max)
            {
                var w = new GameObject(name);
                w.transform.SetParent(go.transform, false);
                w.transform.position = (min + max) / 2f;
                w.AddComponent<BoxCollider>().size = max - min;
            }
            Wall("North wall", new Vector3(8.6f, f, OfficeNorth), new Vector3(gap0, 7.1f, OfficeNorth + 0.16f));
            Wall("North wall by the window", new Vector3(gap1, f, OfficeNorth), new Vector3(OfficeEast + 0.16f, 7.1f, OfficeNorth + 0.16f));
            Wall("Over the door", new Vector3(gap0, f + 2.2f, OfficeNorth), new Vector3(gap1, 7.1f, OfficeNorth + 0.16f));
            Wall("East wall", new Vector3(OfficeEast, f, 85.1f), new Vector3(OfficeEast + 0.16f, 7.1f, OfficeNorth + 0.16f));
            DoorGap = new Vector2(gap0, gap1);
            return go;
        }

        /// <summary>Where the office's north and east walls stand (their inner faces), and the doorway in the north one.</summary>
        public const float OfficeNorth = 90.88f, OfficeEast = 14.36f;
        public static Vector2 DoorGap { get; private set; }

        /// <summary>The office's floor and inner wall faces, by rays from inside it (it is the game's, not ours).</summary>
        private static void MeasureOffice()
        {
            var mask = ~LayerMask.GetMask("Invisible", "Tile", "Ignore Raycast");
            var inside = new Vector3(11.6f, 5.5f, 88f);
            float Ray(Vector3 dir, float fallback) => Physics.Raycast(inside, dir, out var hit, 8f, mask, QueryTriggerInteraction.Ignore) ? Vector3.Dot(hit.point - inside, dir) : fallback;
            var floor = Physics.Raycast(inside, Vector3.down, out var down, 4f, mask, QueryTriggerInteraction.Ignore) ? down.point.y : 4.3f;
            var west = inside.x - Ray(Vector3.left, 2.75f);
            var south = inside.z - Ray(Vector3.back, 2.75f);
            Office = Rect.MinMaxRect(west, south, OfficeEast, OfficeNorth); // (the game seals the office with one solid box, so rays from inside find only the building's walls)
            OfficeFloor = floor;
        }

        /// <summary>The Casino keeps the game's opening hours for everyone else; its owner can come and go at any hour.</summary>
        [HarmonyPatch(typeof(TimedAccessZone), nameof(TimedAccessZone.GetIsOpen))]
        private static class OpenForTheOwner
        {
            private static void Postfix(TimedAccessZone __instance, ref bool __result)
            {
                if (!__result && Business != null && Business.IsOwned && _root != null && __instance.gameObject == _root)
                    __result = true;
            }
        }
    }
}
