using System.Collections.Generic;
using MelonLoader;
using S1API.Items;
using QualityItemCreator = S1API.Items.Quality.QualityItemCreator;
using QualityItemDefinition = S1API.Items.Quality.QualityItemDefinition;

namespace DrugsPlus.Content
{
    /// <summary>
    /// The production-chain items. All are quality items, so plant quality carries through to the pills.
    /// They are clones of the coca leaf / cocaine base definitions (native item behaviour), with DrugsPlus models
    /// on shelves, on the drying rack and in hand (ItemVisuals) and DrugsPlus icons (ModVisuals).
    /// </summary>
    internal static class Items
    {
        private static readonly Dictionary<string, QualityItemDefinition> Registered = new();

        public static IReadOnlyDictionary<string, QualityItemDefinition> All => Registered;

        /// <summary>Called on every GameLifecycle.OnPreLoad. Creates the items once, then re-registers them if
        /// the game dropped runtime items on a menu-to-game transition.</summary>
        public static void Register()
        {
            Ensure(Ids.FreshPods, Ids.Game.CocaLeaf, "Fresh Green Pods",
                "Unripe poppy pods, fresh off the plant. Lance them at a Cutting Table.", 8f, "DP_FreshPods", true);
            Ensure(Ids.ScoredPods, Ids.Game.CocaLeaf, "Scored Pods",
                "Lanced poppy pods weeping pale latex. Hang them on a Drying Rack until the latex darkens.", 9f, "DP_ScoredPods", true);
            Ensure(Ids.CuredPods, Ids.Game.CocaLeaf, "Dried Pods",
                "Pods crusted with dark, dried latex. Scrape them at a Cutting Table.", 10f, "DP_CuredPods", true);
            Ensure(Ids.RawOpiumGum, Ids.Game.CocaineBase, "Raw Opium Gum",
                "A sticky brown lump scraped from dried pods. Refine it with acid.", 40f, "DP_RawOpiumGum", false);
            Ensure(Ids.BasePowder, Ids.Game.CocaineBase, "Base Powder",
                "Refined off-white powder. Press it into pills with a filler.", 45f, "DP_BasePowder", false);
        }

        private static void Ensure(string id, string templateId, string name, string description, float price, string model, bool pod)
        {
            if (Registered.TryGetValue(id, out var existing))
            {
                ItemManager.EnsureItemRegistered(existing);
                return;
            }

            var definition = QualityItemCreator.CloneFrom(templateId)
                .WithBasicInfo(id, name, description, ItemCategory.Ingredient)
                .WithPricing(price, 0.5f)
                .WithLegalStatus(LegalStatus.Illegal)
                .Build();

            Registered[id] = definition;
            ItemVisuals.Apply(id, model, pod);
            MelonLogger.Msg($"Registered {id} (cloned from '{templateId}', model {(ModAssets.Available ? model : "borrowed")}).");
        }
    }
}
