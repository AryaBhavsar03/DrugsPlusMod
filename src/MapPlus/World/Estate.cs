using System.Collections.Generic;
using System.Linq;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// The Shore Drive Estate on the north tip: a traditional shingle-style beach house, bigger than the game's
    /// Modern Mansion (46 x 19 m and 16 m to the ridge, against 35 x 26 m and 12 m). A three-storey centre with a
    /// cross gable over the front door, two two-storey wings, a turret, a veranda with a balcony on top, a raised deck
    /// with a pool over the dunes behind, and a motor court with six parking spaces in front. Built in the game's own
    /// house siding and shingles.
    ///
    /// Inside it is a finished house, empty, ready to become a property the player can buy: wooden floors on every
    /// storey, plastered walls and ceilings, doorways between all the rooms, a staircase from the hall to the first
    /// floor, another to the top floor, and one up into the turret room. Every window opens onto a room or the sky.
    /// </summary>
    internal static class Estate
    {
        public static GameObject Root { get; private set; }
        public static readonly List<Transform> ParkingSpots = new();

        /// <summary>The ground kept level round the house, its veranda and front steps (world).</summary>
        public static Rect Pad => Rect.MinMaxRect(Town.Estate.xMin - 0.5f, Town.Estate.yMin - 6.5f, Town.Estate.xMax + 0.5f, Town.Estate.yMin + 17.5f);

        private static Vector3 Origin => new(Town.Estate.xMin, Layout.GroundY, Town.Estate.yMin);

        // Floor levels: the ground floor stands on a stone plinth; storeys are 3.3 m
        private const float B = 0.6f, Storey = 3.3f, L1 = B + Storey, L2 = B + 2f * Storey, CentreTop = B + 3f * Storey, TurretTop = B + 10.6f;
        private const float Slab = 0.25f, Wall = 0.35f;

        public static void Build(Transform parent, MelonLogger.Instance log)
        {
            ParkingSpots.Clear();
            Root = new GameObject(Town.EstateName);
            Root.transform.SetParent(parent, false);
            var house = BuildHouse();
            house.transform.SetParent(Root.transform, true);
            BuildCourt();
            log.Msg($"{Town.EstateName} built ({ParkingSpots.Count} parking spaces).");
        }

        public static void Reset()
        {
            Root = null;
            ParkingSpots.Clear();
        }

        // ------------------------------------------------------------------------------------------ the house

        private sealed class Kit
        {
            public MeshBuilder Mb;
            public Walls.Style Lining, Partition;
            public Material Trim, Floor, Ceiling;
        }

        private static GameObject BuildHouse()
        {
            var mb = new MeshBuilder { UvMetres = 2.4f };
            var siding = Materials.Tinted(Materials.Siding, new Color(0.86f, 0.89f, 0.92f));
            var wingSiding = Materials.Tinted(Materials.Siding, new Color(0.8f, 0.85f, 0.9f));
            var roof = Materials.Tinted(Materials.Shingles, new Color(0.36f, 0.39f, 0.44f));
            var trim = Materials.White;
            var stone = Materials.Get("concrete_browngrey light", new Color(0.57f, 0.53f, 0.49f));
            var shutters = Materials.Flat("estate shutters", new Color(0.2f, 0.29f, 0.36f));
            var door = Materials.Flat("estate door", new Color(0.24f, 0.17f, 0.12f), 0.35f);
            var plaster = Materials.Flat("estate plaster", new Color(0.92f, 0.9f, 0.85f));
            var dark = Materials.Flat("estate dark interior", new Color(0.07f, 0.08f, 0.09f));
            var style = new Walls.Style { Wall = siding, Frame = trim, Glass = Materials.Glass, Shutters = shutters, ShuttersOnWindows = true, Thickness = Wall };
            var wing = new Walls.Style { Wall = wingSiding, Frame = trim, Glass = Materials.Glass, Shutters = shutters, ShuttersOnWindows = true, Thickness = Wall };
            var k = new Kit
            {
                Mb = mb,
                Lining = new Walls.Style { Wall = plaster, Thickness = 0.05f },
                Partition = new Walls.Style { Wall = plaster, Thickness = 0.14f },
                Trim = trim,
                Floor = Materials.Deck,
                Ceiling = Materials.Flat("estate ceiling", new Color(0.95f, 0.95f, 0.93f)),
            };

            Walls.Opening Win(float at, float floor, float w = 1.2f, float h = 1.8f) => new(at - w / 2f, at + w / 2f, floor + 1f, floor + 1f + h, Walls.Kind.Window);
            Walls.Opening Glass(float at, float w) => new(at - w / 2f, at + w / 2f, B + 0.1f, B + 2.7f, Walls.Kind.Shopfront);
            Walls.Opening Doorway(float at, float floor, float w = 1.2f) => new(at - w / 2f, at + w / 2f, floor, floor + 2.4f, Walls.Kind.Door);

            // Plinths (the ground floor's base, stone all round)
            mb.Block(new Vector3(-0.2f, -0.6f, 0.8f), new Vector3(12.2f, B, 16.2f), stone);
            mb.Block(new Vector3(11.8f, -0.6f, -2.2f), new Vector3(34.2f, B, 17.2f), stone);
            mb.Block(new Vector3(33.8f, -0.6f, 0.8f), new Vector3(46.2f, B, 17.2f), stone);

            // ---- outside walls (each lined with plaster inside, its openings left open)
            // Centre block: three storeys
            Outer(k, new Vector2(12f, 0f), new Vector2(18f, 0f), B, CentreTop, style, Vector2.down, Win(3f, B), Win(3f, L1), Win(3f, L2));
            Outer(k, new Vector2(28f, 0f), new Vector2(34f, 0f), B, CentreTop, style, Vector2.down, Win(3f, B), Win(3f, L1), Win(3f, L2));
            Outer(k, new Vector2(12f, 17f), new Vector2(34f, 17f), B, CentreTop, style, Vector2.up,
                Glass(4f, 3f), Doorway(11f, B, 2.4f), Glass(18f, 3f),
                Win(4f, L1), Win(8.5f, L1), Win(13.5f, L1), Win(18f, L1),
                Win(6f, L2), Win(11f, L2), Win(16f, L2));
            // above the wings' ceilings (their attics and roofs lie against these)
            Outer(k, new Vector2(12f, 0f), new Vector2(12f, 17f), L2, CentreTop, style, Vector2.left, Win(8.5f, L2));
            Outer(k, new Vector2(34f, 0f), new Vector2(34f, 17f), L2, CentreTop, style, Vector2.right, Win(8.5f, L2));
            // short returns where the wings stand back from the centre's front and back
            Outer(k, new Vector2(12f, 0f), new Vector2(12f, 1f), B, L2, style, Vector2.left);
            Outer(k, new Vector2(12f, 16f), new Vector2(12f, 17f), B, L2, style, Vector2.left);
            Outer(k, new Vector2(34f, 0f), new Vector2(34f, 2f), B, L2, style, Vector2.right);
            mb.Gable(new Vector3(23f, CentreTop, 8.5f), 17f, 22f, 5.6f, 90f, roof, siding);

            // The cross gable over the front door, standing 2 m forward, open to the hall on every floor
            Outer(k, new Vector2(18f, -2f), new Vector2(28f, -2f), B, CentreTop, style, Vector2.down,
                new Walls.Opening(4f, 6f, B, B + 2.7f, Walls.Kind.Door), Win(1.8f, B), Win(8.2f, B),
                Win(2.2f, L1), Win(5f, L1, 1.6f, 2f), Win(7.8f, L1), Win(5f, L2, 2.2f, 1.8f));
            Outer(k, new Vector2(18f, -2f), new Vector2(18f, 0f), B, CentreTop, style, Vector2.left);
            Outer(k, new Vector2(28f, -2f), new Vector2(28f, 0f), B, CentreTop, style, Vector2.right);
            mb.Gable(new Vector3(23f, CentreTop, 3f), 10f, 10f, 4.6f, 0f, roof, siding);
            // the front door: two leaves standing open into the hall, a transom above
            mb.Block(new Vector3(21.92f, B, -1.85f), new Vector3(22f, B + 2.68f, -0.85f), door, false);
            mb.Block(new Vector3(24f, B, -1.85f), new Vector3(24.08f, B + 2.68f, -0.85f), door, false);
            mb.Block(new Vector3(21.7f, B + 2.7f, -2.2f), new Vector3(24.3f, B + 3.1f, -1.85f), trim);
            // the round window high in the gable: glass over a dark attic
            mb.Box(new Vector3(23f, CentreTop + 2f, -2.12f), new Vector3(1.5f, 1.5f, 0.06f), dark, false);
            mb.Box(new Vector3(23f, CentreTop + 2f, -2.2f), new Vector3(1.4f, 1.4f, 0.04f), Materials.Glass, false);
            WindowFrame(mb, new Vector3(23f, CentreTop + 2f, -2.27f), 1.4f, 1.4f, trim);
            // French doors to the deck behind, standing open
            foreach (var (hinge, dir) in new[] { (21.8f, 1f), (24.2f, -1f) })
            {
                mb.Block(new Vector3(hinge - (dir < 0f ? 0.08f : 0f), B, 17.2f), new Vector3(hinge + (dir > 0f ? 0.08f : 0f), B + 2.4f, 18.3f), trim, false);
                mb.Box(new Vector3(hinge + dir * 0.04f, B + 1.25f, 17.75f), new Vector3(0.03f, 2f, 0.9f), Materials.Glass, false);
            }

            // Dormers on the front slope: windows onto a dark loft
            foreach (var x in new[] { 14.6f, 31.4f })
            {
                mb.Block(new Vector3(x - 1.3f, CentreTop + 0.6f, 1.2f), new Vector3(x + 1.3f, CentreTop + 2.6f, 4f), siding);
                mb.Box(new Vector3(x, CentreTop + 1.6f, 1.17f), new Vector3(1.5f, 1.4f, 0.04f), dark, false);
                mb.Box(new Vector3(x, CentreTop + 1.6f, 1.13f), new Vector3(1.4f, 1.3f, 0.04f), Materials.Glass, false);
                WindowFrame(mb, new Vector3(x, CentreTop + 1.6f, 1.08f), 1.4f, 1.3f, trim);
                mb.Gable(new Vector3(x, CentreTop + 2.6f, 2.6f), 3f, 3f, 1.2f, 0f, roof, siding, 0.25f);
            }

            // West wing: two storeys, its gable to the front
            Outer(k, new Vector2(0f, 1f), new Vector2(12f, 1f), B, L2, wing, Vector2.down,
                Win(3f, B), Win(6f, B), Win(9f, B), Win(3.5f, L1), Win(8.5f, L1));
            Outer(k, new Vector2(0f, 1f), new Vector2(0f, 16f), B, L2, wing, Vector2.left,
                Win(4f, B), Win(11f, B), Win(4f, L1), Win(11f, L1));
            Outer(k, new Vector2(0f, 16f), new Vector2(12f, 16f), B, L2, wing, Vector2.up,
                Glass(6f, 5f), Win(3f, L1), Win(9f, L1));
            mb.Gable(new Vector3(6f, L2, 8.5f), 12f, 15f, 4.4f, 0f, roof, wingSiding, 0.2f);

            // East wing, set back two metres; the turret stands on its front corner and runs a storey higher
            Outer(k, new Vector2(34f, 2f), new Vector2(40f, 2f), B, L2, wing, Vector2.down, Win(2f, B), Win(5f, B), Win(2.5f, L1));
            Outer(k, new Vector2(46f, 7f), new Vector2(46f, 17f), B, L2, wing, Vector2.right,
                Win(3f, B), Win(7f, B), Win(3f, L1), Win(7f, L1));
            Outer(k, new Vector2(34f, 17f), new Vector2(46f, 17f), B, L2, wing, Vector2.up,
                Glass(6f, 6f), Win(3f, L1), Win(9f, L1));
            mb.Gable(new Vector3(40f, L2, 12.15f), 12f, 9.6f, 4f, 0f, roof, wingSiding, 0.3f);
            Shed(mb, 34f, 40f, 2f, 7.35f, L2, L2 + 2f, roof, wingSiding);
            // turret: on the ground and first floors it is a bay of the wing; above, a room of its own
            Outer(k, new Vector2(40f, 1f), new Vector2(46f, 1f), B, TurretTop, style, Vector2.down, Win(3f, B), Win(3f, L1), Win(3f, L2));
            Outer(k, new Vector2(46f, 1f), new Vector2(46f, 7f), B, TurretTop, style, Vector2.right, Win(3f, B), Win(3f, L1), Win(3f, L2));
            Outer(k, new Vector2(40f, 1f), new Vector2(40f, 2f), B, L2, style, Vector2.left);
            Outer(k, new Vector2(40f, 1f), new Vector2(40f, 7f), L2, TurretTop, style, Vector2.left);
            Outer(k, new Vector2(40f, 7f), new Vector2(46f, 7f), L2, TurretTop, style, Vector2.up);
            Pyramid(mb, new Vector3(43f, TurretTop, 4f), 7.2f, 5.2f, roof);
            mb.Block(new Vector3(42.85f, TurretTop + 5f, 3.85f), new Vector3(43.15f, TurretTop + 6.2f, 4.15f), Materials.Metal, false);

            // ---- inside
            // Walls between the wings and the centre, with doorways on both floors
            Inner(k, new Vector2(12f, 1f), new Vector2(12f, 16f), B, L2, Doorway(2f, B), Doorway(12.5f, B), Doorway(2f, L1), Doorway(12.5f, L1));
            Inner(k, new Vector2(34f, 2f), new Vector2(34f, 17f), B, L2, Doorway(2f, B), Doorway(11.5f, B), Doorway(2f, L1), Doorway(11.5f, L1));
            // First floor: two bedrooms along the back of the centre, off the landing
            Inner(k, new Vector2(12f, 12.2f), new Vector2(34f, 12.2f), L1, L2, Doorway(6f, L1), Doorway(17f, L1));
            Inner(k, new Vector2(23.5f, 12.2f), new Vector2(23.5f, 17f), L1, L2);
            // the wings' first floors: two rooms each
            Inner(k, new Vector2(0f, 8.5f), new Vector2(12f, 8.5f), L1, L2, Doorway(9f, L1));
            Inner(k, new Vector2(34f, 9.5f), new Vector2(46f, 9.5f), L1, L2, Doorway(3.5f, L1));

            // Floors and ceilings
            var stair1 = Rect.MinMaxRect(12.3f, 6f, 13.65f, 10.85f);
            var stair2 = Rect.MinMaxRect(32.35f, 6f, 33.7f, 10.85f);
            var stair3 = Rect.MinMaxRect(40.25f, 1.5f, 41.45f, 6.35f);
            foreach (var r in new[] { Rect.MinMaxRect(0f, 1f, 12f, 16f), Rect.MinMaxRect(12f, 0f, 34f, 17f), Rect.MinMaxRect(18f, -2f, 28f, 0f), Rect.MinMaxRect(34f, 2f, 46f, 17f), Rect.MinMaxRect(40f, 1f, 46f, 2f) })
                Floor(k, r, B + 0.02f, false);
            Floor(k, Rect.MinMaxRect(0f, 1f, 12f, 16f), L1, true);
            Floor(k, Rect.MinMaxRect(12f, 0f, 34f, 17f), L1, true, stair1);
            Floor(k, Rect.MinMaxRect(18f, -2f, 28f, 0f), L1, true);
            Floor(k, Rect.MinMaxRect(34f, 2f, 46f, 17f), L1, true);
            Floor(k, Rect.MinMaxRect(40f, 1f, 46f, 2f), L1, true);
            Floor(k, Rect.MinMaxRect(12f, 0f, 34f, 17f), L2, true, stair2);
            Floor(k, Rect.MinMaxRect(18f, -2f, 28f, 0f), L2, true);
            Floor(k, Rect.MinMaxRect(40f, 1f, 46f, 7f), L2, true, stair3); // the turret room
            Ceiling(k, Rect.MinMaxRect(0f, 1f, 12f, 16f), L2);
            Ceiling(k, Rect.MinMaxRect(34f, 7f, 46f, 17f), L2);
            Ceiling(k, Rect.MinMaxRect(34f, 2f, 40f, 7f), L2);
            Ceiling(k, Rect.MinMaxRect(12f, 0f, 34f, 17f), CentreTop);
            Ceiling(k, Rect.MinMaxRect(18f, -2f, 28f, 0f), CentreTop);
            Ceiling(k, Rect.MinMaxRect(40f, 1f, 46f, 7f), TurretTop);

            // Stairs: hall to first floor, landing to top floor, the east wing up into the turret room
            Stair(k, stair1, B + 0.02f, L1);
            Stair(k, stair2, L1, L2);
            Stair(k, stair3, L1, L2);
            // railings round the stairwells above
            Railing(mb, new Vector3(stair1.xMax, L1, stair1.yMin), new Vector3(stair1.xMax, L1, stair1.yMax), trim);
            Railing(mb, new Vector3(stair1.xMin, L1, stair1.yMin), new Vector3(stair1.xMax, L1, stair1.yMin), trim);
            Railing(mb, new Vector3(stair2.xMin, L2, stair2.yMin), new Vector3(stair2.xMin, L2, stair2.yMax), trim);
            Railing(mb, new Vector3(stair2.xMin, L2, stair2.yMin), new Vector3(stair2.xMax, L2, stair2.yMin), trim);
            Railing(mb, new Vector3(stair3.xMax, L2, stair3.yMin), new Vector3(stair3.xMax, L2, stair3.yMax), trim);
            Railing(mb, new Vector3(stair3.xMin, L2, stair3.yMin), new Vector3(stair3.xMax, L2, stair3.yMin), trim);
            // ceiling lights (fittings only: the rooms take the daylight through the windows)
            var lamp = Materials.Flat("estate ceiling light", new Color(1f, 0.97f, 0.88f), 0.6f);
            foreach (var (x, z, top) in new[]
                     {
                         (17.5f, 8.5f, L1), (28.5f, 8.5f, L1), (6f, 8.5f, L1), (40f, 10f, L1), (23f, -1f, L1),
                         (23f, 5.5f, L2), (18.5f, 14.3f, L2), (28.7f, 14.3f, L2), (6f, 4.7f, L2), (6f, 12.3f, L2), (37f, 5.5f, L2), (40f, 13.3f, L2),
                         (17.5f, 8.5f, CentreTop), (28.5f, 8.5f, CentreTop), (43.5f, 4f, TurretTop),
                     })
                mb.Cylinder(new Vector3(x, top - Slab - 0.08f, z), new Vector3(x, top - Slab, z), 0.32f, 0.26f, 12, lamp, true, false);

            // ---- outside again: veranda, chimneys, deck and pool
            // Veranda across the front (deck, columns, a balcony on its roof), meeting each front wall
            foreach (var (x0, x1, back) in new[] { (6f, 12f, 1f), (12f, 18f, 0f), (18f, 28f, -2f), (28f, 34f, 0f), (34f, 40f, 2f) })
            {
                mb.Block(new Vector3(x0, B - 0.1f, -4.5f), new Vector3(x1, B + 0.05f, back - Wall / 2f), Materials.Deck);
                // its stone base, down into the ground like the house's plinth, a little in from the deck's edges
                mb.Block(new Vector3(x0 == 6f ? 6.08f : x0, -0.6f, -4.42f), new Vector3(x1 == 40f ? 39.92f : x1, B - 0.1f, back - Wall / 2f), stone);
                mb.Block(new Vector3(x0 == 6f ? 5.8f : x0, L1, -4.7f), new Vector3(x1 == 40f ? 40.2f : x1, L1 + 0.3f, back - Wall / 2f), trim);
            }
            for (var x = 6.4f; x <= 39.7f; x += 3.7f)
                mb.Cylinder(new Vector3(x, B, -4.2f), new Vector3(x, L1, -4.2f), 0.17f, 0.15f, 10, trim);
            Railing(mb, new Vector3(5.9f, L1 + 0.3f, -4.6f), new Vector3(40.1f, L1 + 0.3f, -4.6f), trim);
            Railing(mb, new Vector3(6f, B + 0.05f, -4.4f), new Vector3(21.2f, B + 0.05f, -4.4f), trim);
            Railing(mb, new Vector3(24.8f, B + 0.05f, -4.4f), new Vector3(40f, B + 0.05f, -4.4f), trim);
            for (var s = 0; s < 4; s++)
                mb.Block(new Vector3(21.2f, 0f, -6.1f + s * 0.4f), new Vector3(24.8f, B - 0.1f - (3 - s) * 0.15f, -4.5f), stone);

            // Chimneys (their breasts stand inside the wings)
            mb.Block(new Vector3(10.6f, B, 9f), new Vector3(11.8f, CentreTop + 6.4f, 10.6f), Materials.Brick);
            mb.Block(new Vector3(44.6f, B, 11f), new Vector3(45.8f, L2 + 5.2f, 12.6f), Materials.Brick);

            // The deck over the dunes behind, on posts, with a pool
            const float deckY = B;
            mb.Block(new Vector3(2f, deckY - 0.25f, 17.2f), new Vector3(44f, deckY, 18.3f), Materials.Deck);
            mb.Block(new Vector3(2f, deckY - 0.25f, 23.3f), new Vector3(44f, deckY, 24.5f), Materials.Deck);
            mb.Block(new Vector3(2f, deckY - 0.25f, 18.3f), new Vector3(15f, deckY, 23.3f), Materials.Deck);
            mb.Block(new Vector3(31f, deckY - 0.25f, 18.3f), new Vector3(44f, deckY, 23.3f), Materials.Deck);
            for (var x = 2.3f; x <= 43.8f; x += 4.15f)
                for (var z = 19f; z <= 24.3f; z += 5f)
                    mb.Block(new Vector3(x - 0.15f, deckY - 6f, z - 0.15f), new Vector3(x + 0.15f, deckY - 0.25f, z + 0.15f), Materials.Deck);
            Railing(mb, new Vector3(2f, deckY, 24.4f), new Vector3(44f, deckY, 24.4f), trim);
            Railing(mb, new Vector3(2.1f, deckY, 17.2f), new Vector3(2.1f, deckY, 24.4f), trim);
            Railing(mb, new Vector3(43.9f, deckY, 17.2f), new Vector3(43.9f, deckY, 24.4f), trim);
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY - 1.4f, 23.3f), Materials.Tile, false);
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY + 0.06f, 18.6f), Materials.Tile);
            mb.Block(new Vector3(15f, deckY - 1.5f, 23f), new Vector3(31f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(15.3f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(30.7f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(15.3f, deckY - 0.22f, 18.6f), new Vector3(30.7f, deckY - 0.18f, 23f), Materials.PoolWater, false);
            for (var s = 0; s < 9; s++)
                mb.Block(new Vector3(36f, deckY - 0.3f - s * 0.38f, 24.5f + s * 0.42f), new Vector3(38f, deckY - s * 0.38f, 24.95f + s * 0.42f), Materials.Deck);

            return mb.Build("House", Root.transform, Origin, 0f);
        }

        /// <summary>An outside wall with its windows and doors, lined inside with plaster (its openings left open).</summary>
        private static void Outer(Kit k, Vector2 a, Vector2 b, float y0, float y1, Walls.Style style, Vector2 outward, params Walls.Opening[] openings)
        {
            Walls.Build(k.Mb, a, b, y0, y1, style, outward, openings);
            var inset = -outward * (style.Thickness / 2f + k.Lining.Thickness / 2f + 0.005f);
            Walls.Build(k.Mb, a + inset, b + inset, y0, y1, k.Lining, -outward, openings.Select(Hole).ToArray());
        }

        /// <summary>A plastered wall between rooms, with doorways (cased in white).</summary>
        private static void Inner(Kit k, Vector2 a, Vector2 b, float y0, float y1, params Walls.Opening[] doorways)
        {
            Walls.Build(k.Mb, a, b, y0, y1, k.Partition, Vector2.zero, doorways);
            var dir = (b - a).normalized;
            var across = new Vector3(-dir.y, 0f, dir.x);
            var along = new Vector3(dir.x, 0f, dir.y);
            var yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg - 90f;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (var d in doorways)
            {
                var mid = new Vector3(a.x, 0f, a.y) + along * ((d.From + d.To) / 2f);
                var w = d.To - d.From;
                foreach (var side in new[] { -1f, 1f })
                {
                    var face = mid + across * (side * (k.Partition.Thickness / 2f + 0.02f));
                    k.Mb.Box(face + Vector3.up * (d.Top + 0.06f), new Vector3(w + 0.24f, 0.12f, 0.04f), k.Trim, false, rot);
                    k.Mb.Box(face + along * (w / 2f + 0.06f) + Vector3.up * ((d.Bottom + d.Top) / 2f), new Vector3(0.12f, d.Top - d.Bottom, 0.04f), k.Trim, false, rot);
                    k.Mb.Box(face - along * (w / 2f + 0.06f) + Vector3.up * ((d.Bottom + d.Top) / 2f), new Vector3(0.12f, d.Top - d.Bottom, 0.04f), k.Trim, false, rot);
                }
            }
        }

        private static Walls.Opening Hole(Walls.Opening o) => new(o.From, o.To, o.Bottom, o.Top, Walls.Kind.Door);

        /// <summary>A floor (wooden boards, walkable) with the ceiling of the room below under it, less any stairwells.</summary>
        private static void Floor(Kit k, Rect r, float top, bool ceilingBelow, params Rect[] holes)
        {
            foreach (var piece in Subtract(r, holes))
            {
                k.Mb.Block(new Vector3(piece.xMin, top - 0.05f, piece.yMin), new Vector3(piece.xMax, top, piece.yMax), k.Floor);
                if (ceilingBelow)
                    k.Mb.Block(new Vector3(piece.xMin, top - Slab, piece.yMin), new Vector3(piece.xMax, top - 0.05f, piece.yMax), k.Ceiling, false);
            }
        }

        /// <summary>A ceiling under a roof (its top side is the attic, never seen).</summary>
        private static void Ceiling(Kit k, Rect r, float top) =>
            k.Mb.Block(new Vector3(r.xMin, top - Slab, r.yMin), new Vector3(r.xMax, top, r.yMax), k.Ceiling, false);

        private static IEnumerable<Rect> Subtract(Rect r, Rect[] holes)
        {
            var pieces = new List<Rect> { r };
            foreach (var h in holes)
            {
                var next = new List<Rect>();
                foreach (var p in pieces)
                {
                    if (!p.Overlaps(h))
                    {
                        next.Add(p);
                        continue;
                    }
                    if (h.yMin > p.yMin) next.Add(Rect.MinMaxRect(p.xMin, p.yMin, p.xMax, h.yMin));
                    if (h.yMax < p.yMax) next.Add(Rect.MinMaxRect(p.xMin, h.yMax, p.xMax, p.yMax));
                    var y0 = Mathf.Max(p.yMin, h.yMin);
                    var y1 = Mathf.Min(p.yMax, h.yMax);
                    if (h.xMin > p.xMin) next.Add(Rect.MinMaxRect(p.xMin, y0, h.xMin, y1));
                    if (h.xMax < p.xMax) next.Add(Rect.MinMaxRect(h.xMax, y0, p.xMax, y1));
                }
                pieces = next;
            }
            return pieces;
        }

        /// <summary>
        /// A straight staircase climbing north (+z) up a stairwell, from <paramref name="from"/> to
        /// <paramref name="to"/>: solid steps, a smooth ramp to walk on, a handrail on the open side.
        /// </summary>
        private static void Stair(Kit k, Rect well, float from, float to)
        {
            var rise = to - from;
            var steps = Mathf.Max(2, Mathf.RoundToInt(rise / 0.19f));
            var run = well.height - 0.05f;
            var tread = run / steps;
            for (var i = 0; i < steps; i++)
            {
                var z0 = well.yMin + i * tread;
                k.Mb.Block(new Vector3(well.xMin + 0.05f, from, z0), new Vector3(well.xMax - 0.05f, from + (i + 1) * rise / steps, z0 + tread), k.Floor, false);
            }
            // the walking surface: a ramp from the foot of the stairs to the floor above
            var length = Mathf.Sqrt(run * run + rise * rise);
            var pitch = -Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            k.Mb.ColliderBox(new Vector3(well.center.x, (from + to) / 2f - 0.05f, well.yMin + run / 2f), new Vector3(well.width - 0.1f, 0.1f, length), Quaternion.Euler(pitch, 0f, 0f));
        }

        /// <summary>A lean-to roof from x0 (low eave) up to x1 (against a taller wall), z0..z1, closed at both ends.</summary>
        private static void Shed(MeshBuilder mb, float x0, float x1, float z0, float z1, float low, float high, Material roof, Material ends)
        {
            const float over = 0.35f;
            var drop = over * (high - low) / (x1 - x0);
            var a = new Vector3(x0 - over, low - drop, z0 - over);
            var b = new Vector3(x1 - 0.18f, high, z0 - over);
            var c = new Vector3(x1 - 0.18f, high, z1);
            var d = new Vector3(x0 - over, low - drop, z1);
            mb.Quad(roof, a, b, c, d, Vector3.up + Vector3.left * 0.3f, true);
            mb.Tri(ends, new Vector3(x0, low, z0), new Vector3(x1 - 0.18f, low, z0), new Vector3(x1 - 0.18f, high, z0), Vector3.back, true);
            mb.Tri(ends, new Vector3(x0, low, z1), new Vector3(x1 - 0.18f, low, z1), new Vector3(x1 - 0.18f, high, z1), Vector3.forward, true);
        }

        /// <summary>A window frame facing -z: sill, head, jambs and a cross of glazing bars.</summary>
        private static void WindowFrame(MeshBuilder mb, Vector3 c, float w, float h, Material m)
        {
            const float f = 0.1f;
            mb.Box(c + Vector3.up * (h / 2f), new Vector3(w + 2f * f, f, 0.08f), m, false);
            mb.Box(c - Vector3.up * (h / 2f), new Vector3(w + 2f * f, f * 1.4f, 0.12f), m, false);
            mb.Box(c + Vector3.right * (w / 2f), new Vector3(f, h, 0.08f), m, false);
            mb.Box(c - Vector3.right * (w / 2f), new Vector3(f, h, 0.08f), m, false);
            mb.Box(c, new Vector3(f * 0.6f, h, 0.06f), m, false);
            mb.Box(c, new Vector3(w, f * 0.6f, 0.06f), m, false);
        }

        /// <summary>A four-sided pyramid roof (base square side, height).</summary>
        private static void Pyramid(MeshBuilder mb, Vector3 baseCenter, float side, float height, Material m)
        {
            var h = side / 2f;
            var top = baseCenter + Vector3.up * height;
            var c = new[] { baseCenter + new Vector3(-h, 0f, -h), baseCenter + new Vector3(h, 0f, -h), baseCenter + new Vector3(h, 0f, h), baseCenter + new Vector3(-h, 0f, h) };
            for (var i = 0; i < 4; i++)
            {
                var a = c[i];
                var b = c[(i + 1) % 4];
                var outward = (a + b) * 0.5f - baseCenter + Vector3.up * 0.5f;
                mb.Tri(m, a, b, top, outward, true);
            }
        }

        /// <summary>A white railing: posts, a top rail and balusters.</summary>
        private static void Railing(MeshBuilder mb, Vector3 from, Vector3 to, Material m)
        {
            var d = to - from;
            var length = d.magnitude;
            var yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            mb.Box((from + to) * 0.5f + Vector3.up * 0.95f, new Vector3(0.09f, 0.08f, length), m, true, rot);
            mb.Box((from + to) * 0.5f + Vector3.up * 0.12f, new Vector3(0.07f, 0.06f, length), m, false, rot);
            var n = Mathf.Max(2, (int)(length / 0.32f));
            for (var i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)n);
                var post = i % 8 == 0 || i == n;
                mb.Box(p + Vector3.up * 0.5f, post ? new Vector3(0.12f, 1f, 0.12f) : new Vector3(0.04f, 0.85f, 0.04f), m, false, rot);
            }
        }

        // ------------------------------------------------------------------------------------------ the court

        /// <summary>
        /// The motor court: paving, six marked parking spaces along the road in front of the veranda, a planted
        /// round, gate piers on the road.
        /// </summary>
        private static void BuildCourt()
        {
            var court = Town.EstateCourt;
            var mb = new MeshBuilder();
            var origin = new Vector3(court.xMin, Layout.GroundY, court.yMin);
            var paving = Materials.Get("tilepath_darker", new Color(0.53f, 0.53f, 0.53f));
            mb.Block(new Vector3(0f, -0.04f, 0f), new Vector3(court.width, 0.03f, court.height), paving, false);
            var line = Materials.Flat("parking line", new Color(0.92f, 0.92f, 0.9f));
            const float spaceW = 2.8f, spaceD = 5f, x0 = 2.4f, z0 = 0.2f;
            for (var i = 0; i <= 6; i++)
                mb.Block(new Vector3(x0 + i * spaceW - 0.05f, 0.03f, z0), new Vector3(x0 + i * spaceW + 0.05f, 0.04f, z0 + spaceD), line, false);
            mb.Block(new Vector3(x0, 0.03f, z0 + spaceD - 0.05f), new Vector3(x0 + 6f * spaceW, 0.04f, z0 + spaceD + 0.05f), line, false);
            for (var i = 0; i < 6; i++)
            {
                var spot = new GameObject($"Parking space {i + 1}").transform;
                spot.SetParent(Root.transform, false);
                spot.SetPositionAndRotation(origin + new Vector3(x0 + (i + 0.5f) * spaceW, 0.05f, z0 + spaceD / 2f), Quaternion.identity);
                ParkingSpots.Add(spot);
            }
            // planted round with a stone rim, east half of the court
            var rim = Materials.Get("concrete_browngrey light", new Color(0.57f, 0.53f, 0.49f));
            mb.Cylinder(new Vector3(33f, 0f, 3.2f), new Vector3(33f, 0.45f, 3.2f), 2.6f, 2.6f, 20, rim);
            mb.Cylinder(new Vector3(33f, 0.45f, 3.2f), new Vector3(33f, 0.5f, 3.2f), 2.3f, 2.3f, 20, Materials.Flat("planting soil", new Color(0.3f, 0.25f, 0.2f)), true, true);
            // gate piers either side of the court's opening on Shore Drive
            foreach (var x in new[] { 0.4f, court.width - 0.4f })
            {
                mb.Block(new Vector3(x - 0.45f, 0f, -0.2f), new Vector3(x + 0.45f, 2.2f, 0.7f), rim);
                mb.Block(new Vector3(x - 0.55f, 2.2f, -0.3f), new Vector3(x + 0.55f, 2.4f, 0.8f), Materials.White);
            }
            mb.Build("Motor court", Root.transform, origin, 0f);
        }
    }
}
