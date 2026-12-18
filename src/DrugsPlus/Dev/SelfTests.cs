using System.Collections;
using System.Linq;
using System.Text;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using S1API.Products;
using S1API.Shops;
using Schedule1Mods.Shared;
using UnityEngine;
using Console = Il2CppScheduleOne.Console;
using NativeProductManager = Il2CppScheduleOne.Product.ProductManager;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// In-game checks run by tools/Run-SelfTest.ps1 (see src/Shared/DevHarness.cs).
    /// Single-stage runs never save. "-Stages 2" saves in stage 1 (test copy only) and verifies in stage 2.
    /// </summary>
    internal static class SelfTests
    {
        private static readonly (string Id, int Quantity)[] SaveLoadItems =
        {
            (Ids.FreshPods, 5),
            (Ids.RawOpiumGum, 3),
            (Ids.PercocetAlias, 10),
        };

        public static IEnumerator Run(HarnessContext ctx)
        {
            ctx.Check("rank", true, LevelManager.Instance != null ? LevelManager.Instance.GetFullRank().ToString() : "unknown");

            if (ctx.Suite.StartsWith("probe"))
            {
                yield return Probe.Run(ctx);
                yield break;
            }

            if (ctx.Suite == "mixing")
            {
                // Just the packaging and mixing checks (quick iteration); never saves.
                Percocet.Definition.Discover(listForSale: true);
                yield return PackagingTests.Run(ctx);
                yield return MixingTests.Run(ctx);
                yield break;
            }

            if (ctx.Stage == 1)
                yield return Stage1(ctx);
            else
                yield return Stage2(ctx);
        }

        private static IEnumerator Stage1(HarnessContext ctx)
        {
            // Game data dumps (cheap; keep them current for later phases)
            ctx.WriteFile("registry.txt", DumpRegistry());
            ctx.WriteFile("shops.txt", DumpShops());
            ctx.WriteFile("regions.txt", DumpRegions());
            ctx.WriteFile("suppliers.txt", DumpSuppliers());
            ctx.WriteFile("customers.txt", DumpCustomers());

            CheckRegistrations(ctx);
            CheckCustomerAffinities(ctx);
            PlantTests.CheckDefinitions(ctx);
            StationTests.CheckDefinitions(ctx);
            ModelTests.CheckAssets(ctx);

            // Percocet: discovery + listing; the Product Manager section must exist (no CreateEntry exception)
            Percocet.Definition.Discover(listForSale: true);
            yield return new WaitForSeconds(1f);
            ctx.Check("percocet.discovered", IsDiscovered());
            ctx.Check("percocet.listed", IsListed());

            // Give the save/load set and check it arrived
            foreach (var (id, quantity) in SaveLoadItems)
                Console.SubmitCommand($"give {id} {quantity}");
            yield return new WaitForSeconds(1f);
            foreach (var (id, quantity) in SaveLoadItems)
            {
                var amount = PlayerInventory.Instance.GetAmountOfItem(Resolve(id));
                ctx.Check($"give.{id}", amount >= quantity, $"have {amount}");
            }
            yield return ctx.Screenshot("01_hotbar");

            // Phase 2: plant a poppy in a real pot and half-grow it (saved for stage 2), then grow and harvest it.
            var pot = new Il2CppScheduleOne.ObjectScripts.Pot[1];
            yield return PlantTests.PlantHalfGrown(ctx, pot);
            yield return PlantTests.SowByHand(ctx, pot[0]); // planting from the hand, through the game's sowing task

            // The Mixing Station for MixingTests goes on the grid with the pots before the other stations fill it.
            yield return MixingTests.PlaceStation(ctx);

            // Stations: place them and run the whole chain the way a player does; the Cutting Table keeps contents for stage 2.
            yield return StationTests.Run(ctx);

            // v2: Scored Pods dry on the game's drying rack (one batch left half-dried for stage 2).
            yield return DryingTests.Run(ctx);

            // Percocet at the game's Packaging Station Mk II (DROP into baggies and a jar).
            yield return PackagingTests.Run(ctx);

            // Percocet at the game's Mixing Station: new mixes, kept apart from cocaine mixes (the mixes are saved for stage 2).
            yield return MixingTests.Run(ctx);

            // Phase 4: Walter Greene (checked, shown, then unlocked; the unlock is saved for stage 2).
            yield return NpcTests.Stage1(ctx);

            if (ctx.AllowSave)
            {
                yield return ctx.SaveGame();
                ctx.Check("save", true, "saved for stage 2");
            }

            yield return PlantTests.GrowAndHarvest(ctx, pot[0]);
        }

        private static IEnumerator Stage2(HarnessContext ctx)
        {
            // Everything given and saved in stage 1 must have survived the reload.
            foreach (var (id, quantity) in SaveLoadItems)
            {
                var amount = PlayerInventory.Instance.GetAmountOfItem(Resolve(id));
                ctx.Check($"reload.{id}", amount >= quantity, $"have {amount}");
            }
            PlantTests.CheckReloaded(ctx);
            StationTests.CheckReloaded(ctx);
            DryingTests.CheckReloaded(ctx);
            MixingTests.CheckReloaded(ctx);
            NpcTests.Stage2(ctx);
            ctx.Check("reload.percocet.discovered", IsDiscovered());
            ctx.Check("reload.percocet.listed", IsListed());
            CheckCustomerAffinities(ctx);
            yield return ctx.Screenshot("02_after_reload");
        }

        private static void CheckRegistrations(HarnessContext ctx)
        {
            ctx.Check("percocet.registered", Registry.ItemExists(Ids.Percocet), Ids.Percocet);
            ctx.Check("percocet.price", Mathf.Approximately(Percocet.Definition.Price, Config.PercocetPrice.Value), $"{Percocet.Definition.Price}");
            ctx.Check("percocet.metadata", ProductKindMetadataRegistry.Get(Ids.OpioidKind) != null);

            foreach (var id in new[] { Ids.FreshPods, Ids.ScoredPods, Ids.CuredPods, Ids.RawOpiumGum, Ids.BasePowder })
            {
                var native = Registry.GetItem(id);
                var quality = native?.TryCast<QualityItemDefinition>();
                var instance = native?.GetDefaultInstance(1)?.TryCast<QualityItemInstance>();
                ctx.Check($"item.{id}",
                    quality != null && native.Category == EItemCategory.Ingredient && instance != null,
                    native != null ? $"'{native.Name}' {native.GetIl2CppType().Name} {native.Category} ${quality?.BasePurchasePrice}" : "missing");
            }
        }

        private static void CheckCustomerAffinities(HarnessContext ctx)
        {
            var customers = Customer.UnlockedCustomers.ToArray().Concat(Customer.LockedCustomers.ToArray()).Where(c => c != null).ToArray();
            var withEntry = customers.Count(c => CustomerAffinities.HasEntry(c.currentAffinityData));
            ctx.Check("affinity.all", customers.Length > 0 && withEntry == customers.Length, $"{withEntry}/{customers.Length} customers");

            var karen = customers.Select(c => c.GetComponent<NPC>()).FirstOrDefault(n => n != null && n.ID == "karen_kennedy");
            if (karen != null)
            {
                var value = karen.GetComponent<Customer>().currentAffinityData.GetAffinity(CustomerAffinities.OpioidSlot);
                ctx.Check("affinity.suburbia", value >= Config.SuburbanAffinityMin.Value - 0.001f && value <= Config.SuburbanAffinityMax.Value + 0.001f,
                    $"karen_kennedy opioid affinity {value:0.00}");
            }
        }

        private static bool IsDiscovered() => NativeProductManager.DiscoveredProducts.ToArray().Any(p => p != null && p.ID == Ids.Percocet);
        private static bool IsListed() => NativeProductManager.ListedProducts.ToArray().Any(p => p != null && p.ID == Ids.Percocet);
        private static string Resolve(string id) => id == Ids.PercocetAlias ? Ids.Percocet : id;

        private static string DumpRegistry()
        {
            var sb = new StringBuilder("ID | Category | Type | BasePurchasePrice | Name\n");
            foreach (var reg in Registry.Instance.ItemRegistry.ToArray().OrderBy(r => r?.ID))
            {
                var def = reg?.Definition;
                if (def == null)
                    continue;
                var storable = def.TryCast<StorableItemDefinition>();
                sb.AppendLine($"{def.ID} | {def.Category} | {def.GetIl2CppType().Name} | {(storable != null ? storable.BasePurchasePrice : 0f)} | {def.Name}");
            }
            return sb.ToString();
        }

        private static string DumpShops()
        {
            var sb = new StringBuilder();
            foreach (var shop in ShopManager.GetAllShops())
                sb.AppendLine($"{shop.Name}: {string.Join(", ", shop.GetItemIds())}");
            return sb.ToString();
        }

        private static string DumpRegions()
        {
            var sb = new StringBuilder();
            foreach (var region in Map.Instance.Regions)
            {
                var npcs = region.StartingNPCs != null ? string.Join(", ", region.StartingNPCs.Where(n => n != null).Select(n => $"{n.FullName} [{n.ID}]")) : "";
                sb.AppendLine($"{region.Region} '{region.Name}': unlockedByDefault={region.UnlockedByDefault} rank={region.RankRequirement} unlocked={region.IsUnlocked}");
                sb.AppendLine($"  starting NPCs: {npcs}");
            }

            sb.AppendLine("\nAll NPCs in Suburbia:");
            foreach (var npc in Object.FindObjectsOfType<NPC>().Where(n => n.Region == EMapRegion.Suburbia).OrderBy(n => n.FullName))
                sb.AppendLine("  " + DescribeNpc(npc));
            return sb.ToString();
        }

        private static string DumpSuppliers()
        {
            var sb = new StringBuilder();
            foreach (var supplier in Object.FindObjectsOfType<Supplier>())
                sb.AppendLine(DescribeNpc(supplier));
            return sb.ToString();
        }

        private static string DumpCustomers()
        {
            var sb = new StringBuilder("Name [ID] | region | unlocked | affinities (current)\n");
            foreach (var customer in Customer.UnlockedCustomers.ToArray().Concat(Customer.LockedCustomers.ToArray()))
            {
                var npc = customer?.GetComponent<NPC>();
                var data = customer?.currentAffinityData;
                if (npc == null || data == null)
                    continue;
                var affinities = data.ProductAffinities != null
                    ? string.Join(", ", data.ProductAffinities.ToArray().Select(a => $"{a.DrugType}={a.Affinity:0.00}"))
                    : "";
                sb.AppendLine($"{npc.FullName} [{npc.ID}] | {npc.Region} | {npc.RelationData?.Unlocked} | {affinities}");
            }
            return sb.ToString();
        }

        private static string DescribeNpc(NPC npc)
        {
            var rel = npc.RelationData;
            var connections = rel?.Connections != null ? string.Join(", ", rel.Connections.ToArray().Where(c => c != null).Select(c => c.ID)) : "";
            var isCustomer = npc.GetComponent<Customer>() != null;
            return $"{npc.FullName} [{npc.ID}] region={npc.Region} type={npc.GetIl2CppType().Name} customer={isCustomer} " +
                   $"unlocked={rel?.Unlocked} unlockType={rel?.UnlockType} connections=[{connections}]";
        }
    }
}
