using System.Collections;
using System.Linq;
using HarmonyLib;
using MelonLoader;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppScheduleOne.UI.Relations;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// A "Sunset Shores" tab in the phone's Contacts app, next to the game's six region tabs. Added before the app's
    /// Start so the game wires its button and S1API places the residents' circles in its container (S1API looks the
    /// container up by region). The seven tabs share the bar's width.
    /// </summary>
    [HarmonyPatch(typeof(ContactsApp), "Start")]
    internal static class ContactsTab
    {
        private const float BarMargin = 20f;

        [HarmonyPrefix]
        private static void Prefix(ContactsApp __instance)
        {
            try
            {
                Add(__instance);
            }
            catch (System.Exception e)
            {
                Core.Log?.Error($"Contacts tab for Sunset Shores failed: {e}");
            }
        }

        [HarmonyPostfix]
        private static void Postfix(ContactsApp __instance)
        {
            // In case the game wires its buttons in the editor rather than in Start: make sure ours selects the region.
            var ui = __instance.RegionUIs?.FirstOrDefault(r => r.Region == RegionRegistration.RegionId);
            if (ui?.Button != null && ui.Button.onClick.GetPersistentEventCount() == 0)
                ui.Button.onClick.AddListener((UnityEngine.Events.UnityAction)(() => __instance.SetSelectedRegion(RegionRegistration.RegionId, true)));
            MelonCoroutines.Start(LayOutWhenReady(__instance));
        }

        private static ContactsApp.RegionUI Ours(ContactsApp app) => app?.RegionUIs?.FirstOrDefault(r => r.Region == RegionRegistration.RegionId);

        /// <summary>S1API adds the residents' circles (and lines) a while after the app starts: lay them out once they are all there.</summary>
        private static IEnumerator LayOutWhenReady(ContactsApp app)
        {
            for (var i = 0; i < 600; i++)
            {
                var ui = Ours(app);
                if (ui == null)
                    yield break;
                var count = ui.Container != null ? ui.Container.GetComponentsInChildren<RelationCircle>(true).Count(c => c.NPCId != null && ContactsLayout.Grid.ContainsKey(c.NPCId)) : 0;
                if (count >= ContactsLayout.Grid.Count)
                    break;
                yield return new WaitForSeconds(0.5f);
            }
            yield return null;
            yield return null;
            try
            {
                LayOut(app);
            }
            catch (System.Exception e)
            {
                Core.Log?.Error($"Contacts tab layout for Sunset Shores failed: {e}");
            }
        }

        /// <summary>
        /// Puts the residents' circles on their grid (<see cref="ContactsLayout"/>), redraws the connection lines
        /// between them the way the game draws its own, and gives the tab its list of NPCs, from which the game works
        /// out the region's extent and what to select when the tab opens.
        /// </summary>
        public static int LayOut(ContactsApp app)
        {
            var ui = Ours(app);
            if (ui?.Container == null)
                return 0;
            var circles = ui.Container.GetComponentsInChildren<RelationCircle>(true).Where(c => c.NPCId != null && ContactsLayout.Grid.ContainsKey(c.NPCId)).ToList();
            foreach (var c in circles)
                c.Rect.anchoredPosition = ContactsLayout.PositionOf(c.NPCId);

            var lines = ui.ConnectionsContainer;
            if (lines != null && app.ConnectionPrefab != null)
            {
                for (var i = lines.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(lines.GetChild(i).gameObject);
                var byId = circles.GroupBy(c => c.NPCId).ToDictionary(g => g.Key, g => g.First());
                foreach (var (a, b) in ContactsLayout.Edges)
                {
                    if (!byId.TryGetValue(a, out var from) || !byId.TryGetValue(b, out var to))
                        continue;
                    var go = Object.Instantiate(app.ConnectionPrefab, lines);
                    go.name = $"{a} -> {b}";
                    var rt = go.GetComponent<RectTransform>();
                    var pa = from.Rect.anchoredPosition;
                    var pb = to.Rect.anchoredPosition;
                    var d = pb - pa;
                    rt.anchoredPosition = (pa + pb) / 2f;
                    rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
                    rt.sizeDelta = new Vector2(rt.sizeDelta.x, d.magnitude);
                    var toRect = to.Rect;
                    var fromRect = from.Rect;
                    rt.Find("StartButton")?.GetComponent<Button>()?.onClick.AddListener((UnityEngine.Events.UnityAction)(() => app.ZoomToRect(toRect)));
                    rt.Find("EndButton")?.GetComponent<Button>()?.onClick.AddListener((UnityEngine.Events.UnityAction)(() => app.ZoomToRect(fromRect)));
                }
            }

            var npcs = new Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.NPCs.NPC>();
            foreach (var c in circles)
                if (c.AssignedNPC != null)
                    npcs.Add(c.AssignedNPC);
            ui.npcs = npcs;
            // ...and finds circles in its own list (S1API's circles were never in it): opening the tab looked the
            // first resident's circle up there, got nothing and threw, leaving the scrolling and the selection ring
            // where the last tab left them
            var known = app.RelationCircles;
            if (known != null)
                foreach (var c in circles)
                    if (!known.Contains(c))
                        known.Add(c);
            Core.Log?.Msg($"Contacts app: Sunset Shores laid out ({circles.Count} residents, {ContactsLayout.Edges.Length} connections).");
            return circles.Count;
        }

        /// <summary>
        /// Opening the Sunset Shores tab: the game's region switch throws part-way for a region it does not know (after
        /// selecting the first resident and moving the view, before it turns scrolling back on), and writes the
        /// region by its number ("Cartel influence in 6"). This finishes the switch for our tab: scrolling on, the
        /// region named, the error kept out of the log after the first time.
        /// </summary>
        [HarmonyPatch(typeof(ContactsApp), nameof(ContactsApp.SetSelectedRegion))]
        internal static class SelectRegion
        {
            private static bool _logged;

            [HarmonyFinalizer]
            private static System.Exception Finalizer(ContactsApp __instance, Il2CppScheduleOne.Map.EMapRegion region, System.Exception __exception)
            {
                if (region != RegionRegistration.RegionId)
                    return __exception;
                try
                {
                    var scroll = __instance.ScrollRect;
                    if (scroll != null)
                    {
                        scroll.enabled = true;
                        scroll.horizontal = true;
                        scroll.vertical = true;
                    }
                    var number = " " + (int)RegionRegistration.RegionId;
                    foreach (var text in new[] { __instance.InfluenceText, __instance.RegionLocked_CartelInfluence_Text })
                        if (text != null && text.text != null && text.text.Contains(number))
                            text.text = text.text.Replace(number, " " + RegionRegistration.RegionName);
                }
                catch (System.Exception e)
                {
                    Core.Log?.Warning($"Contacts tab: finishing the Sunset Shores switch failed: {e.Message}");
                }
                if (__exception != null && !_logged)
                {
                    _logged = true;
                    Core.Log?.Msg($"Contacts tab: the game's region switch stopped part-way for Sunset Shores ({__exception.GetType().Name}); finished it.");
                }
                return null;
            }
        }

        public static void Add(ContactsApp app)
        {
            var uis = app.RegionUIs;
            if (uis == null || uis.Any(r => r.Region == RegionRegistration.RegionId))
                return;
            var template = uis.LastOrDefault(r => r.Button != null && r.Container != null);
            if (template == null)
                return;

            // Button: a copy of the last tab, renamed, with a fresh click event
            var button = Object.Instantiate(template.Button.gameObject, template.Button.transform.parent);
            button.name = RegionRegistration.RegionName;
            var label = button.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Name");
            if (label != null)
            {
                label.text = RegionRegistration.RegionName;
                label.fontSize = 16;
            }
            var b = button.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();

            // Container for the residents' circles and their connection lines, emptied of the template's
            var container = Object.Instantiate(template.Container.gameObject, template.Container.parent);
            container.name = RegionRegistration.RegionName;
            foreach (var circle in container.GetComponentsInChildren<RelationCircle>(true).ToArray())
                Object.DestroyImmediate(circle.gameObject);
            RectTransform connections = null;
            if (template.ConnectionsContainer != null)
            {
                var c = Object.Instantiate(template.ConnectionsContainer.gameObject, template.ConnectionsContainer.parent);
                c.name = RegionRegistration.RegionName;
                for (var i = c.transform.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(c.transform.GetChild(i).gameObject);
                connections = c.GetComponent<RectTransform>();
            }
            container.SetActive(false);
            connections?.gameObject.SetActive(false);

            var ui = new ContactsApp.RegionUI
            {
                Region = RegionRegistration.RegionId,
                Button = b,
                Container = container.GetComponent<RectTransform>(),
                ConnectionsContainer = connections,
            };
            var extended = new Il2CppReferenceArray<ContactsApp.RegionUI>(uis.Length + 1);
            for (var i = 0; i < uis.Length; i++)
                extended[i] = uis[i];
            extended[uis.Length] = ui;
            app.RegionUIs = extended;

            Reflow(extended);
            Core.Log?.Msg("Contacts app: Sunset Shores tab added.");
        }

        /// <summary>Spaces the region tabs evenly across the bar.</summary>
        private static void Reflow(Il2CppReferenceArray<ContactsApp.RegionUI> uis)
        {
            var bar = uis[0].Button.transform.parent.GetComponent<RectTransform>();
            if (bar == null)
                return;
            var count = uis.Length;
            var width = (bar.rect.width - 2f * BarMargin) / count;
            for (var i = 0; i < count; i++)
            {
                var rt = uis[i].Button.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
                rt.anchoredPosition = new Vector2(BarMargin + width * (i + 0.5f), rt.anchoredPosition.y);
            }
        }
    }
}
