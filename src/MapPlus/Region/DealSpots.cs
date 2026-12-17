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
            new() { Name = "Sunset Shores lifeguard tower", Description = "by the lifeguard tower on Sunset Shores beach", StandPoint = new Vector3(62f, -2.6f, 178.5f) },
            new() { Name = "Behind the Sunset Shores Gas-Mart", Description = "behind the Gas-Mart in Sunset Shores", StandPoint = new Vector3(13f, -0.05f, 122f) },
            new() { Name = "Shore Drive turnaround", Description = "at the turnaround at the end of Shore Drive", StandPoint = new Vector3(10f, 0.05f, 141f) },
            new() { Name = "Sunset Shores beach steps", Description = "at the bottom of the beach steps in Sunset Shores", StandPoint = new Vector3(7f, -2.4f, 172f) },
            new() { Name = "Sunset Drive park", Description = "in the little park on Sunset Drive", StandPoint = new Vector3(76f, -0.05f, 120f) },
            new() { Name = "Shore Drive Estate gate", Description = "outside the gate of the Shore Drive Estate", StandPoint = new Vector3(160f, 0.05f, 136.5f) },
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
