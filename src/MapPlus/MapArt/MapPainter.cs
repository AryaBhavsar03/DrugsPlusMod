using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.UI.Phone.Map;
using MapPlus.Region;
using MapPlus.World;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MapPlus.MapArt
{
    /// <summary>
    /// Draws Sunset Shores onto the phone map ("Map_Full", 2048 x 2048) in the map's own flat style: grass, a sand
    /// beach, dark grey roads with round ends, darker building footprints, light grey forecourts. It draws from the
    /// same layout the world is built from, so the map matches the land.
    /// </summary>
    internal static class MapPainter
    {
        // The map's palette, sampled from Map_Full (read the same way it is written back).
        private static readonly Color32 Water = new(51, 66, 77, 255);
        private static readonly Color32 Grass = new(76, 101, 63, 255);
        private static readonly Color32 Sand = new(140, 129, 102, 255);
        private static readonly Color32 Road = new(73, 73, 73, 255);
        private static readonly Color32 Building = new(60, 60, 60, 255);
        private static readonly Color32 Plaza = new(127, 127, 127, 255);

        /// <summary>World metres to map pixels (MapPositionUtility: map = (world - origin) * 5.006, centred).</summary>
        private const float OriginX = 10.49f, OriginZ = -3.69f, PixelsPerMetre = 5.006356f, Half = 1024f;

        private static Sprite _painted;

        public static bool Paint(MelonLogger.Instance log)
        {
            if (!MapApp.InstanceExists)
                return false;
            var app = MapApp.Instance;
            var original = app.MainMapSprite;
            if (original == null)
                return false;
            if (_painted != null && original == _painted)
                return true;

            var started = Time.realtimeSinceStartup;
            var tex = ReadableCopy(original.texture);
            var size = tex.width;
            Color32[] pixels = tex.GetPixels32(); // a managed copy: writes to the IL2CPP array wrapper would be lost

            PaintLand(pixels, size);
            foreach (var (kind, center, yaw) in SunsetShores.Roads?.Placed ?? new List<(RoadBuilder.Piece, Vector3, float)>())
                PaintRoad(pixels, size, kind, center, yaw);
            foreach (var (rect, yaw, color) in Footprints())
                FillRect(pixels, size, rect.center, rect.size, yaw, color);

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _painted = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), original.pixelsPerUnit);
            _painted.name = original.name;
            Object.DontDestroyOnLoad(tex);
            Object.DontDestroyOnLoad(_painted);

            // Swap it everywhere the map image is shown
            app.MainMapSprite = _painted;
            var swapped = 0;
            foreach (var image in Resources.FindObjectsOfTypeAll<Image>())
            {
                if (image != null && image.sprite == original)
                {
                    image.sprite = _painted;
                    swapped++;
                }
            }
            log.Msg($"Phone map: Sunset Shores drawn in {(Time.realtimeSinceStartup - started) * 1000f:0} ms ({swapped} map images updated).");
            return true;
        }

        public static void Reset() => _painted = null;

        // ------------------------------------------------------------------------------------------ land

        private static void PaintLand(Color32[] pixels, int size)
        {
            var (minX, minY) = ToPixel(Layout.MinX, Layout.MinZ);
            var (maxX, maxY) = ToPixel(Layout.MaxX, Layout.MaxZ);
            for (var py = Math.Max(0, (int)minY); py <= Math.Min(size - 1, (int)maxY); py++)
            {
                for (var px = Math.Max(0, (int)minX); px <= Math.Min(size - 1, (int)maxX); px++)
                {
                    var k = py * size + px;
                    // Only repaint water: the game's own shores, wharf and roads stay as drawn
                    if (Distance(pixels[k], Water) > 18f)
                        continue;
                    // 2 x 2 samples per pixel for smooth coastlines
                    int land = 0, sand = 0;
                    for (var sy = 0; sy < 2; sy++)
                        for (var sx = 0; sx < 2; sx++)
                        {
                            var (x, z) = ToWorld(px + 0.25f + 0.5f * sx, py + 0.25f + 0.5f * sy);
                            var y = Layout.TargetY(x, z);
                            if (y == null || y.Value < Layout.WaterY)
                                continue;
                            land++;
                            if (Layout.SandWeight(x, z) > 0.5f)
                                sand++;
                        }
                    if (land == 0)
                        continue;
                    var ground = sand * 2 >= land ? Sand : Grass;
                    pixels[k] = Blend(pixels[k], ground, land / 4f);
                }
            }
        }

        // ------------------------------------------------------------------------------------------ roads

        private static void PaintRoad(Color32[] pixels, int size, RoadBuilder.Piece kind, Vector3 center, float yaw)
        {
            const float width = 9f;
            switch (kind)
            {
                case RoadBuilder.Piece.Straight:
                    FillRect(pixels, size, new Vector2(center.x, center.z), new Vector2(width, 10.2f), yaw, Road);
                    break;
                case RoadBuilder.Piece.Cap:
                {
                    // Half a piece of road, then a round end (the map draws dead ends rounded)
                    var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var c = new Vector2(center.x, center.z) - new Vector2(dir.x, dir.z) * 1.5f;
                    FillRect(pixels, size, c, new Vector2(width, 2.2f), yaw, Road);
                    FillCircle(pixels, size, new Vector2(center.x, center.z) - new Vector2(dir.x, dir.z) * 0.5f, width / 2f, Road);
                    break;
                }
                case RoadBuilder.Piece.Bend:
                case RoadBuilder.Piece.T:
                {
                    // arms from the centre to each open side (a bend joins +x and -z; a T is open to +x, -x and -z), round at the corner
                    var rot = Quaternion.Euler(0f, yaw, 0f);
                    var c = new Vector2(center.x, center.z);
                    Vector2 Arm(Vector3 local)
                    {
                        var v = rot * local;
                        return c + new Vector2(v.x, v.z);
                    }
                    FillRect(pixels, size, Arm(new Vector3(2.6f, 0f, 0f)), new Vector2(width, 5.4f), yaw + 90f, Road);
                    FillRect(pixels, size, Arm(new Vector3(0f, 0f, -2.6f)), new Vector2(width, 5.4f), yaw, Road);
                    if (kind == RoadBuilder.Piece.T)
                        FillRect(pixels, size, Arm(new Vector3(-2.6f, 0f, 0f)), new Vector2(width, 5.4f), yaw + 90f, Road);
                    FillCircle(pixels, size, c, width / 2f, Road);
                    break;
                }
                default:
                    FillRect(pixels, size, new Vector2(center.x, center.z), new Vector2(width + 1f, width + 1f), 0f, Road);
                    break;
            }
        }

        // ------------------------------------------------------------------------------------------ buildings

        /// <summary>Building footprints and forecourts (world centre and size, yaw, colour), in drawing order.</summary>
        private static IEnumerable<(Rect Rect, float Yaw, Color32 Color)> Footprints()
        {
            // Paved ground first: the forecourt, the dock apron, the Estate's court and its deck over the dunes
            yield return (Town.Forecourt, 0f, Plaza);
            yield return (Town.DockApron, 0f, Plaza);
            yield return (Town.EstateCourt, 0f, Plaza);
            yield return (new Rect(Town.Estate.xMin + 2f, Town.Estate.yMax, Town.Estate.width - 4f, 7.5f), 0f, Plaza);
            // Then the buildings
            foreach (var h in HouseCopier.Houses)
                yield return (new Rect(h.Center - h.Size / 2f, h.Size), h.Yaw, Building);
            yield return (new Rect(Town.Store.xMin, Town.Store.yMin, Town.HardwareStartX - Town.Store.xMin, Town.Store.height), 0f, Building);
            yield return (Rect.MinMaxRect(Town.HardwareStartX, Town.DockApron.yMax, Town.Store.xMax, Town.Store.yMax), 0f, Building);
            yield return (new Rect(Town.Estate.xMin, Town.Estate.yMin, Town.Estate.width, Town.Estate.height), 0f, Building);
            yield return (new Rect(Town.Estate.xMin + 18f, Town.Estate.yMin - 2f, 10f, 2f), 0f, Building);
        }

        // ------------------------------------------------------------------------------------------ raster helpers

        private static (float X, float Y) ToPixel(float x, float z) =>
            (Half + (x - OriginX) * PixelsPerMetre, Half + (z - OriginZ) * PixelsPerMetre);

        private static (float X, float Z) ToWorld(float px, float py) =>
            (OriginX + (px - Half) / PixelsPerMetre, OriginZ + (py - Half) / PixelsPerMetre);

        /// <summary>Fills a rotated rectangle (world centre, size along its own x/z, yaw in degrees) with soft edges.</summary>
        private static void FillRect(Color32[] pixels, int size, Vector2 center, Vector2 extent, float yaw, Color32 color)
        {
            var rad = -yaw * (MathF.PI / 180f);
            var cos = MathF.Cos(rad);
            var sin = MathF.Sin(rad);
            var r = 0.5f * Fast.Sqrt(extent.x * extent.x + extent.y * extent.y) + 1f;
            var (x0, y0) = ToPixel(center.x - r, center.y - r);
            var (x1, y1) = ToPixel(center.x + r, center.y + r);
            for (var py = Math.Max(0, (int)y0); py <= Math.Min(size - 1, (int)y1); py++)
            {
                for (var px = Math.Max(0, (int)x0); px <= Math.Min(size - 1, (int)x1); px++)
                {
                    var (wx, wz) = ToWorld(px + 0.5f, py + 0.5f);
                    var dx = wx - center.x;
                    var dz = wz - center.y;
                    // into the rectangle's own frame (yaw turns +z toward +x)
                    var lx = dx * cos + dz * sin;
                    var lz = -dx * sin + dz * cos;
                    var edge = Math.Min(extent.x / 2f - Fast.Abs(lx), extent.y / 2f - Fast.Abs(lz)) * PixelsPerMetre;
                    if (edge <= -0.5f)
                        continue;
                    var k = py * size + px;
                    pixels[k] = Blend(pixels[k], color, Fast.Clamp01(edge + 0.5f));
                }
            }
        }

        private static void FillCircle(Color32[] pixels, int size, Vector2 center, float radius, Color32 color)
        {
            var (x0, y0) = ToPixel(center.x - radius - 1f, center.y - radius - 1f);
            var (x1, y1) = ToPixel(center.x + radius + 1f, center.y + radius + 1f);
            for (var py = Math.Max(0, (int)y0); py <= Math.Min(size - 1, (int)y1); py++)
            {
                for (var px = Math.Max(0, (int)x0); px <= Math.Min(size - 1, (int)x1); px++)
                {
                    var (wx, wz) = ToWorld(px + 0.5f, py + 0.5f);
                    var edge = (radius - Fast.Sqrt((wx - center.x) * (wx - center.x) + (wz - center.y) * (wz - center.y))) * PixelsPerMetre;
                    if (edge <= -0.5f)
                        continue;
                    var k = py * size + px;
                    pixels[k] = Blend(pixels[k], color, Fast.Clamp01(edge + 0.5f));
                }
            }
        }

        private static float Distance(Color32 a, Color32 b) =>
            Fast.Abs(a.r - b.r) + Fast.Abs(a.g - b.g) + Fast.Abs(a.b - b.b);

        /// <summary>Colour blend in plain C# (Color32.Lerp is an interop call per pixel).</summary>
        private static Color32 Blend(Color32 a, Color32 b, float t)
        {
            t = Fast.Clamp01(t);
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);
        }

        /// <summary>A readable RGBA copy of a GPU-only texture (the map is BC7-compressed and not readable).</summary>
        private static Texture2D ReadableCopy(Texture2D source)
        {
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false) { name = source.name + " (MapPlus)", filterMode = source.filterMode, wrapMode = source.wrapMode };
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply(false, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }
    }
}
