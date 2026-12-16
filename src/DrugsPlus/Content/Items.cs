using System.Collections.Generic;
using MelonLoader;
using S1API.Items;
using QualityItemCreator = S1API.Items.Quality.QualityItemCreator;
using QualityItemDefinition = S1API.Items.Quality.QualityItemDefinition;

namespace DrugsPlus.Content
{
    /// <summary>
    /// The production-chain items. All are quality items, so plant quality carries through to the pills.
    /// Until Phase 5's models exist they borrow the coca leaf / cocaine base world models and icons.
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
                "Unripe poppy pods, fresh off the plant. Lance them at a Curing & Scraping Table.", 8f);
            Ensure(Ids.ScoredPods, Ids.Game.CocaLeaf, "Scored Pods",
                "Lanced poppy pods weeping pale latex. Leave them on the table to cure.", 9f);
            Ensure(Ids.CuredPods, Ids.Game.CocaLeaf, "Cured Pods",
                "Pods crusted with dark, hardened gum, ready to scrape.", 10f);
            Ensure(Ids.RawOpiumGum, Ids.Game.CocaineBase, "Raw Opium Gum",
                "A sticky brown lump scraped from cured pods. Refine it with acid.", 40f);
            Ensure(Ids.BasePowder, Ids.Game.CocaineBase, "Base Powder",
                "Refined off-white powder. Press it into pills with a filler.", 45f);
        }

        private static void Ensure(string id, string templateId, string name, string description, float price)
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
            MelonLogger.Msg($"Registered {id} (placeholder visuals from '{templateId}').");
        }
    }
}
