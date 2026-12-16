using DrugsPlus;
using DrugsPlus.Content;
using DrugsPlus.Dev;
using DrugsPlus.Growing;
using DrugsPlus.Stations;
using MelonLoader;
using S1API.Lifecycle;
using Schedule1Mods.Shared;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: MelonAdditionalDependencies("S1API (Forked by Bars)")]

namespace DrugsPlus
{
    /// <summary>
    /// DrugsPlus: adds Percocet and its production chain (poppies, Cutting Table, the game's drying rack,
    /// Refinery, Pill Press) unlocked in Suburbia through a new supplier. Requires S1API.
    /// </summary>
    public sealed class Core : MelonMod
    {
        public const string ModName = "DrugsPlus";
        public const string ModVersion = "0.2.2";
        public const string ModAuthor = "Aryab";

        public override void OnInitializeMelon()
        {
            DebuggerWait.WaitIfRequested(LoggerInstance);
            Config.Initialize();
            DevHarness.Initialize(ModName, LoggerInstance, SelfTests.Run);
            StationManager.Initialize();

            // Content must be registered before the save is restored, on every peer.
            GameLifecycle.OnPreLoad += DrugsPlusStationSave.Clear; // first: no station state from a previous save
            GameLifecycle.OnPreLoad += RegisterContent;
            GameLifecycle.OnLoadComplete += OnLoadComplete;

            LoggerInstance.Msg($"{ModName} {ModVersion} loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            DevHarness.OnSceneInitialized(sceneName);
        }

        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            if (sceneName == "Main")
                StationManager.Reset();
        }

        public override void OnUpdate()
        {
            StationManager.Update();
        }

        private static void RegisterContent()
        {
            Percocet.Register();
            Items.Register();
            PoppyPlant.Register(); // after Items: the plant hands out Fresh Green Pods
            StationDefinitions.Register();
            ModVisuals.ApplyItemIcons(); // DrugsPlus icons once drugsplus.bundle is built
        }

        private static void OnLoadComplete()
        {
            CustomerAffinities.Apply();
            StationDefinitions.OnLoadComplete();
            StationSounds.Load();
            ModVisuals.RefreshShopIcons();
        }
    }
}
