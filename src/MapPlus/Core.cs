using System;
using MapPlus;
using MapPlus.Dev;
using MapPlus.MapArt;
using MapPlus.Region;
using MapPlus.World;
using MelonLoader;
using Schedule1Mods.Shared;
using UnityEngine;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: MelonAdditionalDependencies("S1API (Forked by Bars)")]

namespace MapPlus
{
    /// <summary>
    /// MapPlus: additions to Schedule I's map. Adds Sunset Shores, a beachfront region on new land in the bay north
    /// of Downtown and Uptown (see docs/MapPlus.md).
    /// </summary>
    public sealed class Core : MelonMod
    {
        public const string ModName = "MapPlus";
        public const string ModVersion = "0.1.0";
        public const string ModAuthor = "Aryab";

        internal static MelonLogger.Instance Log { get; private set; }

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            DebuggerWait.WaitIfRequested(LoggerInstance);
            DevHarness.Initialize(ModName, LoggerInstance, SelfTests.Run);
            LoggerInstance.Msg($"{ModName} {ModVersion} loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            if (sceneName == "Main")
            {
                // Before the player and NPCs are placed, so nothing stands where the land is not there yet.
                PropertyProbe.Note("MapPlus: Main scene initialized, building Sunset Shores");
                try
                {
                    SunsetShores.Build(LoggerInstance);
                    RegionRegistration.Register(LoggerInstance);
                }
                catch (Exception e)
                {
                    LoggerInstance.Error($"Building Sunset Shores failed: {e}");
                }
                // The Estate and the Casino for sale: their templates now, spawned once the player has joined
                PropertySale.Build(LoggerInstance);
                _inMain = true;
                _mapPainted = false;
                _regionArt = false;
            }
            DevHarness.OnSceneInitialized(sceneName);
        }

        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            if (sceneName != "Main")
                return;
            _inMain = false;
            SunsetShores.Reset();
            RegionRegistration.Reset();
            MapPainter.Reset();
            PropertySale.Reset();
        }

        private bool _inMain;
        private bool _mapPainted;
        private bool _regionArt;
        private float _nextTick;

        public override void OnUpdate()
        {
            if (!_inMain)
                return;
            try
            {
                CopyDrawer.Draw();
                PropertySale.Update();
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Sunset Shores drawing failed: {e}");
                CopyDrawer.Clear();
            }
            if (Time.unscaledTime < _nextTick)
                return;
            _nextTick = Time.unscaledTime + 1f;
            try
            {
                RegionRegistration.Tick();
                PropertySale.Tick(LoggerInstance);
                if (_mapPainted && !_regionArt && Camera.main != null)
                {
                    _regionArt = true; // one try per load
                    RegionArt.Render(LoggerInstance);
                }
                if (!_mapPainted)
                    _mapPainted = MapPainter.Paint(LoggerInstance); // once the player's phone exists
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Sunset Shores update failed: {e}");
                _mapPainted = true; // do not retry every second
            }
        }
    }
}
