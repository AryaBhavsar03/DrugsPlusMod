using System.Collections;
using System.Linq;
using DrugsPlus.Growing;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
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
            }
        }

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
            var harvest = pot.Plant.GetHarvestedProduct(podCount);
            ctx.Check("harvest.product", harvest != null && harvest.ID == Ids.FreshPods && harvest.Quantity == podCount,
                harvest != null ? $"{harvest.Quantity}x {harvest.ID} quality={harvest.TryCast<QualityItemInstance>()?.Quality}" : "null");
        }

        /// <summary>Stage 2: the half-grown poppy must have been restored from the save.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            var pot = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p != null && PoppyPlant.IsPoppy(p.Plant));
            ctx.Check("reload.poppy", pot != null, pot != null ? $"progress {pot.GetGrowthProgressNormalized():0.00}" : "no pot with a poppy");
            if (pot != null)
                ctx.Check("reload.progress", Mathf.Abs(pot.GetGrowthProgressNormalized() - SavedProgress) < 0.05f);
        }

        private static IEnumerator Frame(HarnessContext ctx, Pot pot, string name)
        {
            var target = pot.transform.position + Vector3.up * 0.6f;
            var away = Vector3.ProjectOnPlane(pot.transform.forward, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.forward;
            yield return ctx.ScreenshotFrom(target + away * 1.4f + Vector3.up * 0.5f, target, name);
        }
    }
}
