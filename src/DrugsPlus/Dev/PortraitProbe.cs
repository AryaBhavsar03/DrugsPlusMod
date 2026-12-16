using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using DrugsPlus.Content;
using DrugsPlus.Npcs;
using Il2CppScheduleOne.NPCs;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;
using S1Npc = S1API.Entities.NPC;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-portrait": renders Walter Greene's phone portrait from his real in-game avatar on a transparent
    /// background, framed and lit like the game's own NPC mugshots (S1API's capture through the game's mugshot rig
    /// also picks up the scene behind him). Saves walter_portrait_*.png at a few framings plus native mugshots for
    /// comparison; the chosen one goes to src/DrugsPlus/Assets/Portraits/walter_greene.png.
    /// </summary>
    internal static class PortraitProbe
    {
        private const int RenderSize = 768;
        private const int Size = 256;

        public static IEnumerator Run(HarnessContext ctx)
        {
            var npcs = Object.FindObjectsOfType<NPC>().Where(n => n != null).ToArray();
            foreach (var id in new[] { "salvador_moreno", "albert_hoover", "benji_coleman", "brad_crosby", "kevin_oakley" })
            {
                var npc = npcs.FirstOrDefault(n => IdOf(n) == id);
                if (MugshotOf(npc) != null)
                {
                    ctx.SaveSprite(npc.MugshotSprite, "m_ref_" + id);
                    var r = npc.MugshotSprite.textureRect;
                    ctx.Info($"ref.{id}", $"{npc.MugshotSprite.texture.width}x{npc.MugshotSprite.texture.height}, rect {r}");
                }
            }

            // The game's own supplier texts, for wording Walter's the same way.
            foreach (var supplier in Object.FindObjectsOfType<Il2CppScheduleOne.Economy.Supplier>())
            {
                try
                {
                    var data = supplier?.SupplierData;
                    if (data != null)
                        ctx.Info($"text.{IdOf(supplier)}", $"recommend: \"{data.SupplierRecommendMessage}\" | unlock hint: \"{data.SupplierUnlockHint}\"");
                }
                catch (Exception e)
                {
                    ctx.Info("text.error", e.Message);
                }
            }

            var wrapper = S1Npc.Get<WalterGreene>();
            var walter = npcs.FirstOrDefault(n => IdOf(n) == WalterGreene.NpcId);
            if (!ctx.Check("portrait.walter", walter != null && walter.Avatar != null && wrapper != null, walter != null ? walter.FullName : "not spawned"))
                yield break;

            // Bring him out where he can stand normally (suppliers hide between meetups).
            var home = walter.transform.position;
            var main = Camera.main;
            if (main == null || !NpcTests.TryFindClearSpot(main.transform.position, out _, out var spot))
                spot = main != null ? main.transform.position + main.transform.forward * 3f : home;
            walter.SetVisible(true, false);
            wrapper.Movement.Warp(spot);
            yield return new WaitForSeconds(1.5f);
            var toPlayer = Vector3.ProjectOnPlane(main != null ? main.transform.position - spot : Vector3.forward, Vector3.up).normalized;
            wrapper.Movement.FacePoint(spot + toPlayer * 3f + Vector3.up * 1.5f);
            yield return new WaitForSeconds(2f);

            var avatar = walter.Avatar.transform;
            var bones = avatar.GetComponentsInChildren<Transform>(true);
            var head = bones.FirstOrDefault(t => t.name.ToLowerInvariant() == "head")
                       ?? bones.FirstOrDefault(t => t.name.ToLowerInvariant().Contains("head"));
            if (!ctx.Check("portrait.head", head != null, head != null ? head.name : "no head bone"))
            {
                Hide(walter, wrapper, home);
                yield break;
            }

            var forward = Vector3.ProjectOnPlane(walter.transform.forward, Vector3.up).normalized;
            ctx.Info("portrait.head", $"head at {head.position}, feet at {walter.transform.position}, facing {forward}");

            var extras = NpcTests.DressRenderers(walter);
            ctx.Check("portrait.dressed", extras.Length >= 4, $"{extras.Length} hair/accessory renderers: {string.Join(", ", extras.Take(8))}");
            DumpRendering(ctx, walter);

            // A native NPC rendered the same way, saved next to its own mugshot, to match framing and lighting.
            var reference = npcs.Where(n => n != walter && IdOf(n) != null && n.Avatar != null && n.isVisible && MugshotOf(n) != null)
                .OrderBy(n => (n.transform.position - spot).sqrMagnitude)
                .FirstOrDefault();
            if (reference != null)
                ctx.SaveSprite(MugshotOf(reference), "cal_native_" + IdOf(reference));

            foreach (var (subject, name) in new[] { (walter, "walter"), (reference, "cal_ours_" + IdOf(reference)) })
            {
                if (subject == null)
                    continue;
                var subjectHead = HeadOf(subject);
                if (subjectHead == null)
                    continue;
                var facing = Vector3.ProjectOnPlane(subject.transform.forward, Vector3.up).normalized;

                // Looking straight at the camera, as in the game's mugshots (NPCs otherwise look at the player).
                var look = subject.Avatar.LookController;
                for (var t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    look?.OverrideLookTarget(subjectHead.position + facing * 1.6f, 100, false);
                    yield return null;
                }
                look?.OverrideLookTarget(subjectHead.position + facing * 1.6f, 100, false);

                // Frame the face itself (idle animations tilt the head): up from the head bone to the head top,
                // forward through the eyes; the camera looks square on with the same up.
                var frame = FaceFrame(subject, subjectHead);
                ctx.Info("portrait." + name + ".frame", $"head height {frame.HeadHeight:0.000}, up {frame.Up}, forward {frame.Forward}");
                // Framed like the game's mugshots (whole head, top near the edge, a little neck; slightly turned),
                // 512 px like theirs.
                const float fov = 16f;
                var distance = frame.HeadHeight * 1.5f * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

                // Eyes on the camera itself, then frame again (the head follows the gaze a little).
                for (var t = 0f; t < 0.8f; t += Time.deltaTime)
                {
                    var eyeTarget = subjectHead.position + frame.Up * (frame.HeadHeight * 0.47f) +
                                    Quaternion.AngleAxis(12f, frame.Up) * frame.Forward * distance;
                    look?.OverrideLookTarget(eyeTarget, 100, false);
                    yield return null;
                }
                frame = FaceFrame(subject, subjectHead);
                var target = subjectHead.position + frame.Up * (frame.HeadHeight * 0.47f);
                var direction = Quaternion.AngleAxis(12f, frame.Up) * frame.Forward;
                var shot = IsolatedRender.Shot(new[] { subject.transform }, target + direction * distance, target, 1024, fov,
                    1.5f, 0.65f, 0.95f, cameraUp: frame.Up);
                var portrait = Downscale(shot, 512);
                Write(ctx, name + "_portrait", portrait);
                Object.Destroy(shot);
                ctx.Info("portrait." + name, $"rendered (head {subjectHead.position}, facing {facing})");
            }

            Hide(walter, wrapper, home);
            ctx.Check("portrait.rendered", File.Exists(Path.Combine(ctx.OutDir, "walter_portrait.png")), "walter_portrait.png (copy to src/DrugsPlus/Assets/Portraits/walter_greene.png), cal_*.png");
        }

        /// <summary>The face's own axes: up (head bone to head top), forward (through the eyes), head height.</summary>
        internal static (Vector3 Up, Vector3 Forward, float HeadHeight) FaceFrame(NPC npc, Transform head)
        {
            var bones = npc.Avatar.GetComponentsInChildren<Transform>(true);
            var top = bones.FirstOrDefault(t => t.name.Contains("HeadTop"));
            var up = top != null ? (top.position - head.position).normalized : head.up;
            var height = top != null ? Vector3.Distance(top.position, head.position) : 0.25f;
            var eyes = npc.Avatar.GetComponentsInChildren<Renderer>(false).Where(r => r.name == "Eye").Select(r => r.bounds.center).ToArray();
            var forward = Vector3.ProjectOnPlane(npc.transform.forward, up).normalized;
            if (eyes.Length > 0)
            {
                var mid = eyes.Aggregate(Vector3.zero, (s, e) => s + e) / eyes.Length;
                var onAxis = head.position + up * Vector3.Dot(mid - head.position, up);
                if ((mid - onAxis).sqrMagnitude > 1e-6f)
                    forward = (mid - onAxis).normalized;
            }
            return (up, forward, height);
        }

        private static Sprite MugshotOf(NPC npc)
        {
            try
            {
                return npc != null ? npc.MugshotSprite : null;
            }
            catch
            {
                return null;
            }
        }

        private static Transform HeadOf(NPC npc)
        {
            var bones = npc.Avatar.GetComponentsInChildren<Transform>(true);
            return bones.FirstOrDefault(t => t.name.ToLowerInvariant().EndsWith(":head") || t.name.ToLowerInvariant() == "head");
        }

        /// <summary>The URP renderers and their screen effects, the game's icon/mugshot/main cameras, layer names and
        /// Walter's renderers (probe_rendering.txt).</summary>
        private static void DumpRendering(HarnessContext ctx, NPC walter)
        {
            var sb = new StringBuilder();
            var list = IsolatedRender.UrpAsset?.m_RendererDataList;
            sb.AppendLine($"URP asset: {IsolatedRender.UrpAsset?.name}; default renderer: {IsolatedRender.UrpAsset?.m_DefaultRendererIndex}");
            for (var i = 0; list != null && i < list.Length; i++)
            {
                var data = list[i];
                var urd = data?.TryCast<UnityEngine.Rendering.Universal.UniversalRendererData>();
                sb.AppendLine($"renderer {i}: {data?.name} ({data?.GetIl2CppType().Name}) opaque mask {urd?.opaqueLayerMask.value} transparent mask {urd?.transparentLayerMask.value} " +
                              $"path {urd?.renderingMode}");
                var features = data?.rendererFeatures;
                for (var f = 0; features != null && f < features.Count; f++)
                    sb.AppendLine($"    feature {features[f]?.name} ({features[f]?.GetIl2CppType().Name}) active {features[f]?.isActive}");
            }
            foreach (var cam in Object.FindObjectsOfType<Camera>(true))
                sb.AppendLine("camera " + Describe(cam));
            try
            {
                var generator = Il2CppScheduleOne.DevUtilities.IconGenerator.Instance;
                sb.AppendLine($"IconGenerator: {(generator != null ? generator.name : "none")} camera {Describe(generator?.CameraPosition)} layer '{Il2CppScheduleOne.DevUtilities.IconGenerator.LayerMaskName}' renderer data {generator?.rendererData?.name}");
            }
            catch (Exception e)
            {
                sb.AppendLine("IconGenerator: " + e.Message);
            }
            foreach (var m in Object.FindObjectsOfType<Il2CppScheduleOne.Avatar.Tools.MugshotGenerator>(true))
            {
                sb.AppendLine($"MugshotGenerator {m.name} size {Il2CppScheduleOne.Avatar.Tools.MugshotGenerator.MugshotSize} cameraPosition {m._cameraPosition?.name}");
                foreach (var cam in m.GetComponentsInChildren<Camera>(true))
                    sb.AppendLine("    camera " + Describe(cam));
            }
            for (var l = 0; l < 32; l++)
            {
                var name = LayerMask.LayerToName(l);
                if (!string.IsNullOrEmpty(name))
                    sb.AppendLine($"layer {l}: {name}");
            }
            sb.AppendLine("Applied skin colours:");
            foreach (var npc in Object.FindObjectsOfType<NPC>().Take(60))
            {
                try
                {
                    var appearance = npc.Avatar?.Appearance;
                    if (appearance != null)
                    {
                        var c = (Color32)appearance._appliedSkinColor;
                        sb.AppendLine($"    {IdOf(npc)}: ({c.r}, {c.g}, {c.b}) tone {appearance.PrimarySkinTone}");
                    }
                }
                catch (Exception e)
                {
                    sb.AppendLine($"    {IdOf(npc)}: {e.Message}");
                }
            }
            sb.AppendLine("Walter's renderers:");
            foreach (var r in walter.GetComponentsInChildren<Renderer>(true))
            {
                var mats = string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : $"{m.name} [{m.shader?.name}]"));
                sb.AppendLine($"    {r.name} ({r.GetIl2CppType().Name}) enabled {r.enabled} active {r.gameObject.activeInHierarchy} layer {LayerMask.LayerToName(r.gameObject.layer)} mats {mats}");
            }
            ctx.WriteFile("probe_rendering.txt", sb.ToString());
        }

        private static string Describe(Camera cam)
        {
            if (cam == null)
                return "null";
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var layers = Enumerable.Range(0, 32).Where(l => (cam.cullingMask & (1 << l)) != 0).Select(LayerMask.LayerToName);
            return $"{cam.name} enabled {cam.enabled} renderer {(data != null ? data.m_RendererIndex : -9)} clear {cam.clearFlags} bg {cam.backgroundColor} " +
                   $"postfx {data?.renderPostProcessing} mask [{string.Join(",", layers)}]";
        }


        private static void Hide(NPC walter, S1Npc wrapper, Vector3 home)
        {
            walter.SetVisible(false, false);
            wrapper.Movement.Warp(home);
        }

        /// <summary>NPC.ID, or null for an NPC whose ID can't be read (some throw while not fully set up).</summary>
        private static string IdOf(NPC npc)
        {
            try
            {
                return npc != null ? npc.ID : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Box-filtered downscale (keeps alpha-weighted colours).</summary>
        private static Texture2D Downscale(Texture2D source, int size)
        {
            Color32[] px = source.GetPixels32();
            var f = source.width / size;
            var result = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (var yy = 0; yy < f; yy++)
                        for (var xx = 0; xx < f; xx++)
                        {
                            var c = px[(y * f + yy) * source.width + x * f + xx];
                            r += c.r * c.a;
                            g += c.g * c.a;
                            b += c.b * c.a;
                            a += c.a;
                        }
                    if (a < 1f)
                        continue;
                    result[y * size + x] = new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / (f * f)));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(result);
            texture.Apply();
            return texture;
        }

        private static void Write(HarnessContext ctx, string name, Texture2D texture) =>
            File.WriteAllBytes(Path.Combine(ctx.OutDir, name + ".png"), Il2CppImageConversionManager.EncodeToPNG(texture));
    }
}
