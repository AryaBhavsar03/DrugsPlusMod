using System;
using System.Collections.Generic;
using Il2CppFishNet;
using Il2CppFishNet.Object;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Weather;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Tiles;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Grid = Il2CppScheduleOne.Tiles.Grid;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// Makes new properties and businesses the way the game's own are made, so every system of the game sees them:
    /// a copy of one of the game's (its <see cref="Property"/> or <see cref="Business"/> with its network object,
    /// bounds, spawn points, sign, map marker, bins, save intercom, loading docks and grids), stripped of the
    /// building, moved and set up as a new property, then registered with the network as a spawnable prefab and
    /// spawned by the server before the save loads (so <c>PropertyManager</c> loads it like any other).
    ///
    /// The copy is a template kept for the whole session (inactive, never awake, under a holder that survives scene
    /// loads), since the network keeps its prefabs between loads; each load spawns a new instance of it.
    /// </summary>
    internal static class PropertyKit
    {
        private static GameObject _holder;

        /// <summary>Inactive, survives scene loads: templates live here so no Awake ever runs on them.</summary>
        public static Transform Holder
        {
            get
            {
                if (_holder == null)
                {
                    _holder = new GameObject("MapPlus Property Templates");
                    _holder.SetActive(false);
                    Object.DontDestroyOnLoad(_holder);
                }
                return _holder.transform;
            }
        }

        public static Property Find(string code)
        {
            foreach (var p in Property.Properties)
                if (p != null && p.PropertyCode == code)
                    return p;
            return null;
        }

        /// <summary>A stable GUID for one of our things, so saves find it again (MD5 of the name, as the deal spots).</summary>
        public static string Guid(string name) => SunsetShores.StableGuid("mapplus:property:" + name).ToString();

        /// <summary>
        /// Copies <paramref name="source"/> (inactive) into the holder at the world origin, moves the descendants
        /// named in <paramref name="lift"/> up to the copy's root (their path from the root, so they survive), then
        /// destroys every child not named in <paramref name="keep"/> or lifted, and every component of the root but its
        /// network object, property and network observer. The property's own lists are cleared.
        /// </summary>
        public static GameObject Template(Property source, string name, string[] keep, params string[] lift)
        {
            var go = Object.Instantiate(source.gameObject, Holder, false);
            go.name = name;
            go.SetActive(false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Remember(source.gameObject, go);
            var kept = new HashSet<string>(keep);
            foreach (var path in lift)
            {
                var t = go.transform.Find(path);
                if (t == null)
                    throw new InvalidOperationException($"{source.PropertyName} has no '{path}'");
                t.SetParent(go.transform, true);
                kept.Add(t.name);
            }
            for (var i = go.transform.childCount - 1; i >= 0; i--)
            {
                var c = go.transform.GetChild(i).gameObject;
                if (!kept.Contains(c.name))
                    Object.DestroyImmediate(c);
            }
            foreach (var c in go.GetComponents<Component>())
            {
                var type = c.GetIl2CppType().Name;
                if (type is "Transform" or "NetworkObject" or "NetworkObserver" || c.TryCast<Property>() != null)
                    continue;
                Object.DestroyImmediate(c);
            }

            var p = go.GetComponent<Property>();
            p.onThisPropertyAcquired = new UnityEvent(); // the source's purchase hooks (quests, its own objects) are not ours
            p.Switches?.Clear();
            p.Toggleables?.Clear();
            p.Configurables?.Clear();
            p.BuildableItems?.Clear();
            p.ObjectsToCull = new Il2CppReferenceArray<GameObject>(0);
            p.ListingPoster = null;
            p.OwnedByDefault = false;
            p.IsOwnedVariable = string.Empty;
            p.AvailableInDemo = true;

            // A copy of a scene object: make it a plain network object (no scene id, nothing nested left)
            var nob = go.GetComponent<NetworkObject>();
            try { nob.ClearRuntimeSceneObject(); } catch { }
            nob._SceneId_k__BackingField = 0;
            nob._scenePathHash = 0;
            nob._ChildNetworkObjects_k__BackingField?.Clear();
            // the game's properties sit under a network object of their own (they are "nested"): a copy spawned on its
            // own is not, or each player's client looks for a parent that is not there and never sets it up
            nob._IsNested_k__BackingField = false;
            nob._ParentNetworkObject_k__BackingField = null;
            return go;
        }

        // ------------------------------------------------------------------------------------------ static batching

        /// <summary>
        /// The game's scene is static-batched: a renderer draws a slice of a combined world-space mesh, so a copy
        /// moved elsewhere still draws where the original stands (the Casino's for-sale sign was invisible, its board
        /// drawn at the Laundromat). For each such renderer of a copy: the original's pose (and batch root), so
        /// <see cref="Rebatch"/> can give it a batch root carrying the slice to the copy's place, and
        /// <see cref="World.CopyDrawer"/> draws it from there, as with every copy MapPlus makes.
        /// </summary>
        private static readonly Dictionary<IntPtr, (Matrix4x4 Pose, Matrix4x4? Root)> Batched = new();

        /// <summary>Notes the original pose of every static-batched renderer of <paramref name="copy"/> (same hierarchy as <paramref name="original"/>).</summary>
        public static void Remember(GameObject original, GameObject copy)
        {
            var from = original.GetComponentsInChildren<Renderer>(true);
            var to = copy.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < Math.Min(from.Length, to.Length); i++)
            {
                if (!to[i].isPartOfStaticBatch)
                    continue;
                if (Batched.TryGetValue(from[i].Pointer, out var known))
                    Batched[to[i].Pointer] = known; // a copy of a copy: the scene original's
                else
                {
                    var root = from[i].staticBatchRootTransform;
                    Batched[to[i].Pointer] = (from[i].transform.localToWorldMatrix, root != null ? root.localToWorldMatrix : null);
                }
            }
        }

        /// <summary>Once the template is finished: a batch root for every static-batched renderer noted, from its final pose.</summary>
        public static int Rebatch(GameObject template)
        {
            var roots = new GameObject("Batch roots").transform;
            roots.SetParent(template.transform, false);
            var made = 0;
            foreach (var r in template.GetComponentsInChildren<Renderer>(true))
            {
                if (!Batched.TryGetValue(r.Pointer, out var noted))
                    continue;
                var delta = r.transform.localToWorldMatrix * noted.Pose.inverse;
                var m = noted.Root.HasValue ? delta * noted.Root.Value : delta;
                var root = new GameObject("BatchRoot " + r.name).transform;
                root.SetParent(roots, false);
                root.SetPositionAndRotation(m.GetColumn(3), m.rotation);
                root.localScale = m.lossyScale;
                r.staticBatchRootTransform = root;
                made++;
            }
            return made;
        }

        /// <summary>Puts <paramref name="t"/> at a world pose (the template's root stays at the origin).</summary>
        public static Transform Place(Transform t, Vector3 position, float yaw = 0f)
        {
            t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        /// <summary>A child with the given name, created if missing.</summary>
        public static Transform Point(Transform parent, string name, Vector3 position, float yaw = 0f)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }
            return Place(t, position, yaw);
        }

        /// <summary>
        /// Registers the template with the network as a spawnable prefab (once), then, on the server, spawns an
        /// instance at the template's pose into <paramref name="scene"/>, the scene of the game's own properties.
        /// That matters: the network shows an object to the players who have its scene, so in any other one (the
        /// scene that is active while the game loads) no player observes it and its messages to players (a laundering
        /// operation starting, say) never arrive.
        /// </summary>
        public static T Spawn<T>(GameObject template, Scene scene, MelonLogger.Instance log) where T : Property
        {
            var nob = template.GetComponent<NetworkObject>();
            var spawnables = InstanceFinder.NetworkManager?.SpawnablePrefabs;
            if (spawnables == null)
                throw new InvalidOperationException("the network has no spawnable prefabs");
            var registered = false;
            for (var i = 0; i < spawnables.GetObjectCount(); i++)
                if (spawnables.GetObject(true, i) == nob)
                    registered = true;
            if (!registered)
            {
                spawnables.AddObject(nob, true);
                log.Msg($"{template.name}: registered as network prefab {nob.PrefabId}.");
            }
            if (!InstanceFinder.IsServer)
                return null; // a client gets the server's

            var go = Object.Instantiate(template);
            go.name = template.name;
            if (scene.IsValid() && go.scene != scene)
                SceneManager.MoveGameObjectToScene(go, scene);
            go.SetActive(true);
            InstanceFinder.ServerManager.Spawn(go.GetComponent<NetworkObject>(), null, scene);
            // MapPlus draws the copied parts the game static-batched (the most detailed level of each); any other level
            // left on would be drawn by Unity on top, from the slice of its batch
            var drawn = World.CopyDrawer.Adopt(go.transform);
            var extra = 0;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.isPartOfStaticBatch)
                {
                    Batch.Add(r);
                    if (r.enabled)
                    {
                        r.enabled = false;
                        extra++;
                    }
                }
            log.Msg($"{template.name}: spawned; {drawn} static-batched part(s) drawn by MapPlus{(extra > 0 ? $", {extra} lower detail level(s) switched off" : "")}.");
            return go.GetComponent<T>();
        }

        private static readonly List<MeshRenderer> Batch = new();

        /// <summary>
        /// Switches off any renderer of our spawned properties the game static-batched that is on again (the network
        /// switches an object's renderers back on when the player's client sets it up; MapPlus draws the most detailed
        /// level itself, and these would draw from their batch on top). Cheap: a handful, kept from the spawn.
        /// </summary>
        public static int SettleRenderers()
        {
            var off = 0;
            foreach (var r in Batch)
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    off++;
                }
            return off;
        }

        public static void Reset() => Batch.Clear();

        /// <summary>
        /// Once the game has loaded: makes sure every player who should see <paramref name="property"/> does (the
        /// host's own player included), as the game's properties are seen.
        /// </summary>
        public static bool Observed(Property property)
        {
            if (property == null || !InstanceFinder.IsServer)
                return true;
            var nob = property.GetComponent<NetworkObject>();
            if (nob == null || !nob.IsSpawned)
                return true;
            if (nob.IsClientInitialized || (nob.Observers != null && nob.Observers.Count > 0))
                return true;
            InstanceFinder.ServerManager.Objects.RebuildObservers(nob, false);
            return false;
        }

        /// <summary>
        /// A loading dock of the game's: a copy of <paramref name="template"/> (painted bay, vehicle detector, parking
        /// spot, the access point workers stand at) with the kerb end at <paramref name="kerb"/>, the bay running
        /// along the dock's +z from there, and new GUIDs for the dock and its parking.
        /// </summary>
        public static LoadingDock Dock(GameObject template, Transform parent, string name, Vector3 kerb, float yaw)
        {
            var go = Object.Instantiate(template, parent, false);
            go.name = name;
            Remember(template, go);
            Place(go.transform, kerb, yaw);
            var dock = go.GetComponent<LoadingDock>();
            dock.BakedGUID = Guid(parent.name + "/" + name);
            if (dock.Parking != null)
                dock.Parking.BakedGUID = Guid(parent.name + "/" + name + "/parking");
            return dock;
        }

        /// <summary>
        /// A building grid of the game's (0.5 m tiles players build on): a copy of <paramref name="template"/>
        /// with its origin tile at <paramref name="origin"/>, turned by <paramref name="yaw"/>, and a tile at every
        /// (x, y) of <paramref name="width"/> x <paramref name="height"/> that <paramref name="include"/> takes
        /// (tile (x, y) sits at the grid's local (x / 2, 0, y / 2)). Its GUID comes from its name.
        /// </summary>
        public static Grid Grid(GameObject template, Transform parent, string name, string guidKey, Vector3 origin, float yaw, int width, int height, Func<int, int, bool> include)
        {
            var go = Object.Instantiate(template, parent, false);
            go.name = name;
            Place(go.transform, origin, yaw);
            var grid = go.GetComponent<Grid>();
            var tiles = new List<GameObject>();
            for (var i = 0; i < go.transform.childCount; i++)
                if (go.transform.GetChild(i).GetComponent<Tile>() != null)
                    tiles.Add(go.transform.GetChild(i).gameObject);
            var sample = tiles[0];
            sample.transform.SetParent(null, false);
            foreach (var t in tiles)
                if (t != sample)
                    Object.DestroyImmediate(t);

            grid.Tiles.Clear();
            grid.CoordinateTilePairs.Clear();
            var step = Il2CppScheduleOne.Tiles.Grid.TileSize;
            for (var x = 0; x < width; x++)
                for (var y = 0; y < height; y++)
                {
                    if (!include(x, y))
                        continue;
                    var t = Object.Instantiate(sample, go.transform, false);
                    t.name = $"Grid [{x},{y}]";
                    t.transform.localPosition = new Vector3(x * step, 0f, y * step);
                    t.transform.localRotation = Quaternion.identity;
                    var tile = t.GetComponent<Tile>();
                    tile.x = x;
                    tile.y = y;
                    tile.OwnerGrid = grid;
                    grid.Tiles.Add(tile);
                    var pair = new CoordinateTilePair { coord = new Coordinate(x, y), tile = tile };
                    grid.CoordinateTilePairs.Add(pair);
                }
            Object.DestroyImmediate(sample);
            grid._guid = Guid(guidKey);
            grid._Width_k__BackingField = width;
            grid._Height_k__BackingField = height;
            return grid;
        }

        /// <summary>Sets the text of every TextMeshPro under <paramref name="root"/> whose object is named <paramref name="child"/>.</summary>
        public static void SetText(Transform root, string child, string text)
        {
            foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
                if (tmp.gameObject.name == child)
                    tmp.text = text;
        }

        /// <summary>A trigger box (layer Invisible, like the game's bounds) as a child, world centre and size.</summary>
        public static BoxCollider Box(GameObject template, Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = template != null ? Object.Instantiate(template, parent, false) : new GameObject(name);
            go.name = name;
            go.transform.SetParent(parent, false);
            Place(go.transform, centre);
            go.transform.localScale = Vector3.one;
            var box = go.GetComponent<BoxCollider>() ?? go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
            box.isTrigger = true;
            go.layer = LayerMask.NameToLayer("Invisible");
            var enclosure = go.GetComponent<BasicEnclosure>();
            if (enclosure != null)
            {
                enclosure._center = Vector3.zero;
                enclosure._size = size;
                enclosure._isBlendZone = false;
            }
            return box;
        }

        /// <summary>
        /// The weather enclosure (no rain or wind indoors) under <paramref name="bounds"/> keeps a list of its boxes:
        /// point it at the boxes there now.
        /// </summary>
        public static void RelinkEnclosures(Transform bounds)
        {
            var world = bounds.GetComponentInChildren<WorldEnclosure>(true);
            if (world == null)
                return;
            var list = new Il2CppSystem.Collections.Generic.List<BasicEnclosure>();
            foreach (var e in bounds.GetComponentsInChildren<BasicEnclosure>(true))
                list.Add(e);
            world._enclosures = list;
        }
    }
}
