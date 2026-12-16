using UnityEngine;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Swappable stamp dies and dye colours for the Pill Press. Purely cosmetic (fictional stamps): they change how
    /// pressed pills look while pressing, not the product, its price or its stacking.
    /// </summary>
    internal static class PressCosmetics
    {
        public static readonly string[] Dies = { "Plain", "DP", "Star", "Leaf" };

        public static readonly (string Name, Color Color)[] Dyes =
        {
            ("White", new Color(0.95f, 0.95f, 0.92f)),
            ("Pale blue", new Color(0.62f, 0.78f, 0.95f)),
            ("Yellow", new Color(0.97f, 0.88f, 0.45f)),
            ("Pink", new Color(0.96f, 0.68f, 0.78f)),
        };

        public static string DieName(StationState s) => Dies[Wrap(s.Die, Dies.Length)];
        public static (string Name, Color Color) Dye(StationState s) => Dyes[Wrap(s.Dye, Dyes.Length)];

        public static string StampText(StationState s) => DieName(s) switch
        {
            "Plain" => "",
            "Star" => "*",
            "Leaf" => "~",
            var text => text,
        };

        public static void NextDie(StationState s) => s.Die = Wrap(s.Die + 1, Dies.Length);
        public static void NextDye(StationState s) => s.Dye = Wrap(s.Dye + 1, Dyes.Length);

        private static int Wrap(int value, int count) => ((value % count) + count) % count;
    }
}
