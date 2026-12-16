using System;
using System.Collections;
using System.Linq;
using System.Text;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.PlayerTasks;
using Il2CppScheduleOne.StationFramework;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-pour": how the game pours acid and gasoline at its stations (the items' StationItem prefabs with
    /// a PourableModule), tried in front of the camera; plus native icons to style Base Powder and Percocet after, and
    /// the coca and Poppy Seed vials held side by side. Writes probe_pour.txt and screenshots.
    /// </summary>
    internal static class PourProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var id in new[] { "cocainebase", "cocaine", "meth", "liquidmeth", "highqualitypseudo", "pseudo", "addy", "paracetamol", "flumedicine", "acid", "gasoline", "baggie", "jar" })
            {
                var item = Registry.GetItem(id);
                if (item?.Icon != null)
                    ctx.SaveSprite(item.Icon, "p_icon_" + id);
                sb.AppendLine($"icon {id}: {(item == null ? "no item" : item.Icon == null ? "no icon" : $"{item.Icon.name} rect {item.Icon.textureRect}")}");
            }

            foreach (var id in new[] { "acid", "gasoline" })
            {
                var definition = Registry.GetItem(id)?.TryCast<StorableItemDefinition>();
                var prefab = definition?.StationItem;
                sb.AppendLine($"===== {id}: station item {prefab?.name}");
                if (prefab == null)
                    continue;
                Dump(sb, prefab.transform, 0);
                var module = prefab.GetComponentInChildren<PourableModule>(true);
                if (module != null)
                {
                    sb.AppendLine($"  pourable: type '{module.LiquidType}', rate {module.PourRate}, angle {module.AngleFromUpToPour}, onlyOverFillable {module.OnlyEmptyOverFillable}, " +
                                  $"capacity {module.LiquidCapacity_L} L, default {module.DefaultLiquid_L} L, colour {module.LiquidColor}, particle colour {module.PourParticlesColor}, " +
                                  $"particles {module.PourParticles?.Length}, pour point {module.PourPoint?.name} {module.PourPoint?.localPosition}, container {module.LiquidContainer?.name}");
                }
                var limit = prefab.GetComponentInChildren<PourableAngleLimit>(true);
                if (limit != null)
                    sb.AppendLine($"  angle limit: max fill {limit.AngleAtMaxFill}, min fill {limit.AngleAtMinFill}, pour max {limit.PourAngleMaxFill}, pour min {limit.PourAngleMinFill}");

                // Try it: a copy in front of the camera, physics and dragging off, module active, tipped over.
                var main = Camera.main;
                if (main == null)
                    continue;
                var copy = Object.Instantiate(prefab.gameObject);
                copy.transform.position = main.transform.position + main.transform.forward * 0.7f - main.transform.up * 0.15f;
                copy.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(main.transform.forward, Vector3.up), Vector3.up);
                foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true))
                    rb.isKinematic = true;
                foreach (var d in copy.GetComponentsInChildren<Draggable>(true))
                    d.enabled = false;
                foreach (var c in copy.GetComponentsInChildren<DraggableConstraint>(true))
                    c.enabled = false;
                var station = copy.GetComponent<StationItem>();
                var live = copy.GetComponentInChildren<PourableModule>(true);
                try
                {
                    station?.Initialize(definition);
                    if (live != null && station != null)
                        live.ActivateModule(station);
                }
                catch (Exception e)
                {
                    sb.AppendLine("  activate: " + e.Message);
                }
                yield return new WaitForSeconds(0.5f);
                sb.AppendLine($"  active {live?.IsModuleActive}, level {live?.LiquidLevel:0.000} ({live?.NormalizedLiquidLevel:0.00})");
                yield return ctx.Screenshot($"50_{id}_upright");

                var axis = main.transform.right;
                var start = copy.transform.rotation;
                for (var t = 0f; t < 3.5f; t += Time.deltaTime)
                {
                    var angle = Mathf.Min(1f, t / 1.2f) * 115f;
                    copy.transform.rotation = Quaternion.AngleAxis(angle, -axis) * start;
                    if (Mathf.Abs(t - 1.0f) < Time.deltaTime || Mathf.Abs(t - 2.0f) < Time.deltaTime || Mathf.Abs(t - 3.0f) < Time.deltaTime)
                    {
                        var particles = live?.PourParticles?.Where(p => p != null).Select(p => $"{p.name}:{(p.isPlaying ? "on" : "off")}/{p.particleCount}");
                        sb.AppendLine($"  t {t:0.0}s angle {angle:0}: pouring {live?.IsPouring}, level {live?.LiquidLevel:0.000}, rate {live?.NormalizedPourRate:0.00}, particles [{string.Join(", ", particles ?? Enumerable.Empty<string>())}]");
                    }
                    if (Mathf.Abs(t - 2.0f) < Time.deltaTime)
                        yield return ctx.Screenshot($"51_{id}_pouring");
                    yield return null;
                }
                Object.Destroy(copy);
                yield return new WaitForSeconds(0.3f);
            }

            // The coca and Poppy Seed vials in hand, for comparing their size.
            var inventory = PlayerInventory.Instance;
            foreach (var id in new[] { "cocaseed", Ids.PoppySeed })
            {
                Il2CppScheduleOne.Console.SubmitCommand($"give {id} 1");
                yield return new WaitForSeconds(0.6f);
                var slot = inventory.hotbarSlots.ToArray().FirstOrDefault(s => s?.ItemInstance?.ID == id);
                if (slot == null)
                    continue;
                inventory.Equip(slot);
                yield return new WaitForSeconds(1f);
                yield return ctx.Screenshot("52_held_" + id);
                var held = inventory.Equippable;
                if (held != null)
                {
                    var bounds = held.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds).ToArray();
                    sb.AppendLine($"held {id}: {held.name} scale {held.transform.lossyScale} renderers {bounds.Length} " +
                                  string.Join("; ", held.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => $"{r.name} {r.bounds.size}")));
                }
                slot.Unequip();
                yield return new WaitForSeconds(0.4f);
            }
            ctx.WriteFile("probe_pour.txt", sb.ToString());
        }

        private static void Dump(StringBuilder sb, Transform t, int level)
        {
            if (level > 7)
                return;
            var comps = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform");
            sb.AppendLine($"  {new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}] pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}");
            for (var i = 0; i < t.childCount; i++)
                Dump(sb, t.GetChild(i), level + 1);
        }
    }
}
