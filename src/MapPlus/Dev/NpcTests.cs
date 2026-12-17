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
            ctx.Check("npcs.count", npcs.Count == Residents.All.Length + 2, $"{npcs.Count} of {Residents.All.Length} residents + the two clerks");
            ctx.Check("npcs.in_region", NPCManager.GetNPCsInRegion(RegionRegistration.RegionId).Count == Residents.All.Length + 2, $"{NPCManager.GetNPCsInRegion(RegionRegistration.RegionId).Count}");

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


            // Contacts app: a Sunset Shores tab holding the residents' circles
            var contacts = Il2CppScheduleOne.UI.Phone.ContactsApp.ContactsApp.Instance;
            var tab = contacts?.RegionUIs?.FirstOrDefault(r => r.Region == RegionRegistration.RegionId);
            var circles = tab?.Container != null ? tab.Container.GetComponentsInChildren<Il2CppScheduleOne.UI.Relations.RelationCircle>(true).Length : 0;
            ctx.Check("contacts.tab", tab != null && tab.Button != null, tab != null ? $"{circles} circles" : "missing");
            ctx.Check("contacts.circles", circles == Residents.All.Length, $"{circles}");
            // laid out on the grid, lines only between neighbours, the tab knows its NPCs
            for (var wait = 0; wait < 60 && tab?.npcs != null && tab.npcs.Count < ContactsLayout.Grid.Count; wait++)
                yield return new WaitForSeconds(0.5f);
            var onGrid = tab?.Container != null ? tab.Container.GetComponentsInChildren<Il2CppScheduleOne.UI.Relations.RelationCircle>(true)
                .Count(c => c.NPCId != null && ContactsLayout.Grid.ContainsKey(c.NPCId) && (c.Rect.anchoredPosition - ContactsLayout.PositionOf(c.NPCId)).magnitude < 1f) : 0;
            var lines = tab?.ConnectionsContainer != null ? tab.ConnectionsContainer.childCount : 0;
            ctx.Check("contacts.grid", onGrid == ContactsLayout.Grid.Count && lines == ContactsLayout.Edges.Length && tab.npcs != null && tab.npcs.Count == ContactsLayout.Grid.Count,
                $"{onGrid} on the grid, {lines} lines, {tab?.npcs?.Count} NPCs");
            // opening the tab leaves the view scrollable, the first resident selected, and the region named
            if (contacts != null)
            {
                var switched = true;
                try
                {
                    contacts.SetSelectedRegion(RegionRegistration.RegionId, true);
                }
                catch (System.Exception e)
                {
                    switched = false;
                    ctx.Check("contacts.tab_switch", false, e.Message);
                }
                yield return new WaitForSeconds(1.5f);
                var scroll = contacts.ScrollRect;
                var influence = contacts.InfluenceText != null ? contacts.InfluenceText.text : "";
                if (switched)
                    ctx.Check("contacts.tab_switch", scroll != null && scroll.enabled && scroll.horizontal && scroll.vertical && influence.Contains(RegionRegistration.RegionName),
                        $"scroll {scroll?.enabled}/{scroll?.horizontal}/{scroll?.vertical}, '{influence}', selection at {contacts.SelectionIndicator?.anchoredPosition}");
                contacts.SetSelectedRegion(Il2CppScheduleOne.Map.EMapRegion.Northtown, false);
            }

            // The Shore Stop: a clerk at each counter, each with its own shop that opens
            foreach (var (id, counter, copy, tag) in new[] { (GasMartClerk.NpcId, GasMartClerk.Counter, StoreShops.GasMart, "gasmart"), (HardwareClerk.NpcId, HardwareClerk.Counter, StoreShops.Hardware, "hardware") })
            {
                var clerkFound = npcs.TryGetValue(id, out var clerk);
                ctx.Check($"{tag}.clerk", clerkFound && (clerk.transform.position - counter).magnitude < 3f, clerkFound ? $"at {clerk.transform.position}, counter {counter}" : "missing");
                var shop = copy.Shop;
                var registered = Il2CppScheduleOne.UI.Shop.ShopInterface.AllShops.ToArray().Any(s => s != null && s.ShopCode == copy.Code);
                ctx.Check($"{tag}.shop", shop != null && registered && shop.Listings.Count > 0, shop != null ? $"{shop.ShopName}, {shop.Listings.Count} listings, registered {registered}" : "missing");
                if (shop == null)
                    continue;
                copy.Open();
                yield return new WaitForSeconds(1.5f);
                ctx.Check($"{tag}.shop_opens", shop.IsOpen);
                yield return ctx.Screenshot($"{tag}_shop_open");
                shop.SetIsOpen(false);
                yield return new WaitForSeconds(0.5f);
            }

            // The player walks over (avatars far from the player draw as grey stand-ins); the land must hold them and
            // the game must say they are in Sunset Shores.
            Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Teleport(new Vector3(Town.WestX + 3f, 0.3f, 152f), true);
            yield return new WaitForSeconds(2f);
            var player = Il2CppScheduleOne.PlayerScripts.Player.Local;
            ctx.Check("player.on_land", player.transform.position.y > -1f && player.transform.position.y < 2f, player.transform.position.ToString());
            ctx.Check("player.region", player.CurrentRegion == RegionRegistration.RegionId, player.CurrentRegion.ToString());

            // The ATM by the doors opens the game's own ATM screen
            var atm = MapPlus.World.ShoreStop.Atm;
            if (atm != null)
            {
                var opened = false;
                try
                {
                    atm.Interacted();
                }
                catch (System.Exception e)
                {
                    sb.AppendLine($"ATM: {e}");
                }
                yield return new WaitForSeconds(2f);
                opened = atm.atmInterface != null && atm.atmInterface.IsOpen;
                ctx.Check("shorestop.atm_opens", opened, opened ? "open" : "closed");
                yield return ctx.Screenshot("atm_open");
                if (opened)
                    atm.atmInterface.Close();
                yield return new WaitForSeconds(1.5f);
            }

            // (the player stands in the Estate's court behind the camera: avatars far from the player draw as grey stand-ins)
            Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Teleport(new Vector3(68.5f, 0.3f, 183f), true);
            // Group photo on Shore Drive in front of the Estate, couples side by side: schedules paused, out of their houses
            var i = 0;
            foreach (var spec in Residents.All)
            {
                if (!npcs.TryGetValue(spec.Id, out var npc) || npc.Movement == null)
                    continue;
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.DisableSchedule();
                if (npc.isInBuilding && npc.CurrentBuilding != null)
                    npc.ExitBuilding(npc.CurrentBuilding);
                npc.Movement.Warp(new Vector3(60f + i * 1.3f, 0.1f, 172.5f));
                npc.SetVisible(true, false);
                i++;
            }
            yield return new WaitForSeconds(3f);
            yield return BayProbe.Shot(ctx, new Vector3(68.5f, 2.2f, 179.2f), new Vector3(68.5f, 1.2f, 172.5f), "residents_lineup");
            yield return BayProbe.Shot(ctx, new Vector3(63.5f, 1.8f, 176.5f), new Vector3(63.5f, 1.3f, 172.5f), "residents_closeup_left");
            yield return BayProbe.Shot(ctx, new Vector3(72.5f, 1.8f, 176.5f), new Vector3(72.5f, 1.3f, 172.5f), "residents_closeup_right");
            foreach (var npc in npcs.Values)
                npc.GetComponentInChildren<NPCScheduleManager>(true)?.EnableSchedule();
            ctx.WriteFile("npcs.txt", sb.ToString());
        }
    }
}
