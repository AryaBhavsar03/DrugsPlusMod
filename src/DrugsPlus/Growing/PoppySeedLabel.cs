using UnityEngine;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// Builds the Poppy Seed's vial label at load time from the game's own coca seed label (same layout, so it fits
    /// the game's vial): the band is recoloured to poppy red, "COCA" is painted out, and DrugsPlus's overlay (the
    /// POPPY lettering and a poppy flower, drawn by tools/Make-PoppySeedLabel.ps1) is laid on top. Only the overlay
    /// ships with the mod.
    ///
    /// Layout measured on the 1024 px coca label (image rows, top = 0): band rows 245-517 (maroon border, then a pink
    /// gradient with brightness 0.83 at the top to 0.49 at the bottom), "COCA" around x 705-950, y 347-422.
    /// </summary>
    internal static class PoppySeedLabel
    {
        private static readonly Color32 Dark = new(110, 20, 24, 255);     // border and the gradient's dark end
        private static readonly Color32 Light = new(242, 147, 138, 255);  // the gradient's light end

        // image coordinates on a 1024 px label
        private const int BandTop = 240, BandBottom = 522;
        private const int EraseLeft = 690, EraseRight = 965, EraseTop = 330, EraseBottom = 440;
        private const int SampleX = 650; // a band column left of the lettering: its colour per row fills the erased area

        public static Texture2D Build(Texture cocaLabel, Texture2D overlay)
        {
            var w = cocaLabel.width;
            var h = cocaLabel.height;
            var source = Read(cocaLabel);
            Color32[] over = null;
            if (overlay != null && overlay.width == w && overlay.height == h)
                over = overlay.isReadable ? (Color32[])overlay.GetPixels32() : Read(overlay);
            var s = w / 1024f;
            var result = new Color32[source.Length];
            for (var i = 0; i < source.Length; i++)
                result[i] = source[i];

            for (var y = (int)(BandTop * s); y <= (int)(BandBottom * s) && y < h; y++)
            {
                var row = h - 1 - y; // texture rows count from the bottom
                var sample = source[row * w + (int)(SampleX * s)];
                for (var x = 0; x < w; x++)
                {
                    var i = row * w + x;
                    var erase = x >= EraseLeft * s && x <= EraseRight * s && y >= EraseTop * s && y <= EraseBottom * s;
                    var c = erase ? sample : source[i];
                    var l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                    Color32 band;
                    if (l < 0.08f || l > 0.97f)
                        band = c; // the thin black/white edge lines
                    else
                        band = Color32.Lerp(Dark, Light, Mathf.Clamp01((l - 0.28f) / 0.58f));
                    if (over != null)
                    {
                        var o = over[i];
                        band = Color32.Lerp(band, new Color32(o.r, o.g, o.b, 255), o.a / 255f);
                    }
                    band.a = 255;
                    result[i] = band;
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "poppy seed label tex" };
            texture.SetPixels32(result);
            texture.Apply(true, true);
            texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return texture;
        }

        /// <summary>Pixels of any texture (also non-readable game textures), via a temporary render texture.</summary>
        private static Color32[] Read(Texture texture)
        {
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            var pixels = copy.GetPixels32();
            Object.Destroy(copy);
            return pixels;
        }
    }
}
