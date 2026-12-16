using System.Collections.Generic;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Map;
using MelonLoader;
using S1API.Items.Buildable;
using S1API.Shops;
using BuildSoundType = S1API.Items.Buildable.BuildSoundType;
using FurnitureDefinition = S1API.Items.Buildable.BuildableItemDefinition;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// The three stations as native buildables (S1API FurnitureCreator): placement, footprint, saving and
    /// multiplayer replication come from the game. Their behaviour is added by StationManager when placed.
    /// Sold at Oscar's Store next to the game's own stations, locked until Suburbia's rank.
    /// </summary>
    internal static class StationDefinitions
    {
        private sealed record Spec(string Id, StationKind Kind, string Name, string Description, int Width, int Depth,
            BuildSoundType Sound, System.Func<float> Price);

        private static readonly Spec[] Specs =
        {
            new(Ids.CuringTable, StationKind.CuringTable, "Cutting Table",
                "A narrow steel bench for poppy pods: lance fresh pods for the drying rack, then scrape the dried pods into Raw Opium Gum. Lancing tool and scraper included.",
                3, 1, BuildSoundType.Metal, () => Config.CuringTablePrice.Value),
            new(Ids.Refinery, StationKind.Refinery, "Refinery",
                "A burner and stock pot on a steel bench: cooks Raw Opium Gum with Acid into Base Powder. Runs on Gasoline.",
                3, 2, BuildSoundType.Metal, () => Config.RefineryPrice.Value),
            new(Ids.PillPress, StationKind.PillPress, "Pill Press",
                "A benchtop lever press: stamps Base Powder and a filler (Paracetamol) into Percocet. Swappable dies and dyes.",
                2, 1, BuildSoundType.Metal, () => Config.PillPressPrice.Value),
        };

        private static readonly Dictionary<string, FurnitureDefinition> Registered = new();

        public static IEnumerable<string> AllIds
        {
            get
            {
                foreach (var spec in Specs)
                    yield return spec.Id;
            }
        }

        public static StationKind? KindOf(string itemId)
        {
            foreach (var spec in Specs)
            {
                if (spec.Id == itemId)
                    return spec.Kind;
            }
            return null;
        }

        public static string NameOf(StationKind kind)
        {
            foreach (var spec in Specs)
            {
                if (spec.Kind == kind)
                    return spec.Name;
            }
            return kind.ToString();
        }

        /// <summary>GameLifecycle.OnPreLoad. S1API keeps furniture definitions across scene changes, so build once.</summary>
        public static void Register()
        {
            foreach (var spec in Specs)
            {
                if (Registered.ContainsKey(spec.Id))
                    continue;

                Registered[spec.Id] = FurnitureCreator.CreateBuilder()
                    .WithBasicInfo(spec.Id, spec.Name, spec.Description)
                    .WithModel(StationModels.Build(spec.Kind))
                    .WithPlacement(FurniturePlacementMode.Grid)
                    .WithFootprint(spec.Width, spec.Depth) // 0.5 m grid cells
                    .WithBuildSound(spec.Sound)
                    .WithPricing(spec.Price())
                    .WithStackLimit(1)
                    .WithGeneratedIcon()
                    .Build();
                MelonLogger.Msg($"Registered {spec.Id} ({spec.Width}x{spec.Depth} cells, ${spec.Price()}).");
            }
        }

        /// <summary>GameLifecycle.OnLoadComplete: list in Oscar's Store, locked until Suburbia's rank requirement.</summary>
        public static void OnLoadComplete()
        {
            var shop = ShopManager.GetShopByName(Ids.Game.StationShop);
            if (shop == null)
                MelonLogger.Warning($"'{Ids.Game.StationShop}' not found; stations are not for sale (use the console 'give' command).");

            var suburbia = Map.Instance != null ? Map.Instance.GetRegionData(EMapRegion.Suburbia) : null;
            foreach (var spec in Specs)
            {
                if (!Registered.TryGetValue(spec.Id, out var definition))
                    continue;

                if (shop != null && !shop.HasItem(spec.Id))
                    shop.AddItem(definition, spec.Price());

                var native = Registry.GetItem(spec.Id)?.TryCast<StorableItemDefinition>();
                if (native != null && suburbia != null)
                {
                    native.RequiresLevelToPurchase = true;
                    native.RequiredRank = suburbia.RankRequirement;
                }
            }
        }
    }
}
