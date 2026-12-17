using Il2CppScheduleOne.UI.Shop;
using MapPlus.World;
using MelonLoader;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// A copy of one of the game's shop screens with its own name and shop code (the game saves shops by code), so
    /// it sells the same things the same way. A clerk opens it.
    /// </summary>
    internal sealed class ShopCopy
    {
        public string Name;
        public string Code;
        public string Original;
        public string Fallback;

        public ShopInterface Shop { get; private set; }

        public void Build(MelonLogger.Instance log)
        {
            if (Shop != null)
                return;
            var original = GameObject.Find(Original) ?? GameObject.Find(Fallback);
            if (original == null)
            {
                log.Warning($"Shop screen {Original} not found; {Name} sells nothing.");
                return;
            }
            var copy = Object.Instantiate(original, ObjectCloner.StagingRoot, false);
            var space = original.name.IndexOf(' ');
            copy.name = (space > 0 ? original.name.Substring(0, space) : original.name) + " (Sunset Shores)";
            var shop = copy.GetComponent<ShopInterface>();
            shop.ShopName = Name;
            shop.ShopCode = Code;
            // The copy carries the original's listing cards (built in its Start); its own Start builds them again.
            if (shop.ListingContainer != null)
                for (var i = shop.ListingContainer.childCount - 1; i >= 0; i--)
                    if (shop.ListingContainer.GetChild(i).GetComponent<ListingUI>() != null)
                        Object.DestroyImmediate(shop.ListingContainer.GetChild(i).gameObject);
            shop.listingUI?.Clear(); // it pointed at the copied cards; Start fills it again
            copy.transform.SetParent(original.transform.parent, false); // wakes it up (registers the shop)
            // goods too big to carry go into a vehicle in the Shore Stop's loading bays (the copy pointed at the original's)
            if (World.ShoreStop.LoadingBayDetector != null)
                shop.LoadingBayDetector = World.ShoreStop.LoadingBayDetector;
            Shop = shop;
            log.Msg($"{Name} shop: {shop.Listings.Count} listings.");
        }

        public void Open()
        {
            if (Shop != null && !Shop.IsOpen)
                Shop.SetIsOpen(true);
        }

        public void Reset() => Shop = null;
    }

    /// <summary>The Shore Stop's two shops: the Gas-Mart and Handy Hank's, each run from its own counter.</summary>
    internal static class StoreShops
    {
        /// <summary>Names as short as the game's "Gas-Mart (Central)": the shop title has no room for "Sunset Shores".</summary>
        public static readonly ShopCopy GasMart = new()
        {
            Name = "Gas-Mart (Beach)", Code = "gas_mart_sunset_shores",
            Original = "UI/Shops/GasStationInterface (West)", Fallback = "UI/Shops/GasStationInterface (Central)",
        };

        public static readonly ShopCopy Hardware = new()
        {
            Name = "Handy Hank's (Beach)", Code = "handy_hanks_sunset_shores",
            Original = "UI/Shops/HardwareStoreInterface (Central)", Fallback = "UI/Shops/HardwareStoreInterface (North Store)",
        };

        public static void Build(MelonLogger.Instance log)
        {
            GasMart.Build(log);
            Hardware.Build(log);
        }

        public static void Reset()
        {
            GasMart.Reset();
            Hardware.Reset();
        }
    }
}
