using System;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// Raises Sunset Shores out of the bay: fills the terrain's holes, sets the heights from <see cref="Layout"/>
    /// (only ever raising; the game's own shores stay as they are) and paints grass, sand and seabed.
    /// Idempotent, so running it twice on the same terrain changes nothing.
    /// </summary>
    internal static class LandBuilder
    {
        public static bool Build(MelonLogger.Instance log)
        {
            var ed = TerrainEditor.FindMain();
            if (ed == null)
            {
                log.Warning("Main Terrain not found; Sunset Shores was not built.");
                return false;
            }

            // Heights
            var hRect = ed.HeightRect(Layout.MinX, Layout.MinZ, Layout.MaxX, Layout.MaxZ);
            var existing = ed.ReadHeights(hRect);
            var heights = (float[])existing.Clone();
            var raised = 0;
            int hx = hRect.x, hy = hRect.y, hw = hRect.width, hh = hRect.height; // struct properties are interop calls
            for (var j = 0; j < hh; j++)
            {
                for (var i = 0; i < hw; i++)
                {
                    var target = Layout.TargetY(ed.HeightX(hx + i), ed.HeightZ(hy + j));
                    var k = j * hw + i;
                    if (target.HasValue && target.Value > heights[k] + 0.005f)
                    {
                        heights[k] = target.Value;
                        raised++;
                    }
                }
            }
            var (gpuError, cpuError) = ed.WriteHeights(hRect, heights);

            // Holes: solid wherever the new ground is above the old seabed level.
            var holesRect = ed.TexelRect(Layout.MinX, Layout.MinZ, Layout.MaxX, Layout.MaxZ, ed.HolesRes);
            ed.FillHoles(holesRect, (i, j) =>
            {
                var target = Layout.TargetY(ed.TexelX(i, ed.HolesRes), ed.TexelZ(j, ed.HolesRes));
                return target.HasValue && target.Value > -9.9f;
            });

            // Paint, only where the ground was raised (the game's own ground keeps its paint).
            var sand = ed.EnsureLayer(SandLayer.Get(ed.Data.terrainLayers[0]));
            var aRect = ed.TexelRect(Layout.MinX, Layout.MinZ, Layout.MaxX, Layout.MaxZ, ed.AlphaRes);
            ed.PaintSplat(aRect, (i, j) =>
            {
                var x = ed.TexelX(i, ed.AlphaRes);
                var z = ed.TexelZ(j, ed.AlphaRes);
                var target = Layout.TargetY(x, z);
                if (!target.HasValue)
                    return null;
                var hi = Fast.Clamp(ed.HeightI(x) - hx, 0, hw - 1);
                var hj = Fast.Clamp(ed.HeightJ(z) - hy, 0, hh - 1);
                if (target.Value <= existing[hj * hw + hi] + 0.005f)
                    return null;
                var w = new float[sand + 1];
                var s = Layout.SandWeight(x, z);
                var seabed = Layout.SeabedWeight(x, z);
                w[0] = 1f - s;
                w[sand] = s * (1f - seabed);
                w[1] = s * seabed;
                return w;
            });

            log.Msg($"Sunset Shores land: {raised} height samples raised (rendered error {gpuError:0.000} m, collider {cpuError:0.000} m).");
            return gpuError < 0.05f && cpuError < 0.05f;
        }
    }
}
