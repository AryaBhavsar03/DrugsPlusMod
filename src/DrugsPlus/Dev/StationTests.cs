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
            public int TableProgress { get; set; }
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

        /// <summary>Stage 1: place the stations, open their screens and run the chain; the Cutting Table keeps contents for stage 2.</summary>
        public static IEnumerator Run(HarnessContext ctx)
        {
            var grid = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
            if (!ctx.Check("grid.found", grid != null, grid != null ? grid.name : "no property grid"))
                yield break;

            var reserved = new HashSet<(int, int)>();
            var placed = new Dictionary<StationKind, StationManager.Runtime>();
            foreach (var (id, kind, w, d) in new[] { (Ids.CuringTable, StationKind.CuringTable, 3, 1), (Ids.Refinery, StationKind.Refinery, 3, 2), (Ids.PillPress, StationKind.PillPress, 2, 1) })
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
                yield return CuttingTable(ctx, table);
            if (placed.TryGetValue(StationKind.Refinery, out var refinery))
                yield return Refinery(ctx, refinery);
            if (placed.TryGetValue(StationKind.PillPress, out var press))
                yield return PillPress(ctx, press);
        }

        /// <summary>
        /// Cutting Table, the way a player uses it: open it, drag pods into the input slot, click pods. Leaves the
        /// table holding pods, a gum and a half-scraped lump, to check after the reload.
        /// </summary>
        private static IEnumerator CuttingTable(HarnessContext ctx, StationManager.Runtime table)
        {
            StationManager.Enter(table);
            yield return new WaitForSeconds(1.2f);
            var controller = StationManager.Controller as CuttingTableController;
            if (!ctx.Check("table.open", controller?.Slots != null, controller != null ? "game-style screen with 2 slots" : "no Cutting Table controller"))
            {
                StationManager.Exit();
                yield break;
            }
            ctx.Check("table.ui", GameObject.Find("DrugsPlusStationInterface") != null, "copied Lab Oven interface present");
            var slots = controller.Slots;
            var state = table.State;
            const int input = CuttingTableController.Input, output = CuttingTableController.Output;

            ctx.Check("table.filter", !slots[input].DoesItemMatchHardFilters(StationSlots.Instance(Ids.ScoredPods, 1, EQuality.Standard)) &&
                                      slots[input].DoesItemMatchHardFilters(StationSlots.Instance(Ids.FreshPods, 1, EQuality.Standard)),
                "input takes Fresh/Dried Pods only (Scored Pods go on the drying rack)");

            // BEGIN, then lance three fresh pods: the screen and hotbar are hidden meanwhile.
            slots[input].SetStoredItem(StationSlots.Instance(Ids.FreshPods, 6, EQuality.Standard), false);
            yield return new WaitForSeconds(0.8f);
            yield return ctx.Screenshot("20_table_fresh");
            ctx.Check("table.begin", controller.Begin() && controller.InTask && !ScreenShown(), "BEGIN hides the screen");
            yield return new WaitForSeconds(0.5f);
            yield return ctx.Screenshot("20a_table_task");
            for (var i = 0; i < 3; i++)
            {
                controller.Work();
                if (i == 0)
                {
                    yield return new WaitForSeconds(0.35f);
                    yield return ctx.Screenshot("20b_table_lancing");
                }
                yield return WaitIdle(controller);
            }
            ctx.Check("table.lance", slots.Quantity(input) == 3 && slots.Id(output) == Ids.ScoredPods && slots.Quantity(output) == 3,
                $"input {slots.Quantity(input)}x {slots.Id(input)}, output {slots.Quantity(output)}x {slots.Id(output)}");
            yield return ctx.Screenshot("21_table_lanced");
            ctx.Check("table.tools", ToolsAtRest(table), ToolsDetail(table));
            controller.CancelTask();
            yield return new WaitForSeconds(0.3f);
            ctx.Check("table.esc", !controller.InTask && ScreenShown(), "Esc ends the task and the screen is back");

            // Scrape five dried pods: four make one gum, the fifth starts the next lump.
            slots[output].ClearStoredInstance(false);
            slots[input].ClearStoredInstance(false);
            slots[input].SetStoredItem(StationSlots.Instance(Ids.CuredPods, 6, EQuality.Premium), false);
            yield return new WaitForSeconds(0.8f);
            controller.Begin();
            for (var i = 0; i < 5; i++)
            {
                controller.Work();
                if (i == 1)
                {
                    yield return new WaitForSeconds(0.45f);
                    yield return ctx.Screenshot("22b_table_scraping");
                }
                yield return WaitIdle(controller);
            }
            ctx.Check("table.scrape", slots.Id(output) == Ids.RawOpiumGum && slots.Quantity(output) == 1 && slots.Quality(output) == EQuality.Premium &&
                                      state.Progress == 1 && slots.Quantity(input) == 1,
                $"output {slots.Quantity(output)}x {slots.Id(output)} ({slots.Quality(output)}), lump {state.Progress}/{Config.CuredPodsPerGum.Value}, input {slots.Quantity(input)}");
            yield return ctx.Screenshot("22_table_scraped");
            controller.CancelTask();
            yield return new WaitForSeconds(0.3f);

            // Fresh pods can't be lanced into an output full of gum.
            slots[input].ClearStoredInstance(false);
            slots[input].SetStoredItem(StationSlots.Instance(Ids.FreshPods, 2, EQuality.Standard), false);
            yield return new WaitForSeconds(0.3f);
            ctx.Check("table.blocked", controller.Problem()?.StartsWith("Take the") == true && !controller.Begin() && !controller.Work(), controller.Problem() ?? "no problem reported");
            yield return ctx.Screenshot("22c_table_screen");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);

            ctx.Check("table.saved", state.Slot(input).Id == Ids.FreshPods && state.Slot(input).Quantity == 2 && state.Slot(output).Id == Ids.RawOpiumGum,
                $"input {state.Slot(input).Quantity}x {state.Slot(input).Id}, output {state.Slot(output).Quantity}x {state.Slot(output).Id}, lump {state.Progress}");
            ctx.Check("table.visible", StationModels.Find(table.Root.transform, "DP_TrayContents")?.childCount >= 3, "pods, gum and lump shown on the trays");
            File.WriteAllText(SharedFile(ctx), JsonSerializer.Serialize(new Shared { TableGuid = table.Guid, TableProgress = state.Progress, TableCount = state.Slot(input).Quantity }));
            var buildable = table.Root.GetComponent<BuildableItem>();
            ctx.Check("table.nopickup", buildable != null && !buildable.CanBeDestroyed(out var reason), "a station with contents can't be picked up");
        }

        private static bool ScreenShown()
        {
            var screen = GameObject.Find("DrugsPlusStationInterface");
            var canvas = screen != null ? screen.GetComponent<Canvas>() : null;
            return canvas != null && canvas.enabled;
        }

        /// <summary>After working, both tools are back in their grooves (a tool left out was the old bug).</summary>
        private static bool ToolsAtRest(StationManager.Runtime table) => ToolOffsets(table).All(d => d < 0.01f);

        private static string ToolsDetail(StationManager.Runtime table) =>
            string.Join(", ", ToolOffsets(table).Select(d => $"{d * 100f:0.0} cm from rest")) + $" (lance/scraper apart {ToolGap(table) * 100f:0.0} cm)";

        private static IEnumerable<float> ToolOffsets(StationManager.Runtime table)
        {
            var prefab = Content.ModAssets.Prefab("DP_CuttingTable");
            foreach (var name in new[] { "Tool_Lance", "Tool_Scraper" })
            {
                var tool = StationModels.Find(table.Root.transform, name);
                var rest = prefab != null ? StationModels.Find(prefab.transform, name) : null;
                yield return tool != null && rest != null ? Vector3.Distance(tool.localPosition, rest.localPosition) : 1f;
            }
        }

        private static float ToolGap(StationManager.Runtime table)
        {
            var a = StationModels.Find(table.Root.transform, "Tool_Lance");
            var b = StationModels.Find(table.Root.transform, "Tool_Scraper");
            return a != null && b != null ? Vector3.Distance(a.position, b.position) : 0f;
        }

        private static IEnumerator WaitIdle(CuttingTableController controller)
        {
            for (var t = 0f; t < 5f && controller.Busy; t += 0.1f)
                yield return new WaitForSeconds(0.1f);
            yield return new WaitForSeconds(0.1f);
        }
        /// <summary>Refinery, as a player uses it: load the slots, BEGIN, the bench steps (gum, acid, gasoline, knob), cook.</summary>
        private static IEnumerator Refinery(HarnessContext ctx, StationManager.Runtime refinery)
        {
            StationManager.Enter(refinery);
            yield return new WaitForSeconds(1.2f);
            var controller = StationManager.Controller as RefineryController;
            if (!ctx.Check("refinery.open", controller?.Slots != null, "game-style screen with 4 slots"))
            {
                StationManager.Exit();
                yield break;
            }
            var slots = controller.Slots;
            var state = refinery.State;
            slots[RefineryLogic.Gum].SetStoredItem(StationSlots.Instance(Ids.RawOpiumGum, RefineryLogic.GumPerBatch, EQuality.Premium), false);
            slots[RefineryLogic.Acid].SetStoredItem(StationSlots.Instance(Ids.Game.Acid, 1, EQuality.Standard), false);
            slots[RefineryLogic.Fuel].SetStoredItem(StationSlots.Instance(Ids.Game.Gasoline, 1, EQuality.Standard), false);
            yield return new WaitForSeconds(0.8f);
            ctx.Check("refinery.loaded", RefineryLogic.Loaded(slots) && RefineryLogic.Problem(slots, state) == null, "gum, acid and gasoline in their slots");
            yield return ctx.Screenshot("25_refinery_loaded");

            // BEGIN (the screen goes away), then each bench step as the player would do it (the knob held perfectly).
            controller.DebugStep();
            ctx.Check("refinery.task", controller.InTask && !ScreenShown(), "BEGIN hides the screen");
            var shots = new[] { "26_refinery_gum", "27_refinery_acid", "28_refinery_fuel", "29_refinery_knob" };
            for (var step = 0; step < 4; step++)
            {
                yield return new WaitForSeconds(0.3f);
                controller.DebugStep();
                if (step == 1 || step == 2)
                {
                    // Acid and gasoline are held to pour: lifted, tipped, then a stream (and the pot fills).
                    for (var t = 0f; t < 4f && controller.DebugPourProgress < 0.45f; t += 0.05f)
                        yield return new WaitForSeconds(0.05f);
                    var streaming = controller.DebugStreaming;
                    var progress = controller.DebugPourProgress;
                    yield return ctx.Screenshot(shots[step]);
                    ctx.Check(step == 1 ? "refinery.pour.acid" : "refinery.pour.fuel", streaming && progress > 0.3f,
                        $"stream {(streaming ? "running" : "off")}, poured {progress:P0}");
                }
                else
                {
                    yield return new WaitForSeconds(step == 3 ? 3f : 0.6f);
                    yield return ctx.Screenshot(shots[step]);
                }
                for (var t = 0f; t < 8f && controller.Busy; t += 0.1f)
                    yield return new WaitForSeconds(0.1f);
            }
            ctx.Check("refinery.screen", !controller.InTask && ScreenShown(), "the screen is back once it cooks");
            ctx.Check("refinery.start", state.Stage == RefineryStage.Cooking && slots.Quantity(RefineryLogic.Gum) == 0 && slots.Quantity(RefineryLogic.Acid) == 0 &&
                                        slots.Quantity(RefineryLogic.Fuel) == 0 && state.Count == Config.RefineryPowderPerBatch.Value,
                $"{state.Stage}, {state.Count} Base Powder coming (temperature {state.Score:P0})");
            yield return new WaitForSeconds(0.5f);
            yield return ctx.Screenshot("30_refinery_cooking");

            state.FinishAt = GameClock.Now; // fast-forward
            yield return new WaitForSeconds(0.5f);
            ctx.Check("refinery.collect", slots.Id(RefineryLogic.Output) == Ids.BasePowder && slots.Quantity(RefineryLogic.Output) == Config.RefineryPowderPerBatch.Value &&
                                          slots.Quality(RefineryLogic.Output) == EQuality.Premium && state.Stage == RefineryStage.Empty,
                $"output {slots.Quantity(RefineryLogic.Output)}x {slots.Id(RefineryLogic.Output)} ({slots.Quality(RefineryLogic.Output)})");
            yield return ctx.Screenshot("31_refinery_done");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Pill Press: load, BEGIN, pull the lever twice (the task ends when the powder runs out).</summary>
        private static IEnumerator PillPress(HarnessContext ctx, StationManager.Runtime press)
        {
            StationManager.Enter(press);
            yield return new WaitForSeconds(1.2f);
            var controller = StationManager.Controller as PillPressController;
            if (!ctx.Check("press.open", controller?.Slots != null, "game-style screen with 3 slots"))
            {
                StationManager.Exit();
                yield break;
            }
            var slots = controller.Slots;
            var state = press.State;
            slots[PillPressLogic.Powder].SetStoredItem(StationSlots.Instance(Ids.BasePowder, 2, EQuality.Premium), false);
            slots[PillPressLogic.Filler].SetStoredItem(StationSlots.Instance(Ids.Game.Paracetamol, 2, EQuality.Standard), false);
            yield return new WaitForSeconds(0.8f);
            yield return ctx.Screenshot("32_press_loaded");
            ctx.Check("press.begin", controller.Begin() && controller.InTask && !ScreenShown(), "BEGIN hides the screen");

            var before = Registry.GetItem(Ids.Percocet) != null;
            MelonLoader.MelonCoroutines.Start(controller.DebugPull());
            yield return new WaitForSeconds(0.5f);
            yield return ctx.Screenshot("33_press_pressing");
            yield return new WaitForSeconds(1.5f);
            yield return controller.DebugPull();
            yield return new WaitForSeconds(0.5f);
            var pills = slots.Quantity(PillPressLogic.Output);
            ctx.Check("press.pills", before && slots.Id(PillPressLogic.Output) == Ids.Percocet && pills == 2 * PillPressLogic.Pills &&
                                     slots.Quantity(PillPressLogic.Powder) == 0 && slots.Quality(PillPressLogic.Output) == EQuality.Premium,
                $"{pills}x {slots.Id(PillPressLogic.Output)} ({slots.Quality(PillPressLogic.Output)})");
            ctx.Check("press.discovered", NativeProductManager.DiscoveredProducts.ToArray().Any(p => p != null && p.ID == Ids.Percocet));
            yield return new WaitForSeconds(0.6f);
            ctx.Check("press.taskend", !controller.InTask && ScreenShown(), "out of powder: the screen is back");
            yield return ctx.Screenshot("34_press_done");
            StationManager.Exit();
            yield return new WaitForSeconds(0.5f);
        }
        /// <summary>Stage 2: the stations and the Cutting Table's contents (slots, half-made gum, tray visuals) must be restored.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            var kinds = StationManager.Placed.Values.Select(r => r.Kind).ToList();
            ctx.Check("reload.stations", kinds.Contains(StationKind.CuringTable) && kinds.Contains(StationKind.Refinery) && kinds.Contains(StationKind.PillPress),
                string.Join(", ", kinds));

            if (!File.Exists(SharedFile(ctx)))
                return;
            var shared = JsonSerializer.Deserialize<Shared>(File.ReadAllText(SharedFile(ctx)));
            var state = DrugsPlusStationSave.Stations.TryGetValue(shared.TableGuid, out var s) ? s : null;
            ctx.Check("reload.table", state != null && state.Progress == shared.TableProgress && state.Slot(CuttingTableController.Input).Quantity == shared.TableCount &&
                                      state.Slot(CuttingTableController.Output).Id == Ids.RawOpiumGum,
                state != null ? $"input {state.Slot(0).Quantity}x {state.Slot(0).Id}, output {state.Slot(1).Quantity}x {state.Slot(1).Id}, lump {state.Progress}" : "no saved state");
            var table = StationManager.Placed.Values.FirstOrDefault(r => r.Guid == shared.TableGuid);
            ctx.Check("reload.table.visible", table != null && StationModels.Find(table.Root.transform, "DP_TrayContents")?.childCount >= 3, "tray contents rebuilt after loading");
        }
        /// <summary>A free w x d block (with a one-tile margin) on the grid, not overlapping earlier picks.</summary>
        internal static Vector2? FindFreeOrigin(Il2CppScheduleOne.Tiles.Grid grid, int w, int d, HashSet<(int, int)> reserved)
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

        /// <summary>
        /// Room for a game buildable: on the grid with the pots first, then on any other grid of the same property
        /// (the full self-test fills the first one).
        /// </summary>
        internal static (Il2CppScheduleOne.Tiles.Grid Grid, Vector2? Origin) FindRoom(int w, int d)
        {
            var home = Object.FindObjectsOfType<Il2CppScheduleOne.ObjectScripts.Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
            if (home == null)
                return (null, null);
            var grids = new[] { home }.Concat(Object.FindObjectsOfType<Il2CppScheduleOne.Tiles.Grid>()
                .Where(g => g != null && g != home && g.ParentProperty == home.ParentProperty));
            foreach (var grid in grids)
            {
                var origin = FindFreeOrigin(grid, w, d, new HashSet<(int, int)>());
                if (origin != null)
                    return (grid, origin);
            }
            return (home, null);
        }
    }
}
