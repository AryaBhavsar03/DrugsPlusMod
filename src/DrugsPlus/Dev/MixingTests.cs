using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Stations;
using S1API.Building;
using S1API.Items;
using S1API.Products;
using Schedule1Mods.Shared;
using UnityEngine;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;
using NativeProductManager = Il2CppScheduleOne.Product.ProductManager;
using ProductDefinition = Il2CppScheduleOne.Product.ProductDefinition;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// Percocet at the game's Mixing Station, run the way a player does: load the station, begin, let the time pass,
    /// name the new mix. Opioid and cocaine mixes with the same effects must stay separate in both directions, mixes
    /// keep the opioid kind, price, colour and packaging, customers rate them by their opioid affinity, and stage 2
    /// checks they survive a save and reload.
    /// </summary>
    internal static class MixingTests
    {
        // Ingredients: the cuke (Energizing) mix is made for cocaine first, then for Percocet; the banana (Gingeritis)
        // mix for Percocet first, then for cocaine. That covers a known mix of the other kind in both directions.
        private const string Cuke = "cuke";
        private const string Banana = "banana";
        private const string Cocaine = "cocaine";
        private const int Quantity = 10;

        public const string PercCuke = "DP Test Perc Cuke";
        public const string PercBanana = "DP Test Perc Banana";
        public const string CokeCuke = "DP Test Coke Cuke";
        public const string CokeBanana = "DP Test Coke Banana";

        public static IEnumerator Run(HarnessContext ctx)
        {
            var percocet = Registry.GetItem(Ids.Percocet)?.TryCast<ProductDefinition>();
            ctx.Check("mix.profile", ProductMixingProfiles.Get(Ids.OpioidKind) != null && percocet != null && percocet.DrugType == EDrugType.Cocaine,
                $"profile {(ProductMixingProfiles.Get(Ids.OpioidKind) != null ? "registered" : "missing")}, Percocet drug type {percocet?.DrugType}");
            if (percocet == null)
                yield break;

            var station = new[] { _placed };
            if (station[0] == null)
                yield return Place(ctx, station);
            if (station[0] == null)
                yield break;

            // Cocaine + cuke first (unless the save already has one), so a known cocaine mix exists when Percocet meets cuke.
            var cokeCuke = new ProductDefinition[1];
            yield return Mix(ctx, station[0], Cocaine, Cuke, CokeCuke, cokeCuke, null);

            var percCuke = new ProductDefinition[1];
            ctx.Check("mix.unknown", Known(Ids.Percocet, Cuke) == null,
                $"Percocet + cuke before it was made: {Describe(Known(Ids.Percocet, Cuke))} (a cocaine mix with the same effects exists: {Describe(cokeCuke[0])})");
            yield return Mix(ctx, station[0], Ids.Percocet, Cuke, PercCuke, percCuke, "37_mix_output");
            var mix = percCuke[0];
            if (!ctx.Check("mix.created", mix != null && Ids.IsOpioid(mix.ID), Describe(mix)))
                yield break;

            ctx.Check("mix.effects", mix.Properties.Count == 1 && mix.Properties[0].ID == cokeCuke[0]?.Properties[0]?.ID,
                $"{Effects(mix)} (cocaine + cuke: {Effects(cokeCuke[0])})");
            var value = Percocet.MixValue(mix.Properties);
            ctx.Check("mix.price", Mathf.Approximately(mix.Price, value) && mix.Price > Config.PercocetPrice.Value,
                $"${mix.Price} (game value on ${Config.PercocetPrice.Value}: ${value}; the cocaine mix: ${cokeCuke[0]?.Price})");
            ctx.Check("mix.discovered", NativeProductManager.DiscoveredProducts.ToArray().Any(p => p != null && p.ID == mix.ID));
            ctx.Check("mix.packaging", mix.ValidPackaging != null && mix.ValidPackaging.Any(p => p?.ID == Ids.Game.Baggie) && mix.ValidPackaging.Any(p => p?.ID == Ids.Game.Jar),
                string.Join(", ", mix.ValidPackaging?.Select(p => p?.ID) ?? Array.Empty<string>()));
            var baseColour = Colour(percocet);
            var mixColour = Colour(mix);
            var (expectedColour, effectColours) = ExpectedColour(mix);
            var nativeCoke = cokeCuke[0]?.TryCast<Il2CppScheduleOne.Product.CocaineDefinition>()?.AppearanceSettings;
            ctx.Check("mix.colour", mixColour.HasValue && Distance(mixColour.Value, expectedColour) < 0.03f,
                $"Percocet {baseColour}, mix {mixColour}, expected {expectedColour} from {effectColours}; the game's cocaine mix: main {nativeCoke?.MainColor} second {nativeCoke?.SecondaryColor}");

            // Known now: Percocet + cuke gives the Percocet mix, cocaine + cuke still the cocaine mix.
            ctx.Check("mix.known", Known(Ids.Percocet, Cuke)?.ID == mix.ID, $"Percocet + cuke: {Describe(Known(Ids.Percocet, Cuke))}");
            ctx.Check("mix.known.cocaine", cokeCuke[0] != null && Known(Cocaine, Cuke)?.ID == cokeCuke[0].ID, $"cocaine + cuke: {Describe(Known(Cocaine, Cuke))}");

            // The other direction: a Percocet + banana mix first, then cocaine + banana must be a new cocaine mix.
            var percBanana = new ProductDefinition[1];
            yield return Mix(ctx, station[0], Ids.Percocet, Banana, PercBanana, percBanana, null);
            var cokeBananaBefore = Known(Cocaine, Banana);
            ctx.Check("mix.separate", percBanana[0] != null && (cokeBananaBefore == null || !Ids.IsOpioid(cokeBananaBefore.ID)),
                $"Percocet + banana: {Describe(percBanana[0])}; then cocaine + banana: {Describe(cokeBananaBefore)}");
            var cokeBanana = new ProductDefinition[1];
            yield return Mix(ctx, station[0], Cocaine, Banana, CokeBanana, cokeBanana, null);
            ctx.Check("mix.separate.output", cokeBanana[0] != null && !Ids.IsOpioid(cokeBanana[0].ID), Describe(cokeBanana[0]));

            // A mix of a mix keeps the kind (Percocet + cuke, then + banana).
            var twice = new ProductDefinition[1];
            yield return Mix(ctx, station[0], mix.ID, Banana, "DP Test Perc Twice", twice, null);
            ctx.Check("mix.twice", twice[0] != null && Ids.IsOpioid(twice[0].ID) && twice[0].Properties.Count >= 2, $"{Describe(twice[0])}: {Effects(twice[0])}");

            yield return Preview(ctx, station[0]);
            yield return Hotbar(ctx, mix);
            yield return PackagingTests.PackBaggie(ctx, mix.ID, "mix.pack", "39_mix_baggie");
            CheckEnjoyment(ctx, percocet, mix, cokeCuke[0]);

            // Mix it once more (a known mix now: straight to the output) and leave it there for stage 2.
            var again = new ProductDefinition[1];
            yield return Mix(ctx, station[0], Ids.Percocet, Cuke, PercCuke, again, null);
            ctx.Check("mix.again", again[0]?.ID == mix.ID, $"Percocet + cuke again: {Describe(again[0])}");
        }

        /// <summary>Stage 2: the mixes, their kind and price, and the station's output came back with the save.</summary>
        public static void CheckReloaded(HarnessContext ctx)
        {
            var mix = Named(PercCuke);
            var coke = Named(CokeCuke);
            ctx.Check("reload.mix", mix != null && Ids.IsOpioid(mix.ID) && Mathf.Approximately(mix.Price, Percocet.MixValue(mix.Properties)),
                $"{Describe(mix)}: {Effects(mix)}");
            ctx.Check("reload.mix.known", mix != null && Known(Ids.Percocet, Cuke)?.ID == mix.ID && coke != null && Known(Cocaine, Cuke)?.ID == coke.ID,
                $"Percocet + cuke: {Describe(Known(Ids.Percocet, Cuke))}, cocaine + cuke: {Describe(Known(Cocaine, Cuke))}");
            var output = Object.FindObjectsOfType<MixingStation>().Select(s => s?.OutputSlot?.ItemInstance).FirstOrDefault(i => i != null && Ids.IsOpioid(i.ID));
            ctx.Check("reload.mix.output", output != null, output != null ? $"{output.Quantity} x {output.Name}" : "no mixing station holds a Percocet mix");
            ctx.Check("reload.mix.colour", mix != null && Colour(mix).HasValue && Distance(Colour(mix).Value, ExpectedColour(mix).Colour) < 0.03f,
                mix != null ? $"{Colour(mix)}, expected {ExpectedColour(mix).Colour}" : "no mix");
        }

        // ---- The station ----

        private static MixingStation _placed;

        /// <summary>The full run places the Mixing Station first, on the grid with the pots, before the other stations fill it.</summary>
        public static IEnumerator PlaceStation(HarnessContext ctx)
        {
            var station = new MixingStation[1];
            yield return Place(ctx, station);
            _placed = station[0];
        }

        private static IEnumerator Place(HarnessContext ctx, MixingStation[] station)
        {
            var built = Registry.GetItem("mixingstation")?.TryCast<BuildableItemDefinition>()?.BuiltItem?.GetComponent<GridItem>();
            var (grid, origin) = built != null ? StationTests.FindRoom(built.FootprintX, built.FootprintY) : (null, null);
            if (!ctx.Check("mix.placed", origin != null, origin != null ? $"Mixing Station at {origin}" : "no room for a Mixing Station"))
                yield break;
            var go = BuildManager.CreateGridItem(ItemManager.GetDefinition("mixingstation").CreateInstance(), grid, origin.Value, 0);
            yield return new WaitForSeconds(1.5f);
            station[0] = go != null ? go.GetComponent<MixingStation>() : null;
            ctx.Check("mix.station", station[0] != null);
        }

        /// <summary>
        /// One mix, as the station's BEGIN does: the inputs leave their slots, the operation runs for its time, and a new
        /// mix is named (ProductManager.FinishAndNameMix, what the naming screen's confirm does). The output is collected.
        /// </summary>
        private static IEnumerator Mix(HarnessContext ctx, MixingStation station, string productId, string ingredientId, string name,
            ProductDefinition[] result, string shot)
        {
            var label = $"{ShortId(productId)}+{ingredientId}";
            var product = Registry.GetItem(productId)?.TryCast<ProductDefinition>();
            var ingredient = Registry.GetItem(ingredientId);
            if (!ctx.Check($"mix.{label}.items", product != null && ingredient != null, $"{productId}, {ingredientId}"))
                yield break;

            station.OutputSlot.ClearStoredInstance(false);
            station.ProductSlot.ClearStoredInstance(false);
            station.MixerSlot.ClearStoredInstance(false);
            var known = Known(productId, ingredientId);
            var operation = new MixOperation(productId, EQuality.Standard, ingredientId, Quantity);
            try
            {
                station.SendMixingOperation(operation, 0);
            }
            catch (Exception e)
            {
                ctx.Check($"mix.{label}.begin", false, e.Message);
                yield break;
            }
            yield return new WaitForSeconds(0.5f);
            var minutes = station.GetMixTimeForCurrentOperation();
            station.OnTimePass(minutes + 1);
            yield return new WaitForSeconds(1f);

            // A new mix waits in the station's discovery box: open it and name the mix on the game's naming screen.
            // A known mix is output straight away.
            if (known == null)
                yield return NameNewMix(ctx, station, productId, ingredientId, name, label, minutes, shot != null ? shot + "_name" : null);

            var output = station.OutputSlot.ItemInstance;
            result[0] = output != null ? Registry.GetItem(output.ID)?.TryCast<ProductDefinition>() : null;
            ctx.Check($"mix.{label}.output", output != null && output.Quantity == Quantity && (known == null ? result[0]?.Name == name : output.ID == known.ID),
                output != null ? $"{output.Quantity} x {Describe(result[0])}{(known != null ? " (already known)" : "")}" : "empty output");
            if (shot != null && station.CameraPosition != null)
            {
                var eye = station.CameraPosition;
                yield return ctx.ScreenshotFrom(eye.position, eye.position + eye.forward, shot);
            }
        }

        /// <summary>
        /// What a player does with a new mix: click the discovery box on the station, read the naming screen, type the
        /// name and confirm. Falls back to ProductManager.FinishAndNameMix (the confirm's own call) if the screen never opens.
        /// </summary>
        private static IEnumerator NameNewMix(HarnessContext ctx, MixingStation station, string productId, string ingredientId, string name,
            string label, int minutes, string shot)
        {
            var box = station.DiscoveryBox;
            var state = State(station);
            // A finished new mix waits for the player: opening the station puts it in the discovery box. The player
            // stands at the station, as when they open it themselves (the box needs them in reach).
            StandAt(station);
            yield return new WaitForSeconds(0.3f);
            var ui = MixingStationInterface.Instance;
            if (ui != null)
                ui.Open(station);
            for (var t = 0f; t < 4f && (box == null || !box.gameObject.activeInHierarchy); t += 0.2f)
                yield return new WaitForSeconds(0.2f);
            var shown = box != null && box.gameObject.activeInHierarchy;
            var op = station.CurrentMixOperation;
            ctx.Check($"mix.{label}.asks", shown && op != null && op.ProductID == productId && op.IngredientID == ingredientId && station.OutputSlot.ItemInstance == null,
                $"{(shown ? "the discovery box is shown" : "no discovery box")}; when the time was up: {state}; with the station open: {State(station)}");

            var screen = NewMixScreen.Instance;
            // Does the naming screen come up by itself, or does the box wait for a click?
            var before = screen != null && screen.IsOpen;
            for (var t = 0f; shown && screen != null && !screen.IsOpen && t < 2f; t += 0.2f)
                yield return new WaitForSeconds(0.2f);
            var byItself = screen != null && screen.IsOpen;
            ctx.Check($"mix.{label}.opens", true, byItself
                ? $"the naming screen opened by itself ({(before ? "already open with the station" : "after the box showed")})"
                : "the box waits for a click");
            if (shown && screen != null && !screen.IsOpen)
            {
                string error = null;
                try
                {
                    box.Interacted();
                }
                catch (Exception e)
                {
                    var player = Player.Local;
                    error = $"{e.GetType().Name}: {e.Message.Split('\n')[0]}; station screen open {ui?.IsOpen} for this station {ui?.Station == station}, " +
                            $"player {(player != null ? Vector3.Distance(player.transform.position, station.transform.position).ToString("0.0") + " m away" : "missing")}, " +
                            $"grid '{station.OwnerGrid?.name}' of {station.OwnerGrid?.ParentProperty?.PropertyName}";
                }
                if (error != null)
                    ctx.Check($"mix.{label}.box", false, error);
                for (var t = 0f; error == null && t < 4f && !screen.IsOpen; t += 0.2f)
                    yield return new WaitForSeconds(0.2f);
            }
            if (screen != null && screen.IsOpen)
            {
                var product = Registry.GetItem(productId)?.TryCast<ProductDefinition>();
                var output = Mixed(productId, ingredientId);
                var value = screen.marketValueLabel != null ? screen.marketValueLabel.text : "";
                if (Ids.IsOpioid(productId))
                {
                    var expected = Percocet.MixValue(output);
                    ctx.Check($"mix.{label}.value", value.Contains(((int)expected).ToString()), $"naming screen shows '{value}', the mix will sell for ${expected}");
                }
                else
                {
                    ctx.Check($"mix.{label}.value", true, $"naming screen shows '{value}' ({product?.DrugType})");
                }
                if (shot != null)
                    yield return ctx.Screenshot(shot);
                screen.nameInputField.text = name;
                yield return new WaitForSeconds(0.2f);
                screen.ConfirmButtonClicked();
                for (var t = 0f; t < 3f && station.OutputSlot.ItemInstance == null; t += 0.2f)
                    yield return new WaitForSeconds(0.2f);
                ctx.Check($"mix.{label}.named", !screen.IsOpen && Named(name) != null,
                    $"named '{name}' on the game's screen; the station output {(station.OutputSlot.ItemInstance != null ? "filled by itself" : "still empty")}");
            }
            else
            {
                ctx.Check($"mix.{label}.named", false, "the naming screen did not open; naming through ProductManager");
                NativeProductManager.Instance.FinishAndNameMix(productId, ingredientId, name);
                yield return new WaitForSeconds(1f);
            }
            if (station.OutputSlot.ItemInstance == null)
            {
                station.TryCreateOutputItems();
                yield return new WaitForSeconds(1f);
            }
            if (ui != null && ui.IsOpen)
            {
                ui.Close();
                yield return new WaitForSeconds(1f);
            }
        }

        /// <summary>Puts the player at the station's access point, facing it.</summary>
        private static void StandAt(MixingStation station)
        {
            var points = station.AccessPoints;
            var spot = points != null && points.Length > 0 && points[0] != null
                ? points[0].position
                : station.transform.position + station.transform.forward * 0.9f;
            var facing = station.transform.position - spot;
            facing.y = 0f;
            PlayerMovement.Instance?.Teleport(spot, facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : Quaternion.identity, true);
        }

        private static string State(MixingStation station)
        {
            var op = station.CurrentMixOperation;
            var box = station.DiscoveryBox;
            return $"operation {(op != null ? op.ProductID + "+" + op.IngredientID : "none")}, {station.CurrentMixTime}/{(op != null ? station.GetMixTimeForCurrentOperation() : 0)} min, " +
                   $"done {station.IsMixingDone}, output {(station.OutputSlot.ItemInstance != null ? station.OutputSlot.ItemInstance.ID : "empty")}, " +
                   $"box {(box != null ? (box.gameObject.activeInHierarchy ? "shown" : "hidden") : "none")}, product manager {(NativeProductManager.Instance.CurrentMixOperation != null ? "naming" : "idle")}";
        }

        /// <summary>The effects the game's mixing gives this product with this ingredient.</summary>
        private static Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect> Mixed(string productId, string ingredientId)
        {
            new MixOperation(productId, EQuality.Standard, ingredientId, 1).GetOutput(out var properties);
            return properties;
        }

        /// <summary>What a mixing station would output for this product and ingredient (null for a new mix).</summary>
        public static ProductDefinition Known(string productId, string ingredientId)
        {
            var operation = new MixOperation(productId, EQuality.Standard, ingredientId, 1);
            return operation.IsOutputKnown(out var product) ? product : null;
        }

        /// <summary>The mixing screen with Percocet and cuke loaded: the preview names the Percocet mix.</summary>
        private static IEnumerator Preview(HarnessContext ctx, MixingStation station)
        {
            station.OutputSlot.ClearStoredInstance(false);
            station.ProductSlot.SetStoredItem(Registry.GetItem(Ids.Percocet).GetDefaultInstance(Quantity), false);
            station.MixerSlot.SetStoredItem(Registry.GetItem(Cuke).GetDefaultInstance(Quantity), false);
            var ui = MixingStationInterface.Instance;
            if (ui == null)
            {
                ctx.Check("mix.preview", false, "no mixing station screen");
                yield break;
            }
            ui.Open(station);
            yield return new WaitForSeconds(1.2f);
            var label = ui.PreviewLabel != null ? ui.PreviewLabel.text : null;
            var unknown = ui.UnknownOutputIcon != null && ui.UnknownOutputIcon.gameObject.activeInHierarchy;
            ctx.Check("mix.preview", label != null && label.Contains(PercCuke) && !unknown, $"preview '{label}', question mark {(unknown ? "shown" : "hidden")}");
            yield return ctx.Screenshot("38_mix_preview");
            ui.Close();
            yield return new WaitForSeconds(1f);
            station.ProductSlot.ClearStoredInstance(false);
            station.MixerSlot.ClearStoredInstance(false);
        }

        private static IEnumerator Hotbar(HarnessContext ctx, ProductDefinition mix)
        {
            PlayerInventory.Instance.AddItemToInventory(mix.GetDefaultInstance(5));
            yield return new WaitForSeconds(0.5f);
            ctx.Check("mix.icon", mix.Icon != null && mix.Icon != Registry.GetItem(Ids.Percocet).Icon, mix.Icon != null ? mix.Icon.name : "no icon");
            yield return ctx.Screenshot("40_mix_hotbar");
        }

        // ---- Customers ----

        /// <summary>
        /// A customer rates Percocet and its mixes by their opioid affinity: with the opioid affinity set to A and the
        /// cocaine affinity to B, Percocet rates like cocaine does at A (same effects), not at B.
        /// </summary>
        private static void CheckEnjoyment(HarnessContext ctx, ProductDefinition percocet, ProductDefinition mix, ProductDefinition cokeMix)
        {
            var customer = Customer.UnlockedCustomers.ToArray().Concat(Customer.LockedCustomers.ToArray())
                .FirstOrDefault(c => c != null && CustomerAffinities.HasEntry(c.currentAffinityData));
            var cocaine = Registry.GetItem(Cocaine)?.TryCast<ProductDefinition>();
            if (!ctx.Check("mix.enjoy.customer", customer != null && cocaine != null))
                return;

            var data = customer.currentAffinityData;
            var opioidEntry = data.ProductAffinities.ToArray().First(a => a != null && a.DrugType == CustomerAffinities.OpioidSlot);
            var cocaineEntry = data.ProductAffinities.ToArray().FirstOrDefault(a => a != null && a.DrugType == EDrugType.Cocaine);
            var added = cocaineEntry == null;
            if (added)
            {
                cocaineEntry = new ProductTypeAffinity { DrugType = EDrugType.Cocaine, Affinity = 0f };
                data.ProductAffinities.Add(cocaineEntry);
            }
            var (opioidBefore, cocaineBefore) = (opioidEntry.Affinity, cocaineEntry.Affinity);
            try
            {
                opioidEntry.Affinity = 0.8f;
                cocaineEntry.Affinity = -0.8f;
                var perc = customer.GetProductEnjoyment(percocet, EQuality.Standard);
                var mixed = cokeMix != null ? customer.GetProductEnjoyment(mix, EQuality.Standard) : float.NaN;
                var cokeLow = customer.GetProductEnjoyment(cocaine, EQuality.Standard);
                cocaineEntry.Affinity = 0.8f;
                var cokeHigh = customer.GetProductEnjoyment(cocaine, EQuality.Standard);
                var cokeMixHigh = cokeMix != null ? customer.GetProductEnjoyment(cokeMix, EQuality.Standard) : float.NaN;
                var name = customer.GetComponent<NPC>()?.ID;
                ctx.Check("mix.enjoy.percocet", Mathf.Abs(perc - cokeHigh) < 0.001f && Mathf.Abs(perc - cokeLow) > 0.01f,
                    $"{name}: Percocet {perc:0.000}; cocaine at the opioid affinity {cokeHigh:0.000}, at its own {cokeLow:0.000}");
                ctx.Check("mix.enjoy.mix", cokeMix != null && Mathf.Abs(mixed - cokeMixHigh) < 0.001f,
                    $"{name}: Percocet mix {mixed:0.000}; the cocaine mix at the opioid affinity {cokeMixHigh:0.000}");
                ctx.Check("mix.enjoy.restored", Mathf.Approximately(cocaineEntry.Affinity, 0.8f) && Mathf.Approximately(opioidEntry.Affinity, 0.8f) &&
                    data.ProductAffinities.ToArray().Count(a => a != null && a.DrugType == EDrugType.Cocaine) == 1);
            }
            finally
            {
                opioidEntry.Affinity = opioidBefore;
                if (added)
                    data.ProductAffinities.Remove(cocaineEntry);
                else
                    cocaineEntry.Affinity = cocaineBefore;
            }

            // Which affinity changes when a customer consumes Percocet (information for later tuning).
            var before = data.ProductAffinities.ToArray().Where(a => a != null).ToDictionary(a => a.DrugType, a => a.Affinity);
            try
            {
                customer.ConsumeProduct(percocet.GetDefaultInstance(1));
            }
            catch (Exception e)
            {
                ctx.Check("mix.consume", true, "ConsumeProduct threw: " + e.Message);
                return;
            }
            var changed = data.ProductAffinities.ToArray().Where(a => a != null && (!before.TryGetValue(a.DrugType, out var v) || !Mathf.Approximately(v, a.Affinity)))
                .Select(a => $"{a.DrugType} {(before.TryGetValue(a.DrugType, out var v) ? v : 0f):0.00}->{a.Affinity:0.00}");
            ctx.Check("mix.consume", true, "affinities changed by consuming Percocet: " + (changed.Any() ? string.Join(", ", changed) : "none"));
        }

        // ---- Helpers ----

        private static ProductDefinition Named(string name)
        {
            var all = NativeProductManager.Instance?.AllProducts;
            for (var i = 0; all != null && i < all.Count; i++)
            {
                if (all[i] != null && all[i].Name == name)
                    return all[i];
            }
            return null;
        }

        /// <summary>The colour of the product's tablet as dropped at the packaging station (S1API tints a mix's visuals).</summary>
        private static Color? Colour(ProductDefinition product)
        {
            var visuals = product?.FunctionalProduct?.Visuals?.VisualsContainer;
            var renderer = visuals != null ? visuals.GetComponentInChildren<Renderer>(true) : null;
            var material = renderer != null ? renderer.sharedMaterial : null;
            if (material == null)
                return null;
            return material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
        }

        /// <summary>The colour S1API gives a mix on the cocaine chart: white, moved toward the colour of its lowest-tier
        /// effect by 13% per tier (ProductMixingColorContract), with each effect's tier and colour for the log.</summary>
        private static (Color Colour, string Detail) ExpectedColour(ProductDefinition product)
        {
            Il2CppScheduleOne.Effects.Effect primary = null;
            var detail = new List<string>();
            for (var i = 0; i < product.Properties.Count; i++)
            {
                var effect = product.Properties[i];
                if (effect == null)
                    continue;
                detail.Add($"{effect.ID} tier {effect.Tier} {effect.ProductColor}");
                if (primary == null || effect.Tier < primary.Tier)
                    primary = effect;
            }
            var colour = primary == null ? Color.white : Color.Lerp(Color.white, primary.ProductColor, Mathf.Clamp01(primary.Tier * 0.13f));
            return (colour, string.Join("; ", detail));
        }

        private static float Distance(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private static string Describe(ProductDefinition product) =>
            product == null ? "none" : $"'{product.Name}' [{product.ID}] {product.DrugType} ${product.Price}";

        private static string Effects(ProductDefinition product) =>
            product?.Properties == null ? "-" : string.Join(", ", product.Properties.ToArray().Where(p => p != null).Select(p => p.ID));

        private static string ShortId(string id) => Ids.IsOpioid(id) ? (id == Ids.Percocet ? "perc" : "percmix") : id;
    }
}
