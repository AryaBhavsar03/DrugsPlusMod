using HarmonyLib;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;

namespace ExampleMod.Patches
{
    /// <summary>
    /// Example Harmony patch. MelonLoader applies every [HarmonyPatch] class in the mod automatically.
    /// Game types live in Il2CppScheduleOne.* (MelonLoader adds the Il2Cpp prefix to the game's namespaces).
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.Awake))]
    internal static class PlayerAwakePatch
    {
        private static void Postfix(Player __instance)
        {
            MelonLogger.Msg($"Player spawned: {__instance.name}");
        }
    }
}
