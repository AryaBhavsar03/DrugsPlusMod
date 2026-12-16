using System.Collections.Generic;
using HarmonyLib;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.UI.Stations;
using MelonLoader;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// Scored Pods dry on the game's own Drying Rack: hang them, and after <see cref="Config.DryingHours"/> in-game
    /// hours the latex has darkened and they come off as Dried Pods. Everything else is the rack's native behaviour:
    /// its slots and UI, heaters speeding it up, botanists loading it, saving, and the quality gain of one tier per
    /// 12 hours of drying (like weed).
    ///
    /// The rack keeps each hanging batch as a DryingOperation (item ID, quantity, start quality, minutes dried; the
    /// minutes reset when a quality tier is reached). We only swap the operation's item ID once it has dried long
    /// enough, so the batch the player takes down is Dried Pods.
    /// </summary>
    internal static class DryingRackPatches
    {
        /// <summary>Minutes a quality tier takes on the rack (DryingRack.DRY_MINS_PER_TIER, measured: 720).</summary>
        private static int MinutesPerTier => DryingRack.DRY_MINS_PER_TIER;

        public static int DryingMinutes => (int)(System.Math.Clamp(Config.DryingHours.Value, 0.5f, 11.5f) * 60f);

        private static bool IsPod(ItemInstance instance) =>
            instance != null && (instance.ID == Ids.ScoredPods || instance.ID == Ids.CuredPods);

        // The rack's input slot and the botanists use this filter. Natively it only admits weed, coca leaves and shrooms.
        [HarmonyPatch(typeof(ItemFilter_Dryable), nameof(ItemFilter_Dryable.DoesItemMatchFilter))]
        private static class AdmitPodsFilter
        {
            private static bool Prefix(ItemInstance instance, ref bool __result)
            {
                if (!IsPod(instance))
                    return true;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(ItemFilter_Dryable), nameof(ItemFilter_Dryable.IsItemDryable))]
        private static class AdmitPodsDryable
        {
            private static bool Prefix(ItemInstance instance, ref bool __result)
            {
                if (!IsPod(instance))
                    return true;
                __result = true;
                return false;
            }
        }

        /// <summary>Start quality of every Scored Pods batch before the rack advances time (a long time skip can cross a
        /// quality tier, which resets the minute counter, in a single call).</summary>
        private static List<(DryingOperation Op, EQuality Quality)> Before(DryingRack rack)
        {
            List<(DryingOperation, EQuality)> list = null;
            var ops = rack?.DryingOperations;
            if (ops == null)
                return null;
            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                if (op != null && op.ItemID == Ids.ScoredPods)
                    (list ??= new List<(DryingOperation, EQuality)>()).Add((op, op.StartQuality));
            }
            return list;
        }

        private static void After(DryingRack rack, List<(DryingOperation Op, EQuality Quality)> before)
        {
            if (before == null || rack == null)
                return;
            var changed = false;
            foreach (var (op, quality) in before)
            {
                if (op == null || op.ItemID != Ids.ScoredPods)
                    continue;
                var crossedTier = op.StartQuality != quality;
                if (!crossedTier && op.Time < DryingMinutes)
                    continue;
                op.ItemID = Ids.CuredPods;
                changed = true;
            }
            if (!changed)
                return;

            rack.RefreshHangingVisuals();
            var ui = DryingRackInterface.Instance;
            if (ui != null && ui.IsOpen && ui.Rack != null && ui.Rack.Pointer == rack.Pointer)
                ui.UpdateUI();
            MelonLogger.Msg("Scored Pods on a drying rack are dry: they are Dried Pods now.");
        }

        /// <summary>True when this Scored Pods batch would turn into Dried Pods at the given minutes (tests and UI).</summary>
        public static bool IsDryEnough(float minutes) => minutes >= DryingMinutes && MinutesPerTier > 0;

        [HarmonyPatch(typeof(DryingRack), nameof(DryingRack.OnMinPass))]
        private static class DryOnMinute
        {
            private static void Prefix(DryingRack __instance, out List<(DryingOperation, EQuality)> __state) => __state = Before(__instance);
            private static void Postfix(DryingRack __instance, List<(DryingOperation, EQuality)> __state) => After(__instance, __state);
        }

        [HarmonyPatch(typeof(DryingRack), nameof(DryingRack.OnTimePass))]
        private static class DryOnTimeSkip
        {
            private static void Prefix(DryingRack __instance, out List<(DryingOperation, EQuality)> __state) => __state = Before(__instance);
            private static void Postfix(DryingRack __instance, List<(DryingOperation, EQuality)> __state) => After(__instance, __state);
        }
    }
}
