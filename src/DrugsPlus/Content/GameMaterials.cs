using System.Collections.Generic;
using Il2CppScheduleOne;
using MelonLoader;
using UnityEngine;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Swaps DrugsPlus's plain metal and plastic materials for the game's own: the "WorldspaceUV" materials its
    /// drying rack, lab oven and shelving use (they texture by world position, so they fit any mesh). Painted parts get
    /// a copy of the game's mid-grey metal tinted to our colour. Wood, plants, pods and products keep their own
    /// materials. Measured from the drying rack and lab oven prefabs (see docs/DrugsPlus-models.md).
    /// </summary>
    internal static class GameMaterials
    {
        // our palette material -> the game material to use instead
        private static readonly Dictionary<string, string> Same = new()
        {
            ["DP_Steel"] = "metal_mediumlightgrey_mat",
            ["DP_SteelDark"] = "metal_mediumdarkgrey_mat",
            ["DP_PaintGrey"] = "metal_mediumgrey_mat",
            ["DP_Iron"] = "metal light black",
            ["DP_Black"] = "metal light black",
            ["DP_Enamel"] = "plastic white mat",
        };

        // our palette material -> tint for a copy of the game's mid-grey metal
        private static readonly Dictionary<string, Color> Tinted = new()
        {
            ["DP_Red"] = new Color(0.70f, 0.16f, 0.12f),
            ["DP_PaintGreen"] = new Color(0.22f, 0.45f, 0.38f),
        };

        private static Dictionary<string, Material> _game;
        private static readonly Dictionary<string, Material> Made = new();

        /// <summary>Replaces matching materials on every renderer under <paramref name="root"/> (a bundle prefab).</summary>
        public static void Apply(GameObject root)
        {
            if (!Load())
                return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var replacement = For(materials[i]);
                    if (replacement == null)
                        continue;
                    materials[i] = replacement;
                    changed = true;
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        private static Material For(Material ours)
        {
            if (ours == null)
                return null;
            var name = ours.name.Replace(" (Instance)", "");
            if (Made.TryGetValue(name, out var made))
                return made;
            Material result = null;
            if (Same.TryGetValue(name, out var gameName) && _game.TryGetValue(gameName, out var game))
                result = game;
            else if (Tinted.TryGetValue(name, out var tint) && _game.TryGetValue("metal_mediumgrey_mat", out var grey))
            {
                result = new Material(grey) { name = name + "_Game" };
                result.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                if (result.HasProperty("_BaseColor")) result.SetColor("_BaseColor", tint);
                if (result.HasProperty("_Color")) result.SetColor("_Color", tint);
            }
            if (result != null)
                Made[name] = result;
            return result;
        }

        private static bool Load()
        {
            if (_game != null && _game.Count > 0)
                return true;
            _game = new Dictionary<string, Material>();
            foreach (var id in new[] { "dryingrack", "laboven", "chemistrystation", "mixingstation" })
            {
                var built = Registry.GetItem(id)?.TryCast<BuildableItemDefinition>()?.BuiltItem;
                if (built == null)
                    continue;
                foreach (var renderer in built.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var m in renderer.sharedMaterials)
                    {
                        if (m != null && !_game.ContainsKey(m.name))
                            _game[m.name] = m;
                    }
                }
            }
            var found = 0;
            foreach (var name in Same.Values)
            {
                if (_game.ContainsKey(name))
                    found++;
            }
            if (found == 0)
            {
                MelonLogger.Warning("The game's station materials were not found; DrugsPlus parts keep their own.");
                _game.Clear();
                return false;
            }
            return true;
        }

        /// <summary>Self-tests: how many of our materials have a game counterpart loaded.</summary>
        public static int Matched => _game == null ? 0 : Made.Count;
    }
}
