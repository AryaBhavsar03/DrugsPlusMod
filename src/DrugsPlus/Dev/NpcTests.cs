using System.Collections;
using System.Linq;
using System.Text;
using DrugsPlus.Npcs;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Relation;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;
using S1Npc = S1API.Entities.NPC;

namespace DrugsPlus.Dev
{
    /// <summary>Phase 4: Walter Greene, the Suburbia supplier.</summary>
    internal static class NpcTests
    {
        private static NPC Native() =>
            Object.FindObjectsOfType<NPC>().FirstOrDefault(n => n != null && n.ID == WalterGreene.NpcId);

        public static IEnumerator Stage1(HarnessContext ctx)
        {
            ctx.WriteFile("positions.txt", DumpPositions());

            var wrapper = S1Npc.Get<WalterGreene>();
            var native = Native();
            ctx.Check("walter.exists", wrapper != null && native != null, native != null ? native.FullName : "not spawned");
            if (native == null)
                yield break;

            ctx.Check("walter.supplier", native.TryCast<Supplier>() != null && wrapper.Supplier.IsSupplier);
            ctx.Check("walter.region", native.Region == EMapRegion.Suburbia, native.Region.ToString());

            var relation = native.RelationData;
            var connections = relation.Connections.ToArray().Where(c => c != null).Select(c => c.ID).ToList();
            ctx.Check("walter.connections", WalterGreene.Connections.All(connections.Contains), string.Join(", ", connections));
            ctx.Check("walter.recommendation", relation.UnlockType == NPCRelationData.EUnlockType.Recommendation, relation.UnlockType.ToString());
            ctx.Check("walter.startslocked", !relation.Unlocked, relation.Unlocked ? "already unlocked in this save" : "locked until recommended");

            var shop = wrapper.Supplier.Shop;
            ctx.Check("walter.shop", shop != null && shop.HasItem(Ids.PoppySeed), shop != null ? $"{shop.Name}: {string.Join(", ", shop.GetItemIds())}" : "no shop");

            // His phone portrait (Assets/Portraits/walter_greene.png).
            ctx.Check("walter.mugshot", ctx.SaveSprite(native.MugshotSprite, "30_walter_mugshot"), "saved 30_walter_mugshot.png");

            // His world avatar wears his appearance: hair and accessories are extra renderers on the avatar.
            var extras = DressRenderers(native);
            ctx.Check("walter.dressed", extras.Length >= 4, $"{extras.Length} hair/accessory renderers: {string.Join(", ", extras.Take(8))}");

            // Show him in the world for a screenshot (suppliers stay hidden between meetups), then hide him again.
            var camera = Camera.main;
            if (camera != null && TryFindClearSpot(camera.transform.position, out var direction, out var spot))
            {
                var home = native.transform.position;
                native.SetVisible(true, false);
                wrapper.Movement.Warp(spot);
                yield return new WaitForSeconds(1.5f);
                var eye = spot - direction * 2.4f + Vector3.up * 1.55f;
                wrapper.Movement.FacePoint(eye);
                yield return new WaitForSeconds(0.8f);
                yield return ctx.ScreenshotFrom(eye, spot + Vector3.up * 1.2f, "31_walter_world");
                native.SetVisible(false, false);
                wrapper.Movement.Warp(home);
            }

            // Unlock exactly as in play: a connected customer recommends him (the game calls this after a
            // well-received deal once the relationship is high enough).
            ctx.Info("recommendation.thresholds",
                $"min normalized relationship {Customer.MIN_NORMALIZED_RELATIONSHIP_FOR_RECOMMENDATION:0.00}, " +
                $"guaranteed supplier recommendation at {Customer.RELATIONSHIP_FOR_GUARANTEED_SUPPLIER_RECOMMENDATION:0.00}");
            var karen = Object.FindObjectsOfType<Customer>().FirstOrDefault(c => c != null && c.GetComponent<NPC>()?.ID == "karen_kennedy");
            if (ctx.Check("walter.recommender", karen != null, "karen_kennedy"))
            {
                karen.RecommendSupplier(native.TryCast<Supplier>());
                yield return new WaitForSeconds(2f);
            }
            ctx.Check("walter.unlock", native.RelationData.Unlocked,
                $"{native.RelationData.UnlockType} (recommended by Karen Kennedy)");

            // The game shows his recommendation and unlock texts word for word: no template placeholders such as
            // <PRODUCT> or <NAME> (the game's own <h1>...</h> highlights are fine).
            var data = native.TryCast<Supplier>()?.SupplierData;
            var placeholder = new System.Text.RegularExpressions.Regex("<[A-Z_]+>|\\{\\w*\\}");
            ctx.Check("walter.texts", data != null && !placeholder.IsMatch(data.SupplierUnlockHint) && !placeholder.IsMatch(data.SupplierRecommendMessage),
                data != null ? $"hint \"{data.SupplierUnlockHint}\"" : "no supplier data");
            var hint = Il2CppScheduleOne.UI.HintDisplay.Instance;
            ctx.Info("walter.hint.shown", hint != null && hint.IsOpen && hint.Label != null ? hint.Label.text : "(no hint open)");
        }

        /// <summary>Renderers on an NPC's avatar beyond the bare body, face and eyes: hair and accessories.</summary>
        internal static string[] DressRenderers(NPC npc)
        {
            if (npc == null || npc.Avatar == null)
                return new string[0];
            var bare = new[] { "Body_LOD", "Face", "Eye", "Pupil", "Model", "Impostor" };
            return npc.Avatar.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.TryCast<SkinnedMeshRenderer>() != null || r.TryCast<MeshRenderer>() != null)
                .Select(r => r.name)
                .Where(n => !bare.Any(b => n.StartsWith(b)))
                .ToArray();
        }

        public static void Stage2(HarnessContext ctx)
        {
            var native = Native();
            ctx.Check("reload.walter.unlocked", native != null && native.RelationData.Unlocked);
            var shop = S1Npc.Get<WalterGreene>()?.Supplier.Shop;
            ctx.Check("reload.walter.shop", shop != null && shop.HasItem(Ids.PoppySeed));
        }

        /// <summary>A floor spot about 2.5 m from <paramref name="eye"/> in a direction with clear line of sight.</summary>
        internal static bool TryFindClearSpot(Vector3 eye, out Vector3 direction, out Vector3 spot)
        {
            direction = Vector3.forward;
            spot = eye;
            var best = 0f;
            for (var i = 0; i < 8; i++)
            {
                var dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                var free = Physics.Raycast(eye, dir, out var wall, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? wall.distance : 6f;
                if (free > best)
                {
                    best = free;
                    direction = dir;
                }
            }
            if (best < 2.5f)
                return false;

            var above = eye + direction * 2.5f;
            if (!Physics.Raycast(above, Vector3.down, out var floor, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            spot = floor.point;
            return true;
        }

        private static string DumpPositions()
        {
            var sb = new StringBuilder("Suburbia NPCs:\n");
            foreach (var npc in Object.FindObjectsOfType<NPC>().Where(n => n.Region == EMapRegion.Suburbia).OrderBy(n => n.ID))
                sb.AppendLine($"  {npc.ID}: {npc.transform.position}");
            sb.AppendLine("Suppliers:");
            foreach (var supplier in Object.FindObjectsOfType<Supplier>())
                sb.AppendLine($"  {supplier.ID}: {supplier.transform.position} visible={supplier.isVisible}");
            sb.AppendLine("Supplier meeting locations:");
            foreach (var location in Object.FindObjectsOfType<SupplierLocation>())
                sb.AppendLine($"  {location.name}: {location.transform.position}");
            return sb.ToString();
        }
    }
}
