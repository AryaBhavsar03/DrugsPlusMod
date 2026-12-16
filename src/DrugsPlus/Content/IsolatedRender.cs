using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Renders just some objects onto a transparent background, the way the game's own item icons were made: each
    /// shot is taken on black and on white, and the difference gives the alpha (glass comes out see-through).
    /// Lighting is fixed (our key and fill light plus flat ambient; every scene light is off for the shot), so the
    /// result does not depend on the scene, time of day or weather. Used for the Poppy Seed icon (at load time) and,
    /// in the dev probe, for Walter Greene's portrait.
    /// </summary>
    internal static class IsolatedRender
    {
        public static int Layer
        {
            get
            {
                // The game's own icon layer (its icon camera renders just this one; nothing else in the world uses it).
                var layer = LayerMask.NameToLayer("RuntimePreviewGeneration");
                if (layer < 0)
                    layer = LayerMask.NameToLayer("IconGeneration");
                return layer >= 0 ? layer : 20;
            }
        }

        internal static UniversalRenderPipelineAsset UrpAsset =>
            (GraphicsSettings.currentRenderPipeline ?? QualitySettings.renderPipeline)?.TryCast<UniversalRenderPipelineAsset>();

        /// <param name="subjects">Objects to render (their renderers go on the game's icon layer for the shot).</param>
        /// <param name="size">Square render size in pixels (render large and <see cref="Fit"/> down for smooth edges).</param>
        /// <param name="cameraUp">Camera roll (default: world up).</param>
        /// <param name="include">Which of the subjects' renderers to draw (default: all enabled ones).</param>
        /// <remarks>Uses the game's main URP renderer with its screen effects (its own fog, volumetric fog, Beautify,
        /// god rays, outlines, ...) switched off for the shot, as they paint the background and would spoil the alpha.
        /// Everything changed is restored before returning, in the same frame.</remarks>
        public static Texture2D Shot(IEnumerable<Transform> subjects, Vector3 cameraPosition, Vector3 target, int size,
            float fov = 16f, float key = 1.05f, float fill = 0.4f, float ambient = 0.5f, float reflections = 0.25f,
            Vector3 cameraUp = default, System.Func<Renderer, bool> include = null)
        {
            var layer = Layer;
            var renderers = subjects.Where(s => s != null)
                .SelectMany(s => s.GetComponentsInChildren<Renderer>(false))
                .Where(r => r.enabled && (include == null || include(r)))
                .ToArray();
            var oldLayers = renderers.Select(r => r.gameObject.layer).ToArray();
            var oldProbes = renderers.Select(r => r.lightProbeUsage).ToArray();
            var sceneLights = Object.FindObjectsOfType<Light>().Where(l => l != null && l.enabled).ToArray();
            var oldAmbientMode = RenderSettings.ambientMode;
            var oldAmbientProbe = RenderSettings.ambientProbe;
            var oldFog = RenderSettings.fog;
            var pausedFeatures = new List<ScriptableRendererFeature>();
            GameObject rig = null, keyLight = null, fillLight = null;
            RenderTexture rt = null;
            try
            {
                foreach (var r in renderers)
                {
                    r.gameObject.layer = layer;
                    r.lightProbeUsage = LightProbeUsage.Off; // the flat ambient below, not the scene's light probes
                }

                // Fixed lighting: scene lights off, flat ambient, no fog.
                foreach (var l in sceneLights)
                    l.enabled = false;
                var flat = new SphericalHarmonicsL2();
                flat.AddAmbientLight(new Color(ambient, ambient, ambient));
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientProbe = flat;
                RenderSettings.fog = false;

                var asset = UrpAsset;
                var rendererIndex = asset != null ? asset.m_DefaultRendererIndex : -1;
                if (asset != null && rendererIndex >= 0 && rendererIndex < asset.m_RendererDataList.Length)
                {
                    var features = asset.m_RendererDataList[rendererIndex]?.rendererFeatures;
                    for (var f = 0; features != null && f < features.Count; f++)
                    {
                        if (features[f] != null && features[f].isActive)
                        {
                            features[f].SetActive(false);
                            pausedFeatures.Add(features[f]);
                        }
                    }
                }

                rig = new GameObject("DP_ShotRig");
                var camera = rig.AddComponent<Camera>();
                camera.enabled = false;
                camera.cullingMask = 1 << layer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 50f;
                camera.fieldOfView = fov;
                var cameraData = rig.GetComponent<UniversalAdditionalCameraData>() ?? rig.AddComponent<UniversalAdditionalCameraData>();
                if (rendererIndex >= 0)
                    cameraData.SetRenderer(rendererIndex);
                cameraData.renderPostProcessing = false;
                rig.transform.position = cameraPosition;
                rig.transform.LookAt(target, cameraUp == Vector3.zero ? Vector3.up : cameraUp);

                // Key from the upper left (as seen by the camera), soft fill from the right.
                var forward = rig.transform.forward;
                var right = rig.transform.right;
                keyLight = new GameObject("DP_ShotKey");
                var keyComponent = keyLight.AddComponent<Light>();
                keyComponent.type = LightType.Directional;
                keyComponent.intensity = key;
                keyComponent.shadows = LightShadows.None;
                keyLight.transform.rotation = Quaternion.LookRotation(forward + Vector3.down * 0.7f + right * 0.6f);
                fillLight = new GameObject("DP_ShotFill");
                var fillComponent = fillLight.AddComponent<Light>();
                fillComponent.type = LightType.Directional;
                fillComponent.intensity = fill;
                fillComponent.shadows = LightShadows.None;
                fillLight.transform.rotation = Quaternion.LookRotation(forward - right * 0.8f + Vector3.down * 0.2f);

                rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = rt;
                var onBlack = Capture(camera, rt, Color.black, size);
                var onWhite = Capture(camera, rt, Color.white, size);
                camera.targetTexture = null;
                var result = Combine(onBlack, onWhite);
                Object.Destroy(onBlack);
                Object.Destroy(onWhite);
                return result;
            }
            finally
            {
                if (rig != null)
                    Object.Destroy(rig);
                if (keyLight != null)
                    Object.Destroy(keyLight);
                if (fillLight != null)
                    Object.Destroy(fillLight);
                if (rt != null)
                {
                    rt.Release();
                    Object.Destroy(rt);
                }
                foreach (var feature in pausedFeatures)
                {
                    if (feature != null)
                        feature.SetActive(true);
                }
                foreach (var l in sceneLights)
                {
                    if (l != null)
                        l.enabled = true;
                }
                RenderSettings.ambientMode = oldAmbientMode;
                RenderSettings.ambientProbe = oldAmbientProbe;
                RenderSettings.fog = oldFog;
                for (var i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null)
                        continue;
                    renderers[i].gameObject.layer = oldLayers[i];
                    renderers[i].lightProbeUsage = oldProbes[i];
                }
            }
        }

        private static Texture2D Capture(Camera camera, RenderTexture rt, Color background, int size)
        {
            camera.backgroundColor = background;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            return texture;
        }

        /// <summary>Alpha = 1 - (white render - black render); colour = black render / alpha.</summary>
        private static Texture2D Combine(Texture2D onBlack, Texture2D onWhite)
        {
            Color32[] b = onBlack.GetPixels32();
            Color32[] w = onWhite.GetPixels32();
            var result = new Color32[b.Length];
            for (var i = 0; i < b.Length; i++)
            {
                var diff = ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 765f;
                var a = Mathf.Clamp01(1f - diff);
                if (a < 0.004f)
                {
                    result[i] = new Color32(0, 0, 0, 0);
                    continue;
                }
                result[i] = new Color32(
                    (byte)Mathf.Min(255f, b[i].r / a),
                    (byte)Mathf.Min(255f, b[i].g / a),
                    (byte)Mathf.Min(255f, b[i].b / a),
                    (byte)(a * 255f));
            }
            var texture = new Texture2D(onBlack.width, onBlack.height, TextureFormat.RGBA32, false);
            texture.SetPixels32(result);
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// Crops a render to its visible pixels and centres it on a transparent square of <paramref name="size"/> px,
        /// <paramref name="fill"/> of the height (area-averaged, so a large render comes out smooth), its width scaled by <paramref name="widthScale"/>.
        /// <paramref name="visible"/> is the drawn area (the game's seed icons use it as the sprite rect).
        /// </summary>
        public static Texture2D Fit(Texture2D source, int size, float fill, out Rect visible, float widthScale = 1f)
        {
            Color32[] px = source.GetPixels32();
            int sw = source.width, sh = source.height;
            int minX = sw, minY = sh, maxX = -1, maxY = -1;
            for (var y = 0; y < sh; y++)
                for (var x = 0; x < sw; x++)
                    if (px[y * sw + x].a > 5)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }

            var result = new Color32[size * size];
            visible = new Rect(0, 0, size, size);
            if (maxX >= 0)
            {
                var bw = maxX - minX + 1;
                var bh = maxY - minY + 1;
                var scale = Mathf.Min(size * fill / bh, size * 0.96f / (bw * widthScale)); // target px per source px (vertically)
                var scaleX = scale * widthScale;
                var ox = (size - bw * scaleX) / 2f;
                var oy = (size - bh * scale) / 2f;
                int vMinX = size, vMinY = size, vMaxX = -1, vMaxY = -1;
                for (var ty = 0; ty < size; ty++)
                {
                    // Source footprint of this target row; rows entirely outside the visible area stay transparent
                    // (clamping them instead would smear the edge row across the margin).
                    var fy0 = (ty - oy) / scale + minY;
                    var fy1 = (ty + 1 - oy) / scale + minY;
                    if (fy1 <= minY || fy0 >= maxY + 1)
                        continue;
                    var sy0 = Mathf.Max(minY, Mathf.FloorToInt(fy0));
                    var sy1 = Mathf.Min(maxY + 1, Mathf.Max(sy0 + 1, Mathf.CeilToInt(fy1)));
                    for (var tx = 0; tx < size; tx++)
                    {
                        var fx0 = (tx - ox) / scaleX + minX;
                        var fx1 = (tx + 1 - ox) / scaleX + minX;
                        if (fx1 <= minX || fx0 >= maxX + 1)
                            continue;
                        var sx0 = Mathf.Max(minX, Mathf.FloorToInt(fx0));
                        var sx1 = Mathf.Min(maxX + 1, Mathf.Max(sx0 + 1, Mathf.CeilToInt(fx1)));
                        if (sx1 <= sx0 || sy1 <= sy0)
                            continue;
                        float r = 0, g = 0, b = 0, a = 0;
                        var n = 0;
                        for (var y = sy0; y < sy1; y++)
                            for (var x = sx0; x < sx1; x++)
                            {
                                var c = px[y * sw + x];
                                r += c.r * c.a;
                                g += c.g * c.a;
                                b += c.b * c.a;
                                a += c.a;
                                n++;
                            }
                        if (a < 1f)
                            continue;
                        var alpha = a / n;
                        result[ty * size + tx] = new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)alpha);
                        if (alpha > 8f)
                        {
                            if (tx < vMinX) vMinX = tx;
                            if (tx > vMaxX) vMaxX = tx;
                            if (ty < vMinY) vMinY = ty;
                            if (ty > vMaxY) vMaxY = ty;
                        }
                    }
                }
                if (vMaxX >= 0)
                    visible = new Rect(vMinX, vMinY, vMaxX - vMinX + 1, vMaxY - vMinY + 1);
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(result);
            texture.Apply();
            return texture;
        }
    }
}
