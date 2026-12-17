using System.Linq;
using HarmonyLib;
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
