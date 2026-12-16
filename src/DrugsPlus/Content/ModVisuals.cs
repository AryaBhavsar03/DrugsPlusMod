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
        /// </summary>
        public static void RegisterPercocetPresentation()
        {
            if (_percocetRegistered || !ModAssets.Available)
                return;

            var pile = ModAssets.Prefab("DP_PercPillPile");
            var pill = ModAssets.Prefab("DP_PercPill");
            var loose = pile != null ? pile : pill;
            if (loose == null)
                return;
            _percocetRegistered = true;

            // Loose, held, station and functional-product visuals, plus a generated inventory icon.
            var presentation = new ProductPresentationProfileBuilder()
                .WithLooseVisual(() => loose)
                .WithFunctionalProductConvexMeshColliders()
                .WithGeneratedIconFromLooseVisual(512, true, 0.8f)
                .Build();
            ProductPresentationProfileRegistry.RegisterForProduct(Ids.Owner, Ids.Percocet, presentation);

            // What shows inside filled baggies and jars (and their packaged icons).
            var baggie = new ProductPackagingContentProfileBuilder()
                .WithContent(() => loose)
                .AddPlacement(new ProductPresentationTransform(new Vector3(0f, 0.01f, 0f), Vector3.zero, Vector3.one))
                .Build();
            ProductPackagingContentProfileRegistry.Register(Ids.Owner, Ids.Percocet, Ids.Game.Baggie, baggie);

            var jar = new ProductPackagingContentProfileBuilder()
                .WithContent(() => loose)
                .AddPlacements(
                    new ProductPresentationTransform(new Vector3(0f, 0.01f, 0f), Vector3.zero, Vector3.one),
                    new ProductPresentationTransform(new Vector3(0.012f, 0.025f, 0.008f), new Vector3(0f, 70f, 0f), Vector3.one),
                    new ProductPresentationTransform(new Vector3(-0.01f, 0.04f, -0.006f), new Vector3(0f, 140f, 0f), Vector3.one))
                .Build();
            ProductPackagingContentProfileRegistry.Register(Ids.Owner, Ids.Percocet, Ids.Game.Jar, jar);

            MelonLogger.Msg("Percocet uses the DrugsPlus pill models.");
        }
    }
}
