using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFishNet.Object;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// Copies the game's own scene objects (buildings, props) to new places.
    ///
    /// Most of the world is static-batched: those renderers draw part of a "Combined Mesh" whose vertices are already
    /// in world space, so a plain copy would keep drawing at the original spot. Every copy therefore gets a batch root
    /// (<see cref="Renderer.staticBatchRootTransform"/>) that carries the original geometry to the copy's pose:
    /// root = copyPose x originalPose^-1. Once the region is built, <see cref="CopyDrawer"/> takes the copies' parts out
    /// of static batching and draws them itself with those matrices.
    ///
    /// Copies are made inactive and stripped of networked parts (FishNet NetworkObjects and NetworkBehaviours) before
    /// they wake up, so nothing is registered with the network twice.
    /// </summary>
    internal static class ObjectCloner
    {
        private static Transform _staging;

        /// <param name="beforeWake">Runs on the copy while it is still inactive (to strip parts before they wake up).</param>
        /// <param name="scale">Scales the copy (1 keeps the original size).</param>
        /// <param name="keep">Networked components to keep (made local-only by the caller), such as an ATM.</param>
        public static GameObject Clone(GameObject original, Vector3 position, Quaternion rotation, Transform parent, string name = null, Action<GameObject> beforeWake = null, float scale = 1f, Func<Component, bool> keep = null)
        {
            var staging = Staging();
            var clone = Object.Instantiate(original, original.transform.position, original.transform.rotation, staging);
            clone.name = name ?? original.name + " (MapPlus)";
            StripNetworked(clone, keep);

            var originalPose = original.transform.localToWorldMatrix;
            clone.transform.SetPositionAndRotation(position, rotation);
            if (scale != 1f)
                clone.transform.localScale = original.transform.localScale * scale;
            var copyPose = Matrix4x4.TRS(position, rotation, original.transform.lossyScale * scale);
            var delta = copyPose * originalPose.inverse;

            // A batch root is the copy's pose times the original's inverse: a turn, a move and the copy's scale (always
            // even). Roots live under the copy so they go with it, unless the copy is scaled unevenly (from an unevenly
            // scaled original): a child turned differently from such a parent would be skewed, so they go beside it.
            var rootOwner = IsEven(clone.transform.lossyScale) ? clone.transform : parent != null ? parent : staging;
            Transform defaultRoot = null;
            var composedRoots = new Dictionary<IntPtr, Transform>();
            foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.isPartOfStaticBatch)
                    continue;
                var oldRoot = renderer.staticBatchRootTransform;
                Transform root;
                if (oldRoot == null)
                {
                    defaultRoot ??= MakeRoot(rootOwner, delta, "BatchRoot " + clone.name);
                    root = defaultRoot;
                }
                else if (!composedRoots.TryGetValue(oldRoot.Pointer, out root))
                {
                    root = MakeRoot(rootOwner, delta * oldRoot.localToWorldMatrix, "BatchRoot " + oldRoot.name);
                    composedRoots[oldRoot.Pointer] = root;
                }
                renderer.staticBatchRootTransform = root;
            }

            beforeWake?.Invoke(clone);
            clone.transform.SetParent(parent, true);
            return clone;
        }

        /// <summary>
        /// Copies one of a group of the game's objects that belong together (a canopy, its supports and pumps),
        /// moving the whole group: <paramref name="pivotFrom"/> goes to <paramref name="pivotTo"/> and the group turns
        /// by <paramref name="turn"/> degrees about it, so every part keeps its place relative to the others.
        /// </summary>
        public static GameObject CloneMoved(GameObject original, Vector3 pivotFrom, Vector3 pivotTo, float turn, Transform parent, string name = null, Action<GameObject> beforeWake = null, float scale = 1f)
        {
            var r = Quaternion.Euler(0f, turn, 0f);
            var position = pivotTo + r * (original.transform.position - pivotFrom) * scale;
            return Clone(original, position, r * original.transform.rotation, parent, name, beforeWake, scale);
        }

        // Props the player can pick up or open: they carry baked GUIDs and save data, so copies of them go entirely
        private static readonly HashSet<string> GameplayObjects = new()
        {
            "SceneDraggable", "StorageEntity", "StorageEntityInteractable", "StorageEntityVisualizer", "PhysicsDamageable",
        };

        // Components that register themselves by a baked GUID or as a place in the game (parking, docks, buildings)
        private static readonly HashSet<string> GameplayComponents = new()
        {
            "ParkingLot", "ParkingSpot", "VehicleDetector", "DeliveryLocation", "POI", "NPCEnterableBuilding", "LoadingDock",
            "Property", "Business", "PropertyContentsContainer", "ContentsActivator",
        };

        /// <summary>
        /// Before a copy wakes: removes what would make it a second copy of a game object in the save or the
        /// world's registries (anything with a baked GUID, pick-up props, parking lots and buildings).
        /// <paramref name="keepTypes"/> are left for the caller to give new identities.
        /// </summary>
        /// <summary>
        /// Like <see cref="StripGameplay"/> but takes away only the components, never whole objects: for props whose
        /// visible parts sit under a storage object (the game's stocked pallet stands).
        /// </summary>
        public static void StripGameplayParts(GameObject copy)
        {
            foreach (var c in copy.GetComponentsInChildren<Component>(true).ToArray())
            {
                if (c == null || c is Transform || c.TryCast<Renderer>() != null || c.TryCast<MeshFilter>() != null || c.TryCast<Collider>() != null)
                    continue;
                var type = c.GetIl2CppType();
                if (GameplayObjects.Contains(type.Name) || GameplayComponents.Contains(type.Name) || type.GetField("BakedGUID") != null || type.Name.Contains("Interactable") || type.Name.Contains("Storage"))
                    Object.DestroyImmediate(c);
            }
        }

        public static void StripGameplay(GameObject copy, params string[] keepTypes)
        {
            foreach (var c in copy.GetComponentsInChildren<Component>(true).ToArray())
            {
                if (c == null || c is Transform)
                    continue;
                var type = c.GetIl2CppType();
                var name = type.Name;
                if (keepTypes.Contains(name))
                    continue;
                if (GameplayObjects.Contains(name))
                {
                    if (c.gameObject != copy)
                        Object.DestroyImmediate(c.gameObject);
                    continue;
                }
                if (GameplayComponents.Contains(name) || type.GetField("BakedGUID") != null)
                    Object.DestroyImmediate(c);
            }
        }

        /// <summary>Removes networked components (they must not be duplicated) and anything they depend on.</summary>
        public static void StripNetworked(GameObject go, Func<Component, bool> keep = null)
        {
            foreach (var behaviour in go.GetComponentsInChildren<NetworkBehaviour>(true).ToArray())
                if (keep == null || !keep(behaviour))
                    Object.DestroyImmediate(behaviour);
            foreach (var observer in go.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetIl2CppType().Name == "NetworkObserver").ToArray())
                Object.DestroyImmediate(observer);
            foreach (var networkObject in go.GetComponentsInChildren<NetworkObject>(true).ToArray())
                Object.DestroyImmediate(networkObject);
        }

        /// <summary>
        /// Prepares a flat piece (a road) while it is still inactive: LOD groups removed with only the full-detail
        /// meshes kept, the crack randomizer removed (only the straights have one, and only the straights vanished
        /// beyond ~30 m), and no dynamic occlusion culling (copies are not in the baked occlusion data).
        /// </summary>
        public static void FlattenLods(GameObject go)
        {
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true).ToArray())
                Object.DestroyImmediate(lod);
            foreach (var c in go.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetIl2CppType().Name == "RoadCracksRandomizer").ToArray())
                Object.DestroyImmediate(c);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var n = renderer.name;
                if (n.EndsWith("_lowres", StringComparison.OrdinalIgnoreCase) || n.Contains("_LOD1") || n.Contains("_LOD2") || n.Contains("_LOD3"))
                    renderer.enabled = false;
                renderer.allowOcclusionWhenDynamic = false;
            }
        }

        /// <summary>
        /// Moves one part of a placed copy (a garden chair) by <paramref name="offset"/>: its static-batched renderers
        /// get a batch root of their own under it first, so their geometry moves with it.
        /// </summary>
        public static void MovePart(Transform part, Vector3 offset)
        {
            if (!IsEven(part.lossyScale))
                return;
            var roots = new Dictionary<IntPtr, Transform>();
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                var old = r.isPartOfStaticBatch ? r.staticBatchRootTransform : null;
                if (old == null)
                    continue;
                if (!roots.TryGetValue(old.Pointer, out var mine))
                {
                    mine = new GameObject("BatchRoot " + part.name).transform;
                    mine.SetParent(part, false);
                    mine.SetPositionAndRotation(old.position, old.rotation);
                    var ps = part.lossyScale.x;
                    mine.localScale = Vector3.one * (Math.Abs(ps) > 1e-5f ? old.lossyScale.x / ps : old.lossyScale.x);
                    roots[old.Pointer] = mine;
                }
                r.staticBatchRootTransform = mine;
            }
            part.position += offset;
        }

        /// <summary>The next original of <paramref name="pool"/> from <paramref name="index"/> on that is still switched on (null when none is left).</summary>
        public static GameObject NextFree(IList<GameObject> pool, ref int index)
        {
            while (index < pool.Count)
            {
                var candidate = pool[index++];
                if (candidate != null && candidate.activeInHierarchy)
                    return candidate;
            }
            return null;
        }

        private static Transform MakeRoot(Transform owner, Matrix4x4 pose, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(owner, false);
            root.SetPositionAndRotation(pose.GetColumn(3), pose.rotation);
            // the pose's scale (even), relative to the owner's
            var s = new Vector3(pose.m00, pose.m10, pose.m20).magnitude;
            var ownerScale = owner.lossyScale.x;
            root.localScale = Vector3.one * (Math.Abs(ownerScale) > 1e-5f ? s / ownerScale : s);
            return root;
        }

        private static bool IsEven(Vector3 s) => Math.Abs(s.x - s.y) < 1e-3f * Math.Abs(s.x) && Math.Abs(s.x - s.z) < 1e-3f * Math.Abs(s.x);

        /// <summary>An inactive parent: anything made under it does not run Awake until it is moved out.</summary>
        public static Transform StagingRoot => Staging();

        private static Transform Staging()
        {
            if (_staging != null)
                return _staging;
            var go = new GameObject("MapPlus_Staging");
            go.SetActive(false);
            Object.DontDestroyOnLoad(go);
            _staging = go.transform;
            return _staging;
        }
    }
}
