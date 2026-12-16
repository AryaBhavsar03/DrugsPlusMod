using System.IO;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Schedule1Mods.Shared
{
    /// <summary>
    /// Loads Unity asset bundles that are embedded in the mod's own DLL.
    /// Put a bundle at src/&lt;Mod&gt;/Assets/&lt;name&gt;.bundle (the Unity project's
    /// "S1 Modding > Build Asset Bundles" does this for you) and it is embedded on build.
    /// </summary>
    /// <remarks>
    /// This file is compiled into every mod (see src/Directory.Build.props), so each mod
    /// gets its own internal copy and reads resources from its own assembly.
    /// </remarks>
    internal static class AssetBundleLoader
    {
        /// <summary>Loads an embedded bundle by resource name, e.g. "examplemod.bundle". Returns null if it is missing.</summary>
        public static Il2CppAssetBundle LoadEmbedded(string resourceName)
        {
            var assembly = typeof(AssetBundleLoader).Assembly;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                MelonLogger.Warning($"Embedded asset bundle '{resourceName}' not found. Embedded resources: " +
                                    string.Join(", ", assembly.GetManifestResourceNames()));
                return null;
            }

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);

            var bundle = Il2CppAssetBundleManager.LoadFromMemory(buffer.ToArray());
            if (bundle == null)
                MelonLogger.Error($"Unity refused to load '{resourceName}'. Was it built with Unity 2022.3.62f2 for StandaloneWindows64?");
            return bundle;
        }

        /// <summary>
        /// Loads an asset by name (e.g. "ExampleModel" or "assets/mods/examplemod/examplemodel.prefab")
        /// and protects it from Unity's unused-asset cleanup on scene changes.
        /// </summary>
        public static T LoadAsset<T>(Il2CppAssetBundle bundle, string assetName) where T : Object
        {
            if (bundle == null)
                return null;

            var asset = bundle.LoadAsset<T>(assetName);
            if (asset == null)
            {
                MelonLogger.Warning($"Asset '{assetName}' not found in bundle. Assets in it: " +
                                    string.Join(", ", bundle.GetAllAssetNames()));
                return null;
            }

            asset.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return asset;
        }

        /// <summary>
        /// Points each material at the game's own loaded copy of its shader (matched by name).
        /// Fixes pink or black materials on bundled models. Call it on an instantiated object.
        /// </summary>
        public static void FixShaders(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null)
                        continue;

                    var gameShader = Shader.Find(material.shader.name);
                    if (gameShader != null && gameShader != material.shader)
                        material.shader = gameShader;
                }
            }
        }
    }
}
