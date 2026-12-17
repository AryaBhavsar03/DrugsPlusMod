using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// Edits the game's "Main Terrain" in memory (nothing is written to disk; the scene's terrain asset is reloaded
    /// with the scene). IL2CPP strips TerrainData.SetHeights/SetHoles/SetAlphamaps, so this goes through the GPU
    /// paths the game build keeps: the heightmap and holes render textures (CopyActiveRenderTextureTo...) and the
    /// readable splat textures.
    /// </summary>
    internal sealed class TerrainEditor
    {
        public readonly Terrain Terrain;
        public readonly TerrainData Data;
        public readonly Vector3 Origin;
        public readonly Vector3 Size;
        public readonly int HeightRes;
        public readonly int HolesRes;
        public readonly int AlphaRes;

        /// <summary>
        /// The heightmap texture stores normalized heights halved ([0, 1] packed into [0, 0.5]); values copied in
        /// with CopyActiveRenderTextureToHeightmap are stored as they are, so writes pack the same way.
        /// </summary>
        private const float Pack = 0.5f;

        private TerrainEditor(Terrain terrain)
        {
            Terrain = terrain;
            Data = terrain.terrainData;
            Origin = terrain.transform.position;
            Size = Data.size;
            HeightRes = Data.heightmapResolution;
            HolesRes = Data.holesResolution;
            AlphaRes = Data.alphamapResolution;
        }

        public static TerrainEditor FindMain()
        {
            var terrain = Terrain.activeTerrains.FirstOrDefault(t => t != null && t.name == "Main Terrain");
            return terrain != null ? new TerrainEditor(terrain) : null;
        }

        // ------------------------------------------------------------------ coordinates

        /// <summary>World x of heightmap column i (heightmap samples sit on the terrain's grid corners).</summary>
        public float HeightX(int i) => Origin.x + i * Size.x / (HeightRes - 1);
        public float HeightZ(int j) => Origin.z + j * Size.z / (HeightRes - 1);
        public int HeightI(float x) => Fast.Clamp(Fast.RoundToInt((x - Origin.x) / Size.x * (HeightRes - 1)), 0, HeightRes - 1);
        public int HeightJ(float z) => Fast.Clamp(Fast.RoundToInt((z - Origin.z) / Size.z * (HeightRes - 1)), 0, HeightRes - 1);

        /// <summary>World centre of holes/alphamap texel i (those textures cover the terrain cell by cell).</summary>
        public float TexelX(int i, int res) => Origin.x + (i + 0.5f) * Size.x / res;
        public float TexelZ(int j, int res) => Origin.z + (j + 0.5f) * Size.z / res;
        public int TexelI(float x, int res) => Fast.Clamp((int)((x - Origin.x) / Size.x * res), 0, res - 1);
        public int TexelJ(float z, int res) => Fast.Clamp((int)((z - Origin.z) / Size.z * res), 0, res - 1);

        /// <summary>Heightmap rectangle covering world [minX..maxX] x [minZ..maxZ].</summary>
        public RectInt HeightRect(float minX, float minZ, float maxX, float maxZ)
        {
            var i0 = HeightI(minX);
            var j0 = HeightJ(minZ);
            return new RectInt(i0, j0, HeightI(maxX) - i0 + 1, HeightJ(maxZ) - j0 + 1);
        }

        public RectInt TexelRect(float minX, float minZ, float maxX, float maxZ, int res)
        {
            var i0 = TexelI(minX, res);
            var j0 = TexelJ(minZ, res);
            return new RectInt(i0, j0, TexelI(maxX, res) - i0 + 1, TexelJ(maxZ, res) - j0 + 1);
        }

        // ------------------------------------------------------------------ heights

        /// <summary>World heights (metres) of a heightmap rectangle, row by row (index = j * width + i).</summary>
        public float[] ReadHeights(RectInt rect)
        {
            var raw = ReadRenderTexture(Data.heightmapTexture, rect, RenderTextureFormat.RFloat);
            for (var k = 0; k < raw.Length; k++)
                raw[k] = Origin.y + raw[k] / Pack * Size.y;
            return raw;
        }

        /// <summary>
        /// Writes world heights (metres) into a heightmap rectangle and syncs the CPU copy (collider, SampleHeight).
        /// Returns the largest difference between the target and what the terrain reports afterwards, as
        /// (rendered, collider) in metres, measured over a few samples.
        /// </summary>
        public (float Gpu, float Cpu) WriteHeights(RectInt rect, float[] worldY)
        {
            var packed = new float[worldY.Length];
            for (var k = 0; k < worldY.Length; k++)
                packed[k] = Fast.Clamp01((worldY[k] - Origin.y) / Size.y) * Pack;
            var hm = Data.heightmapTexture;
            WriteRenderTexture(rect, packed, hm.format, () =>
                Data.CopyActiveRenderTextureToHeightmap(new RectInt(0, 0, rect.width, rect.height), rect.position, TerrainHeightmapSyncControl.HeightAndLod));
            Data.SyncHeightmap();

            float gpu = 0f, cpu = 0f;
            foreach (var (fi, fj) in new[] { (0.5f, 0.5f), (0.25f, 0.75f), (0.75f, 0.25f) })
            {
                var i = (int)(fi * (rect.width - 1));
                var j = (int)(fj * (rect.height - 1));
                var target = worldY[j * rect.width + i];
                var rendered = ReadHeights(new RectInt(rect.x + i, rect.y + j, 1, 1))[0];
                var collider = Data.GetHeight(rect.x + i, rect.y + j) + Origin.y;
                gpu = Math.Max(gpu, Fast.Abs(rendered - target));
                cpu = Math.Max(cpu, Fast.Abs(collider - target));
            }
            return (gpu, cpu);
        }

        // ------------------------------------------------------------------ holes

        /// <summary>Makes every holes texel in the rectangle solid where <paramref name="solid"/> says so (others are left).</summary>
        public void FillHoles(RectInt rect, Func<int, int, bool> solid)
        {
            var current = ReadRenderTexture(Data.holesRenderTexture != null ? Data.holesRenderTexture : (RenderTexture)null, rect, RenderTextureFormat.RFloat);
            int rx = rect.x, ry = rect.y, rw = rect.width, rh = rect.height;
            var values = new float[rw * rh];
            for (var j = 0; j < rh; j++)
                for (var i = 0; i < rw; i++)
                {
                    var k = j * rw + i;
                    values[k] = solid(rx + i, ry + j) ? 1f : current[k];
                }
            var format = Data.holesRenderTexture != null ? Data.holesRenderTexture.format : RenderTextureFormat.R8;
            WriteRenderTexture(rect, values, format, () =>
                Data.CopyActiveRenderTextureToTexture(TerrainData.HolesTextureName, 0, new RectInt(0, 0, rect.width, rect.height), rect.position, false));
            Data.SyncTexture(TerrainData.HolesTextureName);
        }

        // ------------------------------------------------------------------ splat

        /// <summary>
        /// Adds a terrain layer if the terrain does not have one with this name yet. Returns its index.
        /// </summary>
        public int EnsureLayer(TerrainLayer layer)
        {
            var layers = Data.terrainLayers;
            for (var i = 0; i < layers.Length; i++)
                if (layers[i] != null && layers[i].name == layer.name)
                    return i;
            var extended = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<TerrainLayer>(layers.Length + 1);
            for (var i = 0; i < layers.Length; i++)
                extended[i] = layers[i];
            extended[layers.Length] = layer;
            Data.terrainLayers = extended;
            return layers.Length;
        }

        /// <summary>
        /// Paints splat weights over an alphamap rectangle. <paramref name="weights"/> gets the texel and returns
        /// per-layer weights (any length; missing layers are 0), or null to leave that texel as it is.
        /// </summary>
        public void PaintSplat(RectInt rect, Func<int, int, float[]> weights)
        {
            int rx = rect.x, ry = rect.y, rw = rect.width, rh = rect.height; // struct properties are interop calls
            var count = Data.alphamapTextureCount;
            var textures = Enumerable.Range(0, count).Select(Data.GetAlphamapTexture).ToArray();
            var pixels = textures.Select(t => (Color[])t.GetPixels(rx, ry, rw, rh)).ToArray(); // managed copies
            for (var j = 0; j < rh; j++)
                for (var i = 0; i < rw; i++)
                {
                    var w = weights(rx + i, ry + j);
                    if (w == null)
                        continue;
                    var k = j * rw + i;
                    for (var t = 0; t < count; t++)
                        pixels[t][k] = new Color(W(w, t * 4), W(w, t * 4 + 1), W(w, t * 4 + 2), W(w, t * 4 + 3));
                }
            for (var t = 0; t < count; t++)
            {
                textures[t].SetPixels(rx, ry, rw, rh, pixels[t]);
                textures[t].Apply();
            }
            Data.SetBaseMapDirty();
        }

        private static float W(float[] w, int i) => i < w.Length ? w[i] : 0f;

        // ------------------------------------------------------------------ render texture helpers

        private static float[] ReadRenderTexture(RenderTexture source, RectInt rect, RenderTextureFormat readFormat)
        {
            var values = new float[rect.width * rect.height];
            if (source == null)
                return values;
            // CopyTexture needs matching formats: copy the region in the source format, then convert with a 1:1 blit.
            var same = RenderTexture.GetTemporary(rect.width, rect.height, 0, source.format, RenderTextureReadWrite.Linear);
            same.filterMode = FilterMode.Point;
            Graphics.CopyTexture(source, 0, 0, rect.x, rect.y, rect.width, rect.height, same, 0, 0, 0, 0);
            var rt = RenderTexture.GetTemporary(rect.width, rect.height, 0, readFormat, RenderTextureReadWrite.Linear);
            Graphics.Blit(same, rt);
            RenderTexture.ReleaseTemporary(same);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rect.width, rect.height, TextureFormat.RFloat, false, true);
            tex.ReadPixels(new Rect(0, 0, rect.width, rect.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color[] pixels = tex.GetPixels(); // managed copy
            for (var k = 0; k < values.Length; k++)
                values[k] = pixels[k].r;
            Object.Destroy(tex);
            return values;
        }

        private static void WriteRenderTexture(RectInt rect, float[] values, RenderTextureFormat format, Action copy)
        {
            var tex = new Texture2D(rect.width, rect.height, TextureFormat.RFloat, false, true);
            var pixels = new Color[values.Length];
            for (var k = 0; k < values.Length; k++)
                pixels[k] = new Color(values[k], 0f, 0f, 1f);
            tex.SetPixels(pixels);
            tex.Apply();
            var rt = RenderTexture.GetTemporary(rect.width, rect.height, 0, format, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            try
            {
                copy();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(tex);
            }
        }
    }
}
