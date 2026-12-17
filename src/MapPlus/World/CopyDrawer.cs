using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// Draws the copies of the game's static-batched objects itself, every frame.
    ///
    /// A copy's renderers still point at a slice of the game's world-space "Combined Mesh". Drawn through static
    /// batching (with a batch root carrying them to the copy), they broke in three ways: the renderer draws a run
    /// of neighbouring slices with the first one's batch root, so a copied sidewalk next to, say, a copied shelf item
    /// was drawn inside the copied shop and left a gap; copies of the same original drew only once; and the baked
    /// occlusion culling judged copies from their originals' spots. So once Sunset Shores is built, each copied part
    /// is switched off and drawn here instead with <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, ShadowCastingMode, bool)"/>:
    /// its own sub-meshes of the combined mesh, with its batch root's matrix. Small parts are drawn only nearby.
    /// </summary>
    internal static class CopyDrawer
    {
        private sealed class Part
        {
            public Mesh Mesh;
            public int First;
            public Material[] Materials;
            public Matrix4x4 Matrix;
            public int Layer;
            public ShadowCastingMode Shadows;
            public bool ReceiveShadows;
            public Vector3 Centre;
            public float Reach;
            public GameObject Owner;
            public bool Active;
        }

        private static readonly List<Part> Parts = new();
        private static int _frame;
        private static readonly Stopwatch Watch = new();
        private static double _drawMs;
        private static int _drawFrames;

        /// <summary>A camera other than the main one to measure draw distances from (the self-test's photo cameras).</summary>
        public static Transform View;

        public static int Count => Parts.Count;
        public static int SubMeshCount => Parts.Sum(p => p.Materials.Length);

        /// <summary>Average time <see cref="Draw"/> took per frame since the last call (ms), and the frames counted.</summary>
        public static (double Ms, int Frames) TakeTiming()
        {
            var result = (_drawFrames > 0 ? _drawMs / _drawFrames : 0, _drawFrames);
            _drawMs = 0;
            _drawFrames = 0;
            return result;
        }

        /// <summary>
        /// Takes over every switched-on, static-batched renderer under <paramref name="root"/> (the copies'): each is
        /// switched off and drawn from here. Of a level-of-detail group only the most detailed level is kept.
        /// Parts switched off before this stay off; to hide one afterwards use <see cref="Hide"/>.
        /// </summary>
        public static int Adopt(Transform root)
        {
            foreach (var group in root.GetComponentsInChildren<LODGroup>(true).ToArray())
            {
                var lods = group.GetLODs();
                for (var i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r != null && !InLevel(lods[0], r))
                            r.enabled = false;
                Object.DestroyImmediate(group);
            }

            var adopted = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || !r.enabled || !r.isPartOfStaticBatch)
                    continue;
                var batchRoot = r.staticBatchRootTransform;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (batchRoot == null || mesh == null)
                    continue;
                var materials = r.sharedMaterials.ToArray();
                var bounds = r.bounds;
                Parts.Add(new Part
                {
                    Mesh = mesh,
                    First = r.subMeshStartIndex,
                    Materials = materials,
                    Matrix = batchRoot.localToWorldMatrix,
                    Layer = r.gameObject.layer,
                    Shadows = r.shadowCastingMode,
                    ReceiveShadows = r.receiveShadows,
                    Centre = bounds.center,
                    Reach = ReachFor(bounds.extents.magnitude),
                    Owner = r.gameObject,
                    Active = r.gameObject.activeInHierarchy,
                });
                r.enabled = false;
                adopted++;
            }
            return adopted;
        }

        private static bool InLevel(LOD level, Renderer r)
        {
            foreach (var other in level.renderers)
                if (other != null && other.Pointer == r.Pointer)
                    return true;
            return false;
        }

        /// <summary>How far away a part of this size (bounding radius) is still drawn: bottles only up close, buildings far.</summary>
        private static float ReachFor(float radius) => radius < 0.25f ? 35f : radius < 1.2f ? 140f : radius < 5f ? 450f : 1200f;

        /// <summary>True if MapPlus draws the part on <paramref name="owner"/> (its renderer itself is switched off).</summary>
        public static bool Draws(GameObject owner)
        {
            foreach (var p in Parts)
                if (p.Active && p.Owner != null && p.Owner.Pointer == owner.Pointer)
                    return true;
            return false;
        }

        /// <summary>Stops drawing the parts on <paramref name="owner"/> and its children (a sidewalk a driveway replaces).</summary>
        public static void Hide(GameObject owner)
        {
            foreach (var p in Parts)
                if (p.Owner != null && (p.Owner.Pointer == owner.Pointer || p.Owner.transform.IsChildOf(owner.transform)))
                {
                    p.Owner = null;
                    p.Active = false;
                }
        }

        public static void Clear()
        {
            Parts.Clear();
            View = null;
        }

        /// <summary>Every frame: queues each part near enough to the camera (it is drawn by every camera this frame).</summary>
        public static void Draw()
        {
            if (Parts.Count == 0)
                return;
            Watch.Restart();
            var eyeTransform = View != null ? View : Camera.main != null ? Camera.main.transform : null;
            if (eyeTransform == null)
                return;
            var eye = eyeTransform.position;
            // Which parts are switched on changes rarely (the Gas-Mart interior wakes up once): looked at twice a second
            var refresh = ++_frame % 30 == 1;
            foreach (var p in Parts)
            {
                if (refresh)
                    p.Active = p.Owner != null && p.Owner.activeInHierarchy;
                if (!p.Active)
                    continue;
                float dx = p.Centre.x - eye.x, dy = p.Centre.y - eye.y, dz = p.Centre.z - eye.z;
                if (dx * dx + dy * dy + dz * dz > p.Reach * p.Reach)
                    continue;
                for (var i = 0; i < p.Materials.Length; i++)
                    if (p.Materials[i] != null)
                        Graphics.DrawMesh(p.Mesh, p.Matrix, p.Materials[i], p.Layer, null, p.First + i, null, p.Shadows, p.ReceiveShadows);
            }
            Watch.Stop();
            _drawMs += Watch.Elapsed.TotalMilliseconds;
            _drawFrames++;
        }
    }
}
