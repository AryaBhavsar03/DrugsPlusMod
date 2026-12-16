using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// A station's real item slots (the game's ItemSlot), created from and written back to its saved state. While the
    /// station is open they are bound to its screen, so the player moves items in and out natively.
    /// </summary>
    internal sealed class StationSlots
    {
        private readonly StationState _state;
        private string _lastSignature = "";

        public ItemSlot[] Slots { get; }

        /// <param name="accepted">Per slot: the item IDs the player may put in (null = nothing; an output slot).</param>
        public StationSlots(StationState state, IReadOnlyList<string[]> accepted)
        {
            _state = state;
            Slots = new ItemSlot[accepted.Count];
            for (var i = 0; i < Slots.Length; i++)
            {
                var slot = new ItemSlot();
                if (accepted[i] == null)
                    slot.SetIsAddLocked(true);
                else
                {
                    var ids = new Il2CppSystem.Collections.Generic.List<string>();
                    foreach (var id in accepted[i])
                        ids.Add(id);
                    var filter = new ItemFilter_ID(ids) { IsWhitelist = true };
                    slot.AddFilter(filter);
                }
                Slots[i] = slot;
            }
            Load();
        }

        public ItemSlot this[int index] => Slots[index];

        public string Id(int index) => Slots[index].ItemInstance?.ID;
        public int Quantity(int index) => Slots[index].ItemInstance != null ? Slots[index].Quantity : 0;
        public EQuality Quality(int index) => Slots[index].ItemInstance?.TryCast<QualityItemInstance>()?.Quality ?? EQuality.Standard;

        /// <summary>True if <paramref name="count"/> of <paramref name="id"/> at <paramref name="quality"/> fit in the slot.</summary>
        public bool CanAdd(int index, string id, EQuality quality, int count = 1)
        {
            var slot = Slots[index];
            if (slot.ItemInstance == null)
                return true;
            if (slot.ItemInstance.ID != id || Quality(index) != quality)
                return false;
            return slot.Quantity + count <= slot.ItemInstance.StackLimit;
        }

        /// <summary>Adds to a slot from station code (outputs are locked against the player, not against us).</summary>
        public void Add(int index, string id, EQuality quality, int count = 1)
        {
            var slot = Slots[index];
            if (slot.ItemInstance == null)
                slot.SetStoredItem(Instance(id, count, quality), false);
            else
                slot.ChangeQuantity(count, false);
        }

        public void Remove(int index, int count = 1)
        {
            if (Slots[index].ItemInstance != null)
                Slots[index].ChangeQuantity(-count, false);
        }

        /// <summary>Copies the slots into the saved state. Returns true if anything changed since the last call.</summary>
        public bool Save()
        {
            for (var i = 0; i < Slots.Length; i++)
            {
                var s = _state.Slot(i);
                var instance = Slots[i].ItemInstance;
                s.Id = instance?.ID;
                s.Quantity = instance != null ? Slots[i].Quantity : 0;
                s.Quality = (int)Quality(i);
            }
            var signature = string.Join("|", _state.Slots.Select(s => $"{s.Id}:{s.Quantity}:{s.Quality}"));
            var changed = signature != _lastSignature;
            _lastSignature = signature;
            return changed;
        }

        private void Load()
        {
            for (var i = 0; i < Slots.Length; i++)
            {
                var s = _state.Slot(i);
                if (s.IsEmpty || Registry.GetItem(s.Id) == null)
                    continue;
                Slots[i].SetStoredItem(Instance(s.Id, s.Quantity, (EQuality)s.Quality), false);
            }
            Save();
        }

        public static ItemInstance Instance(string id, int count, EQuality quality)
        {
            var instance = Registry.GetItem(id).GetDefaultInstance(count);
            instance.TryCast<QualityItemInstance>()?.SetQuality(quality);
            return instance;
        }
    }
}
