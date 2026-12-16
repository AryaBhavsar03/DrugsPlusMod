using System.Collections.Generic;
using HarmonyLib;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.UI.Stations;
using MelonLoader;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// Scored Pods dry on the game's own Drying Rack. They are dry when the rack raises their quality one tier (12
    /// in-game hours, less with heaters), as weed gains its tiers: at that moment the latex has darkened and the batch
    /// becomes Dried Pods at the new quality. Taken down earlier, they are still Scored Pods. Heavenly pods can't go
    /// up a tier: they are dry after the same time. Everything else is the rack's native behaviour: its slots and UI,
    /// heaters, botanists loading it, saving.
    ///
    /// The rack keeps each hanging batch as a DryingOperation (item ID, quantity, start quality, minutes dried; the
    /// minutes reset when a quality tier is reached). We swap the operation's item ID in the time step that reaches its
    /// tier, just before the rack raises the quality (and, at its target quality, takes the batch down), so the batch
    /// the player or the rack takes down is Dried Pods.
    /// </summary>
    internal static class DryingRackPatches
    {
        /// <summary>Minutes a quality tier takes on the rack (DryingRack.DRY_MINS_PER_TIER, measured: 720).</summary>
        private static int MinutesPerTier => DryingRack.DRY_MINS_PER_TIER;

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


        /// <summary>One time step of a rack: the Scored Pods batches still waiting for their tier, and whether any
        /// batch changed.</summary>
        private sealed class Pass
        {
            public readonly List<Hanging> Waiting = new();
            public bool Changed;
        }

        internal readonly record struct Hanging(DryingOperation Op, EQuality Quality, float Minutes);

        /// <summary>
        /// Before the rack advances time: a Scored Pods batch that reaches its next tier in this step dries now. When
        /// a batch reaches its tier the rack raises its quality and, at its target quality (Heavenly unless set
        /// otherwise), takes it down to the output in the same step; drying first means that is Dried Pods too.
        /// </summary>
        private static Pass Before(DryingRack rack, float minutes)
        {
            var ops = rack?.DryingOperations;
            if (ops == null)
                return null;
            var pass = new Pass();
            var speed = 1f;
            try
            {
                speed = UnityEngine.Mathf.Max(1f, rack.GetDryMultiplier());
            }
            catch
            {
                // keep 1
            }
            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                if (op == null || op.ItemID != Ids.ScoredPods)
                    continue;
                if (op.Time + minutes * speed >= MinutesPerTier - 0.001f) // the step that reaches the tier (a heater makes a minute count up to 1.5)
                {
                    op.ItemID = Ids.CuredPods;
                    pass.Changed = true;
                }
                else
                    pass.Waiting.Add(new Hanging(op, op.StartQuality, op.Time));
            }
            return pass;
        }

        private static void After(DryingRack rack, Pass pass)
        {
            if (pass == null || rack == null)
                return;
            // In case a batch reached its tier sooner than expected (a heater warming up mid-step).
            foreach (var h in pass.Waiting)
            {
                if (h.Op == null || h.Op.ItemID != Ids.ScoredPods || !IsDry(h, h.Op))
                    continue;
                h.Op.ItemID = Ids.CuredPods;
                pass.Changed = true;
                // ...and if the rack already took it down at its target quality, it is in the output as Scored Pods.
                var slot = rack.OutputSlot;
                if (!IsHanging(rack, h.Op) && slot?.ItemInstance != null && slot.ItemInstance.ID == Ids.ScoredPods)
                {
                    var quality = slot.ItemInstance.TryCast<QualityItemInstance>()?.Quality ?? h.Op.StartQuality;
                    slot.SetStoredItem(Stations.StationSlots.Instance(Ids.CuredPods, slot.Quantity, quality), false);
                }
            }
            var dried = pass.Changed;

            // Heavenly batches: the rack raises them past Heavenly (to an unnamed sixth tier) and takes them down. Keep
            // our pods at Heavenly, hanging or in the output.
            var ops = rack.DryingOperations;
            for (var i = 0; ops != null && i < ops.Count; i++)
            {
                var op = ops[i];
                if (op != null && IsPodId(op.ItemID) && op.StartQuality > EQuality.Heavenly)
                {
                    op.StartQuality = EQuality.Heavenly;
                    pass.Changed = true;
                }
            }
            var output = rack.OutputSlot?.ItemInstance?.TryCast<QualityItemInstance>();
            if (output != null && IsPodId(output.ID) && output.Quality > EQuality.Heavenly)
            {
                output.SetQuality(EQuality.Heavenly);
                pass.Changed = true;
            }
            if (!pass.Changed)
                return;

            rack.RefreshHangingVisuals();
            var ui = DryingRackInterface.Instance;
            if (ui != null && ui.IsOpen && ui.Rack != null && ui.Rack.Pointer == rack.Pointer)
                ui.UpdateUI();
            if (dried)
                MelonLogger.Msg("Scored Pods on a drying rack reached their next quality tier: they are Dried Pods now.");
        }

        private static bool IsPodId(string id) => id == Ids.ScoredPods || id == Ids.CuredPods;

        private static bool IsHanging(DryingRack rack, DryingOperation op)
        {
            var ops = rack.DryingOperations;
            for (var i = 0; ops != null && i < ops.Count; i++)
            {
                if (ops[i] != null && ops[i].Pointer == op.Pointer)
                    return true;
            }
            return false;
        }

        /// <summary>A Scored Pods batch is dry once the rack has raised it a tier. Heavenly can't go higher: it is dry
        /// once it has hung for a tier's time (its minutes reach the tier, or roll over).</summary>
        internal static bool IsDry(Hanging before, DryingOperation op) =>
            op.StartQuality > before.Quality ||
            (before.Quality == EQuality.Heavenly && (op.Time >= MinutesPerTier || op.Time < before.Minutes));

        [HarmonyPatch(typeof(DryingRack), nameof(DryingRack.OnMinPass))]
        private static class DryOnMinute
        {
            // One minute per call.
            private static void Prefix(DryingRack __instance, out Pass __state) => __state = Before(__instance, 1f);
            private static void Postfix(DryingRack __instance, Pass __state) => After(__instance, __state);
        }

        [HarmonyPatch(typeof(DryingRack), nameof(DryingRack.OnTimePass))]
        private static class DryOnTimeSkip
        {
            private static void Prefix(DryingRack __instance, int minutes, out Pass __state) => __state = Before(__instance, minutes);
            private static void Postfix(DryingRack __instance, Pass __state) => After(__instance, __state);
        }
    }
}
