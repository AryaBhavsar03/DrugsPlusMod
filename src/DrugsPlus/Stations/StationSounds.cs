using Il2CppScheduleOne;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using MelonLoader;
using UnityEngine;

namespace DrugsPlus.Stations
{
    internal enum StationSound
    {
        Press,  // Brick Press slam
        Button, // Lab Oven button
        Ding,   // Lab Oven "done" ding
        Snip,   // plant trimmers (lancing and scraping pods)
    }

    /// <summary>
    /// Station sounds borrowed from the game's own stations (Brick Press, Lab Oven). Their AudioSourceControllers
    /// are cloned and played in place, so the game's mixer and the player's volume settings apply.
    /// </summary>
    internal static class StationSounds
    {
        private static AudioSourceController _press;
        private static AudioSourceController _button;
        private static AudioSourceController _ding;
        private static AudioSourceController _snip;

        /// <summary>GameLifecycle.OnLoadComplete: find the source sounds on the native station prefabs.</summary>
        public static void Load()
        {
            var brickPress = Prefab<BrickPress>("brickpress");
            var labOven = Prefab<LabOven>("laboven");
            _press = brickPress != null ? brickPress.SlamSound : null;
            _button = labOven != null ? labOven.ButtonSound : null;
            _ding = labOven != null ? labOven.DingSound : null;
            _snip = Registry.GetItem("cocaseed")?.TryCast<Il2CppScheduleOne.Growing.SeedDefinition>()?.PlantPrefab?.SnipSound;
            if (_press == null || _button == null || _ding == null)
                MelonLogger.Warning("Some station sounds were not found; those actions will be silent.");
        }

        public static bool Loaded => _press != null && _button != null && _ding != null;

        public static void Play(StationSound sound, Vector3 position)
        {
            var source = sound switch
            {
                StationSound.Press => _press,
                StationSound.Button => _button,
                StationSound.Snip => _snip,
                _ => _ding,
            };
            if (source == null)
                return;

            var copy = Object.Instantiate(source.gameObject);
            copy.transform.position = position;
            copy.SetActive(true);
            copy.GetComponent<AudioSourceController>()?.PlayOneShot();
            Object.Destroy(copy, 6f);
        }

        private static T Prefab<T>(string itemId) where T : Component
        {
            var built = Registry.GetItem(itemId)?.TryCast<BuildableItemDefinition>()?.BuiltItem;
            return built != null ? built.GetComponent<T>() : null;
        }
    }
}
