using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.ItemFramework;

namespace DrugsPlus.Stations
{
    internal enum StationKind
    {
        CuringTable, // the Cutting Table (the save key and item ID predate the rename)
        Refinery,
        PillPress,
    }

    /// <summary>Old Curing &amp; Scraping Table stages, only read to convert saves from before the Cutting Table.</summary>
    internal static class TableStage
    {
        public const string Empty = "Empty";
        public const string NeedsLancing = "NeedsLancing";
        public const string Curing = "Curing";
        public const string NeedsScraping = "NeedsScraping";
    }

    internal static class RefineryStage
    {
        public const string Empty = "Empty";
        public const string Cooking = "Cooking"; // until FinishAt
        public const string Done = "Done";       // Base Powder ready to collect
    }

    /// <summary>What one station slot holds (saved).</summary>
    internal sealed class SlotState
    {
        public string Id { get; set; }
        public int Quantity { get; set; }
        public int Quality { get; set; } = (int)EQuality.Standard;

        public bool IsEmpty => string.IsNullOrEmpty(Id) || Quantity <= 0;
    }

    /// <summary>One placed station's saved state (JSON via S1API's Saveable; keyed by the station's GUID).</summary>
    internal sealed class StationState
    {
        public string Kind { get; set; }
        public string Stage { get; set; } = TableStage.Empty;

        /// <summary>The station's item slots (Cutting Table: 0 input, 1 output).</summary>
        public List<SlotState> Slots { get; set; } = new();

        /// <summary>Cutting Table: pods scraped into the gum lump that is not finished yet (0 to CuredPodsPerGum - 1).</summary>
        public int Progress { get; set; }

        /// <summary>Cutting Table: quality of the unfinished gum lump (the lowest of the pods in it).</summary>
        public int ProgressQuality { get; set; } = (int)EQuality.Heavenly;

        /// <summary>Refinery: Base Powder it will produce. Old tables: pods on the table.</summary>
        public int Count { get; set; }

        /// <summary>EQuality of the contents.</summary>
        public int Quality { get; set; } = (int)EQuality.Standard;

        /// <summary>Refinery: absolute game minute (GameClock) when cooking finishes.</summary>
        public long FinishAt { get; set; }

        /// <summary>Score of the last minigame, 0-1 (informational).</summary>
        public float Score { get; set; }

        /// <summary>Pill Press, up to 0.2.3: the stamp die and dye picked (cosmetic, no longer used; kept so old saves load).</summary>
        public int Die { get; set; }
        public int Dye { get; set; }

        /// <summary>Output that did not fit in the player's inventory; handed over on the next visit.</summary>
        public List<PendingItem> Pending { get; set; } = new();

        public bool IsEmpty => (Stage == TableStage.Empty || Stage == null) && Pending.Count == 0 && Progress == 0
                               && (Slots == null || Slots.All(s => s == null || s.IsEmpty));

        public SlotState Slot(int index)
        {
            Slots ??= new List<SlotState>();
            while (Slots.Count <= index)
                Slots.Add(new SlotState());
            return Slots[index] ??= new SlotState();
        }
    }

    internal sealed class PendingItem
    {
        public string Id { get; set; }
        public int Count { get; set; }
        public int Quality { get; set; }
    }
}
