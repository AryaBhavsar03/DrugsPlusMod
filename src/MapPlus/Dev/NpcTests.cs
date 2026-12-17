using System.Collections;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.NPCs;
using MapPlus.Npcs;
using MapPlus.Region;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>The 13 customers and the dealer: spawned, in the region, configured, dressed; then a group photo.</summary>
    internal static class NpcTests
    {

        /// <summary>An NPC's ID, or null for the prefab templates whose ID getter throws.</summary>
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
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var npcs = Object.FindObjectsOfType<NPC>(true).Select(n => (Npc: n, Id: SafeId(n))).Where(p => p.Id != null && p.Id.StartsWith("mapplus_")).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Npc);
            ctx.Check("npcs.count", npcs.Count == Residents.All.Length + 1, $"{npcs.Count} of {Residents.All.Length} residents + the Gas-Mart clerk");
            ctx.Check("npcs.in_region", NPCManager.GetNPCsInRegion(RegionRegistration.RegionId).Count == Residents.All.Length + 1, $"{NPCManager.GetNPCsInRegion(RegionRegistration.RegionId).Count}");

            foreach (var spec in Residents.All)
            {
                if (!npcs.TryGetValue(spec.Id, out var npc))
                {
                    ctx.Check($"npc.{spec.FirstName}", false, "not spawned");
                    continue;
                }
                var renderers = npc.Avatar != null ? npc.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length : 0;
                var line = $"{npc.FullName} ({spec.Id}) region {npc.Region} at {npc.transform.position} renderers {renderers} mugshot {npc.MugshotSprite?.name}";
                if (spec.IsDealer)
                {
                    var dealer = npc.TryCast<Dealer>();
                    var home = dealer?.Home?.BuildingName;
                    line += $" dealer home '{home}' fee {dealer?.DealerData?.SigningFee} cut {dealer?.DealerData?.SalesCutPercentage}";
                    ctx.Check($"npc.{spec.FirstName}", dealer != null && home == spec.Home && npc.Region == RegionRegistration.RegionId, line);
                }
                else
                {
                    var customer = npc.GetComponent<Customer>();
                    var data = customer?.CustomerData;
                    var props = data?.PreferredProperties?.ToArray().Select(p => p?.name).ToArray() ?? new string[0];
                    line += $" spend {data?.MinWeeklySpend}-{data?.MaxWeeklySpend} standards {data?.Standards} props [{string.Join(",", props)}] connections {npc.RelationData?.Connections?.Count}";
                    ctx.Check($"npc.{spec.FirstName}", customer != null && npc.Region == RegionRegistration.RegionId && data.MinWeeklySpend == spec.MinSpend, line);
                    ctx.Check($"npc.{spec.FirstName}.properties", props.Length == spec.Properties.Length, string.Join(",", props));
                }
                sb.AppendLine(line);
                if (npc.MugshotSprite != null)
                    ctx.SaveSprite(npc.MugshotSprite, "mugshot_" + spec.Id.Replace("mapplus_", ""));
            }
            ctx.WriteFile("npcs.txt", sb.ToString());

            // Contacts app: a Sunset Shores tab holding the residents' circles
            var contacts = Il2CppScheduleOne.UI.Phone.ContactsApp.ContactsApp.Instance;
            var tab = contacts?.RegionUIs?.FirstOrDefault(r => r.Region == RegionRegistration.RegionId);
            var circles = tab?.Container != null ? tab.Container.GetComponentsInChildren<Il2CppScheduleOne.UI.Relations.RelationCircle>(true).Length : 0;
            ctx.Check("contacts.tab", tab != null && tab.Button != null, tab != null ? $"{circles} circles" : "missing");
            ctx.Check("contacts.circles", circles == Residents.All.Length, $"{circles}");

            // The Gas-Mart: its clerk at the counter and its own shop, which opens
            var clerkFound = npcs.TryGetValue(GasMartClerk.NpcId, out var clerk);
            ctx.Check("gasmart.clerk", clerkFound && (clerk.transform.position - GasMartClerk.Counter).magnitude < 3f, clerkFound ? $"at {clerk.transform.position}, counter {GasMartClerk.Counter}" : "missing");
            var shop = GasMartShop.Shop;
            var registered = Il2CppScheduleOne.UI.Shop.ShopInterface.AllShops.ToArray().Any(s => s != null && s.ShopCode == GasMartShop.ShopCode);
            ctx.Check("gasmart.shop", shop != null && registered && shop.Listings.Count > 0, shop != null ? $"{shop.ShopName}, {shop.Listings.Count} listings, registered {registered}" : "missing");
            if (shop != null)
            {
                GasMartShop.Open();
                yield return new WaitForSeconds(1.5f);
                ctx.Check("gasmart.shop_opens", shop.IsOpen);
                yield return ctx.Screenshot("gasmart_shop_open");
                shop.SetIsOpen(false);
                yield return new WaitForSeconds(0.5f);
            }

            // The player walks over (avatars far from the player draw as grey stand-ins); the land must hold them and
            // the game must say they are in Sunset Shores.
            Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Teleport(new Vector3(47f, 0.3f, 134f), true);
            yield return new WaitForSeconds(2f);
            var player = Il2CppScheduleOne.PlayerScripts.Player.Local;
            ctx.Check("player.on_land", player.transform.position.y > -1f && player.transform.position.y < 2f, player.transform.position.ToString());
            ctx.Check("player.region", player.CurrentRegion == RegionRegistration.RegionId, player.CurrentRegion.ToString());

            // Group photo on Shore Drive's north sidewalk, couples side by side: schedules paused, out of their houses
            var i = 0;
            foreach (var spec in Residents.All)
            {
                if (!npcs.TryGetValue(spec.Id, out var npc) || npc.Movement == null)
                    continue;
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.DisableSchedule();
                if (npc.isInBuilding && npc.CurrentBuilding != null)
                    npc.ExitBuilding(npc.CurrentBuilding);
                npc.Movement.Warp(new Vector3(40f + i * 1.3f, 0.1f, 144.5f));
                npc.SetVisible(true, false);
                i++;
            }
            yield return new WaitForSeconds(3f);
            yield return BayProbe.Shot(ctx, new Vector3(49f, 2.2f, 136.5f), new Vector3(49f, 1.2f, 144.5f), "residents_lineup");
            yield return BayProbe.Shot(ctx, new Vector3(44f, 1.8f, 140.5f), new Vector3(44f, 1.3f, 144.5f), "residents_closeup_left");
            yield return BayProbe.Shot(ctx, new Vector3(53f, 1.8f, 140.5f), new Vector3(53f, 1.3f, 144.5f), "residents_closeup_right");
            foreach (var npc in npcs.Values)
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.EnableSchedule();
        }
    }
}
