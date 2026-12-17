using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Economy;
using MapPlus.World;
using MelonLoader;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// The region's deal locations (the game's DeliveryLocation: where customers meet the player for a deal), named
    /// and described the way the game words its own ("behind the western Gas Mart", "at the north waterfront").
    /// GUIDs are derived from the names, so contracts saved at them load again.
    /// </summary>
    internal static class DealSpots
    {
        public sealed class Spot
        {
            public string Name;
            public string Description;
            public Vector3 StandPoint;
        }

        public static readonly Spot[] Spots =
        {
            new() { Name = "Sunset Shores lifeguard tower", Description = "by the lifeguard tower on Sunset Shores beach", StandPoint = Layout.BeachPoint(0.585f, 6f) },
            new() { Name = "Shore Stop loading docks", Description = "by the loading docks at the Shore Stop", StandPoint = new Vector3(Town.DockApron.center.x, Layout.GroundY + 0.05f, Town.DockApron.yMin + 1.5f) },
            new() { Name = "Sunset Shores boardwalk", Description = "at the top of the boardwalk by the Shore Drive Estate", StandPoint = new Vector3(Town.WestX + 1f, Layout.GroundY + 0.05f, Town.NorthZ + Town.RoadHalf + 2f) },
            new() { Name = "Sunset Shores north beach", Description = "on the north beach below the Shore Drive Estate", StandPoint = Layout.BeachPoint(0.36f, 7f) },
            new() { Name = "Sunset Drive park", Description = "in the little park on Sunset Drive", StandPoint = new Vector3(80f, Layout.GroundY, 129.5f) },
            new() { Name = "Shore Drive Estate gate", Description = "outside the gate of the Shore Drive Estate", StandPoint = new Vector3(Town.EstateCourt.xMax + 1.5f, Layout.GroundY + 0.05f, Town.NorthZ + Town.RoadHalf + 1f) },
        };

        public static readonly List<DeliveryLocation> Locations = new();

        public static void Build(Transform parent, MelonLogger.Instance log)
        {
            Locations.Clear();
            var root = new GameObject("Deal Locations").transform;
            root.SetParent(parent, false);
            foreach (var spot in Spots)
            {
                var go = new GameObject(spot.Name);
                go.transform.SetParent(ObjectCloner.StagingRoot, false);
                go.transform.position = spot.StandPoint;
                var stand = new GameObject("CustomerStandPoint").transform;
                stand.SetParent(go.transform, false);
                var teleport = new GameObject("TeleportPoint").transform;
                teleport.SetParent(go.transform, false);
                teleport.localPosition = new Vector3(0f, 0f, -3f);

                var location = go.AddComponent<DeliveryLocation>();
                location.LocationName = spot.Name;
                location.LocationDescription = spot.Description;
                location.CustomerStandPoint = stand;
                location.TeleportPoint = teleport;
                location.StaticGUID = SunsetShores.StableGuid("mapplus:deal:" + spot.Name).ToString();
                go.transform.SetParent(root, true); // wakes it up (registers the GUID)
                Locations.Add(location);
            }
            log.Msg($"Sunset Shores deal locations: {Locations.Count}.");
        }

        /// <summary>Gives the region its deal locations (customers pick theirs from this list).</summary>
        public static void AssignTo(Il2CppScheduleOne.Map.MapRegionData data)
        {
            if (data != null && Locations.Count > 0)
                data.RegionDeliveryLocations = new Il2CppReferenceArray<DeliveryLocation>(Locations.Where(l => l != null).ToArray());
        }
    }
}
