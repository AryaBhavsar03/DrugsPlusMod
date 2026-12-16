using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace S1Modding.Editor
{
    /// <summary>
    /// Import rules for DrugsPlus's generated assets (tools/blender/drugsplus):
    /// - Assets/Mods/DrugsPlus/Icons/*.png import as UI sprites (load with LoadAsset&lt;Sprite&gt;("DP_X_Icon")).
    /// - DrugsPlus models import without cameras, lights or animation.
    /// - Every imported DrugsPlus model gets (or refreshes) its prefab at Assets/Mods/DrugsPlus/&lt;Name&gt;.prefab,
    ///   WITHOUT colliders: S1API builds station collision itself, pills get convex colliders from S1API's
    ///   presentation profile (non-convex mesh colliders on physics objects are an error), and plant visuals must not
    ///   intercept clicks meant for the pot. Because the prefab already exists afterwards, the generic
    ///   "Create Prefabs From Models" step (which adds mesh colliders) skips DrugsPlus models.
    ///   Don't hand-edit these prefabs; change the generator in tools/blender/drugsplus and re-export.
    /// </summary>
    public class DrugsPlusAssetPostprocessor : AssetPostprocessor
    {
        private const string ModFolder = "Assets/Mods/DrugsPlus";
        private const string IconFolder = ModFolder + "/Icons/";
        private const string ModelFolder = ModFolder + "/Models/";

        private const string TextureFolder = ModFolder + "/Textures/";

        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return;

            // Textures the mod reads pixel by pixel at load time (e.g. the Poppy Seed label overlay): readable,
            // uncompressed, exact.
            if (assetPath.StartsWith(TextureFolder, StringComparison.Ordinal))
            {
                var texture = (TextureImporter)assetImporter;
                texture.textureType = TextureImporterType.Default;
                texture.isReadable = true;
                texture.sRGBTexture = true;
                texture.alphaSource = TextureImporterAlphaSource.FromInput;
                texture.alphaIsTransparency = true;
                texture.mipmapEnabled = false;
                texture.npotScale = TextureImporterNPOTScale.None;
                texture.maxTextureSize = 2048;
                texture.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }

            if (!assetPath.StartsWith(IconFolder, StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 256;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder, StringComparison.Ordinal))
                return;

            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.addCollider = false;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (!path.StartsWith(ModelFolder, StringComparison.Ordinal) ||
                    !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                    continue;

                var prefabPath = $"{ModFolder}/{Path.GetFileNameWithoutExtension(path)}.prefab";
                var instance = Object.Instantiate(model);
                instance.name = model.name;
                foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(collider);

                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);
                Debug.Log($"[S1 Modding] DrugsPlus: built {prefabPath} (no colliders).");
            }
        }
    }
}
