using MelonLoader;

namespace DrugsPlus
{
    /// <summary>
    /// Balance values, saved to &lt;game&gt;\UserData\MelonPreferences.cfg under [DrugsPlus].
    /// Defaults aim at the coca chain's value per seed; see docs/DrugsPlus.md.
    /// Every peer in a multiplayer game must use the same values.
    /// </summary>
    internal static class Config
    {
        private static MelonPreferences_Category _category;

        // Product
        public static MelonPreferences_Entry<float> PercocetPrice;
        public static MelonPreferences_Entry<float> PercocetAddictiveness;

        // Growing
        public static MelonPreferences_Entry<float> PoppySeedPrice;
        public static MelonPreferences_Entry<int> PodsPerPlant;
        public static MelonPreferences_Entry<int> PlantGrowthHours;

        // Curing & Scraping Table
        public static MelonPreferences_Entry<int> PodsPerBatch;
        public static MelonPreferences_Entry<float> CureMinHours;
        public static MelonPreferences_Entry<float> CureMaxHours;
        public static MelonPreferences_Entry<int> CuredPodsPerGum;
        public static MelonPreferences_Entry<float> MaxScrapeYieldMultiplier;

        // Refinery and Pill Press
        public static MelonPreferences_Entry<int> RefineryGumPerBatch;
        public static MelonPreferences_Entry<int> RefineryPowderPerBatch;
        public static MelonPreferences_Entry<int> RefineryCookMinutes;
        public static MelonPreferences_Entry<int> PillsPerPowder;

        // Station prices (Oscar's Store)
        public static MelonPreferences_Entry<float> CuringTablePrice;
        public static MelonPreferences_Entry<float> RefineryPrice;
        public static MelonPreferences_Entry<float> PillPressPrice;

        // Customers: opioid affinity given to customers that have none (deterministic per customer).
        public static MelonPreferences_Entry<float> SuburbanAffinityMin;
        public static MelonPreferences_Entry<float> SuburbanAffinityMax;
        public static MelonPreferences_Entry<float> OtherAffinityMin;
        public static MelonPreferences_Entry<float> OtherAffinityMax;

        public static void Initialize()
        {
            _category = MelonPreferences.CreateCategory("DrugsPlus", "DrugsPlus");

            PercocetPrice = _category.CreateEntry("PercocetPrice", 60f, "Percocet base price ($ per pill)");
            PercocetAddictiveness = _category.CreateEntry("PercocetAddictiveness", 0.35f, "Percocet addictiveness (0-1)");

            PoppySeedPrice = _category.CreateEntry("PoppySeedPrice", 120f, "Poppy Seed price ($)");
            PodsPerPlant = _category.CreateEntry("PodsPerPlant", 8, "Fresh Green Pods per mature plant");
            PlantGrowthHours = _category.CreateEntry("PlantGrowthHours", 36, "Poppy plant growth time (in-game hours)");

            PodsPerBatch = _category.CreateEntry("PodsPerBatch", 10, "Pods per Curing & Scraping Table batch");
            CureMinHours = _category.CreateEntry("CureMinHours", 4f, "Minimum curing time (in-game hours)");
            CureMaxHours = _category.CreateEntry("CureMaxHours", 6f, "Maximum curing time (in-game hours)");
            CuredPodsPerGum = _category.CreateEntry("CuredPodsPerGum", 4, "Cured pods scraped into one Raw Opium Gum");
            MaxScrapeYieldMultiplier = _category.CreateEntry("MaxScrapeYieldMultiplier", 1.5f, "Gum yield multiplier for a perfect scrape");

            RefineryGumPerBatch = _category.CreateEntry("RefineryGumPerBatch", 4, "Raw Opium Gum per Refinery batch (plus 1 acid, 1 gasoline)");
            RefineryPowderPerBatch = _category.CreateEntry("RefineryPowderPerBatch", 4, "Base Powder produced per Refinery batch");
            RefineryCookMinutes = _category.CreateEntry("RefineryCookMinutes", 120, "Refinery cook time after the temperature minigame (in-game minutes)");
            PillsPerPowder = _category.CreateEntry("PillsPerPowder", 4, "Percocet pills per Base Powder (plus 1 paracetamol)");

            CuringTablePrice = _category.CreateEntry("CuringTablePrice", 3500f, "Curing & Scraping Table price ($)");
            RefineryPrice = _category.CreateEntry("RefineryPrice", 5000f, "Refinery price ($)");
            PillPressPrice = _category.CreateEntry("PillPressPrice", 2500f, "Pill Press price ($)");

            SuburbanAffinityMin = _category.CreateEntry("SuburbanAffinityMin", 0.2f, "Lowest opioid affinity for Suburbia/Uptown customers");
            SuburbanAffinityMax = _category.CreateEntry("SuburbanAffinityMax", 0.9f, "Highest opioid affinity for Suburbia/Uptown customers");
            OtherAffinityMin = _category.CreateEntry("OtherAffinityMin", -0.6f, "Lowest opioid affinity for other customers");
            OtherAffinityMax = _category.CreateEntry("OtherAffinityMax", 0.5f, "Highest opioid affinity for other customers");
        }
    }
}
