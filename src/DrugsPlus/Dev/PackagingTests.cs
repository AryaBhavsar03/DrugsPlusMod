using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Packaging;
using Il2CppScheduleOne.PlayerTasks;
using S1API.Building;
using S1API.Items;
using Schedule1Mods.Shared;
using UnityEngine;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// Percocet at the game's Packaging Station Mk II: DROP tablets into baggies and a jar, as a player does, and every
    /// one must be packed (0.2.3 and earlier: a dropped tablet often lay in the baggie unpacked).
    /// </summary>
    internal static class PackagingTests
    {
        private static PackagingStationMk2 _station;

        /// <summary>Drops one unit of <paramref name="productId"/> into a baggie at the station Run placed.</summary>
        public static IEnumerator PackBaggie(HarnessContext ctx, string productId, string check, string shot)
        {
            if (_station == null)
            {
                ctx.Check(check, false, "no Packaging Station Mk II placed");
                yield break;
            }
            var packed = new int[1];
            yield return Drop(ctx, _station, productId, "baggie", 1, packed, shot);
            ctx.Check(check, packed[0] == 1, $"{packed[0]}/1 dropped {productId} packed into a baggie");
        }

        public static IEnumerator Run(HarnessContext ctx)
        {
            var built = Registry.GetItem("packagingstationmk2")?.TryCast<BuildableItemDefinition>()?.BuiltItem?.GetComponent<GridItem>();
            var (grid, origin) = built != null ? StationTests.FindRoom(built.FootprintX, built.FootprintY) : (null, null);
            if (!ctx.Check("pack.placed", origin != null, origin != null ? $"Packaging Station Mk II at {origin}" : "no room for a Packaging Station Mk II"))
                yield break;
            var go = BuildManager.CreateGridItem(ItemManager.GetDefinition("packagingstationmk2").CreateInstance(), grid, origin.Value, 0);
            yield return new WaitForSeconds(1.5f);
            var station = go != null ? go.GetComponent<PackagingStationMk2>() : null;
            if (!ctx.Check("pack.station", station?.PackagingTool != null))
                yield break;
            _station = station;

            var packed = new int[1];
            var baggies = 0;
            for (var i = 0; i < 3; i++)
            {
                yield return Drop(ctx, station, Ids.Percocet, "baggie", 1, packed, i == 0 ? "35_pack_baggie" : null);
                if (packed[0] >= 1)
                    baggies++;
            }
            ctx.Check("pack.baggie", baggies == 3, $"{baggies}/3 dropped tablets packed into baggies");

            yield return Drop(ctx, station, Ids.Percocet, "jar", 5, packed, "36_pack_jar");
            ctx.Check("pack.jar", packed[0] == 5, $"{packed[0]}/5 dropped tablets packed into the jar");
        }

        /// <summary>Starts the station's task with the product and the packaging, drops <paramref name="units"/> tablets
        /// (DROP) and counts how many the packaging under the nozzle packed.</summary>
        private static IEnumerator Drop(HarnessContext ctx, PackagingStationMk2 station, string productId, string packaging, int units, int[] packed, string shot)
        {
            packed[0] = 0;
            station.ProductSlot.ClearStoredInstance(false);
            station.PackagingSlot.ClearStoredInstance(false);
            station.OutputSlot.ClearStoredInstance(false);
            station.ProductSlot.SetStoredItem(Registry.GetItem(productId).GetDefaultInstance(10), false);
            station.PackagingSlot.SetStoredItem(Registry.GetItem(packaging).GetDefaultInstance(2), false);
            yield return new WaitForSeconds(0.3f);
            try
            {
                station.StartTask();
            }
            catch (Exception e)
            {
                ctx.Check("pack.task", false, e.Message);
                yield break;
            }
            yield return new WaitForSeconds(2f);

            var tool = station.PackagingTool;
            for (var i = 0; i < units; i++)
            {
                tool.DropProduct();
                for (var t = 0f; t < 3f && Packed(tool) <= i; t += 0.1f)
                    yield return new WaitForSeconds(0.1f);
            }
            yield return new WaitForSeconds(0.5f);
            packed[0] = Packed(tool);
            if (shot != null)
                yield return ctx.Screenshot(shot);

            TaskManager.Instance?.CurrentTask?.CancelTask();
            yield return new WaitForSeconds(1.5f);
        }

        private static int Packed(PackagingTool tool)
        {
            var count = 0;
            var packs = tool.PackagingInstances;
            for (var i = 0; packs != null && i < packs.Count; i++)
                count += packs[i]?.Packaging?.PackedProducts?.Count ?? 0;
            return count;
        }
    }
}
