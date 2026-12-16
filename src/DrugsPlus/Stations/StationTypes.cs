using System.Collections.Generic;
using Il2CppScheduleOne.ItemFramework;

namespace DrugsPlus.Stations
{
    internal enum StationKind
    {
        CuringTable,
        Refinery,
        PillPress,
    }

    /// <summary>Curing &amp; Scraping Table stages. Stored by name in the save.</summary>
    internal static class TableStage
    {
        public const string Empty = "Empty";
        public const string NeedsLancing = "NeedsLancing"; // fresh pods loaded
        public const string Curing = "Curing";             // scored pods curing until FinishAt
        public const string NeedsScraping = "NeedsScraping"; // cured pods ready to scrape
    }

    internal static class RefineryStage
    {
        public const string Empty = "Empty";
        public const string Cooking = "Cooking"; // until FinishAt
        public const string Done = "Done";       // Base Powder ready to collect
    }

    /// <summary>One placed station's saved state (JSON via S1API's Saveable; keyed by the station's GUID).</summary>
    internal sealed class StationState
    {
        public string Kind { get; set; }
        public string Stage { get; set; } = TableStage.Empty;

        /// <summary>Pods on the table, or Base Powder the Refinery will produce.</summary>
        public int Count { get; set; }

        /// <summary>EQuality of the contents.</summary>
        public int Quality { get; set; } = (int)EQuality.Standard;

        /// <summary>Absolute game minute (GameClock) when curing/cooking finishes.</summary>
        public long FinishAt { get; set; }

        /// <summary>Score of the last minigame, 0-1 (informational).</summary>
        public float Score { get; set; }

        /// <summary>Pill Press only: selected stamp die and dye colour (cosmetic; see PressCosmetics).</summary>
        public int Die { get; set; }
        public int Dye { get; set; }

        /// <summary>Output that did not fit in the player's inventory; handed over on the next visit.</summary>
        public List<PendingItem> Pending { get; set; } = new();

        public bool IsEmpty => Stage == TableStage.Empty && Pending.Count == 0;
    }

    internal sealed class PendingItem
    {
        public string Id { get; set; }
        public int Count { get; set; }
        public int Quality { get; set; }
    }
}
