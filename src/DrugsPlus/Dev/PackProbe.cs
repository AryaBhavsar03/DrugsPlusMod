using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DrugsPlus.Stations;
using Il2CppScheduleOne;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Packaging;
using Il2CppScheduleOne.PlayerTasks;
using Il2CppScheduleOne.Product;
using S1API.Building;
using S1API.Items;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;
using PackagingDefinition = Il2CppScheduleOne.Product.Packaging.PackagingDefinition;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-pack": the Packaging Station Mk II with Percocet and with cocaine (drop a few into a baggie and
    /// a jar: do they land and get packed?), the products' functional prefabs, and "probe-views": where the game's
    /// stations put their cameras. Writes probe_pack.txt / probe_views.txt and screenshots.
    /// </summary>
    internal static class PackProbe
    {
        public static IEnumerator Pack(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"physics: contact offset {Physics.defaultContactOffset}, solver {Physics.defaultSolverIterations}, fixed dt {Time.fixedDeltaTime}");
            foreach (var id in new[] { Ids.Percocet, "cocaine", "meth", "ogkush" })
            {
                var product = Registry.GetItem(id)?.TryCast<ProductDefinition>();
                var functional = product?.FunctionalProduct;
                sb.AppendLine($"===== {id}: functional {functional?.name}");
                if (functional != null)
                    Dump(sb, functional.transform, 1);
            }
            foreach (var id in new[] { "baggie", "jar" })
            {
                var packaging = Registry.GetItem(id)?.TryCast<PackagingDefinition>()?.FunctionalPackaging;
                sb.AppendLine($"===== {id}: functional {packaging?.name} contact time {packaging?.ProductContactTime} max velocity {packaging?.ProductContactMaxVelocity}");
                if (packaging != null)
                    Dump(sb, packaging.transform, 1);
            }

            var grid = Object.FindObjectsOfType<Pot>().FirstOrDefault(p => p?.OwnerGrid != null)?.OwnerGrid;
            var definition = Registry.GetItem("packagingstationmk2")?.TryCast<BuildableItemDefinition>();
            var builtGrid = definition?.BuiltItem?.GetComponent<GridItem>();
            var origin = grid != null && builtGrid != null ? StationTests.FindFreeOrigin(grid, builtGrid.FootprintX, builtGrid.FootprintY, new HashSet<(int, int)>()) : null;
            sb.AppendLine($"mk2 footprint {builtGrid?.FootprintX}x{builtGrid?.FootprintY}, origin {origin}");
            if (origin == null)
            {
                ctx.WriteFile("probe_pack.txt", sb.ToString());
                yield break;
            }
            var go = BuildManager.CreateGridItem(ItemManager.GetDefinition("packagingstationmk2").CreateInstance(), grid, origin.Value, 0);
            yield return new WaitForSeconds(1.5f);
            var station = go != null ? go.GetComponent<PackagingStationMk2>() : null;
            sb.AppendLine($"placed {go?.name}, station {station != null}, tool {station?.PackagingTool != null}");
            if (station == null)
            {
                ctx.WriteFile("probe_pack.txt", sb.ToString());
                yield break;
            }

            // Percocet dropped into fresh baggies a few times (it used to be packed only some of the time), then a jar.
            // (Earlier variants found: the tablet's layer and collider shape don't matter; it fell asleep in the bag.)
            var runs = new (string Label, string Product, string Packaging, Action Setup)[]
            {
                ("perc_1", Ids.Percocet, "baggie", null),
                ("perc_2", Ids.Percocet, "baggie", null),
                ("perc_3", Ids.Percocet, "baggie", null),
                ("perc_4", Ids.Percocet, "baggie", null),
                ("perc_jar", Ids.Percocet, "jar", null),
            };
            foreach (var (label, productId, packagingId, setup) in runs)
            {
                try { setup?.Invoke(); } catch (Exception e) { sb.AppendLine("setup: " + e.Message); }
                sb.AppendLine($"===== {label}: {productId} into {packagingId}");
                station.ProductSlot.ClearStoredInstance(false);
                station.PackagingSlot.ClearStoredInstance(false);
                station.OutputSlot.ClearStoredInstance(false);
                station.ProductSlot.SetStoredItem(Registry.GetItem(productId).GetDefaultInstance(10), false);
                station.PackagingSlot.SetStoredItem(Registry.GetItem(packagingId).GetDefaultInstance(3), false);
                yield return new WaitForSeconds(0.3f);

                Task started = null;
                try
                {
                    started = station.StartTask();
                }
                catch (Exception e)
                {
                    sb.AppendLine("StartTask: " + e.Message);
                }
                yield return new WaitForSeconds(2f);
                var tool = station.PackagingTool;
                sb.AppendLine($"task {started?.TaskName} active {started?.TaskActive}, current {TaskManager.Instance?.CurrentTask?.TaskName}, hopper {tool.ProductInHopper}, packaging {tool.PackagingInstances?.Count}");
                yield return ctx.Screenshot($"60_{label}_start");

                var units = packagingId == "jar" ? 5 : 1;
                for (var i = 0; i < units; i++)
                {
                    try
                    {
                        tool.DropProduct();
                    }
                    catch (Exception e)
                    {
                        sb.AppendLine("DropProduct: " + e.Message);
                    }
                    for (var t = 0f; t < 2.5f; t += 0.25f)
                    {
                        yield return new WaitForSeconds(0.25f);
                        sb.AppendLine($"  drop {i + 1} t {t + 0.25f:0.00}: " + State(tool));
                    }
                    if (i == 0)
                        yield return ctx.Screenshot($"61_{label}_dropped");
                }
                yield return new WaitForSeconds(2f);
                sb.AppendLine("  final: " + State(tool));
                yield return ctx.Screenshot($"62_{label}_end");

                try
                {
                    if (TaskManager.Instance?.CurrentTask != null)
                        TaskManager.Instance.CurrentTask.CancelTask();
                }
                catch (Exception e)
                {
                    sb.AppendLine("CancelTask: " + e.Message);
                }
                yield return new WaitForSeconds(1.5f);
                sb.AppendLine($"  after: product slot {station.ProductSlot.Quantity}x{station.ProductSlot.ItemInstance?.ID}, packaging {station.PackagingSlot.Quantity}, output {station.OutputSlot.Quantity}x{station.OutputSlot.ItemInstance?.ID}");
                ctx.WriteFile("probe_pack.txt", sb.ToString());
            }
            ctx.WriteFile("probe_pack.txt", sb.ToString());
        }

        private static string State(PackagingTool tool)
        {
            var sb = new StringBuilder();
            sb.Append($"hopper {tool.ProductInHopper}; ");
            var packs = tool.PackagingInstances;
            for (var i = 0; packs != null && i < packs.Count; i++)
            {
                var p = packs[i];
                sb.Append($"pack{i} {p.Packaging?.name} packed {p.Packaging?.PackedProducts?.Count} full {p.Packaging?.IsFull} sealed {p.Packaging?.IsSealed} at {p.Container?.position}; ");
            }
            var products = tool.ProductInstances;
            for (var i = 0; products != null && i < products.Count; i++)
            {
                var f = products[i];
                if (f == null)
                {
                    sb.Append($"prod{i} gone; ");
                    continue;
                }
                var rb = f.GetComponent<Rigidbody>();
                sb.Append($"prod{i} pos {f.transform.position} parent {f.transform.parent?.name} v {(rb != null ? rb.velocity.magnitude : -1):0.000} kin {rb?.isKinematic} sleep {rb?.IsSleeping()}; ");
            }
            return sb.ToString();
        }

        /// <summary>"-Suite probe-views": the camera points of the game's stations (and ours), relative to each station.</summary>
        public static void Views(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var id in new[] { "packagingstation", "packagingstationmk2", "mixingstation", "mixingstationmk2", "chemistrystation", "laboven", "brickpress", "cauldron", "dryingrack",
                         Ids.CuringTable, Ids.Refinery, Ids.PillPress })
            {
                var built = Registry.GetItem(id)?.TryCast<BuildableItemDefinition>()?.BuiltItem;
                if (built == null)
                {
                    sb.AppendLine($"===== {id}: no built item");
                    continue;
                }
                var root = built.transform;
                var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                var lo = Vector3.one * 1e9f;
                var hi = -lo;
                foreach (var r in renderers)
                {
                    var b = r.bounds;
                    lo = Vector3.Min(lo, root.InverseTransformPoint(b.min));
                    hi = Vector3.Max(hi, root.InverseTransformPoint(b.max));
                }
                sb.AppendLine($"===== {id}: {built.name} bounds {lo} - {hi}");
                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.ToLowerInvariant().Contains("camera")))
                {
                    var p = root.InverseTransformPoint(t.position);
                    var f = root.InverseTransformDirection(t.forward);
                    var pitch = Mathf.Asin(-f.y) * Mathf.Rad2Deg;
                    // where its view ray meets the bench top (the highest renderer point under 1.2 m, roughly)
                    var y = Mathf.Min(hi.y, 1.0f);
                    var k = f.y < -0.01f ? (p.y - y) / -f.y : 0f;
                    var hit = p + f * k;
                    sb.AppendLine($"  {t.name}: pos {p} fwd {f} pitch {pitch:0.0} -> meets y {y:0.00} at {hit} (distance {k:0.00})");
                }
            }
            ctx.WriteFile("probe_views.txt", sb.ToString());
        }

        private static void Dump(StringBuilder sb, Transform t, int level)
        {
            if (level > 6)
                return;
            var parts = new List<string>();
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null)
                    continue;
                var type = c.GetIl2CppType().Name;
                if (type == "Transform")
                    continue;
                var box = c.TryCast<BoxCollider>();
                var sphere = c.TryCast<SphereCollider>();
                var capsule = c.TryCast<CapsuleCollider>();
                var mesh = c.TryCast<MeshCollider>();
                var rb = c.TryCast<Rigidbody>();
                if (box != null) type += $"(en {box.enabled} trig {box.isTrigger} c {box.center} s {box.size})";
                else if (sphere != null) type += $"(en {sphere.enabled} trig {sphere.isTrigger} r {sphere.radius})";
                else if (capsule != null) type += $"(en {capsule.enabled} r {capsule.radius} h {capsule.height})";
                else if (mesh != null) type += $"(en {mesh.enabled} convex {mesh.convex} mesh {mesh.sharedMesh?.name} {mesh.sharedMesh?.bounds.size})";
                else if (rb != null) type += $"(mass {rb.mass} drag {rb.drag}/{rb.angularDrag} cd {rb.collisionDetectionMode} interp {rb.interpolation} kin {rb.isKinematic} grav {rb.useGravity} maxDepen {rb.maxDepenetrationVelocity})";
                parts.Add(type);
            }
            sb.AppendLine($"{new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} layer {LayerMask.LayerToName(t.gameObject.layer)} [{string.Join(", ", parts)}] pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}");
            for (var i = 0; i < t.childCount; i++)
                Dump(sb, t.GetChild(i), level + 1);
        }
    }
}
