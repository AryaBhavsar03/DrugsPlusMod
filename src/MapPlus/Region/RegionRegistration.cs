using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using MapPlus.World;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// Makes Sunset Shores the game's 7th region: a <see cref="MapRegionData"/> appended to <see cref="Map.Regions"/>
    /// (EMapRegion 6) with polygon bounds under Map/Region Bounds, so <see cref="Map.GetRegionFromPosition"/>,
    /// Player.CurrentRegion, the unlock flow and everything that looks regions up by value know it.
    /// </summary>
    internal static class RegionRegistration
    {
        public const EMapRegion RegionId = (EMapRegion)6;
        public const string RegionName = "Sunset Shores";

        /// <summary>One rank after Uptown (Baron I): the final region.</summary>
        public static FullRank RankRequirement => new(ERank.Kingpin, 1);

        /// <summary>Starting cartel influence, like the game's later regions (Uptown starts at 0.775).</summary>
        public const float DefaultInfluence = 0.6f;

        /// <summary>
        /// The region's bounds (x, z). They fill the gap between Northtown's east edge, Downtown's and Uptown's north
        /// edges (the game's own polygons, which win where they overlap since they come first) and the bay.
        /// </summary>
        public static readonly Vector2[] Bounds =
        {
            new(6.8f, 113.2f), new(26.4f, 113.2f), new(27f, 112.5f), new(96.2f, 128.1f), new(161.4f, 134.3f),
            new(178f, 137f), new(200f, 148f), new(216f, 156f), new(216f, 214f), new(-14f, 214f), new(-14f, 181f),
            new(-0.1f, 180f),
        };

        public static MapRegionData Data { get; private set; }

        public static bool Register(MelonLogger.Instance log)
        {
            var map = Map.Instance;
            if (map == null)
            {
                log.Warning("Map not found; Sunset Shores is not a region.");
                return false;
            }
            for (var i = 0; i < map.Regions.Length; i++)
            {
                if (map.Regions[i].Region == RegionId)
                {
                    Data = map.Regions[i];
                    return true;
                }
            }

            var data = new MapRegionData
            {
                Region = RegionId,
                Name = RegionName,
                UnlockedByDefault = false,
                RankRequirement = RankRequirement,
                StartingNPCs = new Il2CppReferenceArray<NPC>(0),
                RegionDeliveryLocations = new Il2CppReferenceArray<DeliveryLocation>(0),
                RegionBounds = MakeBounds(),
            };
            data.RegionSprite = map.GetRegionData(EMapRegion.Uptown)?.RegionSprite; // replaced by RegionArt once rendered
            DealSpots.AssignTo(data);

            // Neighbours, both ways
            data.AdjacentRegions = new Il2CppReferenceArray<MapRegionData.RegionContainer>(
                new[] { EMapRegion.Uptown, EMapRegion.Downtown, EMapRegion.Northtown }
                    .Select(r => new MapRegionData.RegionContainer { Region = r }).ToArray());
            foreach (var neighbour in new[] { EMapRegion.Uptown, EMapRegion.Downtown, EMapRegion.Northtown })
            {
                var n = map.GetRegionData(neighbour);
                if (n == null)
                    continue;
                var list = n.AdjacentRegions?.ToList() ?? new System.Collections.Generic.List<MapRegionData.RegionContainer>();
                if (list.All(c => c.Region != RegionId))
                {
                    list.Add(new MapRegionData.RegionContainer { Region = RegionId });
                    n.AdjacentRegions = new Il2CppReferenceArray<MapRegionData.RegionContainer>(list.ToArray());
                }
            }

            var regions = new Il2CppReferenceArray<MapRegionData>(map.Regions.Length + 1);
            for (var i = 0; i < map.Regions.Length; i++)
                regions[i] = map.Regions[i];
            regions[map.Regions.Length] = data;
            map.Regions = regions;
            Data = data;

            log.Msg($"Sunset Shores registered as region {(int)RegionId} (unlocks at {RankRequirement.ToString()}).");
            return true;
        }

        public static void Reset() => Data = null;

        /// <summary>
        /// Keeps the region's runtime state in line (called every second): its cartel influence entry (the save loader
        /// rebuilds the list) and the unlock, once the player has the rank.
        /// </summary>
        public static void Tick()
        {
            if (Data == null)
                return;
            EnsureInfluence();
            EnsureStartingNpc();
            if (!Data.IsUnlocked && LevelManager.InstanceExists && LevelManager.Instance.GetFullRank() >= RankRequirement)
                Data.SetUnlocked();
        }


        /// <summary>The region's first customer (the game gives each region one), once the residents exist.</summary>
        private static void EnsureStartingNpc()
        {
            if (Data.StartingNPCs != null && Data.StartingNPCs.Length > 0)
                return;
            foreach (var npc in NPCManager.NPCRegistry)
            {
                string id = null;
                try
                {
                    id = npc?.ID;
                }
                catch
                {
                    // prefab templates throw
                }
                if (id != MapPlus.Npcs.Residents.StartingCustomer)
                    continue;
                Data.StartingNPCs = new Il2CppReferenceArray<NPC>(new[] { npc });
                return;
            }
        }
        private static void EnsureInfluence()
        {
            var influence = Object.FindObjectOfType<CartelInfluence>();
            if (influence == null)
                return;
            var list = influence.regionInfluence;
            if (list == null)
                return;
            for (var i = 0; i < list.Count; i++)
                if (list[i].Region == RegionId)
                    return;
            list.Add(new CartelInfluence.RegionInfluenceData(RegionId, DefaultInfluence));

            var defaults = influence.DefaultRegionInfluence;
            if (defaults != null && defaults.All(d => d.Region != RegionId))
            {
                var extended = new Il2CppReferenceArray<CartelInfluence.RegionInfluenceData>(defaults.Length + 1);
                for (var i = 0; i < defaults.Length; i++)
                    extended[i] = defaults[i];
                extended[defaults.Length] = new CartelInfluence.RegionInfluenceData(RegionId, DefaultInfluence);
                influence.DefaultRegionInfluence = extended;
            }
        }

        /// <summary>A PolygonalZone under Map/Region Bounds, like the game's six.</summary>
        private static PolygonalZone MakeBounds()
        {
            var go = new GameObject(RegionName);
            go.transform.SetParent(ObjectCloner.StagingRoot, false);
            foreach (var p in Bounds)
            {
                var point = new GameObject("Point").transform;
                point.SetParent(go.transform, false);
                point.position = new Vector3(p.x, 0f, p.y);
            }
            var zone = go.AddComponent<PolygonalZone>();
            zone.PointContainer = go.transform;
            zone.IsClosed = true;
            zone.VerticalSize = 0f;
            var parent = GameObject.Find("Map/Region Bounds");
            go.transform.SetParent(parent != null ? parent.transform : null, true); // wakes it up (Awake reads the points)
            return zone;
        }
    }
}
