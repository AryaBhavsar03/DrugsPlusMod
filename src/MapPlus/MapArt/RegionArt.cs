using MapPlus.Region;
using MelonLoader;
using UnityEngine;

namespace MapPlus.MapArt
{
    /// <summary>
    /// The picture the game's "region unlocked" screen shows (MapRegionData.RegionSprite, 1024 x 576 like the game's
    /// own): rendered once per load from above the Downtown wharf, looking over Shore Drive to the beach.
    /// </summary>
    internal static class RegionArt
    {
        private static readonly Vector3 From = new(112f, 38f, 104f);
        private static readonly Vector3 To = new(80f, 0f, 172f);

        public static bool Render(MelonLogger.Instance log)
        {
            var main = Camera.main;
            var data = RegionRegistration.Data;
            if (main == null || data == null)
                return false;

            var go = new GameObject("MapPlus Region Art Camera");
            var rt = RenderTexture.GetTemporary(1024, 576, 24, RenderTextureFormat.ARGB32);
            var fog = RenderSettings.fog;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.CopyFrom(main);
                cam.enabled = false;
                cam.fieldOfView = 46f;
                cam.farClipPlane = 1500f;
                cam.targetTexture = rt;
                go.transform.position = From;
                go.transform.LookAt(To);
                RenderSettings.fog = false;
                cam.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(1024, 576, TextureFormat.RGBA32, false) { name = "Region_SunsetShores" };
                tex.ReadPixels(new Rect(0, 0, 1024, 576), 0, 0);
                tex.Apply(false, false);
                RenderTexture.active = previous;
                Object.DontDestroyOnLoad(tex);
                var sprite = Sprite.Create(tex, new Rect(0, 0, 1024, 576), new Vector2(0.5f, 0.5f), 100f);
                sprite.name = "Region_SunsetShores";
                Object.DontDestroyOnLoad(sprite);
                data.RegionSprite = sprite;
                log.Msg("Sunset Shores region picture rendered.");
                return true;
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(go);
            }
        }
    }
}
