using System.Collections;
using System.IO;
using System.Linq;
using Il2CppScheduleOne.NPCs;
using MapPlus.Npcs;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-portraits": renders each resident's phone portrait from their real in-game avatar on a
    /// transparent background, framed like the game's own mugshots (S1API's generated mugshots miss clothing on this
    /// game version). Writes portraits/&lt;name&gt;.png; copy them to src/MapPlus/Assets/Portraits/.
    /// Same method as DrugsPlus' Walter Greene portrait (Dev/PortraitProbe.cs there).
    /// </summary>
    internal static class PortraitProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var dir = Path.Combine(ctx.OutDir, "portraits");
            Directory.CreateDirectory(dir);
            Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Teleport(new Vector3(47f, 0.3f, 134f), true);
            yield return new WaitForSeconds(2f);

            var npcs = Object.FindObjectsOfType<NPC>(true).Select(n => (Npc: n, Id: SafeId(n))).Where(p => p.Id != null && p.Id.StartsWith("mapplus_"))
                .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Npc);
            var spot = new Vector3(47f, 0.1f, 139f);
            var written = 0;
            foreach (var (specId, fileName) in Residents.All.Select(s => (s.Id, s.Id.Replace("mapplus_", ""))).Append((GasMartClerk.NpcId, "marisol_reyes")).Append((HardwareClerk.NpcId, "wade_pruitt")))
            {
                if (!npcs.TryGetValue(specId, out var npc) || npc.Avatar == null)
                    continue;
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.DisableSchedule();
                if (npc.isInBuilding && npc.CurrentBuilding != null)
                    npc.ExitBuilding(npc.CurrentBuilding);
                npc.SetVisible(true, false);
                npc.Movement.Warp(spot);
                yield return new WaitForSeconds(1f);
                npc.Movement.FacePoint(spot + Vector3.back * 3f + Vector3.up * 1.5f); // toward the player
                yield return new WaitForSeconds(1.5f);

                var head = HeadOf(npc);
                if (head == null)
                    continue;
                var look = npc.Avatar.LookController;
                var frame = FaceFrame(npc, head);
                const float fov = 16f;
                var distance = frame.HeadHeight * 1.5f * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                for (var t = 0f; t < 1.2f; t += Time.deltaTime)
                {
                    var eyeTarget = head.position + frame.Up * (frame.HeadHeight * 0.47f) + Quaternion.AngleAxis(12f, frame.Up) * frame.Forward * distance;
                    look?.OverrideLookTarget(eyeTarget, 100, false);
                    yield return null;
                }
                frame = FaceFrame(npc, head);
                var target = head.position + frame.Up * (frame.HeadHeight * 0.47f);
                var direction = Quaternion.AngleAxis(12f, frame.Up) * frame.Forward;
                var shot = IsolatedRender.Shot(new[] { npc.transform }, target + direction * distance, target, 1024, fov, 1.5f, 0.65f, 0.95f, cameraUp: frame.Up);
                var portrait = Downscale(shot, 512);
                File.WriteAllBytes(Path.Combine(dir, fileName + ".png"), UnityEngine.Il2CppImageConversionManager.EncodeToPNG(portrait));
                Object.Destroy(shot);
                Object.Destroy(portrait);
                written++;

                var spec = Residents.All.FirstOrDefault(s => s.Id == specId);
                npc.Movement.Warp(spec != null ? SunsetShoresResident.HomeDoorFor(spec) : GasMartClerk.Counter);
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.EnableSchedule();
            }
            ctx.Check("portraits.written", written == Residents.All.Length + 2, $"{written} portraits in {dir}");
        }

        private static string SafeId(NPC npc)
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

        private static Transform HeadOf(NPC npc)
        {
            var bones = npc.Avatar.GetComponentsInChildren<Transform>(true);
            return bones.FirstOrDefault(t => t.name.ToLowerInvariant().EndsWith(":head") || t.name.ToLowerInvariant() == "head");
        }

        /// <summary>The face's own axes: up (head bone to head top), forward (through the eyes), head height.</summary>
        private static (Vector3 Up, Vector3 Forward, float HeadHeight) FaceFrame(NPC npc, Transform head)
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
    }
}
