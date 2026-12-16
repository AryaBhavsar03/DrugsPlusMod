using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DrugsPlus.Content;
using DrugsPlus.Growing;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Schedule1Mods.Shared;
using UnityEngine;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-seed": how the game's seed vials are built (coca and weed seeds): icon, the held, stored and
    /// planting (functional) prefabs, their materials, and the label textures saved as PNG, so the Poppy Seed can get
    /// a vial of its own in the same style.
    /// </summary>
    internal static class SeedProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var saved = new HashSet<string>();
            foreach (var id in new[] { "cocaseed", "ogkushseed", "sourdieselseed", "greencrackseed", "granddaddypurpleseed", Ids.PoppySeed })
            {
                var seed = Registry.GetItem(id)?.TryCast<SeedDefinition>();
                sb.AppendLine($"===== {id}: {seed?.Name}");
                if (seed == null)
                    continue;
                if (seed.Icon != null)
                {
                    ctx.SaveSprite(seed.Icon, "s_icon_" + id);
                    sb.AppendLine($"  icon '{seed.Icon.name}' {seed.Icon.texture.width}x{seed.Icon.texture.height} rect {seed.Icon.textureRect}");
                }
                Dump(sb, "stored", seed.StoredItem?.transform);
                Dump(sb, "equippable", seed.Equippable?.transform);
                Dump(sb, "functional", seed.FunctionSeedPrefab?.transform);
                if (seed.FunctionSeedPrefab?.TrashPrefab != null)
                    Dump(sb, "trash", seed.FunctionSeedPrefab.TrashPrefab.transform);

                foreach (var root in new[] { seed.StoredItem?.transform, seed.Equippable?.transform, seed.FunctionSeedPrefab?.transform })
                {
                    if (root == null)
                        continue;
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            var tex = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                            if (tex != null && saved.Add(tex.name))
                                SaveTexture(ctx, tex, "s_tex_" + tex.name);
                        }
                    }
                }
                yield return null;
            }

            // Our vial icon pipeline run on the coca vial (compare with the game's own coca icon) and the poppy vial as
            // the mod renders it at load time.
            var cocaSeed = Registry.GetItem("cocaseed")?.TryCast<SeedDefinition>();
            var poppySeed = Registry.GetItem(Ids.PoppySeed)?.TryCast<SeedDefinition>();
            if (cocaSeed?.StoredItem != null)
            {
                var visuals = PoppySeedVisuals.Visuals(cocaSeed.StoredItem.transform);
                sb.AppendLine($"label yaw from mesh: {PoppySeedVisuals.LabelYawFromMesh(visuals)?.ToString("0.0") ?? "mesh not readable"}");
                foreach (var r in visuals.GetComponentsInChildren<Renderer>(true))
                {
                    var path = r.transform == visuals ? r.name : r.transform.parent.name + "/" + r.name;
                    sb.AppendLine($"vial renderer {path} ({r.GetIl2CppType().Name}) enabled {r.enabled} layer {LayerMask.LayerToName(r.gameObject.layer)} " +
                                  $"bounds {r.bounds.size} mats [{string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : m.name))}]");
                }
                var coca = PoppySeedVisuals.RenderVialIcon(cocaSeed.StoredItem.transform, PoppySeedVisuals.IconYaw(cocaSeed.StoredItem.transform), out var cocaRect);
                Save(ctx, coca, "s_ours_cocaseed");
                sb.AppendLine($"our coca icon: visible rect {cocaRect}");
            }
            // Like the game's seed icons: a 256 px square sprite (slots stretch the sprite's rect to fill them) with a
            // tall, narrow vial in it (coca: 73 x 225 px visible).
            var iconRect = PoppySeedVisuals.Icon != null ? PoppySeedVisuals.Icon.rect : default;
            ctx.Check("seed.icon", PoppySeedVisuals.Icon != null && poppySeed != null && poppySeed.Icon == PoppySeedVisuals.Icon &&
                                   Mathf.Approximately(iconRect.width, iconRect.height),
                PoppySeedVisuals.Icon != null ? $"rect {iconRect}" : "not rendered");
            if (PoppySeedVisuals.Icon != null)
                ctx.SaveSprite(PoppySeedVisuals.Icon, "s_ours_dp_poppy_seed");
            if (PoppySeedVisuals.LabelTexture != null)
                SaveTexture(ctx, PoppySeedVisuals.LabelTexture, "s_tex_poppy_label");
            ctx.WriteFile("probe_seeds.txt", sb.ToString());
        }

        private static void Save(HarnessContext ctx, Texture2D texture, string name) =>
            File.WriteAllBytes(Path.Combine(ctx.OutDir, name + ".png"), Il2CppImageConversionManager.EncodeToPNG(texture));

        private static void Dump(StringBuilder sb, string label, Transform root)
        {
            sb.AppendLine($"  -- {label}: {root?.name}");
            if (root != null)
                Walk(sb, root, root, 0);
        }

        private static void Walk(StringBuilder sb, Transform root, Transform t, int level)
        {
            if (level > 8)
                return;
            var comps = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform").ToArray();
            var line = $"    {new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (inactive)")} [{string.Join(",", comps)}] " +
                       $"pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}";
            var mf = t.GetComponent<MeshFilter>();
            var r = t.GetComponent<Renderer>();
            if (mf?.sharedMesh != null)
                line += $" mesh '{mf.sharedMesh.name}' {mf.sharedMesh.vertexCount}v bounds {mf.sharedMesh.bounds.size}";
            if (r != null)
            {
                line += " mats [" + string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" :
                    $"{m.name} ({m.shader?.name}, #{ColorUtility.ToHtmlStringRGBA(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.clear)}, " +
                    $"tex {(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap")?.name : "-")}, smooth {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1):0.##})")) + "]";
            }
            sb.AppendLine(line);
            for (var i = 0; i < t.childCount; i++)
                Walk(sb, root, t.GetChild(i), level + 1);
        }

        /// <summary>Saves any texture (also non-readable ones) by blitting it to a readable copy.</summary>
        private static void SaveTexture(HarnessContext ctx, Texture texture, string name)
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
            File.WriteAllBytes(Path.Combine(ctx.OutDir, name + ".png"), Il2CppImageConversionManager.EncodeToPNG(copy));
        }
    }
}
