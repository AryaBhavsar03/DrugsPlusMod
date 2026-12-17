using System.Collections;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.AvatarFramework;
using Schedule1Mods.Shared;
using UnityEngine;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-avatars": the looks of every NPC in the game (Resources "charactersettings/*") and the avatar
    /// asset catalogue (hair, face and body layers, accessories), so the Sunset Shores residents use valid asset
    /// paths and look unlike anyone already in town.
    /// </summary>
    internal static class AvatarProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var all = Resources.LoadAll<AvatarSettings>("charactersettings");
            sb.AppendLine($"charactersettings: {all.Length}");
            foreach (var s in all.OrderBy(s => s.name))
            {
                sb.AppendLine($"== {s.name}: gender {s.Gender:0.00} height {s.Height:0.00} weight {s.Weight:0.00} skin {Hex(s.SkinColor)} hair '{s.HairPath}' {Hex(s.HairColor)} brows {s.EyebrowScale:0.00}/{s.EyebrowThickness:0.00}");
                foreach (var l in s.FaceLayerSettings)
                    sb.AppendLine($"   face '{l.layerPath}' {Hex(l.layerTint)}");
                foreach (var l in s.BodyLayerSettings)
                    sb.AppendLine($"   body '{l.layerPath}' {Hex(l.layerTint)}");
                foreach (var a in s.AccessorySettings)
                    sb.AppendLine($"   acc  '{a.path}' {Hex(a.color)}");
            }
            ctx.WriteFile("avatars.txt", sb.ToString());

            // Usage counts of each path (to pick unusual ones)
            var usage = new StringBuilder();
            foreach (var group in all.SelectMany(s => s.FaceLayerSettings.ToArray().Select(l => "face " + l.layerPath)
                         .Concat(s.BodyLayerSettings.ToArray().Select(l => "body " + l.layerPath))
                         .Concat(s.AccessorySettings.ToArray().Select(a => "acc  " + a.path))
                         .Append("hair " + s.HairPath))
                         .GroupBy(p => p).OrderBy(g => g.Key))
                usage.AppendLine($"{group.Count(),3} {group.Key}");
            ctx.WriteFile("avatar_usage.txt", usage.ToString());

            // The catalogue: every asset under the avatar folders (names only; paths follow the patterns above)
            var catalogue = new StringBuilder();
            foreach (var folder in new[] { "Avatar/Hair", "Avatar/Layers/Face", "Avatar/Layers/Top", "Avatar/Layers/Bottom", "Avatar/Layers/Accessories", "Avatar/Accessories/Head", "Avatar/Accessories/Feet", "Avatar/Accessories/Chest", "Avatar/Accessories/Waist", "Avatar/Accessories/Neck", "Avatar/Accessories/Hands", "Avatar/Accessories/FacialHair", "Avatar/Accessories/Bottom", "Avatar/Accessories/Top" })
            {
                var assets = Resources.LoadAll<Object>(folder);
                catalogue.AppendLine($"== {folder}: {assets.Length}");
                foreach (var a in assets.Where(a => a != null && (a.TryCast<GameObject>() != null || a.GetIl2CppType().Name.Contains("Layer"))).Select(a => $"{a.name} ({a.GetIl2CppType().Name})").Distinct().OrderBy(n => n))
                    catalogue.AppendLine("   " + a);
            }
            ctx.WriteFile("avatar_catalogue.txt", catalogue.ToString());
            yield break;
        }

        private static string Hex(Color c) => $"#{(int)(c.r * 255):X2}{(int)(c.g * 255):X2}{(int)(c.b * 255):X2}";
    }
}
