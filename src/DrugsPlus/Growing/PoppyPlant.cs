using System;
using System.Linq;
using DrugsPlus.Content;
using DrugsPlus.Stations;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// Poppy Seed and the poppy plant. Both are clones of the game's coca seed and coca plant, so planting, watering,
    /// growth, quality, additives, harvesting with trimmers and saving all run through the native pot code.
    ///
    /// Harvesting is the game's own: the final growth stage has 16 growth sites (DP_PoppyPlant_Final) and the game hangs
    /// one harvestable on BaseYield x YieldMultiplier of them, so the plant shows exactly what it will give: 8 pods,
    /// 12 with PGR. Each harvestable is a whole stalk with its pod (DP_PodHarvestable) that trimmers snip like a weed
    /// branch, and it gives one Fresh Green Pod.
    /// </summary>
    internal static class PoppyPlant
    {
        // The coca plant's 11 growth stages, shown with the poppy models: sprout, young plant with buds, flowering,
        // pods forming, and the final stage that carries the harvestable pods.
        private static readonly string[] StageModels =
        {
            "DP_PoppyPlant_Stage1", "DP_PoppyPlant_Stage1",
            "DP_PoppyPlant_Stage2", "DP_PoppyPlant_Stage2", "DP_PoppyPlant_Stage2",
            "DP_PoppyPlant_Stage3", "DP_PoppyPlant_Stage3", "DP_PoppyPlant_Stage3",
            "DP_PoppyPlant_Stage4", "DP_PoppyPlant_Stage4",
            "DP_PoppyPlant_Final",
        };

        private const string SitePrefix = "Anchor_Pod_";

        private static GameObject _sourceHolder;

        public static SeedDefinition Seed { get; private set; }
        public static Plant PlantPrefab { get; private set; }
        public static PlantHarvestable PodHarvestable { get; private set; }

        public static bool IsPoppy(Plant plant) =>
            plant != null && plant.SeedDefinition != null && plant.SeedDefinition.ID == Ids.PoppySeed;

        /// <summary>Called on every GameLifecycle.OnPreLoad (after Items.Register).</summary>
        public static void Register()
        {
            if (Seed == null)
                Create();

            // The registry forgets runtime items when returning to the menu; put the seed back if needed.
            if (!Registry.ItemExists(Ids.PoppySeed))
                Registry.Instance.AddToRegistry(Seed);
        }

        private static void Create()
        {
            var cocaSeed = Registry.GetItem(Ids.Game.CocaSeed)?.TryCast<SeedDefinition>()
                ?? throw new InvalidOperationException("Native coca seed definition is unavailable.");
            var pods = Registry.GetItem(Ids.FreshPods)?.TryCast<StorableItemDefinition>()
                ?? throw new InvalidOperationException("Fresh Green Pods must be registered before the poppy plant.");

            // Sources live under an inactive, persistent holder so they never run their own Awake. Pots instantiate
            // copies of the plant exactly like the original prefab.
            _sourceHolder = new GameObject("DP_PoppyPlant_SourceHolder");
            _sourceHolder.SetActive(false);
            Object.DontDestroyOnLoad(_sourceHolder);

            var plantObject = Object.Instantiate(cocaSeed.PlantPrefab.gameObject, _sourceHolder.transform);
            plantObject.name = "PoppyPlant";
            PlantPrefab = plantObject.GetComponent<Plant>();
            PlantPrefab.GrowthTime = Config.PlantGrowthHours.Value;
            PlantPrefab.BaseYieldQuantity = Config.PodsPerPlant.Value;
            PlantPrefab.HarvestTarget = "pods";

            // The coca plant's harvestable is a shared prefab asset: clone it, never edit it (editing it would make
            // the game's own coca plants drop pods).
            var coca = PlantPrefab.TryCast<CocaPlant>()
                ?? throw new InvalidOperationException("The coca plant prefab is not a CocaPlant.");
            PodHarvestable = CreatePodHarvestable(coca.Harvestable, pods);
            coca.Harvestable = PodHarvestable;

            ApplyVisuals(PlantPrefab);

            // Seed: a clone of the coca seed definition (keeps the planting equippable and functional seed).
            Seed = Object.Instantiate(cocaSeed);
            Seed.name = "PoppySeed";
            Seed.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            Seed.ID = Ids.PoppySeed;
            Seed.Name = "Poppy Seed";
            Seed.Description = "Seeds for 'ornamental' poppies. Plant in a pot; harvest the pods.";
            Seed.BasePurchasePrice = Config.PoppySeedPrice.Value;
            Seed.PlantPrefab = PlantPrefab;
            PlantPrefab.SeedDefinition = Seed;

            // Its own vials (held, stored, planting): POPPY label, poppy-coloured seed, and a held seed that knows it
            // is a Poppy Seed (so planting uses up a Poppy Seed, not a coca seed).
            PoppySeedVisuals.Apply(Seed, cocaSeed);

            MelonLogger.Msg($"Registered {Ids.PoppySeed} (poppy plant cloned from coca, {PlantPrefab.GrowthStages.Length} stages, " +
                            $"{PlantPrefab.FinalGrowthStage?.GrowthSites?.Length} pod sites, " +
                            $"{(ModAssets.Available ? "custom models" : "placeholder visuals")}).");
        }

        /// <summary>A copy of the coca leaf harvestable that gives one Fresh Green Pod and looks like a stalk with a pod.</summary>
        private static PlantHarvestable CreatePodHarvestable(PlantHarvestable source, StorableItemDefinition pods)
        {
            var go = Object.Instantiate(source.gameObject, _sourceHolder.transform);
            go.name = "PoppyPod_Harvestable";
            var harvestable = go.GetComponent<PlantHarvestable>();
            harvestable.Product = pods;
            harvestable.ProductQuantity = 1;

            var model = ModAssets.Prefab("DP_PodHarvestable");
            if (model == null)
                return harvestable; // placeholder: a coca leaf that gives a pod

            // The trimmer task finds harvestables by raycasting their collider's layer; keep the leaf collider's layer.
            var leafCollider = go.GetComponentInChildren<Collider>(true);
            var layer = leafCollider != null ? leafCollider.gameObject.layer : go.layer;
            for (var i = go.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

            var visual = Object.Instantiate(model, go.transform, false);
            visual.name = "PoppyPod";
            var center = StationModels.Find(visual.transform, "Anchor_PodCenter");
            var click = new GameObject("PodCollider") { layer = layer };
            click.transform.SetParent(go.transform, false);
            click.transform.localPosition = center != null ? go.transform.InverseTransformPoint(center.position) : new Vector3(0f, 0.85f, 0f);
            var box = click.AddComponent<BoxCollider>();
            box.size = new Vector3(0.1f, 0.12f, 0.1f);
            return harvestable;
        }

        /// <summary>
        /// Puts a poppy model under each coca growth stage and hides the coca meshes. The final stage's growth sites
        /// become the model's 16 Anchor_Pod sites. Without the bundle the coca meshes are tinted instead.
        /// </summary>
        private static void ApplyVisuals(Plant plant)
        {
            var stages = plant.GrowthStages;
            for (var i = 0; i < stages.Length; i++)
            {
                var stage = stages[i];
                var model = ModAssets.Prefab(StageModels[Math.Min(i, StageModels.Length - 1)]);
                if (model == null)
                {
                    foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true))
                        renderer.material.SetColor("_BaseColor", new Color(0.36f, 0.55f, 0.3f));
                    continue;
                }

                foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
                var visual = Object.Instantiate(model, stage.transform, false);

                if (i == stages.Length - 1)
                {
                    var sites = visual.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.name.StartsWith(SitePrefix))
                        .OrderBy(t => t.name)
                        .ToArray();
                    if (sites.Length > 0)
                    {
                        // Like the coca prefab, every site carries its harvestable from the start; the game switches
                        // yield-many sites on when the plant is fully grown and the rest stay hidden.
                        foreach (var site in sites)
                        {
                            var pod = Object.Instantiate(PodHarvestable.gameObject, site, false);
                            pod.name = "PoppyPod_Harvestable";
                            pod.transform.localPosition = Vector3.zero;
                            pod.transform.localRotation = Quaternion.identity;
                            pod.transform.localScale = Vector3.one;
                        }
                        stage.GrowthSites = new Il2CppReferenceArray<Transform>(sites);
                    }
                    else
                        MelonLogger.Warning("DP_PoppyPlant_Final has no Anchor_Pod sites; the poppy keeps the coca leaf sites.");
                }
            }
        }

        /// <summary>
        /// The game parents each harvestable to its growth site and re-scales/rotates it for the coca leaf sites. Poppy
        /// sites already carry the stalk's lean and height, so the pod sits on its site unchanged.
        /// </summary>
        internal static void SeatPods(Plant plant)
        {
            if (!IsPoppy(plant) || plant.FinalGrowthStage?.GrowthSites == null)
                return;
            foreach (var site in plant.FinalGrowthStage.GrowthSites)
            {
                if (site == null)
                    continue;
                for (var i = 0; i < site.childCount; i++)
                {
                    var child = site.GetChild(i);
                    if (child.GetComponent<PlantHarvestable>() == null)
                        continue;
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                    child.localScale = Vector3.one;
                }
            }
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.Initialize))]
        private static class SeatPodsOnInitialize
        {
            private static void Postfix(Plant __instance) => SeatPods(__instance);
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthDone))]
        private static class SeatPodsOnGrowthDone
        {
            private static void Postfix(Plant __instance) => SeatPods(__instance);
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.SetHarvestableActive))]
        private static class SeatPodsOnActivate
        {
            private static void Postfix(Plant __instance) => SeatPods(__instance);
        }

        /// <summary>
        /// The coca plant's native harvest may hard-wire coca leaves; for poppies, hand out Fresh Green Pods
        /// with the same quantity and quality instead.
        /// </summary>
        [HarmonyPatch(typeof(CocaPlant), nameof(CocaPlant.GetHarvestedProduct))]
        private static class HarvestPodsPatch
        {
            private static void Postfix(CocaPlant __instance, int quantity, ref ItemInstance __result)
            {
                if (!IsPoppy(__instance) || (__result != null && __result.ID == Ids.FreshPods))
                    return;

                var amount = __result != null ? __result.Quantity : quantity;
                var quality = __result?.TryCast<QualityItemInstance>()?.Quality ?? EQuality.Standard;
                var pods = Registry.GetItem(Ids.FreshPods).GetDefaultInstance(amount).TryCast<QualityItemInstance>();
                if (pods == null)
                    return;
                pods.Quality = quality;
                __result = pods;
            }
        }
    }
}
