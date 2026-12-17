using System;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// Where things stand in Sunset Shores. Sunset Drive comes in from the Downtown waterfront and becomes the west
    /// side of Shore Drive, a loop round the Shore Stop (the Gas-Mart and Handy Hank's in one building). The houses
    /// stand outside the loop with their backs to the beach; the Shore Drive Estate takes the north tip.
    /// </summary>
    internal static class Town
    {
        /// <summary>Road surface height (the Downtown roads are at 0).</summary>
        public const float RoadY = 0f;
        public const float DowntownRoadZ = 91f;

        /// <summary>Shore Drive, the loop (road centre lines). Sunset Drive is its west side and runs on south to Downtown.</summary>
        public const float WestX = 51.5f, EastX = 111.5f, SouthZ = 141f, NorthZ = 171f;

        /// <summary>Half the width of a road piece with its sidewalks: 3 m of asphalt and a 2 m sidewalk each side.</summary>
        public const float RoadHalf = 5f;

        /// <summary>
        /// The road centre lines: Sunset Drive from the wharf (the Downtown T's north edge) and the loop. Corners
        /// are taken square; the bends lie inside them.
        /// </summary>
        public static readonly (Vector2 A, Vector2 B)[] RoadLines =
        {
            (new Vector2(WestX, DowntownRoadZ + RoadHalf), new Vector2(WestX, NorthZ)),
            (new Vector2(WestX, NorthZ), new Vector2(EastX, NorthZ)),
            (new Vector2(EastX, NorthZ), new Vector2(EastX, SouthZ)),
            (new Vector2(EastX, SouthZ), new Vector2(WestX, SouthZ)),
        };

        /// <summary>Metres from (x, z) to the outer edge of the nearest sidewalk (negative on the road itself).</summary>
        public static float RoadEdgeDistance(float x, float z)
        {
            var best = float.MaxValue;
            foreach (var (a, b) in RoadLines)
            {
                float dx = b.x - a.x, dz = b.y - a.y;
                var len2 = dx * dx + dz * dz;
                var t = len2 > 0f ? ((x - a.x) * dx + (z - a.y) * dz) / len2 : 0f;
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                var px = a.x + dx * t - x;
                var pz = a.y + dz * t - z;
                var d2 = px * px + pz * pz;
                if (d2 < best)
                    best = d2;
            }
            return MathF.Sqrt(best) - RoadHalf;
        }

        public enum Role { Couple, Single, Dealer }

        /// <summary>A house lot: which of the game's houses stands there, where its front is and which way it faces.</summary>
        public sealed class Lot
        {
            public string Name;
            /// <summary>Path of one of the game's houses (the object carrying its NPCEnterableBuilding).</summary>
            public string Template;
            /// <summary>Middle of the house's front, at the front-yard edge (world x, z).</summary>
            public Vector2 Front;
            /// <summary>The way the front faces (yaw: 0 north, 90 east, 180 south, 270 west).</summary>
            public float Facing;
            public Role Role;
            /// <summary>Siding colour, trim colour and roof colour.</summary>
            public Color Walls, Trim, Roof;

            /// <summary>A point on the front walk, a few metres out from the door: where residents appear and NPCs aim for.</summary>
            public Vector3 Walk
            {
                get
                {
                    var dir = Quaternion.Euler(0f, Facing, 0f) * Vector3.forward;
                    return new Vector3(Front.x + dir.x * 2.5f, Layout.GroundY + 0.1f, Front.y + dir.z * 2.5f);
                }
            }
        }

        private const string Suburbia = "Map/Hyland Point/Region_Suburbia/";
        private const string Westville = "Map/Hyland Point/Region_Westville/";

        // Beach-house colours: faded pastels, white trim, weathered roofs
        private static readonly Color White = new(0.95f, 0.95f, 0.93f);
        private static readonly Color SlateRoof = new(0.36f, 0.38f, 0.41f);
        private static readonly Color CedarRoof = new(0.55f, 0.43f, 0.34f);
        private static readonly Color GreyRoof = new(0.62f, 0.62f, 0.6f);
        private static readonly Color TealRoof = new(0.34f, 0.46f, 0.47f);

        /// <summary>
        /// The nine houses, clockwise from the south-west (the Estate is the tenth): five for couples, three for
        /// singles and the dealer's cabin. Every one is a different house of the game's.
        /// </summary>
        public static readonly Lot[] Lots =
        {
            // West side, facing Sunset Drive
            new() { Name = "1 Shore Drive", Template = Suburbia + "Carl's House", Front = new(44f, 130f), Facing = 90f, Role = Role.Single,
                Walls = new Color(0.98f, 0.9f, 0.68f), Trim = White, Roof = GreyRoof },
            new() { Name = "3 Shore Drive", Template = Suburbia + "Holt House", Front = new(44.5f, 147.5f), Facing = 90f, Role = Role.Couple,
                Walls = new Color(0.68f, 0.86f, 0.82f), Trim = White, Roof = SlateRoof },
            new() { Name = "5 Shore Drive", Template = Suburbia + "Kennedy House", Front = new(44f, 164f), Facing = 90f, Role = Role.Single,
                Walls = new Color(0.96f, 0.74f, 0.66f), Trim = White, Roof = CedarRoof },
            // North-west, beside the Estate
            new() { Name = "7 Shore Drive", Template = Westville + "George and Molly's House", Front = new(45f, 184f), Facing = 90f, Role = Role.Couple,
                Walls = new Color(0.74f, 0.84f, 0.94f), Trim = White, Roof = SlateRoof },
            // North-east, beside the Estate
            new() { Name = "9 Shore Drive", Template = Suburbia + "Thompson house/House_C_1", Front = new(119f, 188f), Facing = 180f, Role = Role.Couple,
                Walls = new Color(0.97f, 0.96f, 0.92f), Trim = new Color(0.36f, 0.55f, 0.66f), Roof = TealRoof },
            // East side, facing the loop
            new() { Name = "11 Shore Drive", Template = Suburbia + "Knight House", Front = new(118f, 172.5f), Facing = 270f, Role = Role.Couple,
                Walls = new Color(0.82f, 0.8f, 0.92f), Trim = White, Roof = GreyRoof },
            new() { Name = "13 Shore Drive", Template = Suburbia + "Stevenson House", Front = new(118.5f, 155f), Facing = 270f, Role = Role.Single,
                Walls = new Color(0.78f, 0.92f, 0.76f), Trim = White, Roof = SlateRoof },
            new() { Name = "15 Shore Drive", Template = Suburbia + "Wilkinson House", Front = new(118f, 139f), Facing = 270f, Role = Role.Couple,
                Walls = new Color(0.62f, 0.83f, 0.88f), Trim = White, Roof = CedarRoof },
            // South, between the loop and the wharf
            new() { Name = "2 Sunset Drive", Template = Suburbia + "Wei's Cabin", Front = new(63.5f, 128.5f), Facing = 270f, Role = Role.Dealer,
                Walls = new Color(0.72f, 0.66f, 0.58f), Trim = new Color(0.86f, 0.84f, 0.8f), Roof = GreyRoof },
        };

        // ------------------------------------------------------------------------------------------ the Shore Stop

        /// <summary>The Shore Stop building (inside the loop): its west front faces Sunset Drive across the pumps.</summary>
        public static readonly Rect Store = new(70f, 147.6f, 33f, 17f);

        /// <summary>The whole block inside the loop, sidewalk edge to sidewalk edge: all of it paved.</summary>
        public static readonly Rect Block = Rect.MinMaxRect(WestX + RoadHalf, SouthZ + RoadHalf, EastX - RoadHalf, NorthZ - RoadHalf);

        /// <summary>The forecourt with the canopy and pumps, between Sunset Drive and the store front.</summary>
        public static readonly Rect Forecourt = Rect.MinMaxRect(Block.xMin, Block.yMin, Store.xMin, Block.yMax);

        /// <summary>Where the hardware half begins (east of this x).</summary>
        public const float HardwareStartX = 87f;

        /// <summary>
        /// The loading docks' apron: asphalt from the loop's south side (its sidewalk gives way to a driveway here)
        /// up to the dock doors in the hardware half's south wall, and on round the store's east side.
        /// </summary>
        public static readonly Rect DockApron = Rect.MinMaxRect(HardwareStartX - 0.5f, SouthZ + 3f, Block.xMax, Store.yMin + 6.4f);

        // ------------------------------------------------------------------------------------------ the Estate

        public const string EstateName = "Shore Drive Estate";

        /// <summary>The Estate's house (north of the loop, facing south over its motor court).</summary>
        public static readonly Rect Estate = new(58f, 186f, 46f, 19f);

        /// <summary>The motor court between the loop and the Estate, with its six parking spaces.</summary>
        public static readonly Rect EstateCourt = new(58f, NorthZ + RoadHalf, 46f, 186f - (NorthZ + RoadHalf));
    }
}
