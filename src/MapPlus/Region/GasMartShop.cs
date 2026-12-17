using Il2CppScheduleOne.UI.Shop;
using MapPlus.World;
using MelonLoader;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// The Sunset Shores Gas-Mart's shop: a copy of the game's Gas-Mart (West) shop screen with its own name and shop
    /// code (the game saves shops by code), so it sells the same things the same way. Its clerk opens it.
    /// </summary>
    internal static class GasMartShop
    {
        /// <summary>As short as the game's "Gas-Mart (Central)": the shop title has no room for "Sunset Shores".</summary>
        public const string ShopName = "Gas-Mart (Beach)";
        public const string ShopCode = "gas_mart_sunset_shores";

        public static ShopInterface Shop { get; private set; }

        public static void Build(MelonLogger.Instance log)
        {
            if (Shop != null)
                return;
            var original = GameObject.Find("UI/Shops/GasStationInterface (West)") ?? GameObject.Find("UI/Shops/GasStationInterface (Central)");
            if (original == null)
            {
                log.Warning("Gas-Mart shop screen not found; the Sunset Shores Gas-Mart sells nothing.");
                return;
            }
            var copy = Object.Instantiate(original, ObjectCloner.StagingRoot, false);
            copy.name = "GasStationInterface (Sunset Shores)";
            var shop = copy.GetComponent<ShopInterface>();
            shop.ShopName = ShopName;
            shop.ShopCode = ShopCode;
            // The copy carries the original's listing cards (built in its Start); its own Start builds them again.
            if (shop.ListingContainer != null)
                for (var i = shop.ListingContainer.childCount - 1; i >= 0; i--)
                    if (shop.ListingContainer.GetChild(i).GetComponent<ListingUI>() != null)
                        Object.DestroyImmediate(shop.ListingContainer.GetChild(i).gameObject);
            shop.listingUI?.Clear(); // it pointed at the copied cards; Start fills it again
            copy.transform.SetParent(original.transform.parent, false); // wakes it up (registers the shop)
            Shop = shop;
            log.Msg($"{ShopName} shop: {shop.Listings.Count} listings.");
        }

        public static void Open()
        {
            if (Shop != null && !Shop.IsOpen)
                Shop.SetIsOpen(true);
        }

        public static void Reset() => Shop = null;
    }
}
