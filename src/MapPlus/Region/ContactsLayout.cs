using System.Collections.Generic;
using System.Linq;

namespace MapPlus.Region
{
    /// <summary>
    /// Where the residents sit in the Contacts app's Sunset Shores tab and who knows whom: a tidy grid like the
    /// game's own regions (Downtown's circles stand 200 apart, joined only to their neighbours), so the lines run
    /// straight across and down and never cross. The connections are also the residents' relationships (who can
    /// recommend whom): neighbours on the grid know each other. Couples sit side by side.
    /// </summary>
    internal static class ContactsLayout
    {
        /// <summary>Grid spacing in the app's units (the game's own).</summary>
        public const float Spacing = 200f;

        /// <summary>Each resident's place: column (right) and row (up).</summary>
        public static readonly Dictionary<string, (int Col, int Row)> Grid = new()
        {
            ["mapplus_skyler_vance"] = (0, 2), ["mapplus_brooke_whitmore"] = (1, 2), ["mapplus_chad_whitmore"] = (2, 2), ["mapplus_naomi_sterling"] = (3, 2),
            ["mapplus_harper_kensington"] = (0, 1), ["mapplus_reid_kensington"] = (1, 1), ["mapplus_rory_calloway"] = (2, 1), ["mapplus_dex_holloway"] = (3, 1),
            ["mapplus_vanessa_delgado"] = (0, 0), ["mapplus_rafael_delgado"] = (1, 0), ["mapplus_stanley_feldman"] = (2, 0), ["mapplus_gloria_feldman"] = (3, 0),
            ["mapplus_jade_monroe"] = (1, -1), ["mapplus_tyrell_monroe"] = (2, -1),
        };

        /// <summary>Who knows whom: neighbours on the grid only, across or down.</summary>
        public static readonly (string A, string B)[] Edges =
        {
            ("mapplus_skyler_vance", "mapplus_brooke_whitmore"), ("mapplus_brooke_whitmore", "mapplus_chad_whitmore"), ("mapplus_chad_whitmore", "mapplus_naomi_sterling"),
            ("mapplus_skyler_vance", "mapplus_harper_kensington"), ("mapplus_chad_whitmore", "mapplus_rory_calloway"), ("mapplus_naomi_sterling", "mapplus_dex_holloway"),
            ("mapplus_harper_kensington", "mapplus_reid_kensington"), ("mapplus_reid_kensington", "mapplus_rory_calloway"), ("mapplus_rory_calloway", "mapplus_dex_holloway"),
            ("mapplus_harper_kensington", "mapplus_vanessa_delgado"), ("mapplus_rory_calloway", "mapplus_stanley_feldman"), ("mapplus_dex_holloway", "mapplus_gloria_feldman"),
            ("mapplus_vanessa_delgado", "mapplus_rafael_delgado"), ("mapplus_rafael_delgado", "mapplus_stanley_feldman"), ("mapplus_stanley_feldman", "mapplus_gloria_feldman"),
            ("mapplus_rafael_delgado", "mapplus_jade_monroe"), ("mapplus_stanley_feldman", "mapplus_tyrell_monroe"), ("mapplus_jade_monroe", "mapplus_tyrell_monroe"),
        };

        /// <summary>The ids a resident is connected to.</summary>
        public static string[] ConnectionsOf(string id) =>
            Edges.Where(e => e.A == id || e.B == id).Select(e => e.A == id ? e.B : e.A).ToArray();

        /// <summary>A resident's position in the tab's container (the game's regions start at the origin too).</summary>
        public static UnityEngine.Vector2 PositionOf(string id) =>
            Grid.TryGetValue(id, out var g) ? new UnityEngine.Vector2(g.Col * Spacing, g.Row * Spacing) : UnityEngine.Vector2.zero;
    }
}
