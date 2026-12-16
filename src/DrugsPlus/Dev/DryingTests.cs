using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DrugsPlus.Growing;
using Il2CppScheduleOne;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using S1API.Building;
using S1API.Items;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// v2: Scored Pods dry on the game's Drying Rack and come off as Dried Pods one quality tier up; a long time skip
    /// (sleeping) works too; a batch left half-dried survives the save.
    /// </summary>
    internal static class DryingTests
    {
        private sealed class Shared
        {
            public string RackGuid { get; set; }
            public float Minutes { get; set; }
        }

        private static string SharedFile(HarnessContext ctx) => Path.Combine(Directory.GetParent(ctx.OutDir)!.FullName, "rack.json");

        public static IEnumerator Run(HarnessContext ctx)
        {
            var rack = Object.FindObjectsOfType<DryingRack>().FirstOrDefault(r => r != null && r.DryingOperations.Count == 0);
            if (rack == null)
            {
                var grid = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
                var origin = grid != null ? StationTests.FindFreeOrigin(grid, 2, 1, new HashSet<(int, int)>()) : null;
                if (origin.HasValue)
                {
                    var placed = BuildManager.CreateGridItem(ItemManager.GetDefinition("dryingrack").CreateInstance(), grid, origin.Value, 0);
                    yield return new WaitForSeconds(1f);
                    rack = placed != null ? placed.GetComponent<DryingRack>() : null;
                }
            }
            if (!ctx.Check("rack.found", rack != null, rack != null ? rack.name : "no drying rack and no room to place one"))
                yield break;

            // 1. The rack takes Scored Pods (natively it only takes weed, coca leaves and shrooms).
            var hung = new DryingOperation[1];
            yield return Hang(rack, 5, hung);
            var op = hung[0];
            ctx.Check("rack.accepts", op != null, (op != null ? $"hung 5x {op.ItemID}; " : "the rack refused Scored Pods; ") + _lastHang);
            if (op == null)
                yield break;

            // 2. Still Scored Pods just before the rack raises their quality, Dried Pods one tier up right after.
            var tier = DryingRack.DRY_MINS_PER_TIER;
            for (var i = 0; i < 2000 && op.Time < tier - 3; i++)
                rack.OnMinPass();
            var before = op.ItemID;
            var beforeAt = op.Time;
            for (var i = 0; i < 20 && op.ItemID == Ids.ScoredPods; i++)
                rack.OnMinPass();
            ctx.Check("rack.dries", before == Ids.ScoredPods && op.ItemID == Ids.CuredPods && op.GetQuality() == EQuality.Premium,
                $"{before} at {beforeAt:0} min, {op.ItemID} after the tier ({op.GetQuality()}, was Standard)");
            yield return new WaitForSeconds(0.5f);
            yield return Frame(ctx, rack, "24_rack_dried");

            // 3. Taking them down gives Dried Pods.
            var index = IndexOf(rack, op);
            rack.TryEndOperation(index, false, op.GetQuality(), Random.Range(1, int.MaxValue));
            yield return new WaitForSeconds(0.5f);
            ctx.Check("rack.output", rack.OutputSlot.ItemInstance?.ID == Ids.CuredPods && rack.OutputSlot.Quantity == 5,
                $"output {rack.OutputSlot.Quantity}x {rack.OutputSlot.ItemInstance?.ID}");
            rack.OutputSlot.ClearStoredInstance(false);

            // 4. Sleeping through the night (one long time skip that also crosses a quality tier).
            yield return Hang(rack, 3, hung);
            var skipped = hung[0];
            if (skipped != null)
            {
                rack.OnTimePass(DryingRack.DRY_MINS_PER_TIER + 60);
                ctx.Check("rack.timeskip", skipped.ItemID == Ids.CuredPods && skipped.GetQuality() > EQuality.Standard,
                    $"{skipped.ItemID}, quality {skipped.GetQuality()}");
                rack.RemoveOperation(IndexOf(rack, skipped));
            }

            // 5. Heavenly pods can't go up a tier: they are dry after the same time, still Heavenly. (At its target
            // quality the rack takes a batch down by itself: they may already be in the output.)
            yield return Hang(rack, 2, hung, EQuality.Heavenly);
            var top = hung[0];
            if (top != null)
            {
                for (var i = 0; i < 2000 && top.ItemID == Ids.ScoredPods && top.Time < tier - 5; i++)
                    rack.OnMinPass();
                var early = top.ItemID;
                for (var i = 0; i < 20 && IndexOf(rack, top) >= 0 && top.Time > 1f; i++)
                    rack.OnMinPass();
                yield return new WaitForSeconds(0.5f);
                var hanging = IndexOf(rack, top) >= 0;
                var output = rack.OutputSlot.ItemInstance?.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>();
                var id = hanging ? top.ItemID : output?.ID;
                var quality = hanging ? top.GetQuality() : output?.Quality;
                ctx.Check("rack.heavenly", early == Ids.ScoredPods && id == Ids.CuredPods && quality == EQuality.Heavenly,
                    $"{early} near the tier, then {id} ({quality}) {(hanging ? "still hanging" : "taken down by the rack")}");
                if (hanging)
                    rack.RemoveOperation(IndexOf(rack, top));
                rack.OutputSlot.ClearStoredInstance(false);
            }

            // 6. A batch half way through drying, saved for stage 2.
            yield return Hang(rack, 4, hung);
            var saved = hung[0];
            if (saved != null)
            {
                for (var i = 0; i < 2000 && saved.Time < tier / 2f; i++)
                    rack.OnMinPass();
                File.WriteAllText(SharedFile(ctx), JsonSerializer.Serialize(new Shared { RackGuid = rack.GUID.ToString(), Minutes = saved.Time }));
                ctx.Check("rack.halfway", saved.ItemID == Ids.ScoredPods, $"{saved.ItemID} at {saved.Time:0} min");
            }
        }

        /// <summary>Stage 2: the half-dried batch is still Scored Pods after the reload and finishes drying.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            if (!File.Exists(SharedFile(ctx)))
                return;
            var shared = JsonSerializer.Deserialize<Shared>(File.ReadAllText(SharedFile(ctx)));
            var rack = Object.FindObjectsOfType<DryingRack>().FirstOrDefault(r => r != null && r.GUID.ToString() == shared.RackGuid);
            var op = rack != null ? Enumerable.Range(0, rack.DryingOperations.Count).Select(i => rack.DryingOperations[i]).FirstOrDefault(o => o.ItemID == Ids.ScoredPods) : null;
            // The rack keeps drying while the game saves, quits and loads, so allow some minutes on top.
            if (!ctx.Check("reload.rack", op != null && op.Time >= shared.Minutes - 1f && op.Time < shared.Minutes + 90f,
                    op != null ? $"{op.Quantity}x {op.ItemID} at {op.Time:0} min (saved at {shared.Minutes:0})" : "no Scored Pods on the rack"))
                return;
            rack.OnTimePass(DryingRack.DRY_MINS_PER_TIER);
            ctx.Check("reload.rack.dries", op.ItemID == Ids.CuredPods, op.ItemID);
        }

        private static string _lastHang = "";

        /// <summary>Puts pods in the rack's input and hangs them (the rack creates the batch a moment later, over the network).</summary>
        private static IEnumerator Hang(DryingRack rack, int quantity, DryingOperation[] result, EQuality quality = EQuality.Standard)
        {
            result[0] = null;
            var pods = Stations.StationSlots.Instance(Ids.ScoredPods, quantity, quality);
            var filter = new ItemFilter_Dryable().DoesItemMatchFilter(pods);
            var dryable = ItemFilter_Dryable.IsItemDryable(pods);
            var hard = rack.InputSlot.DoesItemMatchHardFilters(pods);
            var capacity = rack.InputSlot.GetCapacityForItem(pods, false);
            rack.InputSlot.InsertItem(pods);
            _lastHang = $"filter={filter} dryable={dryable} hardFilters={hard} capacity={capacity} inserted={rack.InputSlot.Quantity}x{rack.InputSlot.ItemInstance?.ID} canStart={rack.CanStartOperation()}";
            if (rack.InputSlot.Quantity != quantity || !rack.CanStartOperation())
            {
                rack.InputSlot.ClearStoredInstance(false);
                yield break;
            }
            var count = rack.DryingOperations.Count;
            rack.StartOperation();
            for (var i = 0; i < 20 && rack.DryingOperations.Count <= count; i++)
                yield return new WaitForSeconds(0.1f);
            result[0] = rack.DryingOperations.Count > count ? rack.DryingOperations[rack.DryingOperations.Count - 1] : null;
        }

        private static int IndexOf(DryingRack rack, DryingOperation op)
        {
            for (var i = 0; i < rack.DryingOperations.Count; i++)
            {
                if (rack.DryingOperations[i].Pointer == op.Pointer)
                    return i;
            }
            return -1;
        }

        private static IEnumerator Frame(HarnessContext ctx, DryingRack rack, string name)
        {
            var view = rack.CameraPositions != null && rack.CameraPositions.Length > 0 ? rack.CameraPositions[0] : null;
            if (view != null)
                yield return ctx.ScreenshotFrom(view.position, view.position + view.forward, name);
            else
                yield return ctx.ScreenshotFrom(rack.transform.position + rack.transform.forward * 1.6f + Vector3.up * 1.5f, rack.transform.position + Vector3.up * 1f, name);
        }
    }
}
