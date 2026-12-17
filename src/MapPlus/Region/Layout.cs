using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapPlus.Region
{
    /// <summary>
    /// The shape of Sunset Shores (world metres; x east, z north): a rounded peninsula that pops out of the bay
    /// between the Downtown wharf and the foot of the Uptown cliffs, with water on both sides and a sand beach all
    /// the way round. The coast is a smooth curve through <see cref="CoastPoints"/>; the beach is a band inside it
    /// whose width varies along the shore, so no two stretches look alike.
    /// </summary>
    internal static class Layout
    {
        /// <summary>The bay's water surface (Map/StylizedWater2_Ocean).</summary>
        public const float WaterY = -6.5f;

        /// <summary>Ground level: just under the Downtown wharf deck and roads (y 0).</summary>
        public const float GroundY = -0.05f;

        /// <summary>The terrain area MapPlus may change (anything outside is never touched).</summary>
        public const float MinX = 0f, MaxX = 172f, MinZ = 88f, MaxZ = 238f;

        /// <summary>
        /// The waterline, clockwise from the Downtown wharf (west) round the north tip to the foot of the Uptown
        /// cliffs (east). Northtown's shore is 8-12 m west of the west coast: a narrow channel, as drawn.
        /// </summary>
        public static readonly Vector2[] CoastPoints =
        {
            new(42f, 97f), new(31f, 106f), new(21f, 118f), new(15f, 134f), new(13f, 152f), new(14f, 170f), new(16f, 188f),
            new(24f, 204f), new(40f, 216f), new(62f, 223f), new(86f, 225f), new(108f, 221f), new(127f, 212f), new(141f, 199f),
            new(150f, 183f), new(155f, 166f), new(156f, 150f), new(152f, 138f), new(146f, 132f),
        };

        /// <summary>
        /// Closes the coast through the mainland (the Uptown cliff foot, the Downtown waterfront): no beach along
        /// these, the land simply meets the game's ground.
        /// </summary>
        private static readonly Vector2[] InlandPoints = { new(150f, 124f), new(100f, 118f), new(88f, 96f), new(44f, 92f) };

        /// <summary>Level grass kept beside every sidewalk, wherever the beach comes close (Sunset Drive by the wharf).</summary>
        public const float RoadVerge = 2f;

        // Level ground under buildings: (centre, half size, cos, sin of the turn)
        private static readonly List<(Vector2 Center, Vector2 Half, float Cos, float Sin)> Pads = new();

        /// <summary>
        /// Keeps the ground level under a building and its yard (world centre, size along its own axes, yaw) and
        /// <see cref="RoadVerge"/> metres round it, falling away beyond like a road's verge: no house overhangs the
        /// beach. Pads must be added before the land is raised.
        /// </summary>
        public static void AddPad(Vector2 center, Vector2 size, float yaw)
        {
            var rad = -yaw * MathF.PI / 180f;
            Pads.Add((center, size * 0.5f, MathF.Cos(rad), MathF.Sin(rad)));
        }

        public static void ClearPads() => Pads.Clear();

        /// <summary>
        /// Metres from (x, z) to the nearest level ground that must stay level: a road's sidewalk edge or a
        /// building's pad (negative or zero on it). The Downtown waterfront south of the wharf is the game's own.
        /// </summary>
        public static float FlatDistance(float x, float z)
        {
            var best = float.MaxValue;
            foreach (var (c, half, cos, sin) in Pads)
            {
                var dx = x - c.x;
                var dz = z - c.y;
                var ex = Math.Max(0f, Math.Abs(dx * cos + dz * sin) - half.x);
                var ez = Math.Max(0f, Math.Abs(-dx * sin + dz * cos) - half.y);
                var d = MathF.Sqrt(ex * ex + ez * ez);
                if (d < best)
                    best = d;
            }
            if (z >= Town.DowntownRoadZ + 3f)
                best = Math.Min(best, Town.RoadEdgeDistance(x, z));
            return best;
        }

        /// <summary>How steeply the ground falls away beyond a road's verge where the beach is close (rise over run).</summary>
        private const float Embankment = 0.65f;

        // ------------------------------------------------------------------------------------------ queries

        /// <summary>
        /// Target terrain height at (x, z), or null where MapPlus leaves the game's terrain alone. Dry land, then
        /// the beach: a short dune bank, a slope of sand into the water, and a drop to the seabed (y -10). Next to
        /// a road the ground stays level for <see cref="RoadVerge"/> metres past the sidewalk and then falls away no
        /// steeper than an embankment, so no sidewalk ever hangs over the beach.
        /// </summary>
        public static float? TargetY(float x, float z)
        {
            if (x < MinX || x > MaxX || z < MinZ || z > MaxZ)
                return null;
            var shore = ShoreY(x, z);
            var r = FlatDistance(x, z);
            if (r > RoadVerge + 13f)
                return shore;
            var bank = GroundY - Math.Max(0f, r - RoadVerge) * Embankment;
            return shore.HasValue ? Math.Max(shore.Value, bank) : bank;
        }

        /// <summary>The land and beach alone, roads left out.</summary>
        private static float? ShoreY(float x, float z)
        {
            var (d, s) = Sample(x, z);
            if (d < -14f)
                return null;
            var w = BeachWidth(s);
            if (d >= w)
                return GroundY;
            // one smooth curve from the grass down to the waterline: rounded at the top, flattening out at the water
            if (d >= 0f)
                return Fast.Lerp(GroundY, WaterY - 0.35f, Fast.SmoothStep(0f, 1f, (w - d) / w));
            if (d >= -12f)
                return Fast.Lerp(WaterY - 0.35f, -10f, Fast.SmoothStep(0f, 1f, -d / 12f));
            return -10f;
        }

        /// <summary>True on dry, flat land (not the beach), with <paramref name="margin"/> metres to spare.</summary>
        public static bool IsLand(float x, float z, float margin = 0f)
        {
            if (x < MinX || x > MaxX || z < MinZ || z > MaxZ)
                return false;
            var (d, s) = Sample(x, z);
            return d >= BeachWidth(s) + margin || FlatDistance(x, z) < RoadVerge - margin;
        }

        /// <summary>Sand weight at (x, z): 0 on the grass (and the road verges), 1 on the beach and under the water near it.</summary>
        public static float SandWeight(float x, float z)
        {
            var (d, s) = Sample(x, z);
            var w = BeachWidth(s);
            var sand = Fast.SmoothStep(0f, 1f, Fast.InverseLerp(w + 0.5f, w - 1.5f, d));
            return sand * Fast.SmoothStep(0f, 1f, Fast.InverseLerp(RoadVerge - 0.5f, RoadVerge + 2.5f, FlatDistance(x, z)));
        }

        /// <summary>Seabed weight (blends the sand into the game's seabed out in the water).</summary>
        public static float SeabedWeight(float x, float z)
        {
            var (d, _) = Sample(x, z);
            return Fast.SmoothStep(0f, 1f, Fast.InverseLerp(-4f, -14f, d));
        }

        /// <summary>Metres inland from the waterline (negative out in the water).</summary>
        public static float CoastDistance(float x, float z) => Sample(x, z).D;

        /// <summary>Beach width at a point (from the waterline to the grass).</summary>
        public static float BeachWidthAt(float x, float z) => BeachWidth(Sample(x, z).S);

        /// <summary>A point on the beach: <paramref name="t"/> runs 0..1 along the coast (wharf to cliffs); <paramref name="inland"/> metres from the water.</summary>
        public static Vector3 BeachPoint(float t, float inland)
        {
            var coast = Coast;
            var target = Fast.Clamp01(t) * CoastLength;
            var i = 0;
            while (i < coast.Count - 2 && CoastArc[i + 1] < target)
                i++;
            var seg = Fast.InverseLerp(CoastArc[i], CoastArc[i + 1], target);
            var p = Vector2.LerpUnclamped(coast[i], coast[i + 1], seg);
            var along = (coast[i + 1] - coast[i]).normalized;
            var inward = new Vector2(along.y, -along.x); // clockwise coast: the land is on the right
            var q = p + inward * inland;
            return new Vector3(q.x, TargetY(q.x, q.y) ?? WaterY, q.y);
        }

        /// <summary>The direction from a beach point toward the water (unit, on the ground plane).</summary>
        public static Vector3 Seaward(float t)
        {
            var a = BeachPoint(t, 0f);
            var b = BeachPoint(Math.Min(1f, t + 0.002f), 0f);
            var along = new Vector2(b.x - a.x, b.z - a.z).normalized;
            return new Vector3(-along.y, 0f, along.x);
        }

        /// <summary>Beach width along the coast (s = metres from the wharf end): 11.5 to 22.5 m.</summary>
        private static float BeachWidth(float s) => 17f + 3.5f * MathF.Sin(s * 0.05f) + 2f * MathF.Sin(s * 0.13f + 1.3f);

        // ------------------------------------------------------------------------------------------ distance field

        private const float Cell = 0.5f;
        private static float[] _d, _s;
        private static int _w, _h;
        private static List<Vector2> _coast;
        private static float[] _arc;

        /// <summary>The coast curve (Catmull-Rom through <see cref="CoastPoints"/>), about every metre.</summary>
        public static List<Vector2> Coast
        {
            get
            {
                if (_coast != null)
                    return _coast;
                var pts = CoastPoints;
                var list = new List<Vector2>();
                for (var i = 0; i < pts.Length - 1; i++)
                {
                    var p0 = pts[Math.Max(0, i - 1)];
                    var p1 = pts[i];
                    var p2 = pts[i + 1];
                    var p3 = pts[Math.Min(pts.Length - 1, i + 2)];
                    var steps = Math.Max(2, (int)((p2 - p1).magnitude));
                    for (var k = 0; k < steps; k++)
                    {
                        var t = k / (float)steps;
                        var t2 = t * t;
                        var t3 = t2 * t;
                        list.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                    }
                }
                list.Add(pts[pts.Length - 1]);
                _arc = new float[list.Count];
                for (var i = 1; i < list.Count; i++)
                    _arc[i] = _arc[i - 1] + (list[i] - list[i - 1]).magnitude;
                _coast = list;
                return _coast;
            }
        }

        private static float[] CoastArc
        {
            get
            {
                _ = Coast;
                return _arc;
            }
        }

        public static float CoastLength => CoastArc[CoastArc.Length - 1];

        /// <summary>Signed distance to the coast (positive on land) and the arc position of the nearest coast point.</summary>
        private static (float D, float S) Sample(float x, float z)
        {
            if (_d == null)
                BuildField();
            var fx = (x - MinX) / Cell;
            var fz = (z - MinZ) / Cell;
            var i = Fast.Clamp((int)fx, 0, _w - 2);
            var j = Fast.Clamp((int)fz, 0, _h - 2);
            var tx = Fast.Clamp01(fx - i);
            var tz = Fast.Clamp01(fz - j);
            var k = j * _w + i;
            float Bilinear(float[] f) =>
                (f[k] * (1f - tx) + f[k + 1] * tx) * (1f - tz) + (f[k + _w] * (1f - tx) + f[k + _w + 1] * tx) * tz;
            return (Bilinear(_d), Bilinear(_s));
        }

        private static void BuildField()
        {
            var coast = Coast;
            var arc = CoastArc;
            var polygon = new List<Vector2>(coast);
            polygon.AddRange(InlandPoints);
            _w = (int)((MaxX - MinX) / Cell) + 2;
            _h = (int)((MaxZ - MinZ) / Cell) + 2;
            _d = new float[_w * _h];
            _s = new float[_w * _h];
            var n = coast.Count;
            var ax = new float[n];
            var az = new float[n];
            for (var i = 0; i < n; i++)
            {
                ax[i] = coast[i].x;
                az[i] = coast[i].y;
            }
            for (var j = 0; j < _h; j++)
            {
                var z = MinZ + j * Cell;
                for (var i = 0; i < _w; i++)
                {
                    var x = MinX + i * Cell;
                    var best = float.MaxValue;
                    var bestS = 0f;
                    for (var k = 0; k < n - 1; k++)
                    {
                        float x0 = ax[k], z0 = az[k], dx = ax[k + 1] - x0, dz = az[k + 1] - z0;
                        var len2 = dx * dx + dz * dz;
                        var t = len2 > 0f ? Fast.Clamp01(((x - x0) * dx + (z - z0) * dz) / len2) : 0f;
                        var px = x0 + dx * t - x;
                        var pz = z0 + dz * t - z;
                        var d2 = px * px + pz * pz;
                        if (d2 < best)
                        {
                            best = d2;
                            bestS = arc[k] + (arc[k + 1] - arc[k]) * t;
                        }
                    }
                    var dist = MathF.Sqrt(best);
                    _d[j * _w + i] = Inside(polygon, x, z) ? dist : -dist;
                    _s[j * _w + i] = bestS;
                }
            }
        }

        private static bool Inside(List<Vector2> poly, float x, float z)
        {
            var inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if ((a.y > z) != (b.y > z) && x < (b.x - a.x) * (z - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
