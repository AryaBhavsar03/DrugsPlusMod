using DrugsPlus.Content;
using MelonLoader;
using UnityEngine;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Station models, built like the game's own stations: the game's metal table (narrowed to the station's size)
    /// and the game's steel tray, with the station's own parts from drugsplus.bundle on top (DP_CuttingTable,
    /// DP_Refinery, DP_PillPress: tools, burner and pot, press, plus the Anchor_* points the code uses; see
    /// docs/DrugsPlus-models.md). Origin = bottom centre; stations face +z like the game's.
    /// </summary>
    internal static class StationModels
    {
        public static GameObject Build(StationKind kind)
        {
            switch (kind)
            {
                case StationKind.CuringTable:
                {
                    var root = Persistent("DP_CuttingTable_Source");
                    GameParts.MetalTable(root.transform, 1.5f, 0.5f);
                    GameParts.Tray(root.transform, "InTray", 0.48f, 0f, 0.86f);  // the player's left
                    GameParts.Tray(root.transform, "OutTray", -0.48f, 0f, 0.86f);
                    Parts(root.transform, "DP_CuttingTable");
                    return root;
                }
                case StationKind.Refinery:
                {
                    var root = Persistent("DP_Refinery_Source");
                    GameParts.MetalTable(root.transform, 1.5f, 1f);
                    GameParts.Tray(root.transform, "OutTray", -0.45f, 0.08f, 0.86f);
                    Parts(root.transform, "DP_Refinery");
                    return root;
                }
                default:
                {
                    var root = Persistent("DP_PillPress_Source");
                    GameParts.MetalTable(root.transform, 1f, 0.5f);
                    GameParts.Tray(root.transform, "OutTray", -0.3f, 0.04f, 0.62f);
                    Parts(root.transform, "DP_PillPress");
                    return root;
                }
            }
        }

        private static void Parts(Transform root, string prefabName)
        {
            var prefab = ModAssets.Prefab(prefabName);
            if (prefab == null)
            {
                MelonLogger.Warning($"{prefabName} is missing from drugsplus.bundle; the station is only a table.");
                return;
            }
            var model = Object.Instantiate(prefab, root, false);
            model.name = prefabName;
        }

        /// <summary>Finds a descendant by name (anchors can sit anywhere in the hierarchy).</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null)
                return null;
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

        private static GameObject Persistent(string name)
        {
            var root = new GameObject(name);
            Object.DontDestroyOnLoad(root);
            root.transform.position = new Vector3(0f, -1000f, 0f); // kept alive, out of the playable area
            return root;
        }
    }
}
