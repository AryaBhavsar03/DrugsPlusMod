using System;
using DrugsPlus.Content;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// Poppy Seed and the poppy plant. Both are clones of the game's coca seed and coca plant, so planting,
    /// watering, growth, quality, harvesting with trimmers and saving all run through the native pot code.
    /// The clone gets its own growth time, yield, harvest label, visuals and harvest product (Fresh Green Pods).
    /// </summary>
    internal static class PoppyPlant
    {
        // 11 native coca growth stages map onto the 4 poppy model stages (sprout, stalk, flowering, mature).
        private static readonly string[] StageModels =
        {
            "DP_PoppyPlant_Stage1", "DP_PoppyPlant_Stage1", "DP_PoppyPlant_Stage1",
            "DP_PoppyPlant_Stage2", "DP_PoppyPlant_Stage2", "DP_PoppyPlant_Stage2",
            "DP_PoppyPlant_Stage3", "DP_PoppyPlant_Stage3", "DP_PoppyPlant_Stage3",
            "DP_PoppyPlant_Stage4", "DP_PoppyPlant_Stage4",
        };

        private static GameObject _sourceHolder;

        public static SeedDefinition Seed { get; private set; }
        public static Plant PlantPrefab { get; private set; }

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

            // Plant prefab source: a clone of the coca plant kept under an inactive, persistent holder so it never
            // runs its own Awake. Pots instantiate copies of it exactly like the original prefab.
            _sourceHolder = new GameObject("DP_PoppyPlant_SourceHolder");
            _sourceHolder.SetActive(false);
            Object.DontDestroyOnLoad(_sourceHolder);

            var plantObject = Object.Instantiate(cocaSeed.PlantPrefab.gameObject, _sourceHolder.transform);
            plantObject.name = "PoppyPlant";
            PlantPrefab = plantObject.GetComponent<Plant>();
            PlantPrefab.GrowthTime = Config.PlantGrowthHours.Value;
            PlantPrefab.BaseYieldQuantity = Config.PodsPerPlant.Value;
            PlantPrefab.HarvestTarget = "pods";

            var coca = PlantPrefab.TryCast<CocaPlant>();
            if (coca?.Harvestable != null)
                coca.Harvestable.Product = pods;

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

            MelonLogger.Msg($"Registered {Ids.PoppySeed} (poppy plant cloned from coca, {PlantPrefab.GrowthStages.Length} stages, " +
                            $"{(ModAssets.Available ? "custom models" : "placeholder visuals")}).");
        }

        /// <summary>
        /// Uses the DP_PoppyPlant_Stage* models when drugsplus.bundle has them; otherwise tints the coca meshes
        /// poppy-green and adds simple pods and flowers so a poppy is recognisable in testing.
        /// </summary>
        private static void ApplyVisuals(Plant plant)
        {
            var stages = plant.GrowthStages;
            for (var i = 0; i < stages.Length; i++)
            {
                var stage = stages[i];
                var model = ModAssets.Prefab(StageModels[Math.Min(i, StageModels.Length - 1)]);
                if (model != null)
                {
                    foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true))
                        renderer.enabled = false;
                    var visual = Object.Instantiate(model, stage.transform, false);
                    Schedule1Mods.Shared.AssetBundleLoader.FixShaders(visual);
                    continue;
                }

                foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true))
                    renderer.material.SetColor("_BaseColor", new Color(0.36f, 0.55f, 0.3f));

                var progress = (float)i / Math.Max(1, stages.Length - 1);
                if (progress < 0.6f || stage.GrowthSites == null)
                    continue;

                var flowering = progress < 0.9f;
                var material = Placeholder(flowering ? new Color(0.86f, 0.14f, 0.12f) : new Color(0.5f, 0.66f, 0.32f));
                foreach (var site in stage.GrowthSites)
                {
                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(bulb.GetComponent<Collider>());
                    bulb.name = flowering ? "DP_Flower" : "DP_Pod";
                    bulb.transform.SetParent(site, false);
                    // Growth sites are scaled inside the coca prefab; size the bulbs in world units instead.
                    var worldSize = flowering ? new Vector3(0.09f, 0.04f, 0.09f) : new Vector3(0.06f, 0.08f, 0.06f);
                    var parentScale = site.lossyScale;
                    bulb.transform.localScale = new Vector3(
                        worldSize.x / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                        worldSize.y / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)),
                        worldSize.z / Mathf.Max(0.0001f, Mathf.Abs(parentScale.z)));
                    bulb.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
        }

        private static Material Placeholder(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            return material;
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
