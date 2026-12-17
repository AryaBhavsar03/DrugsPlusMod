using System.Collections.Generic;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// The Shore Drive Estate on the north tip: a traditional shingle-style beach house, bigger than the game's
    /// Modern Mansion (46 x 19 m and 16 m to the ridge, against 35 x 26 m and 12 m). A three-storey centre with a
    /// cross gable over the front door, two wings, a turret, a veranda with a balcony on top, a raised deck with a
    /// pool over the dunes behind, and a motor court with six parking spaces in front. Built in the game's own house
    /// siding and shingles. It is empty for now: it is meant to become a property the player can buy.
    /// </summary>
    internal static class Estate
    {
        public static GameObject Root { get; private set; }
        public static readonly List<Transform> ParkingSpots = new();

        private static Vector3 Origin => new(Town.Estate.xMin, Layout.GroundY, Town.Estate.yMin);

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
            var style = new Walls.Style { Wall = siding, Frame = trim, Glass = Materials.Glass, Shutters = shutters, ShuttersOnWindows = true, Thickness = 0.35f };
            var wing = new Walls.Style { Wall = wingSiding, Frame = trim, Glass = Materials.Glass, Shutters = shutters, ShuttersOnWindows = true, Thickness = 0.35f };
            const float b = 0.6f; // floor level, on a stone plinth

            Walls.Opening Win(float at, float y, float w = 1.2f, float h = 1.8f) => new(at - w / 2f, at + w / 2f, y, y + h, Walls.Kind.Window);
            Walls.Opening Glass(float at, float y, float w, float h) => new(at - w / 2f, at + w / 2f, y, y + h, Walls.Kind.Shopfront);

            // Plinths
            mb.Block(new Vector3(-0.2f, -0.6f, 0.8f), new Vector3(12.2f, b, 16.2f), stone);
            mb.Block(new Vector3(11.8f, -0.6f, -2.2f), new Vector3(34.2f, b, 17.2f), stone);
            mb.Block(new Vector3(33.8f, -0.6f, 1.8f), new Vector3(46.2f, b, 17.2f), stone);

            // Centre block: three storeys
            const float cTop = b + 9.9f;
            Walls.Build(mb, new Vector2(12f, 0f), new Vector2(18f, 0f), b, cTop, style, Vector2.down,
                Win(3f, b + 1f), Win(3f, b + 4.3f), Win(3f, b + 7.6f));
            Walls.Build(mb, new Vector2(28f, 0f), new Vector2(34f, 0f), b, cTop, style, Vector2.down,
                Win(3f, b + 1f), Win(3f, b + 4.3f), Win(3f, b + 7.6f));
            Walls.Build(mb, new Vector2(12f, 17f), new Vector2(34f, 17f), b, cTop, style, Vector2.up,
                Glass(4f, b + 0.1f, 3f, 2.6f), Glass(11f, b + 0.1f, 4.4f, 2.6f), Glass(18f, b + 0.1f, 3f, 2.6f),
                Win(4f, b + 4.3f), Win(8.5f, b + 4.3f), Win(13.5f, b + 4.3f), Win(18f, b + 4.3f),
                Win(6f, b + 7.6f), Win(11f, b + 7.6f), Win(16f, b + 7.6f));
            Walls.Build(mb, new Vector2(12f, 0f), new Vector2(12f, 17f), b + 6.6f, cTop, style, Vector2.left, Win(8.5f, b + 7.6f));
            Walls.Build(mb, new Vector2(34f, 0f), new Vector2(34f, 17f), b + 6.6f, cTop, style, Vector2.right, Win(8.5f, b + 7.6f));
            mb.Gable(new Vector3(23f, cTop, 8.5f), 17f, 22f, 5.6f, 90f, roof, siding);

            // The cross gable over the front door, standing 2 m forward
            Walls.Build(mb, new Vector2(18f, -2f), new Vector2(28f, -2f), b, cTop, style, Vector2.down,
                new Walls.Opening(4f, 6f, b, b + 2.7f, Walls.Kind.Door), Win(1.8f, b + 1f), Win(8.2f, b + 1f),
                Win(2.2f, b + 4.3f), Win(5f, b + 4.3f, 1.6f, 2f), Win(7.8f, b + 4.3f), Win(5f, b + 7.6f, 2.2f, 1.8f));
            Walls.Build(mb, new Vector2(18f, -2f), new Vector2(18f, 0f), b, cTop, style, Vector2.left);
            Walls.Build(mb, new Vector2(28f, -2f), new Vector2(28f, 0f), b, cTop, style, Vector2.right);
            mb.Gable(new Vector3(23f, cTop, 3f), 10f, 10f, 4.6f, 0f, roof, siding);
            mb.Block(new Vector3(21.9f, b, -2.15f), new Vector3(24.1f, b + 2.7f, -1.9f), door);
            mb.Block(new Vector3(21.7f, b + 2.7f, -2.2f), new Vector3(24.3f, b + 3.1f, -1.85f), trim);
            mb.Box(new Vector3(23f, cTop + 2f, -2.2f), new Vector3(1.4f, 1.4f, 0.1f), Materials.Glass, false);
            WindowFrame(mb, new Vector3(23f, cTop + 2f, -2.27f), 1.4f, 1.4f, trim);

            // Dormers on the front slope
            foreach (var x in new[] { 14.6f, 31.4f })
            {
                mb.Block(new Vector3(x - 1.3f, cTop + 0.6f, 1.2f), new Vector3(x + 1.3f, cTop + 2.6f, 4f), siding);
                mb.Box(new Vector3(x, cTop + 1.6f, 1.15f), new Vector3(1.4f, 1.3f, 0.06f), Materials.Glass, false);
                WindowFrame(mb, new Vector3(x, cTop + 1.6f, 1.1f), 1.4f, 1.3f, trim);
                mb.Gable(new Vector3(x, cTop + 2.6f, 2.6f), 3f, 3f, 1.2f, 0f, roof, siding, 0.25f);
            }

            // West wing: two storeys, its gable to the front
            const float wTop = b + 6.6f;
            Walls.Build(mb, new Vector2(0f, 1f), new Vector2(12f, 1f), b, wTop, wing, Vector2.down,
                Win(3f, b + 1f), Win(6f, b + 1f), Win(9f, b + 1f), Win(3.5f, b + 4.3f), Win(8.5f, b + 4.3f));
            Walls.Build(mb, new Vector2(0f, 1f), new Vector2(0f, 16f), b, wTop, wing, Vector2.left,
                Win(4f, b + 1f), Win(11f, b + 1f), Win(4f, b + 4.3f), Win(11f, b + 4.3f));
            Walls.Build(mb, new Vector2(0f, 16f), new Vector2(12f, 16f), b, wTop, wing, Vector2.up,
                Glass(6f, b + 0.1f, 5f, 2.6f), Win(3f, b + 4.3f), Win(9f, b + 4.3f));
            Walls.Build(mb, new Vector2(12f, 0f), new Vector2(12f, 17f), b, b + 6.6f, style, Vector2.left);
            mb.Gable(new Vector3(6f, wTop, 8.5f), 12f, 15f, 4.4f, 0f, roof, wingSiding);

            // East wing, set back a metre, with a turret on its front corner
            Walls.Build(mb, new Vector2(34f, 2f), new Vector2(46f, 2f), b, wTop, wing, Vector2.down,
                Win(2f, b + 1f), Win(5f, b + 1f), Win(2.5f, b + 4.3f));
            Walls.Build(mb, new Vector2(46f, 7f), new Vector2(46f, 17f), b, wTop, wing, Vector2.right,
                Win(3f, b + 1f), Win(7f, b + 1f), Win(3f, b + 4.3f), Win(7f, b + 4.3f));
            Walls.Build(mb, new Vector2(34f, 17f), new Vector2(46f, 17f), b, wTop, wing, Vector2.up,
                Glass(6f, b + 0.1f, 6f, 2.6f), Win(3f, b + 4.3f), Win(9f, b + 4.3f));
            Walls.Build(mb, new Vector2(34f, 0f), new Vector2(34f, 17f), b, b + 6.6f, style, Vector2.right);
            mb.Gable(new Vector3(40f, wTop, 9.5f), 12f, 15f, 4.4f, 0f, roof, wingSiding);
            // turret: three storeys, a steep pyramid roof
            const float tTop = b + 10.6f;
            Walls.Build(mb, new Vector2(40f, 1f), new Vector2(46f, 1f), b, tTop, style, Vector2.down, Win(3f, b + 1f), Win(3f, b + 4.3f), Win(3f, b + 7.6f));
            Walls.Build(mb, new Vector2(46f, 1f), new Vector2(46f, 7f), b, tTop, style, Vector2.right, Win(3f, b + 1f), Win(3f, b + 4.3f), Win(3f, b + 7.6f));
            Walls.Build(mb, new Vector2(40f, 1f), new Vector2(40f, 7f), b + 6.6f, tTop, style, Vector2.left, Win(3f, b + 7.6f));
            Walls.Build(mb, new Vector2(40f, 7f), new Vector2(46f, 7f), b + 6.6f, tTop, style, Vector2.up, Win(3f, b + 7.6f));
            Pyramid(mb, new Vector3(43f, tTop, 4f), 7.2f, 5.2f, roof);
            mb.Block(new Vector3(42.85f, tTop + 5f, 3.85f), new Vector3(43.15f, tTop + 6.2f, 4.15f), Materials.Metal, false);

            // Veranda across the front: deck, columns, a balcony on its roof
            mb.Block(new Vector3(6f, b - 0.1f, -4.5f), new Vector3(40f, b + 0.05f, 1f), Materials.Deck);
            for (var x = 6.4f; x <= 39.7f; x += 3.7f)
                mb.Cylinder(new Vector3(x, b, -4.2f), new Vector3(x, b + 3.3f, -4.2f), 0.17f, 0.15f, 10, trim);
            mb.Block(new Vector3(5.8f, b + 3.3f, -4.7f), new Vector3(40.2f, b + 3.6f, 1f), trim);
            Railing(mb, new Vector3(5.9f, b + 3.6f, -4.6f), new Vector3(40.1f, b + 3.6f, -4.6f), trim);
            Railing(mb, new Vector3(6f, b + 0.05f, -4.4f), new Vector3(21.2f, b + 0.05f, -4.4f), trim);
            Railing(mb, new Vector3(24.8f, b + 0.05f, -4.4f), new Vector3(40f, b + 0.05f, -4.4f), trim);
            for (var k = 0; k < 4; k++)
                mb.Block(new Vector3(21.2f, 0f, -6.1f + k * 0.4f), new Vector3(24.8f, b - 0.1f - (3 - k) * 0.15f, -4.5f), stone);

            // Chimneys
            mb.Block(new Vector3(10.6f, b, 9f), new Vector3(12.2f, cTop + 6.4f, 10.6f), Materials.Brick);
            mb.Block(new Vector3(44.6f, b, 11f), new Vector3(46.4f, wTop + 5.2f, 12.6f), Materials.Brick);

            // The deck over the dunes behind, on posts, with a pool
            const float deckY = b;
            // (in four pieces round the pool)
            mb.Block(new Vector3(2f, deckY - 0.25f, 17f), new Vector3(44f, deckY, 18.3f), Materials.Deck);
            mb.Block(new Vector3(2f, deckY - 0.25f, 23.3f), new Vector3(44f, deckY, 24.5f), Materials.Deck);
            mb.Block(new Vector3(2f, deckY - 0.25f, 18.3f), new Vector3(15f, deckY, 23.3f), Materials.Deck);
            mb.Block(new Vector3(31f, deckY - 0.25f, 18.3f), new Vector3(44f, deckY, 23.3f), Materials.Deck);
            for (var x = 2.3f; x <= 43.8f; x += 4.15f)
                for (var z = 19f; z <= 24.3f; z += 5f)
                    mb.Block(new Vector3(x - 0.15f, deckY - 6f, z - 0.15f), new Vector3(x + 0.15f, deckY - 0.25f, z + 0.15f), Materials.Deck);
            Railing(mb, new Vector3(2f, deckY, 24.4f), new Vector3(44f, deckY, 24.4f), trim);
            Railing(mb, new Vector3(2.1f, deckY, 17f), new Vector3(2.1f, deckY, 24.4f), trim);
            Railing(mb, new Vector3(43.9f, deckY, 17f), new Vector3(43.9f, deckY, 24.4f), trim);
            // pool: a tiled basin set into the deck
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY - 1.4f, 23.3f), Materials.Tile, false);
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY + 0.06f, 18.6f), Materials.Tile);
            mb.Block(new Vector3(15f, deckY - 1.5f, 23f), new Vector3(31f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(15f, deckY - 1.5f, 18.3f), new Vector3(15.3f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(30.7f, deckY - 1.5f, 18.3f), new Vector3(31f, deckY + 0.06f, 23.3f), Materials.Tile);
            mb.Block(new Vector3(15.3f, deckY - 0.22f, 18.6f), new Vector3(30.7f, deckY - 0.18f, 23f), Materials.PoolWater, false);
            // steps down to the sand
            for (var k = 0; k < 9; k++)
                mb.Block(new Vector3(36f, deckY - 0.3f - k * 0.38f, 24.5f + k * 0.42f), new Vector3(38f, deckY - k * 0.38f, 24.95f + k * 0.42f), Materials.Deck);

            return mb.Build("House", Root.transform, Origin, 0f);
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

        /// <summary>The motor court: paving, six marked parking spaces, a planted round, gate piers on the road.</summary>
        private static void BuildCourt()
        {
            var court = Town.EstateCourt;
            var mb = new MeshBuilder();
            var origin = new Vector3(court.xMin, Layout.GroundY, court.yMin);
            var paving = Materials.Get("tilepath_darker", new Color(0.53f, 0.53f, 0.53f));
            mb.Block(new Vector3(0f, -0.04f, 0f), new Vector3(court.width, 0.03f, court.height), paving, false);
            var line = Materials.Flat("parking line", new Color(0.92f, 0.92f, 0.9f));
            const float spaceW = 2.8f, spaceD = 5.4f, x0 = 2.4f;
            var z0 = court.height - spaceD - 0.2f;
            for (var i = 0; i <= 6; i++)
                mb.Block(new Vector3(x0 + i * spaceW - 0.05f, 0.03f, z0), new Vector3(x0 + i * spaceW + 0.05f, 0.04f, z0 + spaceD), line, false);
            mb.Block(new Vector3(x0, 0.03f, z0 - 0.05f), new Vector3(x0 + 6f * spaceW, 0.04f, z0 + 0.05f), line, false);
            for (var i = 0; i < 6; i++)
            {
                var spot = new GameObject($"Parking space {i + 1}").transform;
                spot.SetParent(Root.transform, false);
                spot.SetPositionAndRotation(origin + new Vector3(x0 + (i + 0.5f) * spaceW, 0.05f, z0 + spaceD / 2f), Quaternion.identity);
                ParkingSpots.Add(spot);
            }
            // planted round with a stone rim, east half of the court
            var rim = Materials.Get("concrete_browngrey light", new Color(0.57f, 0.53f, 0.49f));
            mb.Cylinder(new Vector3(33f, 0f, 4.6f), new Vector3(33f, 0.45f, 4.6f), 3f, 3f, 20, rim);
            mb.Cylinder(new Vector3(33f, 0.45f, 4.6f), new Vector3(33f, 0.5f, 4.6f), 2.7f, 2.7f, 20, Materials.Flat("planting soil", new Color(0.3f, 0.25f, 0.2f)), true, true);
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
