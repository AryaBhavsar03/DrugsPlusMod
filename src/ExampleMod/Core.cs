using ExampleMod;
using MelonLoader;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace ExampleMod
{
    /// <summary>
    /// Entry point MelonLoader calls into. Press F8 in a loaded save to spawn the mod's 3D model
    /// (or a placeholder cube until you build an asset bundle for this mod).
    /// </summary>
    public sealed class Core : MelonMod
    {
        public const string ModName = "ExampleMod";
        public const string ModVersion = "1.0.0";
        public const string ModAuthor = "YourName";

        private MelonPreferences_Entry<float> _maxSpawnDistance;

        public override void OnInitializeMelon()
        {
            DebuggerWait.WaitIfRequested(LoggerInstance);

            // Saved to <game>\UserData\MelonPreferences.cfg; edit there or via a preferences mod.
            var prefs = MelonPreferences.CreateCategory(ModName);
            _maxSpawnDistance = prefs.CreateEntry("MaxSpawnDistance", 5f, "Max spawn distance",
                "F8 places the model where you look, up to this many metres away.");

            LoggerInstance.Msg($"{ModName} {ModVersion} loaded. Press F8 in-game to spawn the example model.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            LoggerInstance.Msg($"Scene initialized: {sceneName} (build index {buildIndex})");
        }

        public override void OnUpdate()
        {
            // Schedule I uses Unity's new Input System; the legacy UnityEngine.Input API may not work.
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
                SpawnInFrontOfCamera();
        }

        private void SpawnInFrontOfCamera()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                LoggerInstance.Warning("No camera yet. Load into a save first.");
                return;
            }

            // Place it on whatever surface you're looking at; in mid-air if nothing is in range.
            var view = camera.transform;
            var maxDistance = _maxSpawnDistance.Value;
            var position = Physics.Raycast(view.position, view.forward, out var hit, maxDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point
                : view.position + view.forward * maxDistance;

            GameObject spawned;
            var prefab = ModAssets.ExampleModel;
            if (prefab != null)
            {
                // The model's origin is its bottom centre (see blender/ExampleMod), so it sits on the surface.
                spawned = Object.Instantiate(prefab);
                AssetBundleLoader.FixShaders(spawned);
            }
            else
            {
                spawned = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spawned.transform.localScale = Vector3.one * 0.5f;
                position += Vector3.up * 0.25f; // a primitive's origin is its centre
            }

            spawned.name = $"{ModName}_Spawned";
            spawned.transform.position = position;
            spawned.transform.rotation = Quaternion.Euler(0f, view.eulerAngles.y + 180f, 0f);

            LoggerInstance.Msg($"Spawned {(prefab != null ? "bundled model" : "placeholder cube")} at {spawned.transform.position}");
        }
    }
}
