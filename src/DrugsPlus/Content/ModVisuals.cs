using Il2CppScheduleOne;
using MelonLoader;
using S1API.Products;
using S1API.Shops;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Switches items and Percocet from their borrowed placeholder visuals to DrugsPlus's own models and icons once
    /// drugsplus.bundle is built (names from docs/DrugsPlus-models.md). Without the bundle nothing changes.
    /// The poppy plant (PoppyPlant) and stations (StationModels) pick up their models the same way.
    /// </summary>
    internal static class ModVisuals
    {
        private static readonly (string ItemId, string Icon)[] ItemIcons =
        {
            (Ids.PoppySeed, "DP_PoppySeedPacket_Icon"),
            (Ids.FreshPods, "DP_FreshPods_Icon"),
            (Ids.ScoredPods, "DP_ScoredPods_Icon"),
            (Ids.CuredPods, "DP_CuredPods_Icon"),
            (Ids.RawOpiumGum, "DP_RawOpiumGum_Icon"),
            (Ids.BasePowder, "DP_BasePowder_Icon"),
        };

        private static bool _percocetRegistered;

        /// <summary>GameLifecycle.OnPreLoad, after the items are registered.</summary>
        public static void ApplyItemIcons()
        {
            if (!ModAssets.Available)
                return;

            var applied = 0;
            foreach (var (itemId, iconName) in ItemIcons)
            {
                // The Poppy Seed shows its own vial, rendered at load time (the packet icon is the fallback).
                if (itemId == Ids.PoppySeed && Growing.PoppySeedVisuals.Icon != null)
                {
                    applied++;
                    continue;
                }
                var sprite = ModAssets.Icon(iconName);
                var definition = Registry.GetItem(itemId);
                if (sprite == null || definition == null)
                    continue;
                definition.Icon = sprite;
                applied++;
            }
            MelonLogger.Msg($"Applied {applied}/{ItemIcons.Length} DrugsPlus item icons.");
        }

        /// <summary>GameLifecycle.OnLoadComplete: shop rows cache their icons, so refresh the ones that sell our items.</summary>
        public static void RefreshShopIcons()
        {
            if (ModAssets.Available)
                ShopManager.RefreshItemIcon(Ids.PoppySeed);
        }

        /// <summary>
        /// Called by Percocet.Register before the product is built (S1API reads presentation profiles at build time).
        /// Registered for the whole opioid kind, so every mix of Percocet is the same tablet, tinted by S1API in the
        /// mix's colour (loose, held, on stations, in packaging and in its icon).
        /// </summary>
        public static void RegisterPercocetPresentation(ProductKind kind)
        {
            if (_percocetRegistered || !ModAssets.Available)
                return;

            // One Percocet is one tablet (DP_PercTablet; the small press pill as a fallback).
            var tablet = ModAssets.Prefab("DP_PercTablet");
            var loose = tablet != null ? tablet : ModAssets.Prefab("DP_PercPill");
            if (loose == null)
                return;
            _percocetRegistered = true;

            // Loose, held, station and functional-product visuals, plus a generated inventory icon showing the
            // tablet's face and score line (tipped 50 degrees toward the game's near-level icon camera; it lies flat everywhere else).
            var presentation = new ProductPresentationProfileBuilder()
                .WithLooseVisual(() => loose)
                .WithFunctionalProductConvexMeshColliders()
                .WithGeneratedIconFromLooseVisual(512, true, 0.72f)
                .WithGeneratedIconTransform(new ProductPresentationTransform(Vector3.zero, new Vector3(50f, 0f, 0f), Vector3.one))
                .Build();
            ProductPresentationProfileRegistry.RegisterForProductKind(Ids.Owner, kind, presentation);

            // Inside filled packaging: a baggie holds one tablet, a jar five (the game's units per package).
            var baggie = new ProductPackagingContentProfileBuilder()
                .WithContent(() => loose)
                .AddPlacement(new ProductPresentationTransform(new Vector3(0f, 0.008f, 0f), new Vector3(0f, 25f, 0f), Vector3.one))
                .Build();
            ProductPackagingContentProfileRegistry.RegisterForProductKind(Ids.Owner, kind.Id, Ids.Game.Baggie, baggie);

            var jar = new ProductPackagingContentProfileBuilder()
                .WithContent(() => loose)
                .AddPlacements(
                    new ProductPresentationTransform(new Vector3(-0.011f, 0.004f, -0.006f), new Vector3(0f, 10f, 0f), Vector3.one),
                    new ProductPresentationTransform(new Vector3(0.012f, 0.004f, -0.004f), new Vector3(0f, 80f, 0f), Vector3.one),
                    new ProductPresentationTransform(new Vector3(0.001f, 0.004f, 0.013f), new Vector3(0f, 140f, 0f), Vector3.one),
                    new ProductPresentationTransform(new Vector3(-0.003f, 0.013f, -0.001f), new Vector3(18f, 200f, 6f), Vector3.one),
                    new ProductPresentationTransform(new Vector3(0.007f, 0.019f, 0.004f), new Vector3(-12f, 290f, 15f), Vector3.one))
                .Build();
            ProductPackagingContentProfileRegistry.RegisterForProductKind(Ids.Owner, kind.Id, Ids.Game.Jar, jar);

            MelonLogger.Msg("Percocet uses the DrugsPlus tablet model.");
        }
    }
}
