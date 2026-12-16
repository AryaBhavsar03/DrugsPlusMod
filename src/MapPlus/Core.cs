using MapPlus;
using MapPlus.Dev;
using MelonLoader;
using Schedule1Mods.Shared;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace MapPlus
{
    /// <summary>
    /// MapPlus: additions to Schedule I's phone map. Project set up only; the features are still to be
    /// decided (see docs/MapPlus.md).
    /// </summary>
    public sealed class Core : MelonMod
    {
        public const string ModName = "MapPlus";
        public const string ModVersion = "0.1.0";
        public const string ModAuthor = "Aryab";

        public override void OnInitializeMelon()
        {
            DebuggerWait.WaitIfRequested(LoggerInstance);
            DevHarness.Initialize(ModName, LoggerInstance, SelfTests.Run);
            LoggerInstance.Msg($"{ModName} {ModVersion} loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            DevHarness.OnSceneInitialized(sceneName);
        }
    }
}
