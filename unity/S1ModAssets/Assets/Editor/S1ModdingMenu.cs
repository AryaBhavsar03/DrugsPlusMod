using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace S1Modding.Editor
{
    /// <summary>
    /// "S1 Modding" menu: packs 3D assets for Schedule I mods.
    ///
    /// Convention: everything in Assets/Mods/&lt;ModName&gt;/ goes into the asset bundle "&lt;modname&gt;",
    /// which is copied to &lt;repo&gt;/src/&lt;ModName&gt;/Assets/&lt;modname&gt;.bundle and embedded in that mod's DLL
    /// on the next build in Rider.
    /// Model files (.fbx, .obj, .blend) are not added by themselves: they ride along with the
    /// prefabs that use them, so a prefab and its model never fight over the same name.
    /// </summary>
    [InitializeOnLoad]
    public static class S1ModdingMenu
    {
        private const string GameUnityVersion = "2022.3.62f2";
        private const string ModsFolder = "Assets/Mods";
        private const string SettingsFolder = "Assets/Settings";
        private const string BuildOutput = "AssetBundles/StandaloneWindows64";
        private static readonly string[] ModelExtensions = { ".fbx", ".obj", ".blend", ".dae", ".3ds", ".max", ".ma", ".mb" };

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string SourceDir => Path.Combine(RepoRoot, "src");

        static S1ModdingMenu()
        {
            // Check the setup once per editor session, after the editor has finished loading.
            if (Application.isBatchMode || SessionState.GetBool("S1Modding.Checked", false))
                return;
            SessionState.SetBool("S1Modding.Checked", true);
            EditorApplication.delayCall += () => CheckProjectSetup(quietIfOk: true);
        }

        [MenuItem("S1 Modding/Build Asset Bundles", priority = 0)]
        public static void BuildAssetBundles() => BuildAssetBundlesInternal();

        /// <summary>Entry point for tools/Build-UnityBundles.ps1 (Unity -batchmode -executeMethod).</summary>
        public static void BatchBuild()
        {
            var ok = false;
            try
            {
                SetUpProject();
                CreatePrefabsFromModels();
                ok = BuildAssetBundlesInternal();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool BuildAssetBundlesInternal()
        {
            var builds = CollectBundles();
            if (builds.Count == 0)
            {
                const string message = "Nothing to build. Put prefabs (and their models/materials/textures) in " + ModsFolder + "/<ModName>/.";
                Debug.LogWarning($"[S1 Modding] {message}");
                if (!Application.isBatchMode)
                    EditorUtility.DisplayDialog("S1 Modding", message, "OK");
                return false;
            }

            Directory.CreateDirectory(BuildOutput);
            var manifest = BuildPipeline.BuildAssetBundles(BuildOutput, builds.ToArray(),
                BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
            if (manifest == null)
            {
                Debug.LogError("[S1 Modding] Asset bundle build failed. See the errors above.");
                return false;
            }

            var copied = new List<string>();
            foreach (var bundleName in manifest.GetAllAssetBundles())
            {
                var builtFile = Path.Combine(BuildOutput, bundleName);
                var modProject = FindModProject(bundleName);
                if (modProject == null)
                {
                    Debug.LogWarning($"[S1 Modding] No mod project src/{bundleName}/ for bundle '{bundleName}'. " +
                                     $"It is at {Path.GetFullPath(builtFile)}. Create the mod with tools/New-Mod.ps1.");
                    continue;
                }

                var targetDir = Path.Combine(modProject, "Assets");
                Directory.CreateDirectory(targetDir);
                var target = Path.Combine(targetDir, bundleName + ".bundle");
                File.Copy(builtFile, target, overwrite: true);
                copied.Add($"{bundleName} -> {target} (contains: {DescribeBundle(builtFile)})");
            }

            foreach (var line in copied)
                Debug.Log($"[S1 Modding] {line}");
            Debug.Log("[S1 Modding] Done. Build the solution in Rider to embed the bundles and deploy the mods.");
            return true;
        }

        [MenuItem("S1 Modding/Set Up Project (URP + Linear)", priority = 30)]
        public static void SetUpProjectMenu()
        {
            SetUpProject();
            CheckProjectSetup(quietIfOk: false);
        }

        /// <summary>
        /// Makes the project render like the game: a URP asset as the render pipeline and Linear colour space.
        /// Only changes what isn't set yet, so it is safe to run again.
        /// </summary>
        public static void SetUpProject()
        {
            var pipelineAdded = false;
            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsFolder))
                    AssetDatabase.CreateFolder("Assets", "Settings");

                var assetPath = $"{SettingsFolder}/URP_Asset.asset";
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
                if (pipeline == null)
                {
                    // Same steps as URP's own "Create > Rendering > URP Asset (with Universal Renderer)".
                    var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                        UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
                    AssetDatabase.CreateAsset(renderer, $"{SettingsFolder}/URP_Renderer.asset");
                    ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);

                    pipeline = UniversalRenderPipelineAsset.Create(renderer);
                    AssetDatabase.CreateAsset(pipeline, assetPath);
                }

                GraphicsSettings.defaultRenderPipeline = pipeline;
                pipelineAdded = true;
                Debug.Log($"[S1 Modding] URP enabled with {assetPath}.");
            }

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                Debug.Log("[S1 Modding] Color space set to Linear.");
            }

            if (pipelineAdded && AssetDatabase.IsValidFolder(ModsFolder))
            {
                // Models imported before URP was on have built-in materials; reimport so they get URP/Lit.
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModsFolder }))
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Loads a built bundle in the editor and lists its assets, to confirm it is readable.</summary>
        private static string DescribeBundle(string bundlePath)
        {
            var bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null)
                return "UNREADABLE";
            try
            {
                return string.Join(", ", bundle.GetAllAssetNames());
            }
            finally
            {
                bundle.Unload(true);
            }
        }

        [MenuItem("S1 Modding/Create Prefabs From Models", priority = 20)]
        public static void CreatePrefabsFromModels()
        {
            if (!AssetDatabase.IsValidFolder(ModsFolder))
            {
                Debug.LogWarning($"[S1 Modding] {ModsFolder} does not exist yet.");
                return;
            }

            var created = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModsFolder }))
            {
                var modelPath = AssetDatabase.GUIDToAssetPath(guid);
                var modFolder = GetModFolder(modelPath);
                if (modFolder == null)
                    continue;

                var prefabPath = $"{modFolder}/{Path.GetFileNameWithoutExtension(modelPath)}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                    continue;

                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null)
                    continue;

                var instance = Object.Instantiate(model);
                instance.name = model.name;
                // Give every mesh a collider so players and items bump into it in-game.
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh != null && filter.GetComponent<Collider>() == null)
                        filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }

                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);
                created++;
                Debug.Log($"[S1 Modding] Created {prefabPath}");
            }

            Debug.Log(created == 0
                ? "[S1 Modding] Every model already has a prefab."
                : $"[S1 Modding] Created {created} prefab(s).");
        }

        [MenuItem("S1 Modding/Check Project Setup", priority = 40)]
        public static void CheckProjectSetupMenu() => CheckProjectSetup(quietIfOk: false);

        [MenuItem("S1 Modding/Open Mods Source Folder", priority = 60)]
        public static void OpenSourceFolder() => EditorUtility.RevealInFinder(SourceDir);

        private static void CheckProjectSetup(bool quietIfOk)
        {
            var problems = new List<string>();
            if (Application.unityVersion != GameUnityVersion)
                problems.Add($"This editor is {Application.unityVersion}, but Schedule I uses {GameUnityVersion}. " +
                             "Bundles from other versions may not load. Install the matching editor in Unity Hub.");
            if (GraphicsSettings.defaultRenderPipeline == null)
                problems.Add("No URP asset is assigned, so materials won't match the game. Run S1 Modding > Set Up Project (URP + Linear).");
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
                problems.Add("Color space is Gamma, so colours won't match the game. Run S1 Modding > Set Up Project (URP + Linear).");
            if (Directory.Exists(Path.Combine(Application.dataPath, "Mods")) &&
                Directory.GetFiles(Path.Combine(Application.dataPath, "Mods"), "*.cs", SearchOption.AllDirectories).Length > 0)
                problems.Add("There are C# scripts under Assets/Mods. Custom scripts can't run from asset bundles in an IL2CPP game; " +
                             "put behaviour in the mod DLL instead and add components from code.");

            if (problems.Count == 0)
            {
                if (!quietIfOk)
                    EditorUtility.DisplayDialog("S1 Modding", "Project setup looks good.", "OK");
                return;
            }

            foreach (var problem in problems)
                Debug.LogWarning($"[S1 Modding] {problem}");
            if (!quietIfOk)
                EditorUtility.DisplayDialog("S1 Modding", string.Join("\n\n", problems), "OK");
        }

        private static List<AssetBundleBuild> CollectBundles()
        {
            var builds = new List<AssetBundleBuild>();
            if (!AssetDatabase.IsValidFolder(ModsFolder))
                return builds;

            foreach (var modFolder in AssetDatabase.GetSubFolders(ModsFolder))
            {
                var assets = AssetDatabase.FindAssets(string.Empty, new[] { modFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Distinct()
                    .Where(path => !AssetDatabase.IsValidFolder(path))
                    .Where(path => !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .Where(path => !ModelExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
                    .ToArray();

                if (assets.Length == 0)
                    continue;

                builds.Add(new AssetBundleBuild
                {
                    assetBundleName = Path.GetFileName(modFolder).ToLowerInvariant(),
                    assetNames = assets
                });
            }

            return builds;
        }

        private static string FindModProject(string bundleName)
        {
            if (!Directory.Exists(SourceDir))
                return null;

            return Directory.GetDirectories(SourceDir)
                .FirstOrDefault(dir => string.Equals(Path.GetFileName(dir), bundleName, StringComparison.OrdinalIgnoreCase)
                                       && Directory.GetFiles(dir, "*.csproj").Length > 0);
        }

        /// <summary>"Assets/Mods/ExampleMod/Models/Crate.fbx" -> "Assets/Mods/ExampleMod"</summary>
        private static string GetModFolder(string assetPath)
        {
            var parts = assetPath.Split('/');
            return parts.Length >= 4 && parts[0] == "Assets" && parts[1] == "Mods"
                ? $"{parts[0]}/{parts[1]}/{parts[2]}"
                : null;
        }
    }
}
