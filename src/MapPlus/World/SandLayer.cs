using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// A beach-sand terrain layer. The game's terrain has grass, seabed, dirt and gravel but no sand, so the texture
    /// is generated: tileable fine grain over soft patches and faint wind ripples, in the muted tones of the game's
    /// own photo-based ground textures.
    /// </summary>
    internal static class SandLayer
    {
        public const string LayerName = "MapPlus_Sand";
        private const int Size = 512;

        private static TerrainLayer _layer;

        /// <summary>The sand layer, cloned from <paramref name="template"/> (TerrainLayer has no usable constructor under IL2CPP).</summary>
        public static TerrainLayer Get(TerrainLayer template)
        {
            if (_layer != null)
                return _layer;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "MapPlus_SandTex", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color[Size * Size];
            var light = new Color(0.78f, 0.71f, 0.56f);
            var dark = new Color(0.62f, 0.55f, 0.42f);
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var u = x / (float)Size;
                    var v = y / (float)Size;
                    var patches = Fbm(u, v, 4, 3) * 0.55f + 0.45f * Fbm(u + 0.37f, v + 0.11f, 8, 2);
                    var ripples = 0.5f + 0.5f * Mathf.Sin((v * 22f + Fbm(u, v, 3, 2) * 3f) * Mathf.PI * 2f);
                    var grain = Hash(x, y);
                    var t = Mathf.Clamp01(0.15f + patches * 0.55f + ripples * 0.08f + (grain - 0.5f) * 0.35f);
                    var c = Color.Lerp(dark, light, t);
                    if (grain > 0.985f)
                        c = Color.Lerp(c, new Color(0.45f, 0.42f, 0.38f), 0.6f); // a few darker grains
                    c.a = 1f;
                    pixels[y * Size + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            Object.DontDestroyOnLoad(texture);

            _layer = Object.Instantiate(template);
            _layer.name = LayerName;
            _layer.diffuseTexture = texture;
            _layer.normalMapTexture = null;
            _layer.maskMapTexture = null;
            _layer.tileSize = new Vector2(4f, 4f);
            _layer.tileOffset = Vector2.zero;
            _layer.smoothness = 0f;
            _layer.metallic = 0f;
            Object.DontDestroyOnLoad(_layer);
            return _layer;
        }

        /// <summary>Tileable fractal value noise over [0,1)^2 with <paramref name="cells"/> cells per side.</summary>
        private static float Fbm(float u, float v, int cells, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (var o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(u, v, cells);
                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }
            return sum / norm;
        }

        private static float ValueNoise(float u, float v, int cells)
        {
            var x = Mathf.Repeat(u, 1f) * cells;
            var y = Mathf.Repeat(v, 1f) * cells;
            var x0 = (int)x;
            var y0 = (int)y;
            var fx = x - x0;
            var fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var x1 = (x0 + 1) % cells;
            var y1 = (y0 + 1) % cells;
            var a = Hash(x0 + cells * 131, y0 + cells * 71);
            var b = Hash(x1 + cells * 131, y0 + cells * 71);
            var c = Hash(x0 + cells * 131, y1 + cells * 71);
            var d = Hash(x1 + cells * 131, y1 + cells * 71);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
