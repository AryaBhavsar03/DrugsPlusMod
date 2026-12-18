using System;
using MelonLoader;
using S1API.Console;
using S1API.Items;
using S1API.Products;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// The Percocet product: an S1API generic product of its own kind ("Opioids") that mixes like the game's drugs.
    /// Registered during GameLifecycle.OnPreLoad so saves containing it (and its mixes) can be restored.
    /// </summary>
    /// <remarks>
    /// Mixing runs the game's own effect chart for cocaine (S1API's "mixer map"), so Percocet's native drug type is
    /// Cocaine. The logical kind stays "drugsplus:opioid": mixes are named by the player, sorted under Opioids,
    /// priced from Percocet's base price and tinted by their effects. PercocetMixing keeps opioid and cocaine mixes
    /// apart and keeps customers judging Percocet by their opioid taste.
    /// </remarks>
    internal static class Percocet
    {
        // Native products the placeholder representation can be borrowed from, in order of preference.
        private static readonly string[] TemplateIds = { "cocaine", "meth", "ogkush" };

        public static readonly Color KindColor = new(0.55f, 0.78f, 0.95f);

        /// <summary>The game's effect chart Percocet mixes on.</summary>
        public const ProductMixingMap MixerMap = ProductMixingMap.Cocaine;

        /// <summary>Bump when the mix factory names or prices mixes differently (S1API compares it between peers).</summary>
        private const int MixingFactoryVersion = 1;

        private static ProductKind _kind;

        public static ProductKind Kind => _kind;
        public static CustomProductDefinition Definition { get; private set; }
        public static ProductKindMetadata Metadata { get; private set; }
        public static ProductMixingProfile Mixing { get; private set; }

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
            ModVisuals.RegisterPercocetPresentation(_kind);

            Definition = CustomProductItemCreator.CreateBuilder(Ids.Percocet, _kind)
                .WithName("Percocet")
                .WithDescription("Pressed opioid pills. Popular with the suburbs.")
                .WithProductPrice(Config.PercocetPrice.Value)
                .WithLegalStatus(LegalStatus.Illegal)
                .WithBaseAddictiveness(Config.PercocetAddictiveness.Value)
                .WithDefaultQuality(Quality.Standard)
                .WithValidPackaging(baggie, jar)
                .WithRepresentationsFrom(template)
                .WithNativeMixerMap(MixerMap)
                .Build();

            // Opt into the game's mixing: the player names each new mix, it keeps the opioid kind, is priced from its
            // effects the way the game prices its own mixes (on Percocet's base price) and its tablets take the mix's colour.
            Mixing ??= new ProductMixingProfileBuilder(_kind)
                .WithMixerMap(MixerMap)
                .WithOutputFactoryCompatibility(Ids.MixingFactory, MixingFactoryVersion)
                .WithOutputFactory(MixOutput)
                .WithPropertyColorMixing()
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

            MelonLogger.Msg($"Registered {Definition.ID} (placeholder visuals from '{template.ID}'; mixes on the game's {MixerMap} chart).");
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

        /// <summary>A new mix: the player's name, the opioid kind, and the game's value for its effects on Percocet's base price.</summary>
        private static ProductMixingOutputDefinition MixOutput(ProductMixingOutput input)
        {
            float price;
            try
            {
                price = input.CalculateNativeValue(Config.PercocetPrice.Value);
            }
            catch (InvalidOperationException)
            {
                price = input.SourcePrice; // not from the native mixing flow: keep the source's price
            }
            return new ProductMixingOutputDefinition(input.MixName, input.SourceKind, Mathf.Clamp(Mathf.Round(price), 1f, 999f));
        }

        /// <summary>The value the game puts on a Percocet mix with these effects (the price MixOutput gives it).</summary>
        public static float MixValue(Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect> properties) =>
            Mathf.Clamp(Mathf.Round(Il2CppScheduleOne.Product.ProductManager.CalculateProductValue(Config.PercocetPrice.Value, properties)), 1f, 999f);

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
