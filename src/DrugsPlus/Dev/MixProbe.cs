using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.Product;
using Schedule1Mods.Shared;
using UnityEngine;
using EffectList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>;
using NativeProductManager = Il2CppScheduleOne.Product.ProductManager;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-mixes": every Percocet mix up to <see cref="MaxDepth"/> ingredients, worked out with the game's own
    /// mixing (EffectMixCalculator on Percocet's chart) and pricing (Percocet.MixValue). Writes mixes.json: the
    /// ingredients (price, effect), the effects (tier, colour, value) and one row per distinct effect set with its
    /// cheapest shortest recipe and price, plus the same effects' price on cocaine for comparison.
    /// </summary>
    internal static class MixProbe
    {
        private const int MaxDepth = 4;

        private sealed class State
        {
            public EffectList Effects;
            public string[] Recipe;
            public float Cost;
        }

        public static IEnumerator Mixes(HarnessContext ctx)
        {
            var pm = NativeProductManager.Instance;
            var percocet = Registry.GetItem(Ids.Percocet).TryCast<ProductDefinition>();
            var cocaine = Registry.GetItem("cocaine")?.TryCast<ProductDefinition>();
            var ingredients = pm.ValidMixIngredients.ToArray().Where(i => i != null && i.Properties != null && i.Properties.Count > 0).ToArray();
            var cost = ingredients.ToDictionary(i => i.ID, i => i.BasePurchasePrice);
            var effects = new Dictionary<string, Effect>();

            var start = new State { Effects = percocet.Properties ?? new EffectList(), Recipe = new string[0], Cost = 0f };
            var known = new Dictionary<string, State> { [Key(start.Effects)] = start };
            var frontier = new List<State> { start };
            var calls = 0;
            for (var depth = 1; depth <= MaxDepth; depth++)
            {
                var next = new Dictionary<string, State>();
                foreach (var state in frontier)
                {
                    foreach (var ingredient in ingredients)
                    {
                        var mixed = EffectMixCalculator.MixProperties(state.Effects, ingredient.Properties[0], percocet.DrugType);
                        calls++;
                        var key = Key(mixed);
                        var candidate = new State { Effects = mixed, Recipe = state.Recipe.Append(ingredient.ID).ToArray(), Cost = state.Cost + cost[ingredient.ID] };
                        if (known.ContainsKey(key))
                        {
                            // Same depth, cheaper: keep the cheaper recipe.
                            if (next.TryGetValue(key, out var same) && candidate.Cost < same.Cost)
                            {
                                next[key] = candidate;
                                known[key] = candidate;
                            }
                            continue;
                        }
                        next[key] = candidate;
                        known[key] = candidate;
                    }
                    if (calls % 400 == 0)
                        yield return null;
                }
                frontier = next.Values.ToList();
                ctx.Check($"probe.mixes.depth{depth}", true, $"{frontier.Count} new effect sets ({known.Count - 1} in all, {calls} mixes worked out)");
            }

            var rows = new List<object>();
            foreach (var state in known.Values.Where(s => s.Recipe.Length > 0).OrderBy(s => s.Recipe.Length).ThenByDescending(s => Percocet.MixValue(s.Effects)))
            {
                foreach (var e in state.Effects.ToArray())
                    effects[e.ID] = e;
                rows.Add(new
                {
                    recipe = state.Recipe,
                    effects = state.Effects.ToArray().Select(e => e.ID).ToArray(),
                    price = Percocet.MixValue(state.Effects),
                    cocaine = cocaine != null ? Mathf.Round(NativeProductManager.CalculateProductValue(cocaine.BasePrice, state.Effects)) : 0f,
                    cost = state.Cost,
                });
            }
            foreach (var i in ingredients)
                effects[i.Properties[0].ID] = i.Properties[0];

            var json = JsonSerializer.Serialize(new
            {
                game = Application.version,
                basePrice = Config.PercocetPrice.Value,
                cocaineBase = cocaine?.BasePrice ?? 0f,
                maxDepth = MaxDepth,
                ingredients = ingredients.Select(i => new { id = i.ID, name = i.Name, price = i.BasePurchasePrice, effect = i.Properties[0].ID }).OrderBy(i => i.name),
                effects = effects.Values.Select(e => new
                {
                    id = e.ID, name = e.Name, tier = e.Tier, color = "#" + ColorUtility.ToHtmlStringRGB(e.LabelColor),
                    valueChange = e.ValueChange, valueMultiplier = e.ValueMultiplier, addBaseValueMultiple = e.AddBaseValueMultiple,
                }).OrderBy(e => e.name),
                mixes = rows,
            }, new JsonSerializerOptions { WriteIndented = false });
            ctx.WriteFile("mixes.json", json);
            ctx.Check("probe.mixes", rows.Count > 0, $"{rows.Count} Percocet mixes up to {MaxDepth} ingredients, {ingredients.Length} ingredients, {effects.Count} effects");
        }

        private static string Key(EffectList effects) =>
            string.Join("|", effects.ToArray().Where(e => e != null).Select(e => e.ID).OrderBy(id => id));
    }
}
