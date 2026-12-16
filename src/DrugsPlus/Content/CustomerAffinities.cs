using System.Linq;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Product;
using MelonLoader;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Customers rank drug types by affinity when ordering. Almost none have an entry for the opioid slot
    /// Percocet uses, so give every customer one on load: stronger in Suburbia and Uptown. Values are derived
    /// from the customer's ID, so they are identical on every load and every peer. Existing entries are kept.
    /// </summary>
    internal static class CustomerAffinities
    {
        public const EDrugType OpioidSlot = EDrugType.Heroin;

        public static void Apply()
        {
            var added = 0;
            foreach (var customer in Customer.UnlockedCustomers.ToArray().Concat(Customer.LockedCustomers.ToArray()))
            {
                var npc = customer?.GetComponent<NPC>();
                if (npc == null)
                    continue;

                var affinity = AffinityFor(npc);
                if (AddIfMissing(customer.currentAffinityData, affinity))
                    added++;
                AddIfMissing(customer.CustomerData?.DefaultAffinityData, affinity);
            }

            if (added > 0)
                MelonLogger.Msg($"Added opioid affinity to {added} customers.");
        }

        /// <summary>The affinity DrugsPlus assigns to this NPC (deterministic).</summary>
        public static float AffinityFor(NPC npc)
        {
            var suburban = npc.Region == EMapRegion.Suburbia || npc.Region == EMapRegion.Uptown;
            var t = StableUnitHash(npc.ID);
            return suburban
                ? Mathf.Lerp(Config.SuburbanAffinityMin.Value, Config.SuburbanAffinityMax.Value, t)
                : Mathf.Lerp(Config.OtherAffinityMin.Value, Config.OtherAffinityMax.Value, t);
        }

        public static bool HasEntry(CustomerAffinityData data) =>
            data?.ProductAffinities != null && data.ProductAffinities.ToArray().Any(a => a != null && a.DrugType == OpioidSlot);

        private static bool AddIfMissing(CustomerAffinityData data, float affinity)
        {
            if (data?.ProductAffinities == null || HasEntry(data))
                return false;

            data.ProductAffinities.Add(new ProductTypeAffinity { DrugType = OpioidSlot, Affinity = affinity });
            return true;
        }

        /// <summary>FNV-1a of the ID, mapped to [0, 1). string.GetHashCode is randomised per process, so not usable.</summary>
        private static float StableUnitHash(string id)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var c in id ?? string.Empty)
                    hash = (hash ^ c) * 16777619u;
                return (hash % 10000u) / 10000f;
            }
        }
    }
}
