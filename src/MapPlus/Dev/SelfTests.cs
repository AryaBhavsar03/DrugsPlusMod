using System.Collections;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Compass;
using Il2CppScheduleOne.UI.Phone.Map;
using Schedule1Mods.Shared;
using UnityEngine;

namespace MapPlus.Dev
{
    /// <summary>
    /// In-game checks run by tools/Run-SelfTest.ps1 -Mod MapPlus (see src/Shared/DevHarness.cs).
    /// For now a smoke test: the mod loads into the test save and the game's map systems that MapPlus
    /// will build on are there. Feature tests go here as features are added.
    /// </summary>
    internal static class SelfTests
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            ctx.Check("player", Player.Local != null);
            ctx.Check("map.app", MapApp.InstanceExists, "phone map app (MapApp)");
            ctx.Check("map.position", MapPositionUtility.InstanceExists, "world-to-map conversion (MapPositionUtility)");
            ctx.Check("compass", CompassManager.InstanceExists, "HUD compass (CompassManager)");

            if (MapPositionUtility.InstanceExists && Player.Local != null)
            {
                var world = Player.Local.transform.position;
                var map = MapPositionUtility.Instance.GetMapPosition(world);
                ctx.Info("map.player", $"world {world} -> map {map}");
            }

            yield return new WaitForSeconds(1f);
            yield return ctx.Screenshot("loaded");
        }
    }
}
