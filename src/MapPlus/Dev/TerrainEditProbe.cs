using System.Collections;
using System.Text;
using MapPlus.World;
using Schedule1Mods.Shared;
using UnityEngine;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-terrainedit": proves the terrain editor on a 20 x 20 m patch of the bay (in memory only):
    /// checks the height encoding against SampleHeight, fills the holes, raises a mound with a sandy rim, and
    /// checks the collider with a raycast. Screenshots from the Downtown wharf.
    /// </summary>
    internal static class TerrainEditProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var ed = TerrainEditor.FindMain();

            // Encoding: a land point on the Uptown plateau (y ~5) and a Downtown one (y ~0).
            foreach (var p in new[] { new Vector3(161f, 0f, 101f), new Vector3(91f, 0f, 101f), new Vector3(-9f, 0f, 117f) })
            {
                var rect = new RectInt(ed.HeightI(p.x), ed.HeightJ(p.z), 1, 1);
                var read = ed.ReadHeights(rect)[0];
                var sample = ed.Terrain.SampleHeight(new Vector3(ed.HeightX(rect.x), 0f, ed.HeightZ(rect.y))) + ed.Origin.y;
                sb.AppendLine($"height at ({p.x},{p.z}): editor {read:0.000} vs SampleHeight {sample:0.000}");
                ctx.Check($"terrainedit.encoding.{p.x}_{p.z}", Mathf.Abs(read - sample) < 0.05f, $"{read:0.000} vs {sample:0.000}");
            }

            yield return BayProbe.Shot(ctx, new Vector3(52f, 6f, 108f), new Vector3(60f, -4f, 150f), "terrainedit_before");

            // A flat 40 x 20 m patch at y -1 (3 m slopes into the water), in five 8 m bands along x:
            // grass, seabed, dirt, gravel, then sand (the added layer).
            const float x0 = 45f, x1 = 85f, z0 = 140f, z1 = 160f, slope = 3f;
            var hRect = ed.HeightRect(x0 - slope, z0 - slope, x1 + slope, z1 + slope);
            var heights = new float[hRect.width * hRect.height];
            for (var j = 0; j < hRect.height; j++)
                for (var i = 0; i < hRect.width; i++)
                {
                    var x = ed.HeightX(hRect.x + i);
                    var z = ed.HeightZ(hRect.y + j);
                    var outside = Mathf.Max(Mathf.Max(x0 - x, x - x1), Mathf.Max(z0 - z, z - z1));
                    heights[j * hRect.width + i] = Mathf.Lerp(-1f, -10f, Mathf.Clamp01(outside / slope));
                }
            var (gpuErr, cpuErr) = ed.WriteHeights(hRect, heights);
            sb.AppendLine($"write error: rendered {gpuErr:0.000} m, collider {cpuErr:0.000} m");
            ctx.Check("terrainedit.write", gpuErr < 0.05f && cpuErr < 0.05f, $"rendered {gpuErr:0.000}, collider {cpuErr:0.000}");
            ed.FillHoles(ed.TexelRect(x0 - slope, z0 - slope, x1 + slope, z1 + slope, ed.HolesRes), (i, j) => true);

            int Band(int i) => Mathf.Clamp((int)((ed.TexelX(i, ed.AlphaRes) - x0) / 8f), 0, 4);
            var aRect = ed.TexelRect(x0 - slope, z0 - slope, x1 + slope, z1 + slope, ed.AlphaRes);
            ed.PaintSplat(aRect, (i, j) =>
            {
                var band = Band(i);
                var w = new float[4];
                w[band < 4 ? band : 0] = 1f;
                return w;
            });
            yield return new WaitForSeconds(1f);
            yield return BayProbe.Shot(ctx, new Vector3(65f, 8f, 128f), new Vector3(65f, -1f, 150f), "bands_4layers");
            yield return BayProbe.Shot(ctx, new Vector3(-62f, 6f, 120f), new Vector3(-79f, -4f, 131f), "northtown_before_layer");

            var sandIndex = ed.EnsureLayer(SandLayer.Get(ed.Data.terrainLayers[0]));
            sb.AppendLine($"sand layer index {sandIndex}, alphamap textures {ed.Data.alphamapTextureCount}, layers {ed.Data.alphamapLayers}");
            for (var t = 0; t < ed.Data.alphamapTextureCount; t++)
            {
                var tex = ed.Data.GetAlphamapTexture(t);
                sb.AppendLine($"  alphamap {t}: {tex.name} {tex.width}x{tex.height} {tex.format} readable {tex.isReadable}");
            }
            ed.PaintSplat(aRect, (i, j) =>
            {
                var band = Band(i);
                var w = new float[sandIndex + 1];
                w[band < 4 ? band : sandIndex] = 1f;
                return w;
            });
            yield return new WaitForSeconds(1f);

            var hit = Physics.Raycast(new Vector3(65f, 50f, 150f), Vector3.down, out var rh, 100f, ~0, QueryTriggerInteraction.Ignore);
            sb.AppendLine($"raycast at the centre: {(hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss")}");
            ctx.Check("terrainedit.collider", hit && Mathf.Abs(rh.point.y + 1f) < 0.3f, hit ? rh.point.y.ToString("0.00") : "miss");

            yield return BayProbe.Shot(ctx, new Vector3(65f, 8f, 128f), new Vector3(65f, -1f, 150f), "bands_5layers");
            yield return BayProbe.Shot(ctx, new Vector3(81f, 3f, 145f), new Vector3(84f, -1f, 152f), "sand_close");
            yield return BayProbe.Shot(ctx, new Vector3(-62f, 6f, 120f), new Vector3(-79f, -4f, 131f), "northtown_after_layer");
            ctx.WriteFile("terrainedit.txt", sb.ToString());
        }
    }
}
