using System;
using MapPlus;
using MapPlus.Dev;
using MapPlus.MapArt;
using MapPlus.Region;
using MelonLoader;
using Schedule1Mods.Shared;
using UnityEngine;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]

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
                try
                {
                    SunsetShores.Build(LoggerInstance);
                    RegionRegistration.Register(LoggerInstance);
                }
                catch (Exception e)
                {
                    LoggerInstance.Error($"Building Sunset Shores failed: {e}");
                }
                _inMain = true;
                _mapPainted = false;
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
        }

        private bool _inMain;
        private bool _mapPainted;
        private float _nextTick;

        public override void OnUpdate()
        {
            if (!_inMain || Time.unscaledTime < _nextTick)
                return;
            _nextTick = Time.unscaledTime + 1f;
            try
            {
                RegionRegistration.Tick();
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
