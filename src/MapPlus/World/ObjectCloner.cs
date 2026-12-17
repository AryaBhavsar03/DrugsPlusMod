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
    /// root = copyPose x originalPose^-1.
    ///
    /// Copies are made inactive and stripped of networked parts (FishNet NetworkObjects and NetworkBehaviours) before
    /// they wake up, so nothing is registered with the network twice.
    /// </summary>
    internal static class ObjectCloner
    {
        private static Transform _staging;

        /// <param name="beforeWake">Runs on the copy while it is still inactive (to strip parts before they wake up).</param>
        public static GameObject Clone(GameObject original, Vector3 position, Quaternion rotation, Transform parent, string name = null, Action<GameObject> beforeWake = null)
        {
            var staging = Staging();
            var clone = Object.Instantiate(original, original.transform.position, original.transform.rotation, staging);
            clone.name = name ?? original.name + " (MapPlus)";
            StripNetworked(clone);

            var originalPose = original.transform.localToWorldMatrix;
            clone.transform.SetPositionAndRotation(position, rotation);
            var copyPose = Matrix4x4.TRS(position, rotation, original.transform.lossyScale);
            var delta = copyPose * originalPose.inverse;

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
                    defaultRoot ??= MakeRoot(clone.transform, delta, "BatchRoot");
                    root = defaultRoot;
                }
                else if (!composedRoots.TryGetValue(oldRoot.Pointer, out root))
                {
                    root = MakeRoot(clone.transform, delta * oldRoot.localToWorldMatrix, "BatchRoot " + oldRoot.name);
                    composedRoots[oldRoot.Pointer] = root;
                }
                renderer.staticBatchRootTransform = root;
            }

            beforeWake?.Invoke(clone);
            clone.transform.SetParent(parent, true);
            return clone;
        }

        /// <summary>Removes networked components (they must not be duplicated) and anything they depend on.</summary>
        public static void StripNetworked(GameObject go)
        {
            foreach (var behaviour in go.GetComponentsInChildren<NetworkBehaviour>(true).ToArray())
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

        private static Transform MakeRoot(Transform owner, Matrix4x4 pose, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(owner, false);
            root.SetPositionAndRotation(pose.GetColumn(3), pose.rotation);
            root.localScale = Vector3.one;
            return root;
        }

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
