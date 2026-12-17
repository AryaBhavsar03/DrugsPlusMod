using System;

namespace MapPlus
{
    /// <summary>
    /// Plain C# versions of the Mathf helpers. Under IL2CPP every Mathf call goes through the interop layer, which
    /// made the per-sample terrain and map loops (millions of calls) take seconds.
    /// </summary>
    internal static class Fast
    {
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));

        /// <summary>Smooth Hermite step of t in [0, 1] from <paramref name="from"/> to <paramref name="to"/> (as Mathf.SmoothStep).</summary>
        public static float SmoothStep(float from, float to, float t)
        {
            t = Clamp01(t);
            t = -2f * t * t * t + 3f * t * t;
            return to * t + from * (1f - t);
        }

        public static float Sqrt(float v) => MathF.Sqrt(v);
        public static float Abs(float v) => v < 0f ? -v : v;
        public static int RoundToInt(float v) => (int)MathF.Round(v);
    }
}
