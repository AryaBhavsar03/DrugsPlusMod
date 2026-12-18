using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Stations;
using EffectList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>;
using NativeProductManager = Il2CppScheduleOne.Product.ProductManager;

namespace DrugsPlus.Content
{
    /// <summary>
    /// What the game needs besides S1API's mixing profile (Percocet.Mixing) for Percocet to mix like its own drugs.
    /// Percocet mixes on the game's cocaine chart, so its native drug type is Cocaine. Two game systems would
    /// otherwise treat it as cocaine:
    /// <list type="bullet">
    /// <item>A mix is "already known" when any product has the same drug type and effects
    /// (ProductManager.GetKnownProduct). A Percocet + Cuke mix would come out as your cocaine + Cuke mix, and the
    /// other way round. While a mixing station asks, only products of the same kind as its input count.</item>
    /// <item>Customers rate a product by their affinity for its drug type (Customer.GetProductEnjoyment). For
    /// Percocet and its mixes they use the opioid affinity DrugsPlus gives them (CustomerAffinities).</item>
    /// </list>
    /// The new-mix naming screen also shows the mix's value on Percocet's base price, the price it will get.
    /// </summary>
    internal static class PercocetMixing
    {
        private enum Source { None, Opioid, Other }

        // The kind of product a mixing station is asking about, while it asks (the game runs this on the main thread).
        private static Source _source;

        private static Source Classify(string productId) =>
            string.IsNullOrEmpty(productId) ? Source.None : Ids.IsOpioid(productId) ? Source.Opioid : Source.Other;

        /// <summary>The known product with this drug type and these effects, of the opioid kind or not.</summary>
        public static ProductDefinition FindKnown(EDrugType type, EffectList properties, bool opioid)
        {
            var wanted = EffectIds(properties);
            var all = NativeProductManager.Instance?.AllProducts;
            for (var i = 0; all != null && i < all.Count; i++)
            {
                var product = all[i];
                if (product == null || product.DrugType != type || Ids.IsOpioid(product.ID) != opioid)
                    continue;
                var have = EffectIds(product.Properties);
                if (have.SetEquals(wanted))
                    return product;
            }
            return null;
        }

        private static HashSet<string> EffectIds(EffectList properties)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; properties != null && i < properties.Count; i++)
            {
                if (properties[i] != null)
                    set.Add(properties[i].ID);
            }
            return set;
        }

        // ---- Known mixes: only the input's own kind ----

        [HarmonyPatch(typeof(NativeProductManager), nameof(NativeProductManager.GetKnownProduct))]
        private static class KnownProductOfSameKind
        {
            private static void Postfix(EDrugType type, EffectList properties, ref ProductDefinition __result)
            {
                if (_source == Source.None)
                    return;
                var opioid = _source == Source.Opioid;
                if (__result != null && Ids.IsOpioid(__result.ID) == opioid)
                    return;
                __result = FindKnown(type, properties, opioid);
            }
        }

        /// <summary>The station's mix: on completion it outputs the known product, or asks the player to name a new one.</summary>
        [HarmonyPatch(typeof(MixOperation), nameof(MixOperation.IsOutputKnown))]
        private static class MixOperationSource
        {
            private static void Prefix(MixOperation __instance, out Source __state)
            {
                __state = _source;
                _source = Classify(__instance?.ProductID);
            }

            private static void Postfix(Source __state) => _source = __state;
        }

        /// <summary>The mixing screen's preview of the output (its name and icon, or a question mark).</summary>
        [HarmonyPatch(typeof(MixingStationInterface), nameof(MixingStationInterface.UpdatePreview))]
        private static class PreviewSource
        {
            private static void Prefix(MixingStationInterface __instance, out Source __state)
            {
                __state = _source;
                var product = __instance?.Station?.ProductSlot?.ItemInstance?.Definition;
                _source = Classify(product?.ID);
            }

            private static void Postfix(Source __state) => _source = __state;
        }

        // ---- Naming a new mix: show the value it will sell for ----

        /// <summary>
        /// A finished new mix waits until the player opens the station; its discovery box then opens the naming screen,
        /// which shows the source product's price raised by the mix's effects. For a mix of a Percocet mix that compounds
        /// (the source's price already includes its effects), so show what MixOutput will price it at.
        /// </summary>
        [HarmonyPatch(typeof(NewMixScreen), nameof(NewMixScreen.Open))]
        private static class NewMixValue
        {
            private static void Prefix(EffectList properties, ref float productMarketValue)
            {
                var ui = MixingStationInterface.Instance;
                var productId = NativeProductManager.Instance?.CurrentMixOperation?.ProductID
                                ?? (ui != null && ui.IsOpen ? ui.Station?.CurrentMixOperation?.ProductID : null);
                if (Ids.IsOpioid(productId))
                    productMarketValue = Percocet.MixValue(properties);
            }
        }

        // ---- Customers: the opioid affinity for Percocet and its mixes ----

        /// <summary>While a customer rates an opioid, their cocaine affinity reads as their opioid affinity.</summary>
        [HarmonyPatch(typeof(Customer), nameof(Customer.GetProductEnjoyment), typeof(ProductDefinition), typeof(EQuality))]
        private static class OpioidEnjoyment
        {
            internal struct Swap
            {
                public ProductTypeAffinity Entry;
                public float Original;
                public bool Added;
            }

            private static void Prefix(Customer __instance, ProductDefinition product, out Swap __state)
            {
                __state = default;
                var data = __instance?.currentAffinityData;
                if (product == null || data?.ProductAffinities == null || !Ids.IsOpioid(product.ID) || product.DrugType == CustomerAffinities.OpioidSlot)
                    return;
                if (!CustomerAffinities.HasEntry(data))
                    return; // not set up yet: leave the game's own rating
                var opioid = data.GetAffinity(CustomerAffinities.OpioidSlot);
                var list = data.ProductAffinities;
                for (var i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].DrugType == product.DrugType)
                    {
                        __state = new Swap { Entry = list[i], Original = list[i].Affinity };
                        list[i].Affinity = opioid;
                        return;
                    }
                }
                var added = new ProductTypeAffinity { DrugType = product.DrugType, Affinity = opioid };
                list.Add(added);
                __state = new Swap { Entry = added, Added = true };
            }

            private static void Postfix(Customer __instance, Swap __state)
            {
                if (__state.Entry == null)
                    return;
                if (__state.Added)
                    __instance.currentAffinityData.ProductAffinities.Remove(__state.Entry);
                else
                    __state.Entry.Affinity = __state.Original;
            }
        }
    }
}
