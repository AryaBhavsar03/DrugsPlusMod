using System;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using S1TimeManager = S1API.GameTime.TimeManager;

namespace DrugsPlus.Stations
{
    /// <summary>Takes station inputs from, and returns outputs to, the local player's inventory (the hotbar).</summary>
    internal static class InventoryOps
    {
        public static int Count(string id) => (int)PlayerInventory.Instance.GetAmountOfItem(id);

        /// <summary>
        /// Removes up to <paramref name="max"/> units of <paramref name="id"/>. Returns how many were taken and,
        /// through <paramref name="quality"/>, their count-weighted average quality (rounded down).
        /// </summary>
        public static int Take(string id, int max, out EQuality quality)
        {
            var taken = 0;
            var qualitySum = 0;
            foreach (var slot in PlayerInventory.Instance.hotbarSlots)
            {
                if (taken >= max)
                    break;
                var instance = slot?.ItemInstance;
                if (instance == null || instance.ID != id || slot.IsLocked)
                    continue;

                var amount = Math.Min(slot.Quantity, max - taken);
                if (amount <= 0)
                    continue;
                var slotQuality = instance.TryCast<QualityItemInstance>()?.Quality ?? EQuality.Standard;
                qualitySum += (int)slotQuality * amount;
                slot.ChangeQuantity(-amount, false);
                taken += amount;
            }

            quality = taken > 0 ? (EQuality)(qualitySum / taken) : EQuality.Standard;
            return taken;
        }

        public static int Take(string id, int max) => Take(id, max, out _);

        /// <summary>Gives <paramref name="count"/> units at <paramref name="quality"/>. Returns how many did NOT fit.</summary>
        public static int Give(string id, int count, EQuality quality)
        {
            if (count <= 0)
                return 0;

            var definition = Registry.GetItem(id) ?? throw new InvalidOperationException($"Item '{id}' is not registered.");
            var fit = count;
            while (fit > 0 && !PlayerInventory.Instance.CanItemFitInInventory(definition.GetDefaultInstance(fit), fit))
                fit--;
            if (fit == 0)
                return count;

            var instance = definition.GetDefaultInstance(fit);
            instance.TryCast<QualityItemInstance>()?.SetQuality(quality);
            PlayerInventory.Instance.AddItemToInventory(instance);
            return count - fit;
        }

        /// <summary>Gives the output, parking whatever does not fit on the station.</summary>
        public static void GiveOrPark(StationState state, string id, int count, EQuality quality)
        {
            var left = Give(id, count, quality);
            if (left > 0)
                state.Pending.Add(new PendingItem { Id = id, Count = left, Quality = (int)quality });
        }

        /// <summary>Hands over parked output. Returns true if everything was delivered.</summary>
        public static bool DeliverPending(StationState state)
        {
            for (var i = state.Pending.Count - 1; i >= 0; i--)
            {
                var item = state.Pending[i];
                var left = Give(item.Id, item.Count, (EQuality)item.Quality);
                if (left == 0)
                    state.Pending.RemoveAt(i);
                else
                    item.Count = left;
            }
            return state.Pending.Count == 0;
        }
    }

    /// <summary>Absolute in-game time in minutes (elapsed days and time of day), unaffected by sleeping or time skips.</summary>
    internal static class GameClock
    {
        public static long Now => S1TimeManager.ElapsedDays * 1440L + S1TimeManager.GetMinutesFrom24HourTime(S1TimeManager.CurrentTime);

        public static string FormatRemaining(long finishAt)
        {
            var minutes = Math.Max(0L, finishAt - Now);
            return minutes >= 60 ? $"{minutes / 60}h {minutes % 60:00}m" : $"{minutes}m";
        }
    }
}
