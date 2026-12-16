using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DrugsPlus.Stations;
using Il2CppScheduleOne;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Tiles;
using S1API.Building;
using S1API.Items;
using S1API.Shops;
using Schedule1Mods.Shared;
using UnityEngine;
using Console = Il2CppScheduleOne.Console;
using NativeProductManager = Il2CppScheduleOne.Product.ProductManager;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// Phase 3: place the three stations in the test save, open their screens, and run the whole chain
    /// (pods -> gum -> powder -> Percocet) through the station logic with the real inventory.
    /// </summary>
    internal static class StationTests
    {
        private sealed class Shared
        {
            public string TableGuid { get; set; }
            public long TableFinishAt { get; set; }
            public int TableCount { get; set; }
        }

        private static string SharedFile(HarnessContext ctx) => Path.Combine(Directory.GetParent(ctx.OutDir)!.FullName, "stations.json");

        public static void CheckDefinitions(HarnessContext ctx)
        {
            ctx.Check("sounds.loaded", StationSounds.Loaded, "Brick Press slam, Lab Oven button and ding");
            var shop = ShopManager.GetShopByName(Ids.Game.StationShop);
            var suburbia = Map.Instance.GetRegionData(EMapRegion.Suburbia);
            foreach (var (id, price) in new[] { (Ids.CuringTable, Config.CuringTablePrice.Value), (Ids.Refinery, Config.RefineryPrice.Value), (Ids.PillPress, Config.PillPressPrice.Value) })
            {
                var native = Registry.GetItem(id)?.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
                ctx.Check($"station.{id}", native != null && Mathf.Approximately(native.BasePurchasePrice, price),
                    native != null ? $"'{native.Name}' ${native.BasePurchasePrice}" : "missing");
                ctx.Check($"shop.{id}", shop != null && shop.HasItem(id), Ids.Game.StationShop);
                ctx.Check($"rank.{id}", native != null && native.RequiresLevelToPurchase && native.RequiredRank.ToString() == suburbia.RankRequirement.ToString(),
                    native != null ? native.RequiredRank.ToString() : "");
            }
        }

        /// <summary>Stage 1: place, open screens, run the chain, and leave a curing batch for stage 2.</summary>
        public static IEnumerator Run(HarnessContext ctx)
        {
            var grid = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
            if (!ctx.Check("grid.found", grid != null, grid != null ? grid.name : "no property grid"))
                yield break;

            var reserved = new HashSet<(int, int)>();
            var placed = new Dictionary<StationKind, StationManager.Runtime>();
            foreach (var (id, kind, w, d) in new[] { (Ids.CuringTable, StationKind.CuringTable, 4, 2), (Ids.Refinery, StationKind.Refinery, 3, 2), (Ids.PillPress, StationKind.PillPress, 2, 2) })
            {
                var origin = FindFreeOrigin(grid, w, d, reserved);
                if (!ctx.Check($"place.{id}.space", origin.HasValue, origin.HasValue ? $"origin {origin.Value}" : "no free space"))
                    continue;

                var item = ItemManager.GetDefinition(id).CreateInstance();
                var go = BuildManager.CreateGridItem(item, grid, origin.Value, 0);
                yield return new WaitForSeconds(1f);

                var guid = go != null ? go.GetComponent<BuildableItem>()?.GUID.ToString() : null;
                var registeredByEvent = guid != null && StationManager.Placed.ContainsKey(guid);
                ctx.Check($"place.{id}.event", registeredByEvent, "BuildEvents.OnBuildableItemInitialized attached behaviour");
                var runtime = registeredByEvent ? StationManager.Placed[guid] : (go != null ? StationManager.Register(go, kind) : null);
                if (runtime == null)
                    continue;
                placed[kind] = runtime;
                ctx.Check($"place.{id}.prompt", runtime.Prompt != null && StationModels.Find(go.transform, "DP_Interact") != null);
                ctx.Check($"place.{id}.camera", runtime.CameraAnchor != null);
                ModelTests.CheckStationModel(ctx, id, kind, go);
                yield return ModelTests.Frame(ctx, go, $"23_{id}_placed");
            }

            if (placed.TryGetValue(StationKind.CuringTable, out var table))
                yield return CuringTable(ctx, table);
            if (placed.TryGetValue(StationKind.Refinery, out var refinery))
                yield return Refinery(ctx, refinery);
            if (placed.TryGetValue(StationKind.PillPress, out var press))
                yield return PillPress(ctx, press);

            if (table != null)
            {
                // Leave a second batch curing, to check it survives the save.
                Console.SubmitCommand($"give {Ids.FreshPods} 10");
                yield return new WaitForSeconds(0.5f);
                var state = table.State;
                CuringTableLogic.Load(state, table.Guid);
                CuringTableLogic.CompleteLancing(state, table.Guid, 1f);
                ctx.Check("table.curing.saved", state.Stage == TableStage.Curing, CuringTableLogic.Status(state));
                File.WriteAllText(SharedFile(ctx), JsonSerializer.Serialize(new Shared { TableGuid = table.Guid, TableFinishAt = state.FinishAt, TableCount = state.Count }));

                var buildable = table.Root.GetComponent<BuildableItem>();
                ctx.Check("table.nopickup", buildable != null && !buildable.CanBeDestroyed(out var reason), "a station with contents can't be picked up");
            }
        }

        private static IEnumerator CuringTable(HarnessContext ctx, StationManager.Runtime table)
        {
            var state = table.State;
            Console.SubmitCommand($"give {Ids.FreshPods} 10");
            yield return new WaitForSeconds(0.5f);

            ctx.Check("table.load", CuringTableLogic.Load(state, table.Guid) && state.Stage == TableStage.NeedsLancing && state.Count == 10,
                CuringTableLogic.Status(state));

            // Screenshot of the lancing minigame in the station view
            StationManager.Enter(table);
            yield return new WaitForSeconds(0.8f);
            StationManager.DebugStartMinigame(new LanceMinigame(state.Count));
            yield return ctx.Screenshot("20_table_lance");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);

            var now = GameClock.Now;
            CuringTableLogic.CompleteLancing(state, table.Guid, 1f);
            var cureMinutes = state.FinishAt - now;
            ctx.Check("table.curing", state.Stage == TableStage.Curing &&
                                      cureMinutes >= Config.CureMinHours.Value * 60 - 1 && cureMinutes <= Config.CureMaxHours.Value * 60 + 1,
                $"cures in {cureMinutes} min");

            state.FinishAt = GameClock.Now; // fast-forward
            CuringTableLogic.Tick(state);
            ctx.Check("table.cured", state.Stage == TableStage.NeedsScraping);

            var gumBefore = InventoryOps.Count(Ids.RawOpiumGum);
            var expected = CuringTableLogic.GumFor(10, 1f);
            var gum = CuringTableLogic.CompleteScraping(state, 1f);
            var gumAfter = InventoryOps.Count(Ids.RawOpiumGum);
            ctx.Check("table.scrape", gum == expected && gumAfter - gumBefore == expected && state.Stage == TableStage.Empty,
                $"{gum} gum from 10 pods at 100% precision ({gumBefore} -> {gumAfter})");
        }

        private static IEnumerator Refinery(HarnessContext ctx, StationManager.Runtime refinery)
        {
            var state = refinery.State;
            Console.SubmitCommand($"give {Ids.RawOpiumGum} {Config.RefineryGumPerBatch.Value}");
            Console.SubmitCommand($"give {Ids.Game.Acid} 1");
            Console.SubmitCommand($"give {Ids.Game.Gasoline} 1");
            yield return new WaitForSeconds(0.5f);
            ctx.Check("refinery.ready", RefineryLogic.Missing() == null, RefineryLogic.Missing() ?? "all inputs present");

            StationManager.Enter(refinery);
            yield return new WaitForSeconds(0.8f);
            StationManager.DebugStartMinigame(new TemperatureMinigame());
            yield return new WaitForSeconds(0.5f);
            yield return ctx.Screenshot("21_refinery_temperature");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);

            var acidBefore = InventoryOps.Count(Ids.Game.Acid);
            ctx.Check("refinery.start", RefineryLogic.Start(state, 1f) && state.Stage == RefineryStage.Cooking &&
                                        InventoryOps.Count(Ids.Game.Acid) == acidBefore - 1, RefineryLogic.Status(state));
            state.FinishAt = GameClock.Now; // fast-forward
            RefineryLogic.Tick(state);
            var powderBefore = InventoryOps.Count(Ids.BasePowder);
            var collected = RefineryLogic.Collect(state);
            ctx.Check("refinery.collect", collected == Config.RefineryPowderPerBatch.Value &&
                                          InventoryOps.Count(Ids.BasePowder) - powderBefore == collected, $"{collected} Base Powder");
        }

        private static IEnumerator PillPress(HarnessContext ctx, StationManager.Runtime press)
        {
            var state = press.State;
            Console.SubmitCommand($"give {Ids.Game.Paracetamol} 2");
            yield return new WaitForSeconds(0.5f);

            // Pick a non-default stamp die and dye so the screenshot shows them on the preview pill.
            PressCosmetics.NextDie(state);
            PressCosmetics.NextDye(state);
            ctx.Check("press.cosmetics", PressCosmetics.DieName(state) == "DP" && PressCosmetics.Dye(state).Name == "Pale blue",
                $"{PressCosmetics.DieName(state)} / {PressCosmetics.Dye(state).Name}");

            StationManager.Enter(press);
            yield return new WaitForSeconds(0.8f);
            StationManager.DebugStartMinigame(new LeverMinigame(() => true, () => { },
                () => (PressCosmetics.StampText(state), PressCosmetics.Dye(state).Color)));
            yield return ctx.Screenshot("22_press_lever");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);

            var before = InventoryOps.Count(Ids.Percocet);
            var pills = PillPressLogic.Press(state) + PillPressLogic.Press(state);
            var after = InventoryOps.Count(Ids.Percocet);
            ctx.Check("press.pills", pills == 2 * Config.PillsPerPowder.Value && after - before == pills, $"{pills} Percocet ({before} -> {after})");
            ctx.Check("press.discovered", NativeProductManager.DiscoveredProducts.ToArray().Any(p => p != null && p.ID == Ids.Percocet));
        }

        /// <summary>Stage 2: stations and the curing batch must be restored.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            var kinds = StationManager.Placed.Values.Select(r => r.Kind).ToList();
            ctx.Check("reload.stations", kinds.Contains(StationKind.CuringTable) && kinds.Contains(StationKind.Refinery) && kinds.Contains(StationKind.PillPress),
                string.Join(", ", kinds));

            if (!File.Exists(SharedFile(ctx)))
                return;
            var shared = JsonSerializer.Deserialize<Shared>(File.ReadAllText(SharedFile(ctx)));
            var state = DrugsPlusStationSave.Stations.TryGetValue(shared.TableGuid, out var s) ? s : null;
            ctx.Check("reload.table", state != null && state.Stage == TableStage.Curing && state.FinishAt == shared.TableFinishAt && state.Count == shared.TableCount,
                state != null ? $"{state.Stage}, {state.Count} pods, finishes at {state.FinishAt} (saved {shared.TableFinishAt})" : "no saved state");
        }

        /// <summary>A free w x d block (with a one-tile margin) on the grid, not overlapping earlier picks.</summary>
        private static Vector2? FindFreeOrigin(Il2CppScheduleOne.Tiles.Grid grid, int w, int d, HashSet<(int, int)> reserved)
        {
            var free = new HashSet<(int, int)>();
            foreach (var pair in grid.CoordinateTilePairs)
            {
                if (pair.coord != null && pair.tile != null && pair.tile.BuildableOccupants.Count == 0)
                    free.Add((pair.coord.x, pair.coord.y));
            }

            foreach (var (x, y) in free.OrderBy(c => c.Item1).ThenBy(c => c.Item2))
            {
                var ok = true;
                for (var dx = -1; dx <= w && ok; dx++)
                    for (var dy = -1; dy <= d && ok; dy++)
                        ok = free.Contains((x + dx, y + dy)) && !reserved.Contains((x + dx, y + dy));
                if (!ok)
                    continue;

                for (var dx = -1; dx <= w; dx++)
                    for (var dy = -1; dy <= d; dy++)
                        reserved.Add((x + dx, y + dy));
                return new Vector2(x, y);
            }
            return null;
        }
    }
}
