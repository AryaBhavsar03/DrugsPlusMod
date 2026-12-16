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
    /// growth, quality, additives, harvesting with trimmers and saving all run through the native pot code; and the
    /// plant looks like the game's own plant because it is one: the coca plant, recoloured into a poppy, flowering and
    /// setting pods at its branch tips (see ApplyVisuals).
    ///
    /// Harvesting is the game's own: the ripe stage has 16 growth sites and the game hangs one harvestable on
    /// BaseYield x YieldMultiplier of them, so the plant shows exactly what it will give: 8 pods, 12 with PGR. Each
    /// harvestable is a pod on its stalk (DP_PodHarvestable) that trimmers snip like a coca leaf, and it gives one
    /// Fresh Green Pod.
    /// </summary>
    internal static class PoppyPlant
    {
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

        // What each of the coca plant's 11 growth stages carries at its branch tips: (buds, flowers, young pods). The
        // last stage carries the ripe pods on its growth sites instead.
        private static readonly (int Buds, int Flowers, int Pods)[] Blooms =
        {
            (0, 0, 0), (0, 0, 0), (0, 0, 0),
            (1, 0, 0), (2, 0, 0),
            (2, 1, 0), (2, 1, 0), (1, 2, 0),
            (0, 1, 2), (0, 0, 3),
            (0, 0, 0),
        };

        /// <summary>Ripe pods go on the highest of the coca plant's 20 growth sites: 8 shown, 12 with PGR.</summary>
        private const int PodSites = 16;

        // Poppy colours over the coca plant's own: green (not woody) stems, and its leaf texture tinted from coca's
        // olive (sRGB 73, 96, 48 on average) to a poppy's cooler grey-green (about 82, 108, 88).
        private static readonly Color StemColour = new(0.37f, 0.48f, 0.29f);
        private static readonly Color LeafTint = new(1.115f, 1.12f, 1.72f);

        /// <summary>
        /// Turns the coca plant into a poppy, keeping the game's own plant: every growth stage keeps the coca plant's
        /// stems and textured leaves, recoloured; nodding buds, red flowers and young pods (DP_PoppyBud,
        /// DP_PoppyFlower, DP_PoppyPodYoung) open at the branch tips as it grows. On the ripe stage the coca leaf
        /// harvestables and red berries go, and each of its 16 highest growth sites carries a pod (DP_PodHarvestable).
        /// Without the bundle it is only recoloured.
        /// </summary>
        private static void ApplyVisuals(Plant plant)
        {
            var stages = plant.GrowthStages;
            var recoloured = new System.Collections.Generic.Dictionary<IntPtr, Material>();
            foreach (var stage in stages)
                Recolour(stage.transform, recoloured);
            if (!ModAssets.Available || stages.Length < 2)
                return;

            var bud = ModAssets.Prefab("DP_PoppyBud");
            var flower = ModAssets.Prefab("DP_PoppyFlower");
            var young = ModAssets.Prefab("DP_PoppyPodYoung");
            for (var i = 0; i < stages.Length - 1; i++)
            {
                var (buds, flowers, pods) = Blooms[Math.Min(i, Blooms.Length - 1)];
                var tips = Tips(stages[i].transform, buds + flowers + pods);
                var rng = new System.Random(31 + i);
                var k = 0;
                // Flowers on the highest tips, then buds, then young pods.
                foreach (var (prefab, count) in new[] { (flower, flowers), (bud, buds), (young, pods) })
                {
                    for (var n = 0; n < count && k < tips.Count; n++, k++)
                        Sprig(prefab, stages[i].transform, tips[k], rng);
                }
            }

            var ripe = stages[stages.Length - 1];
            var allSites = ripe.GrowthSites?.Where(s => s != null).ToArray() ?? Array.Empty<Transform>();
            foreach (var site in allSites)
            {
                // The coca leaves pre-placed on its sites.
                for (var c = site.childCount - 1; c >= 0; c--)
                {
                    if (site.GetChild(c).GetComponent<PlantHarvestable>() != null)
                        Object.DestroyImmediate(site.GetChild(c).gameObject);
                }
            }
            var sites = allSites
                .OrderByDescending(s => ripe.transform.InverseTransformPoint(s.position).y)
                .Take(PodSites)
                .ToArray();
            // Like the coca prefab, every site carries its harvestable from the start; the game switches yield-many of
            // them on when the plant is fully grown and the rest stay hidden.
            foreach (var site in sites)
            {
                var pod = Object.Instantiate(PodHarvestable.gameObject, site, false);
                pod.name = "PoppyPod_Harvestable";
                Seat(pod.transform, site, plant.transform);
            }
            ripe.GrowthSites = new Il2CppReferenceArray<Transform>(sites);
        }

        /// <summary>Gives every coca stem and leaf material its poppy-coloured copy (one copy per material) and hides the
        /// ripe coca plant's red berries.</summary>
        private static void Recolour(Transform stage, System.Collections.Generic.Dictionary<IntPtr, Material> done)
        {
            foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.ToLowerInvariant().Contains("berr") ||
                    renderer.sharedMaterials.Any(m => m != null && m.name.ToLowerInvariant().Contains("berry")))
                {
                    renderer.enabled = false;
                    continue;
                }
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (m == null || !m.HasProperty("_BaseColor"))
                        continue;
                    var name = m.name.ToLowerInvariant();
                    var leaf = name.Contains("leaf");
                    if (!leaf && !name.Contains("stem"))
                        continue;
                    if (!done.TryGetValue(m.Pointer, out var copy))
                    {
                        copy = new Material(m) { name = leaf ? "poppy leaf mat" : "poppy stem mat" };
                        copy.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                        copy.SetColor("_BaseColor", leaf ? LeafTint : StemColour);
                        done[m.Pointer] = copy;
                    }
                    materials[i] = copy;
                    changed = true;
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        /// <summary>Up to <paramref name="count"/> branch tips of a growth stage, in the stage's own space, best first:
        /// its high leaves, favouring those out on side branches (so flowers open around the plant, not stacked up the
        /// main stem), 16 cm apart where possible.</summary>
        private static System.Collections.Generic.List<Vector3> Tips(Transform stage, int count)
        {
            var tips = new System.Collections.Generic.List<Vector3>();
            if (count <= 0)
                return tips;
            var leaves = stage.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.StartsWith("Leaf"))
                .Select(r => stage.InverseTransformPoint(r.transform.position))
                .OrderByDescending(p => p.y + 1.5f * new Vector2(p.x, p.z).magnitude)
                .ToList();
            foreach (var minimum in new[] { 0.16f, 0.08f })
            {
                foreach (var p in leaves)
                {
                    if (tips.Count >= count)
                        break;
                    if (tips.All(t => (t - p).sqrMagnitude > minimum * minimum))
                        tips.Add(p);
                }
            }
            return tips;
        }

        private static void Sprig(GameObject prefab, Transform stage, Vector3 tip, System.Random rng)
        {
            if (prefab == null)
                return;
            var sprig = Object.Instantiate(prefab, stage, false).transform;
            sprig.localPosition = tip;
            sprig.localRotation = Quaternion.Euler((float)(rng.NextDouble() * 20 - 10), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 20 - 10));
        }

        /// <summary>Stands a pod up on its growth site, leaning a little away from the plant's centre, at the plant's scale.</summary>
        private static void Seat(Transform pod, Transform site, Transform plant)
        {
            var up = plant.up;
            var outward = Vector3.ProjectOnPlane(site.position - plant.position, up);
            var direction = (up + (outward.sqrMagnitude > 1e-6f ? outward.normalized * 0.3f : Vector3.zero)).normalized;
            pod.localPosition = Vector3.zero;
            pod.rotation = Quaternion.FromToRotation(up, direction) * plant.rotation;
            pod.localScale = Vector3.one * (plant.lossyScale.x / Mathf.Max(1e-4f, site.lossyScale.x));
        }

        /// <summary>
        /// The game parents each harvestable to its growth site and turns and scales it for a coca leaf. A pod stands
        /// up from its branch instead, leaning a little outward, at the plant's own scale.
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
                    if (child.GetComponent<PlantHarvestable>() != null)
                        Seat(child, site, plant.transform);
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
