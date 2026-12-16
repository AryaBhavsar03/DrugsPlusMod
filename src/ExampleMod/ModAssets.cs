using MelonLoader;
using Schedule1Mods.Shared;
using UnityEngine;

namespace ExampleMod
{
    /// <summary>
    /// The 3D assets this mod ships. They come from the Unity project's Assets/Mods/ExampleMod folder,
    /// which "S1 Modding > Build Asset Bundles" packs into Assets/examplemod.bundle in this project.
    /// </summary>
    internal static class ModAssets
    {
        private const string BundleResource = "examplemod.bundle";

        private static bool _loadAttempted;
        private static GameObject _exampleModel;

        /// <summary>The ExampleModel prefab, or null if the bundle hasn't been built yet.</summary>
        public static GameObject ExampleModel
        {
            get
            {
                EnsureLoaded();
                return _exampleModel;
            }
        }

        private static void EnsureLoaded()
        {
            if (_loadAttempted)
                return;
            _loadAttempted = true;

            var bundle = AssetBundleLoader.LoadEmbedded(BundleResource);
            if (bundle == null)
            {
                MelonLogger.Msg("No asset bundle embedded yet; using a placeholder cube. See docs/3D-MODELS.md.");
                return;
            }

            _exampleModel = AssetBundleLoader.LoadAsset<GameObject>(bundle, "ExampleModel");
        }
    }
}
