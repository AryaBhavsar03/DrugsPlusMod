using System.Collections;
using System.Linq;
using DrugsPlus.Growing;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerScripts;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// Phase 2: plant a Poppy Seed in one of the save's real pots through the native pot API, grow it and harvest it.
    /// </summary>
    internal static class PlantTests
    {
        public const float SavedProgress = 0.5f;

        public static void CheckDefinitions(HarnessContext ctx)
        {
            var seed = Registry.GetItem(Ids.PoppySeed)?.TryCast<SeedDefinition>();
            ctx.Check("seed.registered", seed != null && seed.PlantPrefab != null && seed.PlantPrefab.SeedDefinition == seed,
                seed != null ? $"'{seed.Name}' ${seed.BasePurchasePrice}" : "missing");
            if (seed?.PlantPrefab != null)
            {
                var plant = seed.PlantPrefab;
                ctx.Check("plant.settings",
                    plant.GrowthTime == Config.PlantGrowthHours.Value && plant.BaseYieldQuantity == Config.PodsPerPlant.Value && plant.HarvestTarget == "pods",
                    $"growth={plant.GrowthTime}h yield={plant.BaseYieldQuantity} target='{plant.HarvestTarget}'");
                ctx.Check("plant.sites", plant.FinalGrowthStage?.GrowthSites != null && plant.FinalGrowthStage.GrowthSites.Length >= 12,
                    $"{plant.FinalGrowthStage?.GrowthSites?.Length} pod sites on '{plant.FinalGrowthStage?.name}'");
            }

            // The poppy must use its own harvestable: the game's coca plants keep dropping coca leaves.
            var cocaPlant = Registry.GetItem(Ids.Game.CocaSeed)?.TryCast<SeedDefinition>()?.PlantPrefab?.TryCast<CocaPlant>();
            ctx.Check("coca.untouched", cocaPlant?.Harvestable?.Product?.ID == Ids.Game.CocaLeaf,
                $"coca harvestable gives '{cocaPlant?.Harvestable?.Product?.ID}'");
        }

        /// <summary>
        /// Planting from the hand, as the player does: hold a Poppy Seed, start the game's sowing task on an empty pot,
        /// finish it. The pot must grow a poppy (not coca) and exactly one Poppy Seed must be used up.
        /// </summary>
        public static IEnumerator SowByHand(HarnessContext ctx, Pot exclude)
        {
            var seed = Registry.GetItem(Ids.PoppySeed)?.TryCast<SeedDefinition>();
            var held = seed?.Equippable?.TryCast<Il2CppScheduleOne.Equipping.Equippable_Seed>();
            ctx.Check("seed.held", held != null && held.Seed?.ID == Ids.PoppySeed, $"the held Poppy Seed plants '{held?.Seed?.ID}'");
            var cocaHeld = Registry.GetItem(Ids.Game.CocaSeed)?.TryCast<SeedDefinition>()?.Equippable?.TryCast<Il2CppScheduleOne.Equipping.Equippable_Seed>();
            ctx.Check("coca.held.untouched", cocaHeld?.Seed?.ID == Ids.Game.CocaSeed, $"the held coca seed plants '{cocaHeld?.Seed?.ID}'");

            var pots = Object.FindObjectsOfType<Pot>()
                .Where(p => p != null && p != exclude && p.NPCUserObject == null && (exclude == null || p.OwnerGrid == exclude.OwnerGrid))
                .OrderBy(p => p.potConfiguration?.AssignedBotanist?.SelectedNPC != null ? 1 : 0)
                .ToArray();
            var pot = pots.FirstOrDefault(p => !p.ContainsGrowable());
            if (pot == null && pots.Length > 0)
            {
                // All in use: empty one, as clearing out a pot does in play (test save copy only).
                pot = pots[0];
                pot.OnPlantFullyHarvested();
                yield return new WaitForSeconds(0.5f);
            }
            if (!ctx.Check("sow.pot", pot != null && !pot.ContainsGrowable(), pot != null ? pot.name : "no pot"))
                yield break;
            pot.SetSoilData_Server("soil", pot.SoilCapacity, 3);
            pot.SetMoistureData_Server(pot.MoistureCapacity);

            Il2CppScheduleOne.Console.SubmitCommand($"give {Ids.PoppySeed} 3");
            yield return new WaitForSeconds(0.6f);
            var inventory = Il2CppScheduleOne.PlayerScripts.PlayerInventory.Instance;
            var slot = inventory.hotbarSlots.ToArray().FirstOrDefault(s => s?.ItemInstance?.ID == Ids.PoppySeed);
            if (!ctx.Check("sow.slot", slot != null, "Poppy Seeds in the hotbar"))
                yield break;
            var before = (int)inventory.GetAmountOfItem(Ids.PoppySeed);
            inventory.Equip(slot);
            yield return new WaitForSeconds(0.8f);
            var hand = inventory.Equippable?.TryCast<Il2CppScheduleOne.Equipping.Equippable_Seed>();
            ctx.Check("sow.equipped", hand != null && hand.Seed?.ID == Ids.PoppySeed, $"in hand: '{inventory.Equippable?.name}' plants '{hand?.Seed?.ID}'");
            yield return ctx.Screenshot("12a_seed_in_hand");
            if (hand == null)
                yield break;

            hand.StartSowSeedTask(pot);
            yield return new WaitForSeconds(1.2f);
            var task = Il2CppScheduleOne.PlayerTasks.TaskManager.Instance?.CurrentTask?.TryCast<Il2CppScheduleOne.PlayerTasks.SowSeedTask>();
            ctx.Check("sow.task", task != null && task.definition?.ID == Ids.PoppySeed, $"sowing '{task?.definition?.ID}'");
            yield return ctx.Screenshot("12b_sowing");
            if (task == null)
                yield break;

            task.Success();
            yield return new WaitForSeconds(1.2f);
            var after = (int)inventory.GetAmountOfItem(Ids.PoppySeed);
            ctx.Check("sow.planted", PoppyPlant.IsPoppy(pot.Plant) && after == before - 1,
                $"pot grows '{pot.Plant?.SeedDefinition?.ID}', Poppy Seeds {before} -> {after}");
            slot.Unequip();
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>The harvestable pods the game hung on the plant (one per active growth site).</summary>
        private static int VisiblePods(Pot pot) =>
            pot.Plant?.FinalGrowthStage?.GrowthSites?.Count(site => site != null && site.gameObject.activeSelf &&
                                                                   site.GetComponentInChildren<PlantHarvestable>() != null) ?? 0;

        /// <summary>Stage 1, part 1: plant and half-grow. Returns the pot through <paramref name="potOut"/>.</summary>
        public static IEnumerator PlantHalfGrown(HarnessContext ctx, Pot[] potOut)
        {
            // Prefer an empty pot no employee is assigned to or using, so a botanist can't interfere with the test.
            var empty = Object.FindObjectsOfType<Pot>().Where(p => p != null && !p.ContainsGrowable()).ToArray();
            var pot = empty.FirstOrDefault(p => p.NPCUserObject == null && p.potConfiguration?.AssignedBotanist?.SelectedNPC == null)
                      ?? empty.FirstOrDefault();
            if (!ctx.Check("pot.found", pot != null,
                    pot != null ? $"{pot.name}, botanist={pot.potConfiguration?.AssignedBotanist?.SelectedNPC?.FullName ?? "none"} ({empty.Length} empty)" : "no empty pot in this save"))
                yield break;
            potOut[0] = pot;


            // Make sure it has soil and water, then plant through the server path a player's planting uses.
            pot.SetSoilData_Server("soil", pot.SoilCapacity, 3);
            pot.SetMoistureData_Server(pot.MoistureCapacity);
            yield return new WaitForSeconds(0.5f);
            ctx.Check("pot.accepts", pot.CanAcceptSeed(out var reason), reason ?? "");

            pot.PlantSeed_Server(Ids.PoppySeed, 0f);
            yield return new WaitForSeconds(1f);
            ctx.Check("pot.planted", PoppyPlant.IsPoppy(pot.Plant), pot.Plant != null ? pot.Plant.name : "no plant");
            if (pot.Plant == null)
                yield break;

            pot.SetGrowthProgress_Server(SavedProgress);
            yield return new WaitForSeconds(1f);
            ctx.Check("pot.halfgrown", Mathf.Abs(pot.GetGrowthProgressNormalized() - SavedProgress) < 0.05f, $"{pot.GetGrowthProgressNormalized():0.00}");
            yield return Frame(ctx, pot, "10_poppy_half");
        }

        /// <summary>
        /// Stage 1, part 2 (after the save): finish growing and check what a harvest yields. The trimmer harvest itself
        /// (PlantHarvestable.Harvest) only works from the player's trimmer task, so it stays a manual check.
        /// </summary>
        public static IEnumerator GrowAndHarvest(HarnessContext ctx, Pot pot)
        {
            if (pot == null || pot.Plant == null)
                yield break;

            pot.SetGrowthProgress_Server(0.75f);
            yield return new WaitForSeconds(1f);
            yield return Frame(ctx, pot, "10b_poppy_flowering");

            pot.SetGrowthProgress_Server(1f);
            yield return new WaitForSeconds(1.5f);
            // A botanist assigned to the pot starts harvesting a ready plant at once, which marks the pot "in use".
            // That only happens to ready plants, so it counts as ready too.
            var ready = pot.IsReadyForHarvest(out var reason);
            var employeeHarvesting = !ready && pot.NPCUserObject != null && (reason ?? "").StartsWith("In use");
            ctx.Check("pot.ready", ready || employeeHarvesting, ready ? "ready" : $"{reason} (employee harvesting)");
            yield return Frame(ctx, pot, "11_poppy_mature");

            var coca = pot.Plant.TryCast<CocaPlant>();
            ctx.Check("pot.harvestable", coca?.Harvestable != null && coca.Harvestable.Product != null && coca.Harvestable.Product.ID == Ids.FreshPods,
                coca?.Harvestable?.Product != null ? coca.Harvestable.Product.ID : "none");

            var podCount = Config.PodsPerPlant.Value;
            ctx.Check("pot.pods", pot.Plant.ActiveHarvestables.Count == podCount && VisiblePods(pot) == podCount,
                $"{pot.Plant.ActiveHarvestables.Count} active, {VisiblePods(pot)} pods shown (expected {podCount})");
            var pod = pot.Plant.FinalGrowthStage.GrowthSites.FirstOrDefault(s => s != null && s.gameObject.activeInHierarchy)?.GetComponentInChildren<PlantHarvestable>();
            ctx.Check("pod.harvestable", pod != null && pod.Product?.ID == Ids.FreshPods && pod.ProductQuantity == 1 && pod.GetComponentInChildren<Collider>() != null &&
                                         Mathf.Abs(pod.transform.lossyScale.x - pot.Plant.transform.lossyScale.x) < 0.01f,
                pod != null ? $"'{pod.name}' gives {pod.ProductQuantity}x {pod.Product?.ID}, world scale {pod.transform.lossyScale.x:0.00} (plant {pot.Plant.transform.lossyScale.x:0.00})" : "no pod");

            var harvest = pot.Plant.GetHarvestedProduct(podCount);
            ctx.Check("harvest.product", harvest != null && harvest.ID == Ids.FreshPods && harvest.Quantity == podCount,
                harvest != null ? $"{harvest.Quantity}x {harvest.ID} quality={harvest.TryCast<QualityItemInstance>()?.Quality}" : "null");

            yield return WithPgr(ctx, pot);
        }

        /// <summary>PGR multiplies the yield natively (x1.5): the plant must show the extra pods.</summary>
        private static IEnumerator WithPgr(HarnessContext ctx, Pot used)
        {
            var empty = Object.FindObjectsOfType<Pot>().Where(p => p != null && p != used && !p.ContainsGrowable() && p.NPCUserObject == null).ToArray();
            // Same room as the first pot: pots in other properties may not be rendered at all.
            var pot = empty.FirstOrDefault(p => p.OwnerGrid == used.OwnerGrid && p.potConfiguration?.AssignedBotanist?.SelectedNPC == null)
                      ?? empty.FirstOrDefault(p => p.OwnerGrid == used.OwnerGrid) ?? empty.FirstOrDefault();
            if (!ctx.Check("pgr.pot", pot != null, pot != null ? pot.name : "no second empty pot"))
                yield break;

            pot.SetSoilData_Server("soil", pot.SoilCapacity, 3);
            pot.SetMoistureData_Server(pot.MoistureCapacity);
            yield return new WaitForSeconds(0.3f);
            pot.PlantSeed_Server(Ids.PoppySeed, 0f);
            yield return new WaitForSeconds(1f);
            pot.ApplyAdditive_Server("pgr");
            yield return new WaitForSeconds(0.5f);
            pot.SetGrowthProgress_Server(1f);
            yield return new WaitForSeconds(1.5f);

            var plant = pot.Plant;
            var expected = plant != null ? Mathf.RoundToInt(plant.BaseYieldQuantity * plant.YieldMultiplier) : -1;
            ctx.Check("pgr.pods", plant != null && plant.YieldMultiplier > 1f && plant.ActiveHarvestables.Count == expected && VisiblePods(pot) == expected,
                plant != null ? $"x{plant.YieldMultiplier}: {plant.ActiveHarvestables.Count} active, {VisiblePods(pot)} pods shown (expected {expected})" : "no plant");
            yield return Frame(ctx, pot, "11b_poppy_pgr");
        }

        /// <summary>Stage 2: the half-grown poppy must have been restored from the save.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            // The half-grown one is furthest along (stage 1 also sows a poppy by hand).
            var poppies = Object.FindObjectsOfType<Pot>().Where(p => p != null && PoppyPlant.IsPoppy(p.Plant)).ToArray();
            var pot = poppies.OrderByDescending(p => p.GetGrowthProgressNormalized()).FirstOrDefault();
            ctx.Check("reload.poppy", pot != null, pot != null ? $"{poppies.Length} poppy pots, furthest at {pot.GetGrowthProgressNormalized():0.00}" : "no pot with a poppy");
            if (pot != null)
                // It keeps growing in game time until stage 1 saves (later than it was planted), so allow some growth.
                ctx.Check("reload.progress", pot.GetGrowthProgressNormalized() >= SavedProgress - 0.01f && pot.GetGrowthProgressNormalized() < SavedProgress + 0.25f,
                    $"{pot.GetGrowthProgressNormalized():0.00} (planted at {SavedProgress:0.00})");
        }

        private static IEnumerator Frame(HarnessContext ctx, Pot pot, string name)
        {
            Describe(ctx, pot, name);
            var away = Vector3.ProjectOnPlane(pot.transform.forward, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.forward;

            // Frame the pot and the whole visible plant, however tall this stage is.
            var top = pot.transform.position.y + 0.3f;
            foreach (var r in pot.Plant.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled))
                top = Mathf.Max(top, r.bounds.max.y);
            var height = top - pot.transform.position.y;
            var target = pot.transform.position + Vector3.up * (height * 0.5f);
            var distance = Mathf.Max(1.1f, height * 1.15f);

            // The player or an employee tending the pot would block the view: hide them for the shot only.
            var people = Object.FindObjectsOfType<NPC>().Select(n => n.gameObject)
                .Concat(Player.Local != null ? new[] { Player.Local.gameObject } : new GameObject[0])
                .Where(go => go != null && Vector3.Distance(go.transform.position, pot.transform.position) < 3f);
            var hidden = people.SelectMany(go => go.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled).ToArray();
            foreach (var r in hidden)
                r.enabled = false;
            yield return ctx.ScreenshotFrom(target + away * distance + Vector3.up * (distance * 0.45f), target, name);
            foreach (var r in hidden)
                if (r != null)
                    r.enabled = true;
        }

        /// <summary>Where the visible poppy model sits relative to the pot and its soil (for tuning the models).</summary>
        private static void Describe(HarnessContext ctx, Pot pot, string name)
        {
            var plant = pot.Plant;
            if (plant == null)
                return;
            var potY = pot.transform.position.y;
            var visual = plant.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.StartsWith("DP_Poppy") && t.gameObject.activeInHierarchy);
            var others = pot.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.transform.IsChildOf(plant.transform))
                .Select(r => $"{r.name} top {r.bounds.max.y - potY:0.000}");
            ctx.Info($"{name}.layout",
                (visual != null ? $"{visual.name} at y {visual.position.y - potY:0.000}, scale {visual.lossyScale.x:0.00} (parent local {visual.parent.localScale.x:0.00}, plant {plant.transform.lossyScale.x:0.00})" : "no poppy sprig showing") +
                $"; pot renderers: {string.Join(", ", others)}");

            // Soil surface vs plant container for every pot type in the save (the models' origin should sit on the soil).
            var soil = Object.FindObjectsOfType<Pot>().Where(p => p != null)
                .GroupBy(p => p.name.Split('(')[0].Trim())
                .Select(g => g.First())
                .Select(p => $"{p.name.Split('(')[0].Trim()}: container {Y(p.PlantContainer, p)}, soil max {Y(p._soilMaxTransform, p)}, min {Y(p._soilMinTransform, p)}, full={p.IsFullyFilledWithSoil}");
            ctx.Info($"{name}.soil", string.Join(" | ", soil));
        }

        private static string Y(Transform t, Pot pot) => t != null ? $"{t.position.y - pot.transform.position.y:0.000}" : "-";
    }
}
