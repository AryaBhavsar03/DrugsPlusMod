using System.Linq;
using Il2CppScheduleOne;
using MelonLoader;
using UnityEngine;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Pieces of the game's own station prefabs, copied (mesh and materials only) into DrugsPlus stations so they are
    /// built from the same parts as the Lab Oven, Mixing Station and Chemistry Station: the 2 x 1 m metal table and the
    /// steel tray. Measured from the Lab Oven prefab: table top 2.00 x 0.08 x 1.00 centred at y 0.93 (surface at
    /// 0.97); tray 0.47 x 0.05 x 0.57 centred at y 0.98. Native stations face +z.
    /// </summary>
    internal static class GameParts
    {
        public const float TableTop = 0.97f;

        private static GameObject Prefab(string itemId)
        {
            var built = Registry.GetItem(itemId)?.TryCast<BuildableItemDefinition>()?.BuiltItem;
            return built != null ? built.gameObject : null;
        }

        /// <summary>
        /// Copies the <paramref name="nth"/> renderer named <paramref name="objectName"/> from a native station prefab:
        /// same mesh, materials and placement (relative to the prefab root), as a child of <paramref name="parent"/>.
        /// Returns null if the game no longer has it.
        /// </summary>
        public static Transform Copy(string itemId, string objectName, Transform parent, string newName, int nth = 0)
        {
            var root = Prefab(itemId);
            var source = root != null
                ? root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == objectName && f.sharedMesh != null).Skip(nth).FirstOrDefault()
                : null;
            var renderer = source != null ? source.GetComponent<MeshRenderer>() : null;
            if (source == null || renderer == null)
            {
                MelonLogger.Warning($"Game part '{objectName}' not found on '{itemId}'.");
                return null;
            }

            var go = new GameObject(newName);
            go.transform.SetParent(parent, false);
            var r = root.transform;
            go.transform.localPosition = r.InverseTransformPoint(source.transform.position);
            go.transform.localRotation = Quaternion.Inverse(r.rotation) * source.transform.rotation;
            var ls = source.transform.lossyScale;
            var rs = r.lossyScale;
            go.transform.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            return go.transform;
        }

        /// <summary>
        /// A copy of a game item's own model (from its StoredItem prefab: the highest-detail meshes only, no
        /// components), e.g. the Acid bottle or the Gasoline can, standing on <paramref name="parent"/>'s origin.
        /// </summary>
        public static Transform ItemModel(string itemId, Transform parent, string name)
        {
            var stored = Registry.GetItem(itemId)?.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>()?.StoredItem;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            if (stored == null)
                return holder;
            var root = stored.transform;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var n = filter.name;
                if (renderer == null || filter.sharedMesh == null || n.Contains("LOD1") || n.Contains("LOD2") || n.Contains("LOD3"))
                    continue;
                var go = new GameObject(n);
                go.transform.SetParent(holder, false);
                go.transform.localPosition = root.InverseTransformPoint(filter.transform.position);
                go.transform.localRotation = Quaternion.Inverse(root.rotation) * filter.transform.rotation;
                var ls = filter.transform.lossyScale;
                var rs = root.lossyScale;
                go.transform.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            return holder;
        }

        /// <summary>The game's metal table (top and legs), scaled to <paramref name="width"/> x <paramref name="depth"/> m.</summary>
        public static Transform MetalTable(Transform parent, float width, float depth)
        {
            var table = new GameObject("GameTable").transform;
            table.SetParent(parent, false);
            table.localScale = new Vector3(width / 2f, 1f, depth / 1f);
            Copy("laboven", "Top", table, "Top");
            Copy("laboven", "Legs", table, "Legs");
            return table;
        }

        /// <summary>The game's steel tray, turned sideways (long side along x) and scaled, its centre at (x, z).</summary>
        public static Transform Tray(Transform parent, string name, float x, float z, float scale)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            var tray = Copy("laboven", "tray", holder, "tray");
            if (tray == null)
                return holder;
            // Re-centre the copy's mesh on the holder (x/z only), then turn and scale the holder.
            var mesh = tray.GetComponent<MeshFilter>().sharedMesh;
            var centre = holder.InverseTransformPoint(tray.TransformPoint(mesh.bounds.center));
            tray.localPosition -= new Vector3(centre.x, 0f, centre.z);
            holder.localPosition = new Vector3(x, 0f, z);
            holder.localRotation = Quaternion.Euler(0f, 90f, 0f);
            holder.localScale = new Vector3(scale, 1f, scale);
            return holder;
        }
    }
}
