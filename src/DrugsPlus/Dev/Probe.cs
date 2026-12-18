using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2CppScheduleOne;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Items;
using Il2CppScheduleOne.UI.Stations;
using Il2CppTMPro;
using S1API.Building;
using S1API.Items;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.UI;
using AdditiveDefinition = Il2CppScheduleOne.ItemFramework.AdditiveDefinition;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;
using StorableItemDefinition = Il2CppScheduleOne.ItemFramework.StorableItemDefinition;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe": read-only dumps of the game systems the v2 redesign builds on (plant harvestables, the drying
    /// rack, station UIs, the look of native stations). Nothing is saved; output goes to test-output.
    /// </summary>
    internal static class Probe
    {
        private static readonly string[] LookIds =
            { "dryingrack", "packagingstation", "mixingstation", "laboven", "brickpress", "chemistrystation", "woodsquaretable", "metalsquaretable", "plastictable", "cauldron" };

        public static IEnumerator Run(HarnessContext ctx)
        {
            // "probe" runs everything; "probe-rack", "probe-rack+parts" etc. run only those sections.
            bool Wants(string section) => ctx.Suite == "probe" || ctx.Suite.Substring(6).Split('+').Contains(section);
            if (Wants("plants")) yield return Step(ctx, "plants", Plants(ctx));
            if (Wants("rack")) yield return Step(ctx, "dryingrack", DryingRackProbe(ctx));
            if (Wants("ui")) yield return Step(ctx, "ui", UiProbe(ctx));
            if (Wants("look")) yield return Step(ctx, "look", Look(ctx));
            if (Wants("parts")) yield return Step(ctx, "parts", Parts(ctx));
            if (Wants("portrait")) yield return Step(ctx, "portrait", PortraitProbe.Run(ctx));
            if (Wants("seed")) yield return Step(ctx, "seed", SeedProbe.Run(ctx));
            if (Wants("pour")) yield return Step(ctx, "pour", PourProbe.Run(ctx));
            if (Wants("chem")) yield return Step(ctx, "chem", ChemProbe.Chem(ctx));
            if (Wants("plantmodel")) yield return Step(ctx, "plantmodel", ChemProbe.Plants(ctx));
            if (Wants("views")) PackProbe.Views(ctx);
            if (Wants("pack")) yield return Step(ctx, "pack", PackProbe.Pack(ctx));
            if (Wants("mixes")) yield return Step(ctx, "mixes", MixProbe.Mixes(ctx));
        }

        /// <summary>Runs a probe section; an exception ends only that section and is recorded.</summary>
        private static IEnumerator Step(HarnessContext ctx, string name, IEnumerator body)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext())
                        break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    ctx.Check($"probe.{name}", false, $"{e.GetType().Name}: {e.Message}");
                    ctx.WriteFile($"probe_{name}_error.txt", e.ToString());
                    yield break;
                }
                yield return current;
            }
            ctx.Check($"probe.{name}", true, "done");
        }

        // ------------------------------------------------------------------------------------------ plants

        private static IEnumerator Plants(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var id in new[] { "pgr", "fertilizer", "speedgrow" })
            {
                var additive = Registry.GetItem(id)?.TryCast<AdditiveDefinition>();
                if (additive != null)
                    sb.AppendLine($"additive {id}: yield x{additive.YieldMultiplier}, quality {additive.QualityChange:+0.##;-0.##}, instant growth {additive.InstantGrowth}");
            }

            var pots = Object.FindObjectsOfType<Pot>()
                .Where(p => p != null && !p.ContainsGrowable() && p.NPCUserObject == null)
                .OrderBy(p => p.potConfiguration?.AssignedBotanist?.SelectedNPC != null ? 1 : 0)
                .Take(4).ToArray();
            sb.AppendLine($"empty pots used: {pots.Length}");

            var runs = new[] { ("cocaseed", false, "coca"), ("cocaseed", true, "coca_pgr"), ("ogkushseed", false, "weed"), (Ids.PoppySeed, true, "poppy_pgr") };
            for (var i = 0; i < runs.Length && i < pots.Length; i++)
            {
                var (seed, pgr, label) = runs[i];
                var pot = pots[i];
                pot.SetSoilData_Server("soil", pot.SoilCapacity, 3);
                pot.SetMoistureData_Server(pot.MoistureCapacity);
                yield return new WaitForSeconds(0.3f);
                pot.PlantSeed_Server(seed, 0f);
                yield return new WaitForSeconds(1f);
                if (pgr)
                {
                    pot.ApplyAdditive_Server("pgr");
                    yield return new WaitForSeconds(0.5f);
                }
                pot.SetGrowthProgress_Server(1f);
                yield return new WaitForSeconds(1.5f);

                var plant = pot.Plant;
                sb.AppendLine().AppendLine($"=== {label} ({seed}) in {pot.name}");
                if (plant == null)
                {
                    sb.AppendLine("no plant");
                    continue;
                }
                sb.AppendLine($"type {plant.GetIl2CppType().Name}, base yield {plant.BaseYieldQuantity}, yield multiplier {plant.YieldMultiplier}, " +
                              $"active harvestables {plant.ActiveHarvestables?.Count}, fully grown {plant.IsFullyGrown}, additives {string.Join(",", pot.AppliedAdditives.ToArray().Select(a => a?.ID))}");
                var stages = plant.GrowthStages;
                for (var s = 0; s < stages.Length; s++)
                    sb.AppendLine($"  stage {s} '{stages[s].name}' active={stages[s].gameObject.activeSelf} sites={stages[s].GrowthSites?.Length}");
                sb.AppendLine($"  final stage '{plant.FinalGrowthStage?.name}' sites={plant.FinalGrowthStage?.GrowthSites?.Length}");

                var coca = plant.TryCast<CocaPlant>();
                if (coca?.Harvestable != null)
                    sb.AppendLine($"  CocaPlant.Harvestable '{coca.Harvestable.name}' scene='{coca.Harvestable.gameObject.scene.name}' product={coca.Harvestable.Product?.ID} qty={coca.Harvestable.ProductQuantity}")
                      .Append(Hierarchy(coca.Harvestable.transform, 4, "    "));
                var weed = plant.TryCast<WeedPlant>();
                if (weed?.BranchPrefab != null)
                    sb.AppendLine($"  WeedPlant.BranchPrefab '{weed.BranchPrefab.name}' scene='{weed.BranchPrefab.gameObject.scene.name}' product={weed.BranchPrefab.Product?.ID} qty={weed.BranchPrefab.ProductQuantity}")
                      .Append(Hierarchy(weed.BranchPrefab.transform, 4, "    "));
                if (plant.ActiveHarvestables != null)
                    sb.AppendLine($"  active harvestable indices: {string.Join(",", plant.ActiveHarvestables.ToArray())}");
                sb.AppendLine("  plant hierarchy:").Append(Hierarchy(plant.transform, 7, "    "));
                ctx.WriteFile("probe_plants.txt", sb.ToString());
                yield return Frame(ctx, pot, $"p_{label}");
            }
            ctx.WriteFile("probe_plants.txt", sb.ToString());
        }

        private static IEnumerator Frame(HarnessContext ctx, Pot pot, string name)
        {
            var away = Vector3.ProjectOnPlane(pot.transform.forward, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.forward;
            var target = pot.transform.position + Vector3.up * 0.7f;
            var hidden = HidePeopleNear(pot.transform.position);
            yield return ctx.ScreenshotFrom(target + away * 1.5f + Vector3.up * 0.6f, target, name);
            foreach (var r in hidden)
                if (r != null)
                    r.enabled = true;
        }

        private static Renderer[] HidePeopleNear(Vector3 position)
        {
            var people = Object.FindObjectsOfType<NPC>().Select(n => n.gameObject)
                .Concat(Player.Local != null ? new[] { Player.Local.gameObject } : new GameObject[0])
                .Where(go => go != null && Vector3.Distance(go.transform.position, position) < 3f);
            var hidden = people.SelectMany(go => go.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled).ToArray();
            foreach (var r in hidden)
                r.enabled = false;
            return hidden;
        }

        // ------------------------------------------------------------------------------------------ drying rack

        private static IEnumerator DryingRackProbe(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"DRY_MINS_PER_TIER {DryingRack.DRY_MINS_PER_TIER}, MAX_DRY_MULTIPLIER {DryingRack.MAX_DRY_MULTIPLIER}, " +
                          $"warmth {DryingRack.WARMTH_MIN_THRESHOLD}-{DryingRack.WARMTH_MAX_THRESHOLD}");

            var filter = new ItemFilter_Dryable();
            foreach (var id in new[] { "cocaleaf", "defaultweed", "shroom", Ids.FreshPods, Ids.ScoredPods, Ids.CuredPods, "cocaine" })
            {
                var def = Registry.GetItem(id);
                if (def == null)
                {
                    sb.AppendLine($"dryable {id}: (no such item)");
                    continue;
                }
                var inst = def.GetDefaultInstance(1);
                string result;
                try { result = filter.DoesItemMatchFilter(inst).ToString(); }
                catch (Exception e) { result = "threw " + e.GetType().Name; }
                sb.AppendLine($"dryable {id}: filter={result} ({def.GetIl2CppType().Name})");
            }

            var rack = Object.FindObjectsOfType<DryingRack>().FirstOrDefault();
            if (rack == null)
            {
                var grid = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
                var origin = grid != null ? StationTests.FindFreeOrigin(grid, 2, 1, new HashSet<(int, int)>()) : null;
                if (origin.HasValue)
                {
                    var go = BuildManager.CreateGridItem(ItemManager.GetDefinition("dryingrack").CreateInstance(), grid, origin.Value, 0);
                    yield return new WaitForSeconds(1f);
                    rack = go != null ? go.GetComponent<DryingRack>() : null;
                    sb.AppendLine($"placed a drying rack at {origin.Value}");
                }
            }
            if (rack == null)
            {
                sb.AppendLine("no drying rack available");
                ctx.WriteFile("probe_dryingrack.txt", sb.ToString());
                yield break;
            }

            sb.AppendLine($"rack '{rack.name}' capacity {rack.ItemCapacity}, dry multiplier {rack.GetDryMultiplier()}, ops {rack.DryingOperations.Count}, " +
                          $"input filters {rack.InputSlot.HardFilters.Count}");
            var weed = Registry.GetItem("defaultweed").GetDefaultInstance(5);
            rack.InputSlot.InsertItem(weed);
            yield return new WaitForSeconds(0.3f);
            sb.AppendLine($"after insert: input {rack.InputSlot.Quantity}x{rack.InputSlot.ItemInstance?.ID}, can start {rack.CanStartOperation()}");
            if (rack.CanStartOperation())
                rack.StartOperation();
            yield return new WaitForSeconds(0.5f);
            sb.AppendLine($"ops after start: {rack.DryingOperations.Count}");
            sb.AppendLine("hanging visuals:").Append(Hierarchy(rack.HangingVisuals.transform, 5, "  "));
            yield return ctx.ScreenshotFrom(rack.transform.position - rack.transform.forward * 1.8f + Vector3.up * 1.4f,
                rack.transform.position + Vector3.up * 0.9f, "r_rack_hanging");

            for (var hour = 1; hour <= 14; hour++)
            {
                for (var m = 0; m < 60; m++)
                    rack.OnMinPass();
                var op = rack.DryingOperations.Count > 0 ? rack.DryingOperations[0] : null;
                sb.AppendLine(op != null
                    ? $"after {hour,2} h: {op.ItemID} x{op.Quantity} start {op.StartQuality} quality {op.GetQuality()} Time {op.Time}"
                    : $"after {hour,2} h: no op");
            }

            // The rack's own interface, opened the way the player does.
            try
            {
                rack.Interacted();
            }
            catch (Exception e)
            {
                sb.AppendLine($"Interacted threw {e.Message}");
            }
            yield return new WaitForSeconds(1.5f);
            yield return ctx.Screenshot("r_rack_ui");
            if (DryingRackInterface.Instance != null)
            {
                sb.AppendLine("DryingRackInterface:").Append(Hierarchy(DryingRackInterface.Instance.transform, 9, "  ", ui: true));
                DryingRackInterface.Instance.Close();
            }
            yield return new WaitForSeconds(1f);
            ctx.WriteFile("probe_dryingrack.txt", sb.ToString());
        }

        // ------------------------------------------------------------------------------------------ station UI

        private static IEnumerator UiProbe(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            void Dump(string label, Component c)
            {
                sb.AppendLine($"===== {label}: {(c != null ? c.name : "missing")}");
                if (c != null)
                    sb.Append(Hierarchy(c.transform, 9, "  ", ui: true));
            }

            Dump("LabOvenCanvas", LabOvenCanvas.Instance);
            Dump("BrickPressCanvas", BrickPressCanvas.Instance);
            Dump("MixingStationInterface", MixingStationInterface.Instance);
            Dump("ItemSlotUIPrefab", ItemUIManager.Instance?.ItemSlotUIPrefab);
            ctx.WriteFile("probe_ui.txt", sb.ToString());

            // An owner-less ItemSlot (what station slots will be).
            var log = new StringBuilder();
            try
            {
                var slot = new ItemSlot();
                slot.SetStoredItem(Registry.GetItem("defaultweed").GetDefaultInstance(3), false);
                log.AppendLine($"set: {slot.Quantity}x{slot.ItemInstance?.ID}");
                slot.ChangeQuantity(-1, false);
                log.AppendLine($"change -1: {slot.Quantity}");
                slot.ClearStoredInstance(false);
                log.AppendLine($"cleared: {slot.ItemInstance == null}");
            }
            catch (Exception e)
            {
                log.AppendLine($"owner-less slot threw: {e}");
            }
            ctx.WriteFile("probe_slot.txt", log.ToString());

            // Native station screens, opened the way the player does, for reference screenshots.
            foreach (var (label, type) in new[] { ("laboven", typeof(LabOven)), ("brickpress", typeof(BrickPress)), ("mixingstation", typeof(MixingStation)) })
            {
                var station = Object.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.From(type)).FirstOrDefault()?.TryCast<GridItem>();
                if (station == null)
                    continue;
                var interacted = true;
                try
                {
                    station.GetComponentInChildren<Il2CppScheduleOne.Interaction.InteractableObject>()?.StartInteract();
                }
                catch (Exception e)
                {
                    interacted = false;
                    sb.AppendLine($"{label} interact threw {e.Message}");
                }
                if (!interacted)
                    continue;
                yield return new WaitForSeconds(1.5f);
                yield return ctx.Screenshot($"u_{label}_ui");
                if (LabOvenCanvas.Instance != null && LabOvenCanvas.Instance.IsOpen) LabOvenCanvas.Instance.Close();
                if (BrickPressCanvas.Instance != null && BrickPressCanvas.Instance.IsOpen) BrickPressCanvas.Instance.Close();
                if (MixingStationInterface.Instance != null && MixingStationInterface.Instance.IsOpen) MixingStationInterface.Instance.Close();
                yield return new WaitForSeconds(1f);
            }
            ctx.WriteFile("probe_ui.txt", sb.ToString());
        }

        // ------------------------------------------------------------------------------------------ look

        private static IEnumerator Look(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var placed = Object.FindObjectsOfType<BuildableItem>()
                .Where(b => b != null && b.ItemInstance != null)
                .GroupBy(b => b.ItemInstance.ID)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var id in LookIds)
            {
                sb.AppendLine($"===== {id}");
                if (placed.TryGetValue(id, out var item))
                {
                    sb.Append(Materials(item.transform));
                    var t = item.transform;
                    var hidden = HidePeopleNear(t.position);
                    yield return ctx.ScreenshotFrom(t.position - t.forward * 1.8f + t.right * 0.6f + Vector3.up * 1.6f, t.position + Vector3.up * 0.7f, $"l_{id}");
                    foreach (var r in hidden)
                        if (r != null)
                            r.enabled = true;
                }
                else
                {
                    var def = Registry.GetItem(id)?.TryCast<BuildableItemDefinition>();
                    sb.AppendLine(def?.BuiltItem != null ? "(not placed; prefab materials)" : "(not placed, no prefab)");
                    if (def?.BuiltItem != null)
                        sb.Append(Materials(def.BuiltItem.transform));
                }
            }

            foreach (var id in new[] { "cocaleaf", "cocainebase", "cocaine", "defaultweed", "acid", "gasoline", "paracetamol" })
            {
                var def = Registry.GetItem(id)?.TryCast<StorableItemDefinition>();
                sb.AppendLine($"===== item {id}: StoredItem={def?.StoredItem?.name}, StationItem={def?.StationItem?.name}, Equippable={def?.Equippable?.name}");
                if (def?.StoredItem != null)
                    sb.Append(Hierarchy(def.StoredItem.transform, 4, "  ")).Append(Materials(def.StoredItem.transform));
            }
            ctx.WriteFile("probe_look.txt", sb.ToString());
        }

        // ------------------------------------------------------------------------------------------ parts

        /// <summary>Mesh layout of native station prefabs, to build our stations from the same parts (tables, trays...).</summary>
        private static IEnumerator Parts(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var id in new[] { "laboven", "mixingstation", "chemistrystation", "brickpress", "packagingstation", "dryingrack", "cauldron" })
            {
                var def = Registry.GetItem(id)?.TryCast<BuildableItemDefinition>();
                sb.AppendLine($"===== {id}: {def?.BuiltItem?.name}");
                if (def?.BuiltItem == null)
                    continue;
                sb.Append(MeshTree(def.BuiltItem.transform, def.BuiltItem.transform, 9, "  "));
            }
            ctx.WriteFile("probe_parts.txt", sb.ToString());

            // Placed lab oven seen from its own default camera position (the reference framing for station views).
            var oven = Object.FindObjectsOfType<LabOven>().FirstOrDefault();
            if (oven != null && oven.CameraPosition_Default != null)
                yield return ctx.ScreenshotFrom(oven.CameraPosition_Default.position, oven.CameraPosition_Default.position + oven.CameraPosition_Default.forward, "parts_laboven_view");
            var station = Object.FindObjectsOfType<ChemistryStation>().FirstOrDefault();
            if (station != null)
            {
                var t = station.transform;
                yield return ctx.ScreenshotFrom(t.position + t.forward * 1.6f + Vector3.up * 1.6f, t.position + Vector3.up * 0.9f, "parts_chem_front");
                yield return ctx.ScreenshotFrom(t.position - t.forward * 1.6f + Vector3.up * 1.6f, t.position + Vector3.up * 0.9f, "parts_chem_back");
            }
        }

        /// <summary>Renderers with mesh name, size, position in the station's space and materials.</summary>
        private static string MeshTree(Transform root, Transform node, int depth, string indent, int level = 0)
        {
            if (node == null || level > depth)
                return "";
            var sb = new StringBuilder();
            var mf = node.GetComponent<MeshFilter>();
            var r = node.GetComponent<Renderer>();
            var line = $"{indent}{new string(' ', level * 2)}{node.name}{(node.gameObject.activeSelf ? "" : " (inactive)")}";
            if (mf?.sharedMesh != null && r != null)
            {
                var b = r.bounds;
                var local = root.InverseTransformPoint(b.center);
                line += $" mesh '{mf.sharedMesh.name}' {mf.sharedMesh.vertexCount}v size {b.size} at {local} mats [{string.Join(",", r.sharedMaterials.Select(m => m?.name))}]";
            }
            var comps = node.GetComponents<Component>().Where(c => c != null).Select(c => c.GetIl2CppType().Name)
                .Where(n => n != "Transform" && n != "MeshFilter" && n != "MeshRenderer").ToArray();
            if (comps.Length > 0)
                line += $" [{string.Join(",", comps)}]";
            sb.AppendLine(line);
            for (var i = 0; i < node.childCount; i++)
                sb.Append(MeshTree(root, node.GetChild(i), depth, indent, level + 1));
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------ helpers

        private static string Materials(Transform root)
        {
            var sb = new StringBuilder();
            var seen = new HashSet<string>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !seen.Add(m.name))
                        continue;
                    var color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.clear);
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                    var smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f;
                    var metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f;
                    var scale = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
                    sb.AppendLine($"  mat '{m.name}' shader '{m.shader?.name}' color #{ColorUtility.ToHtmlStringRGBA(color)} " +
                                  $"tex '{tex?.name}' {(tex != null ? $"{tex.width}x{tex.height}" : "")} tiling {scale} smooth {smooth:0.##} metal {metal:0.##} (on '{r.name}')");
                }
            }
            return sb.ToString();
        }

        private static string Hierarchy(Transform t, int depth, string indent, bool ui = false)
        {
            var sb = new StringBuilder();
            Walk(t, 0);
            return sb.ToString();

            void Walk(Transform node, int level)
            {
                if (node == null || level > depth)
                    return;
                var pad = indent + new string(' ', level * 2);
                var comps = node.GetComponents<Component>().Where(c => c != null && c.GetIl2CppType().Name != "Transform")
                    .Select(c => c.GetIl2CppType().Name).ToArray();
                var line = $"{pad}{node.name} [{string.Join(",", comps)}]{(node.gameObject.activeSelf ? "" : " (inactive)")}";
                if (!ui)
                    line += $" pos {node.localPosition} rot {node.localEulerAngles} scale {node.localScale}";
                else
                {
                    var rt = node.TryCast<RectTransform>();
                    if (rt != null)
                        line += $" anchors {rt.anchorMin}-{rt.anchorMax} pos {rt.anchoredPosition} size {rt.sizeDelta}";
                    var img = node.GetComponent<Image>();
                    if (img != null)
                        line += $" img #{ColorUtility.ToHtmlStringRGBA(img.color)} '{img.sprite?.name}' {img.type}";
                    var tmp = node.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                        line += $" text '{Short(tmp.text)}' font '{tmp.font?.name}' {tmp.fontSize} #{ColorUtility.ToHtmlStringRGBA(tmp.color)} {tmp.fontStyle} {tmp.alignment}";
                }
                var renderer = node.GetComponent<Renderer>();
                if (renderer != null)
                    line += $" renderer {(renderer.enabled ? "on" : "off")} mats [{string.Join(",", renderer.sharedMaterials.Select(m => m?.name))}]";
                var mf = node.GetComponent<MeshFilter>();
                if (mf?.sharedMesh != null)
                    line += $" mesh '{mf.sharedMesh.name}' ({mf.sharedMesh.vertexCount}v)";
                var col = node.GetComponent<Collider>();
                if (col != null)
                    line += $" collider {col.GetIl2CppType().Name} bounds {col.bounds.size}";
                sb.AppendLine(line);
                for (var i = 0; i < node.childCount; i++)
                    Walk(node.GetChild(i), level + 1);
            }
        }

        private static string Short(string s) => s == null ? "" : (s.Length > 40 ? s.Substring(0, 40) + "..." : s).Replace("\n", "\\n");
    }
}
