namespace DrugsPlus
{
    /// <summary>
    /// Stable IDs. Never change a published ID: saves store items by these strings.
    /// Products and product kinds must be namespaced ("drugsplus:..."); plain items use the "dp_" prefix.
    /// </summary>
    internal static class Ids
    {
        public const string Owner = "drugsplus";

        // Product
        public const string OpioidKind = "drugsplus:opioid";
        public const string Percocet = "drugsplus:percocet";
        public const string PercocetAlias = "dp_percocet";

        // Production chain items
        public const string PoppySeed = "dp_poppy_seed";
        public const string FreshPods = "dp_fresh_pods";
        public const string ScoredPods = "dp_scored_pods";
        public const string CuredPods = "dp_cured_pods";
        public const string RawOpiumGum = "dp_raw_opium_gum";
        public const string BasePowder = "dp_base_powder";

        // Stations
        public const string CuringTable = "dp_curing_table";
        public const string Refinery = "dp_refinery";
        public const string PillPress = "dp_pill_press";

        // Native game items the chain uses
        public static class Game
        {
            public const string Acid = "acid";
            public const string Gasoline = "gasoline";
            public const string Paracetamol = "paracetamol";
            public const string Baggie = "baggie";
            public const string Jar = "jar";
            public const string CocaSeed = "cocaseed";
            public const string CocaLeaf = "cocaleaf";
            public const string CocaineBase = "cocainebase";
            public const string StationShop = "Oscar's Store";
        }

        // Phase 0 spike only (placement test). Removed once the real stations exist.
        public const string TestBench = "dp_test_bench";
    }
}
