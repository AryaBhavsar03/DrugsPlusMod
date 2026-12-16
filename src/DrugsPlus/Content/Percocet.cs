using System;
using MelonLoader;
using S1API.Console;
using S1API.Items;
using S1API.Products;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// The Percocet product: a fixed, non-mixable S1API generic product of its own kind ("Opioids").
    /// Registered during GameLifecycle.OnPreLoad so saves containing it can be restored.
    /// </summary>
    internal static class Percocet
    {
        // Native products the placeholder representation can be borrowed from, in order of preference.
        private static readonly string[] TemplateIds = { "cocaine", "meth", "ogkush" };

        public static readonly Color KindColor = new(0.55f, 0.78f, 0.95f);

        private static ProductKind _kind;

        public static ProductKind Kind => _kind;
        public static CustomProductDefinition Definition { get; private set; }
        public static ProductKindMetadata Metadata { get; private set; }

        public static void Register()
        {
            if (Definition != null)
                return;

            // The reserved Heroin slot is the game's opioid category; it only supplies native metadata.
            _kind ??= new ProductKindBuilder(Ids.OpioidKind)
                .WithCompatibilityDrugType(DrugType.Heroin)
                .Build();

            var template = FindTemplate()
                ?? throw new InvalidOperationException("No native product template (cocaine/meth/ogkush) is registered yet.");
            var baggie = ProductPopulator.GetPackaging(Ids.Game.Baggie)
                ?? throw new InvalidOperationException("Native 'baggie' packaging is unavailable.");
            var jar = ProductPopulator.GetPackaging(Ids.Game.Jar)
                ?? throw new InvalidOperationException("Native 'jar' packaging is unavailable.");

            // Pill models from drugsplus.bundle (if built) must be registered before the definition is built.
            ModVisuals.RegisterPercocetPresentation();

            Definition = CustomProductItemCreator.CreateBuilder(Ids.Percocet, _kind)
                .WithName("Percocet")
                .WithDescription("Pressed opioid pills. Popular with the suburbs.")
                .WithProductPrice(Config.PercocetPrice.Value)
                .WithLegalStatus(LegalStatus.Illegal)
                .WithBaseAddictiveness(Config.PercocetAddictiveness.Value)
                .WithDefaultQuality(Quality.Standard)
                .WithValidPackaging(baggie, jar)
                .WithRepresentationsFrom(template)
                .Build();

            ConsoleItemAliases.Register(Ids.PercocetAlias, Definition.ID);

            // Gives the kind its own section in the phone's Product Manager. Without it the native app has
            // no section for the opioid slot and throws when Percocet is discovered.
            Metadata = new ProductKindMetadataBuilder(_kind)
                .WithDisplayName("Opioids")
                .WithColor(KindColor)
                .WithIcon(Definition.Icon)
                .WithSortOrder(60)
                .WithSearchAliases("percocet", "percs", "pills")
                .WithProductManagerVisibility()
                .Build();

            MelonLogger.Msg($"Registered {Definition.ID} (placeholder visuals from '{template.ID}').");
        }

        /// <summary>First Percocet ever pressed: discover it and list it for sale, like the game does for new drugs.</summary>
        public static void EnsureDiscovered()
        {
            var discovered = Il2CppScheduleOne.Product.ProductManager.DiscoveredProducts;
            foreach (var product in discovered)
            {
                if (product != null && product.ID == Ids.Percocet)
                    return;
            }
            Definition?.Discover(listForSale: true);
        }

        private static ProductDefinition FindTemplate()
        {
            foreach (var id in TemplateIds)
            {
                if (ItemManager.GetDefinition(id) is ProductDefinition product)
                    return product;
            }
            return null;
        }
    }
}
