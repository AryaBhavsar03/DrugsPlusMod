using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.Storage;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;
using StorableItemDefinition = Il2CppScheduleOne.ItemFramework.StorableItemDefinition;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Gives the chain items their own 3D models wherever the game shows an item in the world: on shelves and in
    /// storage (StoredItem), hanging on the drying rack (StoredItem's HangingAlignment) and in the player's hand
    /// (Equippable). Each is a copy of the template item's native prefab (coca leaf or cocaine base) with only the
    /// model swapped, so the game's own components (footprints, random rotation, hand pose) keep working.
    /// </summary>
    internal static class ItemVisuals
    {
        private static GameObject _holder;

        private static readonly string[] Keep = { "BuildPoint", "StorageFootprintTiles", "HangingAlignment" };

        /// <param name="hangs">Pods hang on the drying rack by their stems; their stems are turned to the template leaf's.</param>
        public static void Apply(string itemId, string modelName, bool hangs)
        {
            var definition = Registry.GetItem(itemId)?.TryCast<StorableItemDefinition>();
            var model = ModAssets.Prefab(modelName);
            if (definition == null || model == null)
                return;

            if (_holder == null)
            {
                _holder = new GameObject("DP_ItemVisuals");
                _holder.SetActive(false);
                Object.DontDestroyOnLoad(_holder);
            }

            try
            {
                if (definition.StoredItem != null)
                    definition.StoredItem = MakeStored(definition.StoredItem, model, itemId, hangs);
                if (definition.Equippable != null)
                    definition.Equippable = MakeEquippable(definition.Equippable, model, itemId, hangs);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning($"Could not give {itemId} its model: {e.Message}");
            }
        }

        private static StoredItem MakeStored(StoredItem template, GameObject model, string itemId, bool hangs)
        {
            var root = Object.Instantiate(template.gameObject, _holder.transform);
            root.name = itemId + "_Stored";
            var hanging = Find(root.transform, "HangingAlignment");
            if (hanging != null)
                hanging.SetParent(root.transform, true);
            StripModel(root.transform, out _);

            var container = AddModel(root.transform, model, Vector3.zero, Quaternion.Euler(0f, hangs ? -90f : 0f, 0f), 1f);
            if (hangs && hanging != null)
            {
                // The rack hangs the item from this point: the end of the stems (the model's far +Z end).
                var b = LocalBounds(root.transform, container);
                hanging.localPosition = new Vector3(b.center.x, b.center.y, b.max.z);
            }
            return root.GetComponent<StoredItem>();
        }

        private static Equippable MakeEquippable(Equippable template, GameObject model, string itemId, bool hangs)
        {
            var root = Object.Instantiate(template.gameObject, _holder.transform);
            root.name = itemId + "_Equippable";
            var removed = StripModel(root.transform, out var size);
            var parent = removed.Parent != null ? removed.Parent : root.transform;

            // Same place and roughly the same size as the template's model, so the hand pose still fits.
            var probe = AddModel(parent, model, removed.Position, removed.Rotation * Quaternion.Euler(0f, hangs ? -90f : 0f, 0f), 1f);
            var ours = LocalBounds(parent, probe).size.magnitude;
            if (ours > 0.0001f && size > 0.0001f)
                probe.localScale = Vector3.one * (size / ours);
            return root.GetComponent<Equippable>();
        }

        private struct Removed
        {
            public Transform Parent;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        /// <summary>Destroys the template's model (every renderer outside the kept helper objects). Returns where the
        /// first model sat and, through <paramref name="size"/>, its bounds diagonal (in its parent's space).</summary>
        private static Removed StripModel(Transform root, out float size)
        {
            var removed = new Removed { Parent = root, Position = Vector3.zero, Rotation = Quaternion.identity };
            size = 0f;
            var renderers = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => !Keep.Any(k => IsUnder(r.transform, root, k)))
                .ToArray();
            if (renderers.Length == 0)
                return removed;

            // The model's top object: the direct ancestor of the first renderer that sits right under a non-model parent.
            var top = renderers[0].transform;
            while (top.parent != null && top.parent != root && top.parent.GetComponentsInChildren<Renderer>(true).Length == top.GetComponentsInChildren<Renderer>(true).Length
                   && top.parent.GetComponent<Equippable>() == null)
                top = top.parent;
            removed.Parent = top.parent;
            removed.Position = top.localPosition;
            removed.Rotation = top.localRotation;
            size = LocalBounds(top.parent, top).size.magnitude;

            foreach (var r in renderers)
            {
                if (r == null)
                    continue;
                var go = r.gameObject;
                // Remove the whole model subtree once, not renderer by renderer.
                var t = go.transform;
                while (t.parent != null && t.parent != removed.Parent)
                    t = t.parent;
                if (t != null && t.parent == removed.Parent && !Keep.Contains(t.name))
                    Object.DestroyImmediate(t.gameObject);
            }
            return removed;
        }

        private static Transform AddModel(Transform parent, GameObject model, Vector3 position, Quaternion rotation, float scale)
        {
            var container = new GameObject("DP_Model").transform;
            container.SetParent(parent, false);
            container.localPosition = position;
            container.localRotation = rotation;
            container.localScale = Vector3.one * scale;
            var visual = Object.Instantiate(model, container, false);
            visual.name = model.name;
            return container;
        }

        /// <summary>Bounds of every mesh under <paramref name="target"/>, in <paramref name="space"/>'s local space
        /// (renderer bounds are empty while inactive, so this uses the meshes).</summary>
        private static Bounds LocalBounds(Transform space, Transform target)
        {
            var any = false;
            var b = new Bounds();
            foreach (var mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null)
                    continue;
                var mb = mesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any)
                    {
                        b = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    else
                        b.Encapsulate(p);
                }
            }
            return b;
        }

        private static bool IsUnder(Transform t, Transform root, string name)
        {
            for (var p = t; p != null && p != root; p = p.parent)
            {
                if (p.name == name)
                    return true;
            }
            return false;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
