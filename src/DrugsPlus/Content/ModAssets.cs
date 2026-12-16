using System.Linq;
using MelonLoader;
using Schedule1Mods.Shared;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// DrugsPlus's own models and icons, from drugsplus.bundle (built from unity/S1ModAssets/Assets/Mods/DrugsPlus,
    /// see docs/DrugsPlus-models.md). Until that bundle exists every lookup returns null and callers keep their
    /// placeholder visuals.
    /// </summary>
    internal static class ModAssets
    {
        private const string BundleResource = "drugsplus.bundle";

        private static bool _loadAttempted;
        private static Il2CppAssetBundle _bundle;

        public static bool Available
        {
            get
            {
                EnsureLoaded();
                return _bundle != null;
            }
        }

        /// <summary>
        /// A prefab by name (e.g. "DP_PoppyPlant_Stage1"), or null if the bundle or asset is missing. Its materials are
        /// pointed at the game's own shaders on first use, so copies made by S1API (product visuals, generated icons)
        /// render too, not just the ones this mod instantiates.
        /// </summary>
        public static GameObject Prefab(string name)
        {
            if (!Available)
                return null;
            var prefab = AssetBundleLoader.LoadAsset<GameObject>(_bundle, name);
            if (prefab != null && ShadersFixed.Add(name))
            {
                AssetBundleLoader.FixShaders(prefab);
                GameMaterials.Apply(prefab); // metals and plastics shade like the game's own objects
            }
            return prefab;
        }

        private static readonly System.Collections.Generic.HashSet<string> ShadersFixed = new();

        /// <summary>A texture by name (e.g. "DP_PoppySeedLabel", from the bundle's Textures folder), or null.</summary>
        public static Texture2D Texture(string name)
        {
            var texture = Available ? AssetBundleLoader.LoadAsset<Texture2D>(_bundle, name) : null;
            if (texture != null)
                texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return texture;
        }

        /// <summary>An icon sprite by name (e.g. "DP_FreshPods_Icon"), or null.</summary>
        public static Sprite Icon(string name) => Available ? AssetBundleLoader.LoadAsset<Sprite>(_bundle, name) : null;

        private static void EnsureLoaded()
        {
            if (_loadAttempted)
                return;
            _loadAttempted = true;

            if (!typeof(ModAssets).Assembly.GetManifestResourceNames().Contains(BundleResource))
            {
                MelonLogger.Msg("drugsplus.bundle is not built yet; using placeholder visuals.");
                return;
            }

            _bundle = AssetBundleLoader.LoadEmbedded(BundleResource);
        }
    }
}
