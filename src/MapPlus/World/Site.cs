using System;
using System.Collections.Generic;
using MapPlus.Region;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// What is already standing where (roads, houses, the Shore Stop, the Estate), so trees and beach things are
    /// only put down in free spots, and the ground height under a point (the terrain as built).
    /// </summary>
    internal static class Site
    {
        private static readonly List<(Vector2 Center, Vector2 Half, float Cos, float Sin)> Taken = new();

        public static void Reset() => Taken.Clear();

        /// <summary>Marks a rectangle (world centre, size along its own axes, yaw) as taken.</summary>
        public static void Take(Vector2 center, Vector2 size, float yaw = 0f)
        {
            var rad = -yaw * MathF.PI / 180f;
            Taken.Add((center, size * 0.5f, MathF.Cos(rad), MathF.Sin(rad)));
        }

        public static void Take(Rect r) => Take(r.center, r.size);

        /// <summary>The roads of the loop and Sunset Drive.</summary>
        public static void TakeRoads()
        {
            var h = Town.RoadHalf;
            Take(Rect.MinMaxRect(Town.WestX - h, Town.DowntownRoadZ - 5f, Town.WestX + h, Town.NorthZ + h));
            Take(Rect.MinMaxRect(Town.WestX - h, Town.NorthZ - h, Town.EastX + h, Town.NorthZ + h));
            Take(Rect.MinMaxRect(Town.EastX - h, Town.SouthZ - h, Town.EastX + h, Town.NorthZ + h));
            Take(Rect.MinMaxRect(Town.WestX - h, Town.SouthZ - h, Town.EastX + h, Town.SouthZ + h));
        }

        /// <summary>True if nothing taken is within <paramref name="margin"/> metres of (x, z).</summary>
        public static bool IsFree(float x, float z, float margin = 0.5f)
        {
            foreach (var (c, half, cos, sin) in Taken)
            {
                var dx = x - c.x;
                var dz = z - c.y;
                var lx = dx * cos + dz * sin;
                var lz = -dx * sin + dz * cos;
                if (Math.Abs(lx) < half.x + margin && Math.Abs(lz) < half.y + margin)
                    return false;
            }
            return true;
        }

        private static int _terrainMask = -1;

        /// <summary>Ground height at (x, z): the terrain under the point (the land as raised), else the layout's.</summary>
        public static float GroundAt(float x, float z)
        {
            if (_terrainMask == -1)
                _terrainMask = 1 << LayerMask.NameToLayer("Terrain");
            if (Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out var hit, 80f, _terrainMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return Layout.TargetY(x, z) ?? Layout.GroundY;
        }

        /// <summary>The terrain's normal at (x, z) (up if there is none).</summary>
        public static Vector3 NormalAt(float x, float z)
        {
            if (_terrainMask == -1)
                _terrainMask = 1 << LayerMask.NameToLayer("Terrain");
            return Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out var hit, 80f, _terrainMask, QueryTriggerInteraction.Ignore) ? hit.normal : Vector3.up;
        }
    }
}
