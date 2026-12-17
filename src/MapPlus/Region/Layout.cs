using System;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// Where everything in Sunset Shores goes (world metres; x east, z north). The land fills the southern part of
    /// the bay north of Downtown/Uptown; its north side is the beach. Measured against the game in docs/MapPlus.md.
    /// </summary>
    internal static class Layout
    {
        /// <summary>The bay's water surface (Map/StylizedWater2_Ocean).</summary>
        public const float WaterY = -6.5f;

        /// <summary>Ground level: just under the Downtown wharf deck and roads (y 0).</summary>
        public const float GroundY = -0.05f;

        /// <summary>Northtown's waterfront level, which the land ramps down to in the west.</summary>
        public const float NorthtownY = -4f;

        /// <summary>The grass ramp from Northtown's waterfront (x -7) up to ground level (x 8), west of Shore Drive's end.</summary>
        public const float RampStartX = -7f, RampEndX = 8f;

        /// <summary>The terrain area MapPlus may change (anything outside is never touched).</summary>
        public const float MinX = -14f, MaxX = 216f, MinZ = 100f, MaxZ = 214f;

        /// <summary>
        /// The dune line (grass gives way to sand), west to east. North of it the beach falls to the water over
        /// <see cref="BeachWidth"/> metres.
        /// </summary>
        public static readonly Vector2[] DuneLine =
        {
            new(-14f, 162f), new(2f, 166f), new(14f, 170f), new(40f, 171.5f), new(80f, 172f), new(120f, 173f),
            new(134f, 174f), new(140f, 184f), new(170f, 185f), new(194f, 184f), new(208f, 178f), new(216f, 172f),
        };

        /// <summary>Dune line to waterline: a 3 m bank, then a long gentle slope of sand.</summary>
        public const float BeachWidth = 21f;

        /// <summary>
        /// The south boundary of the new land, west to east: the existing shores (Northtown's coast, the Downtown
        /// wharf, the Uptown cliffs). South of it the terrain is the game's own.
        /// </summary>
        public static readonly Vector2[] SouthShore =
        {
            new(-14f, 150f), new(-4f, 140f), new(-1f, 112f), new(8f, 104f), new(80f, 104f), new(92f, 113f),
            new(104f, 125f), new(112f, 128f), new(165f, 130f), new(180f, 137f), new(200f, 148f), new(216f, 155f),
        };

        /// <summary>z of a west-to-east polyline at x (clamped at the ends).</summary>
        public static float CurveZ(Vector2[] curve, float x)
        {
            if (x <= curve[0].x)
                return curve[0].y;
            for (var i = 1; i < curve.Length; i++)
                if (x <= curve[i].x)
                    return Fast.Lerp(curve[i - 1].y, curve[i].y, Fast.InverseLerp(curve[i - 1].x, curve[i].x, x));
            return curve[curve.Length - 1].y;
        }

        /// <summary>Ground height of the dry land at x (the west ramp, else <see cref="GroundY"/>).</summary>
        public static float LandY(float x) =>
            Fast.Lerp(NorthtownY, GroundY, Fast.SmoothStep(0f, 1f, Fast.InverseLerp(RampStartX, RampEndX, x)));

        /// <summary>
        /// Target terrain height at (x, z), or null where MapPlus leaves the game's terrain alone. Dry land, then
        /// the beach: a short bank, a long gentle slope into the water, and a drop to the seabed (y -10).
        /// </summary>
        public static float? TargetY(float x, float z)
        {
            if (x < MinX || x > MaxX || z < MinZ || z > MaxZ)
                return null;
            if (z < CurveZ(SouthShore, x) - 6f)
                return null;
            var land = LandY(x);
            var s = z - CurveZ(DuneLine, x); // metres north of the dune line
            if (s <= 0f)
                return land;
            const float bankFoot = -2.0f;
            var foot = Math.Min(land, bankFoot);
            if (s <= 3f)
                return Fast.Lerp(land, foot, Fast.SmoothStep(0f, 1f, s / 3f));
            if (s <= BeachWidth)
            {
                // Sand falls gently, then a little faster at the water's edge
                var t = (s - 3f) / (BeachWidth - 3f);
                return Fast.Lerp(foot, WaterY - 0.35f, t * (0.75f + 0.25f * t));
            }
            if (s <= BeachWidth + 12f)
                return Fast.Lerp(WaterY - 0.35f, -10f, Fast.SmoothStep(0f, 1f, (s - BeachWidth) / 12f));
            return -10f;
        }

        /// <summary>Sand weight at (x, z): 0 on the grass, 1 on the beach (and under the water near it).</summary>
        public static float SandWeight(float x, float z)
        {
            var s = z - CurveZ(DuneLine, x);
            return Fast.SmoothStep(0f, 1f, Fast.InverseLerp(-0.5f, 1.5f, s));
        }

        /// <summary>Seabed weight (blends the sand into the game's seabed out in the water).</summary>
        public static float SeabedWeight(float x, float z)
        {
            var s = z - CurveZ(DuneLine, x);
            return Fast.SmoothStep(0f, 1f, Fast.InverseLerp(BeachWidth + 4f, BeachWidth + 14f, s));
        }
    }
}
