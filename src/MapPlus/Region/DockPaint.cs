using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using MapPlus.Dev;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// The paint of a loading bay: a decal ("LOADING BAY" in a hatched frame, with the bay's number). The game has
    /// bays 1 to 3 ("Loading dock decal mat 1..3", textures "Loading bay 1..3"); for higher numbers this makes the
    /// same paint with another number: bay 1's texture with its "1" taken out, and the digit drawn where bay 2's "2"
    /// stands, as big and turned the same way (found by matching a "2" drawn here against the game's), in the
    /// paint's colour.
    /// </summary>
    internal static class DockPaint
    {
        private static readonly Dictionary<int, Material> Made = new();

        public static Material For(int number, MelonLogger.Instance log)
        {
            var mats = Resources.FindObjectsOfTypeAll<Material>();
            var game = mats.FirstOrDefault(m => m.name == $"Loading dock decal mat {number}");
            if (game != null)
                return game;
            if (Made.TryGetValue(number, out var made) && made != null)
                return made;
            var one = mats.FirstOrDefault(m => m.name == "Loading dock decal mat 1");
            var two = mats.FirstOrDefault(m => m.name == "Loading dock decal mat 2");
            var t1 = one?.GetTexture("_Base_Map");
            var t2 = two?.GetTexture("_Base_Map");
            if (t1 == null || t2 == null)
                return one;
            try
            {
                var mat = Make(number, one, t1, t2, log);
                Made[number] = mat;
                return mat;
            }
            catch (Exception e)
            {
                log.Warning($"Loading bay {number}: could not paint its number ({e.Message}); it shows bay 1's.");
                return one;
            }
        }

        private static Material Make(int number, Material one, Texture t1, Texture t2, MelonLogger.Instance log)
        {
            int w = t1.width, h = t1.height;
            var a = Read(t1, w, h);
            var b = Read(t2, w, h);

            // the number's place: the biggest solid patch where bay 1's paint and bay 2's differ strongly (the worn
            // texture differs here and there between the two; the numbers differ in a block)
            const int cell = 16;
            int cols = w / cell, rows = h / cell;
            var dense = new bool[cols * rows];
            for (var cy = 0; cy < rows; cy++)
                for (var cx = 0; cx < cols; cx++)
                {
                    var count = 0;
                    for (var y = cy * cell; y < (cy + 1) * cell; y++)
                        for (var x = cx * cell; x < (cx + 1) * cell; x++)
                            if (Math.Abs(a[y * w + x].a - b[y * w + x].a) > 150)
                                count++;
                    dense[cy * cols + cx] = count > cell * cell / 5;
                }
            var seen = new bool[dense.Length];
            (int x0, int y0, int x1, int y1, int n) biggest = (0, 0, -1, -1, 0);
            for (var start = 0; start < dense.Length; start++)
            {
                if (!dense[start] || seen[start])
                    continue;
                var queue = new Queue<int>();
                queue.Enqueue(start);
                seen[start] = true;
                (int x0, int y0, int x1, int y1, int n) part = (cols, rows, -1, -1, 0);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    int cx = c % cols, cy = c / cols;
                    part = (Math.Min(part.x0, cx), Math.Min(part.y0, cy), Math.Max(part.x1, cx), Math.Max(part.y1, cy), part.n + 1);
                    for (var dy = -1; dy <= 1; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= cols || ny >= rows)
                                continue;
                            var k = ny * cols + nx;
                            if (dense[k] && !seen[k])
                            {
                                seen[k] = true;
                                queue.Enqueue(k);
                            }
                        }
                }
                if (part.n > biggest.n)
                    biggest = part;
            }
            if (biggest.n == 0)
                throw new InvalidOperationException("bays 1 and 2 look the same");
            const int pad = 6;
            var x0 = Math.Max(0, biggest.x0 * cell - pad);
            var y0 = Math.Max(0, biggest.y0 * cell - pad);
            var x1 = Math.Min(w - 1, (biggest.x1 + 1) * cell - 1 + pad);
            var y1 = Math.Min(h - 1, (biggest.y1 + 1) * cell - 1 + pad);
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            var two = new bool[bw * bh];
            for (var y = 0; y < bh; y++)
                for (var x = 0; x < bw; x++)
                    two[y * bw + x] = b[(y0 + y) * w + x0 + x].a > 128;

            // the paint's colour: bay 1's painted pixels
            long r = 0, g = 0, bl = 0, n = 0;
            foreach (var p in a)
                if (p.a > 200)
                {
                    r += p.r; g += p.g; bl += p.b; n++;
                }
            var paint = n > 0 ? new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 255) : new Color32(230, 170, 60, 255);

            // the digit drawn here, then turned and fitted the way that matches the game's "2" best
            var font = Font();
            var drawnTwo = Glyph("2", font);
            var best = Enumerable.Range(0, 8).Select(o => (o, score: Score(Fit(drawnTwo, bw, bh, o), two))).OrderByDescending(s => s.score).First();
            var digit = Fit(Glyph(number.ToString(), font), bw, bh, best.o);

            var px = (Color32[])a.Clone();
            for (var y = 0; y < bh; y++)
                for (var x = 0; x < bw; x++)
                {
                    var i = (y0 + y) * w + x0 + x;
                    var cover = digit[y * bw + x];
                    px[i] = new Color32(paint.r, paint.g, paint.b, (byte)(cover * 235f));
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = $"Loading bay {number}", wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            Object.DontDestroyOnLoad(tex);
            var mat = new Material(one) { name = $"Loading dock decal mat {number} (MapPlus)" };
            mat.SetTexture("_Base_Map", tex);
            Object.DontDestroyOnLoad(mat);
            log.Msg($"Loading bay {number}: paint made from bay 1's ({w} x {h}, number box {bw} x {bh} at {x0},{y0}, font {font?.name}, turn {best.o}, match {best.score:0.00}).");
            return mat;
        }

        /// <summary>Pixels of a texture that need not be readable (through a render texture).</summary>
        private static Color32[] Read(Texture source, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            Object.Destroy(copy);
            return px;
        }

        /// <summary>A bold font of the game's (stencil numbers on a car park are bold).</summary>
        private static TMP_FontAsset Font()
        {
            var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f => !f.name.Contains("Italic")).ToArray();
            return fonts.FirstOrDefault(f => f.name.Contains("ExtraBold") || f.name.Contains("Black")) ?? fonts.FirstOrDefault(f => f.name.Contains("Bold")) ?? fonts.FirstOrDefault();
        }

        /// <summary>A digit drawn white on clear, 256 px square, as coverage (0..1), cropped to the glyph.</summary>
        private static (float[] cover, int w, int h) Glyph(string text, TMP_FontAsset font)
        {
            var go = new GameObject("MapPlus digit");
            go.transform.position = new Vector3(0f, -400f, 0f);
            try
            {
                var tmp = go.AddComponent<TextMeshPro>();
                if (font != null)
                    tmp.font = font;
                tmp.text = text;
                tmp.fontSize = 10f;
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableWordWrapping = false;
                tmp.ForceMeshUpdate();
                var size = tmp.bounds.size;
                var scale = 1.8f / Math.Max(0.01f, Math.Max(size.x, size.y));
                go.transform.localScale = Vector3.one * scale;
                tmp.ForceMeshUpdate();
                var centre = go.transform.TransformPoint(tmp.bounds.center);
                var shot = IsolatedRender.Shot(new[] { go.transform }, centre - Vector3.forward * 10f, centre, 256, 16f);
                Color32[] px = shot.GetPixels32();
                Object.Destroy(shot);
                int gx0 = 256, gy0 = 256, gx1 = -1, gy1 = -1;
                for (var y = 0; y < 256; y++)
                    for (var x = 0; x < 256; x++)
                        if (px[y * 256 + x].a > 40)
                        {
                            gx0 = Math.Min(gx0, x); gx1 = Math.Max(gx1, x);
                            gy0 = Math.Min(gy0, y); gy1 = Math.Max(gy1, y);
                        }
                if (gx1 < 0)
                    throw new InvalidOperationException($"'{text}' drew nothing");
                int cw = gx1 - gx0 + 1, ch = gy1 - gy0 + 1;
                var cover = new float[cw * ch];
                for (var y = 0; y < ch; y++)
                    for (var x = 0; x < cw; x++)
                        cover[y * cw + x] = px[(gy0 + y) * 256 + gx0 + x].a / 255f;
                return (cover, cw, ch);
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        /// <summary>
        /// The glyph turned/mirrored by <paramref name="o"/> (0..7), scaled to fill the box's height (or width,
        /// whichever its turned shape needs) less a margin, centred.
        /// </summary>
        private static float[] Fit((float[] cover, int w, int h) glyph, int bw, int bh, int o)
        {
            var swap = (o & 1) == 1;
            int gw = swap ? glyph.h : glyph.w, gh = swap ? glyph.w : glyph.h;
            var s = Math.Min((bw - 8f) / gw, (bh - 8f) / gh);
            var outW = gw * s;
            var outH = gh * s;
            var ox = (bw - outW) / 2f;
            var oy = (bh - outH) / 2f;
            var result = new float[bw * bh];
            for (var y = 0; y < bh; y++)
                for (var x = 0; x < bw; x++)
                {
                    var u = (x - ox) / s;
                    var v = (y - oy) / s;
                    if (u < 0 || v < 0 || u >= gw || v >= gh)
                        continue;
                    // turned-glyph (u, v) back to the glyph's own pixel
                    float gu = u, gv = v;
                    if (swap) { gu = v; gv = u; }
                    if ((o & 2) == 2) gu = glyph.w - 1 - gu;
                    if ((o & 4) == 4) gv = glyph.h - 1 - gv;
                    var ix = Math.Clamp((int)gu, 0, glyph.w - 1);
                    var iy = Math.Clamp((int)gv, 0, glyph.h - 1);
                    result[y * bw + x] = glyph.cover[iy * glyph.w + ix];
                }
            return result;
        }

        private static float Score(float[] drawn, bool[] game)
        {
            float hit = 0f, union = 0f;
            for (var i = 0; i < drawn.Length; i++)
            {
                var d = drawn[i] > 0.5f;
                if (d && game[i])
                    hit++;
                if (d || game[i])
                    union++;
            }
            return union > 0f ? hit / union : 0f;
        }
    }
}
