using DrugsPlus;
using DrugsPlus.Content;
using DrugsPlus.Dev;
using DrugsPlus.Growing;
using MelonLoader;
using S1API.Lifecycle;
using Schedule1Mods.Shared;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: MelonAdditionalDependencies("S1API (Forked by Bars)")]

namespace DrugsPlus
{
    /// <summary>
    /// DrugsPlus: adds Percocet and its production chain (poppies, Curing &amp; Scraping Table,
    /// Refinery, Pill Press) unlocked in Suburbia through a new supplier. Requires S1API.
    /// </summary>
    public sealed class Core : MelonMod
    {
        public const string ModName = "DrugsPlus";
        public const string ModVersion = "0.1.0";
        public const string ModAuthor = "Aryab";

        public override void OnInitializeMelon()
        {
            DebuggerWait.WaitIfRequested(LoggerInstance);
            Config.Initialize();
            DevHarness.Initialize(ModName, LoggerInstance, SelfTests.Run);

            // Content must be registered before the save is restored, on every peer.
            GameLifecycle.OnPreLoad += RegisterContent;
            GameLifecycle.OnLoadComplete += OnLoadComplete;

            LoggerInstance.Msg($"{ModName} {ModVersion} loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            DevHarness.OnSceneInitialized(sceneName);
        }

        private static void RegisterContent()
        {
            Percocet.Register();
            Items.Register();
            PoppyPlant.Register(); // after Items: the plant hands out Fresh Green Pods
            TestBench.Register();
        }

        private static void OnLoadComplete()
        {
            CustomerAffinities.Apply();
        }
    }
}
