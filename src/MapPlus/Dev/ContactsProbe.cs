using System.Collections;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppScheduleOne.UI.Relations;
using MapPlus.Region;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-contacts": how the Contacts app lays out and scrolls a region (Downtown against Sunset Shores):
    /// containers, circles, connection lines, the scroll rect and selection indicator after selecting each region,
    /// with screenshots of the phone. Writes contacts_layout.txt and contacts_*.png.
    /// </summary>
    internal static class ContactsProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var app = ContactsApp.Instance;
            if (app == null)
            {
                ctx.Check("contacts.app", false, "no ContactsApp");
                yield break;
            }
            // S1API adds the residents' circles a while after the app starts
            for (var i = 0; i < 120 && Ours(app)?.Container?.GetComponentsInChildren<RelationCircle>(true).Length < 14; i++)
                yield return new WaitForSeconds(0.5f);

            var scroll = app.ScrollRect;
            sb.AppendLine($"ScrollRect {(scroll == null ? "none" : $"h {scroll.horizontal} v {scroll.vertical} movement {scroll.movementType} content {scroll.content?.name} viewport {scroll.viewport?.name} {Rt(scroll.viewport)}")}");
            sb.AppendLine($"ContentRect {Rt(app.ContentRect)} CirclesContainer {Rt(app.CirclesContainer)} ConnectionsContainer {Rt(app.ConnectionsContainer)}");
            sb.AppendLine($"SelectionIndicator active {app.SelectionIndicator?.gameObject.activeSelf} {Rt(app.SelectionIndicator)} parent {app.SelectionIndicator?.parent?.name}");
            foreach (var ui in app.RegionUIs)
            {
                var circles = ui.Container != null ? ui.Container.GetComponentsInChildren<RelationCircle>(true) : new RelationCircle[0];
                sb.AppendLine().AppendLine($"RegionUI {ui.Region}: npcs {ui.npcs?.Count} container {Rt(ui.Container)} parent {ui.Container?.parent?.name} connections {Rt(ui.ConnectionsContainer)} lines {ui.ConnectionsContainer?.childCount}");
                foreach (var c in circles)
                    sb.AppendLine($"  circle {c.NPCId} at {c.Rect.anchoredPosition}");
                if (ui.Region == RegionRegistration.RegionId || ui.Region == EMapRegion.Downtown)
                    for (var i = 0; ui.ConnectionsContainer != null && i < ui.ConnectionsContainer.childCount; i++)
                    {
                        var line = ui.ConnectionsContainer.GetChild(i).GetComponent<RectTransform>();
                        sb.AppendLine($"  line '{line.name}' at {line.anchoredPosition} rot {line.localEulerAngles.z:0} size {line.sizeDelta}");
                    }
            }

            // Open the phone on the Contacts app and look at each region
            var phone = Phone.Instance;
            phone?.SetIsOpen(true);
            yield return new WaitForSeconds(1f);
            app.SetOpen(true);
            yield return new WaitForSeconds(1f);
            sb.AppendLine($"RegionDict: {app.RegionDict?.Count} entries");
            if (app.RegionDict != null)
                foreach (var kv in app.RegionDict)
                    sb.AppendLine($"  {kv.Key} -> {(kv.Value == null ? "null" : kv.Value.GetIl2CppType().Name)}");
            foreach (var region in new[] { EMapRegion.Uptown, EMapRegion.Suburbia, EMapRegion.Downtown, RegionRegistration.RegionId })
            {
                try
                {
                    app.SetSelectedRegion(region, true);
                }
                catch (System.Exception e)
                {
                    sb.AppendLine($"SetSelectedRegion({region}) threw: {e.Message}");
                    ctx.Check($"contacts.select.{region}", false, e.Message);
                }
                yield return new WaitForSeconds(2f);
                sb.AppendLine().AppendLine($"After selecting {region}: ContentRect {Rt(app.ContentRect)} normalized {scroll?.normalizedPosition} indicator active {app.SelectionIndicator?.gameObject.activeInHierarchy} at {app.SelectionIndicator?.anchoredPosition}");
                sb.AppendLine($"  tab underline {app.RegionSelectionIndicator?.anchoredPosition}; influence box {app.InfluenceContainer?.gameObject.activeSelf} slider {app.InfluenceSlider?.value:0.00} count '{app.InfluenceCountLabel?.text}' text '{app.InfluenceText?.text}' notch {app.UnlockRegionSliderNotch?.anchoredPosition}");
                sb.AppendLine($"  lower {app.LowerContainer?.gameObject.activeSelf} hscroll {app.HorizontalScrollbarRectTransform?.gameObject.activeSelf} locked {app.RegionLockedContainer?.gameObject.activeSelf} rank {app.RegionLocked_Rank?.gameObject.activeSelf} cartel {app.RegionLocked_CartelInfluence?.gameObject.activeSelf} '{app.RegionLocked_CartelInfluence_Text?.text}' unavailable {app.RegionLocked_Unavailable?.gameObject.activeSelf}");
                sb.AppendLine($"  scroll enabled {scroll?.enabled} h {scroll?.horizontal} v {scroll?.vertical}; detail panel {app.DetailPanel?.gameObject.activeSelf}");
                var ui = app.RegionUIs.FirstOrDefault(r => r.Region == region);
                sb.AppendLine($"  container {Rt(ui?.Container)} active {ui?.Container?.gameObject.activeInHierarchy}");
                yield return ctx.Screenshot("contacts_" + region.ToString().ToLowerInvariant());
                // try dragging: move the content and see whether it stays
                if (scroll != null)
                {
                    var before = app.ContentRect.anchoredPosition;
                    app.ContentRect.anchoredPosition = before + new Vector2(-300f, 200f);
                    yield return new WaitForSeconds(1f);
                    sb.AppendLine($"  moved content by (-300, 200): now {app.ContentRect.anchoredPosition} (was {before})");
                    yield return ctx.Screenshot("contacts_" + region.ToString().ToLowerInvariant() + "_moved");
                }
            }
            // Which step of selecting a resident fails?
            var first = Ours(app)?.Container?.GetComponentsInChildren<RelationCircle>(true).FirstOrDefault(c => c.NPCId == "mapplus_skyler_vance");
            if (first != null)
            {
                foreach (var (name, step) in new (string, System.Action)[]
                         {
                             ("ZoomToRect", () => app.ZoomToRect(first.Rect)),
                             ("DetailPanel.Open", () => app.DetailPanel.Open(first.AssignedNPC)),
                             ("Select", () => app.Select(first)),
                             ("GetRelationCircle", () => sb.AppendLine($"  GetRelationCircle -> {app.GetRelationCircle(first.NPCId)?.name}")),
                         })
                {
                    try
                    {
                        step();
                        sb.AppendLine($"{name}: ok");
                    }
                    catch (System.Exception e)
                    {
                        sb.AppendLine($"{name}: threw {e.GetType().Name}: {e.Message.Split('\n')[0]}");
                    }
                }
                var npc = first.AssignedNPC;
                sb.AppendLine($"Skyler: npc {npc?.name} relation {npc?.RelationData != null} unlocked {npc?.RelationData?.Unlocked} region {npc?.Region} customer {npc?.GetComponent<Il2CppScheduleOne.Economy.Customer>() != null} mugshot {npc?.MugshotSprite != null}");
                var data = Il2CppScheduleOne.Map.Map.Instance?.GetRegionData(RegionRegistration.RegionId);
                sb.AppendLine($"Region data: {data?.Name} starting {data?.StartingNPCs?.Length} [{string.Join(", ", data?.StartingNPCs?.Select(n => n == null ? "null" : n.ID) ?? new string[0])}] sprite {data?.RegionSprite != null} adjacent {data?.AdjacentRegions?.Length}");
            }
            app.SetOpen(false);
            phone?.SetIsOpen(false);
            ctx.WriteFile("contacts_layout.txt", sb.ToString());
        }

        private static ContactsApp.RegionUI Ours(ContactsApp app) => app.RegionUIs?.FirstOrDefault(r => r.Region == RegionRegistration.RegionId);

        private static string Rt(RectTransform rt) => rt == null ? "-" :
            $"[pos {rt.anchoredPosition} size {rt.sizeDelta} rect {rt.rect.size} pivot {rt.pivot} anchors {rt.anchorMin}-{rt.anchorMax}]";
    }
}
