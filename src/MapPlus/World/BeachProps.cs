using System;
using System.Collections.Generic;
using System.Linq;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// Everything that makes the shore a beach: palms, shells and starfish along the waterline, dune grass and sand
    /// fences on the banks, umbrellas, towels, loungers, surfboards and kayaks, driftwood, rocks (the game's own)
    /// on the points, boardwalks down to the sand, a lifeguard tower, a volleyball net and a fire pit. Streets get
    /// the game's lamp posts, benches, bins and shrubs. Placement is seeded, so the town looks the same every load.
    /// </summary>
    internal static class BeachProps
    {
        public static int Count { get; private set; }

        public static void Build(Transform parent, MelonLogger.Instance log)
        {
            Count = 0;
            var root = new GameObject("Beach").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(7031);
            Park(root);
            var palms = PlantPalms(root, rng);
            Boardwalks(root);
            LifeguardTower(root, 0.6f);
            VolleyballNet(root, 0.2f);
            FirePit(root, 0.44f);
            BeachSpots(root, rng);
            Shells(root, rng);
            DuneGrass(root, rng);
            SandFences(root);
            Driftwood(root, rng);
            Kayaks(root, 0.74f);
            var rocks = Rocks(root, rng);
            var street = StreetFurniture(root, rng);
            log.Msg($"Sunset Shores beach: {palms} palms, {rocks} rocks, {street} street props, {Count} beach props.");
        }

        // ------------------------------------------------------------------------------------------ palms

        private static int PlantPalms(Transform root, System.Random rng)
        {
            var parent = new GameObject("Palms").transform;
            parent.SetParent(root, false);
            var planted = 0;
            // Along the top of the beach, in loose groups
            var t = 0.01f;
            while (t < 0.99f)
            {
                var group = 1 + rng.Next(3);
                for (var g = 0; g < group; g++)
                {
                    var tt = t + g * 0.006f + (float)rng.NextDouble() * 0.004f;
                    var p = Layout.BeachPoint(tt, 0f);
                    var w = Layout.BeachWidthAt(p.x, p.z);
                    var q = Layout.BeachPoint(tt, w - 2.5f - (float)rng.NextDouble() * 4f);
                    if (Palms.Plant(parent, q.x, q.z, rng))
                        planted++;
                }
                t += 0.016f + (float)rng.NextDouble() * 0.02f;
            }
            // Round the park by the wharf
            foreach (var (x, z) in new[] { (73f, 114f), (87f, 116f), (75f, 126f), (85.5f, 125f), (66f, 112f) })
                planted += Palms.Plant(parent, x, z, rng) ? 1 : 0;
            // Down Sunset Drive and round the loop, in the verges outside the sidewalks
            foreach (var z in new[] { 104f, 116f, 128f })
            {
                planted += Palms.Plant(parent, Town.WestX + Town.RoadHalf + 1.4f, z, rng) ? 1 : 0;
                planted += Palms.Plant(parent, Town.WestX - Town.RoadHalf - 1.4f, z + 5f, rng) ? 1 : 0;
            }
            for (var x = Town.WestX + 12f; x < Town.EastX - 4f; x += 13f)
            {
                planted += Palms.Plant(parent, x, Town.SouthZ - Town.RoadHalf - 1.4f, rng) ? 1 : 0;
                planted += Palms.Plant(parent, x + 5f, Town.NorthZ + Town.RoadHalf + 1.2f, rng, -1, 0.6f) ? 1 : 0;
            }
            for (var z = Town.SouthZ + 6f; z < Town.NorthZ; z += 12f)
                planted += Palms.Plant(parent, Town.EastX + Town.RoadHalf + 1.4f, z, rng) ? 1 : 0;
            // The Shore Stop's forecourt corners and the Estate's court: tall ones in rows
            planted += Palms.Plant(parent, Town.Forecourt.xMin + 1.5f, Town.Forecourt.yMin + 1.2f, rng, 4, 0.6f) ? 1 : 0;
            planted += Palms.Plant(parent, Town.Forecourt.xMin + 1.5f, Town.Forecourt.yMax - 3.6f, rng, 4, 0.6f) ? 1 : 0;
            foreach (var x in new[] { 1.2f, 13f, 33f, 44.8f })
                planted += Palms.Plant(parent, Town.EstateCourt.xMin + x, Town.EstateCourt.yMax + 0.6f, rng, 5, 0.3f) ? 1 : 0;
            return planted;
        }

        // ------------------------------------------------------------------------------------------ small beach things

        private static void Shells(Transform root, System.Random rng)
        {
            var mb = new MeshBuilder();
            var colours = new[]
            {
                Materials.Flat("shell cream", new Color(0.93f, 0.87f, 0.77f)), Materials.Flat("shell pink", new Color(0.94f, 0.74f, 0.7f)),
                Materials.Flat("shell coral", new Color(0.92f, 0.6f, 0.42f)), Materials.Flat("shell white", new Color(0.97f, 0.96f, 0.93f)),
            };
            var star = Materials.Flat("starfish", new Color(0.9f, 0.46f, 0.22f));
            var dollar = Materials.Flat("sand dollar", new Color(0.86f, 0.82f, 0.72f));
            var n = 0;
            for (var t = 0.005f; t < 0.995f; t += 0.0035f + (float)rng.NextDouble() * 0.004f)
            {
                var inland = 1.2f + (float)rng.NextDouble() * 5f;
                var p = Layout.BeachPoint(t, inland);
                if (!Site.IsFree(p.x, p.z, 0.2f))
                    continue;
                var y = Site.GroundAt(p.x, p.z);
                var normal = Site.NormalAt(p.x, p.z);
                var rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var at = new Vector3(p.x, y + 0.005f, p.z);
                var kind = rng.Next(10);
                if (kind < 7)
                    Scallop(mb, at, rot, 0.06f + (float)rng.NextDouble() * 0.06f, colours[rng.Next(colours.Length)]);
                else if (kind < 9)
                    Starfish(mb, at, rot, 0.1f + (float)rng.NextDouble() * 0.05f, star);
                else
                    mb.Cylinder(at, at + rot * Vector3.up * 0.012f, 0.06f, 0.06f, 10, dollar, true, false);
                n++;
            }
            mb.Build("Shells", root, Vector3.zero, 0f);
            Count += n;
        }

        private static void Scallop(MeshBuilder mb, Vector3 at, Quaternion rot, float r, Material m)
        {
            const int ribs = 8;
            var hinge = at + rot * new Vector3(0f, 0.012f, -r * 0.45f);
            for (var k = 0; k < ribs; k++)
            {
                var a0 = MathF.PI * (0.1f + 0.8f * k / ribs);
                var a1 = MathF.PI * (0.1f + 0.8f * (k + 1) / ribs);
                var p0 = at + rot * new Vector3(MathF.Cos(a0) * r, 0.012f + (k % 2) * 0.01f, MathF.Sin(a0) * r * 0.9f - r * 0.45f);
                var p1 = at + rot * new Vector3(MathF.Cos(a1) * r, 0.012f + ((k + 1) % 2) * 0.01f, MathF.Sin(a1) * r * 0.9f - r * 0.45f);
                var top = at + rot * new Vector3(0f, r * 0.35f, r * 0.05f);
                mb.Tri(m, hinge, p0, top, rot * Vector3.up);
                mb.Tri(m, p0, p1, top, rot * Vector3.up);
            }
        }

        private static void Starfish(MeshBuilder mb, Vector3 at, Quaternion rot, float r, Material m)
        {
            var center = at + rot * new Vector3(0f, 0.03f, 0f);
            for (var k = 0; k < 5; k++)
            {
                var a = k * MathF.PI * 2f / 5f;
                var tip = at + rot * new Vector3(MathF.Cos(a) * r, 0.006f, MathF.Sin(a) * r);
                var v0 = at + rot * new Vector3(MathF.Cos(a - 0.63f) * r * 0.38f, 0.012f, MathF.Sin(a - 0.63f) * r * 0.38f);
                var v1 = at + rot * new Vector3(MathF.Cos(a + 0.63f) * r * 0.38f, 0.012f, MathF.Sin(a + 0.63f) * r * 0.38f);
                mb.Tri(m, center, v0, tip, rot * Vector3.up);
                mb.Tri(m, center, tip, v1, rot * Vector3.up);
            }
        }

        private static void DuneGrass(Transform root, System.Random rng)
        {
            var mb = new MeshBuilder();
            var blades = new[] { Materials.Flat("dune grass", new Color(0.52f, 0.57f, 0.33f)), Materials.Flat("dune grass dry", new Color(0.66f, 0.62f, 0.42f)) };
            var n = 0;
            for (var t = 0.002f; t < 0.998f; t += 0.0028f + (float)rng.NextDouble() * 0.003f)
            {
                if (rng.NextDouble() < 0.25)
                    continue;
                var p0 = Layout.BeachPoint(t, 0f);
                var w = Layout.BeachWidthAt(p0.x, p0.z);
                var p = Layout.BeachPoint(t, w - 4.5f + (float)rng.NextDouble() * 6f);
                if (!Site.IsFree(p.x, p.z, 0.6f))
                    continue;
                var y = Site.GroundAt(p.x, p.z);
                var m = blades[rng.Next(blades.Length)];
                var count = 6 + rng.Next(5);
                for (var b = 0; b < count; b++)
                {
                    var a = (float)rng.NextDouble() * MathF.PI * 2f;
                    var h = 0.45f + (float)rng.NextDouble() * 0.5f;
                    var lean = 0.15f + (float)rng.NextDouble() * 0.25f;
                    var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
                    var side = new Vector3(-dir.z, 0f, dir.x) * 0.035f;
                    var baseP = new Vector3(p.x, y - 0.05f, p.z) + dir * 0.06f;
                    var tip = baseP + Vector3.up * h + dir * lean;
                    mb.Tri(m, baseP - side, baseP + side, tip, dir + Vector3.up * 0.3f, true);
                }
                n++;
            }
            mb.Build("Dune grass", root, Vector3.zero, 0f);
            Count += n;
        }

        private static void SandFences(Transform root)
        {
            var mb = new MeshBuilder();
            var wood = Materials.Flat("weathered wood", new Color(0.69f, 0.63f, 0.54f));
            var n = 0;
            foreach (var (t0, t1) in new[] { (0.07f, 0.1f), (0.3f, 0.34f), (0.5f, 0.53f), (0.82f, 0.86f) })
            {
                var steps = (int)((t1 - t0) * Layout.CoastLength / 0.16f);
                Vector3? prevPost = null;
                for (var i = 0; i <= steps; i++)
                {
                    var t = t0 + (t1 - t0) * i / steps;
                    var c = Layout.BeachPoint(t, 0f);
                    var w = Layout.BeachWidthAt(c.x, c.z);
                    var p = Layout.BeachPoint(t, w - 4.2f);
                    if (!Site.IsFree(p.x, p.z, 0.3f))
                    {
                        prevPost = null;
                        continue;
                    }
                    var y = Site.GroundAt(p.x, p.z);
                    var tilt = (i * 37 % 7 - 3) * 0.6f;
                    if (i % 12 == 0)
                    {
                        mb.Box(new Vector3(p.x, y + 0.45f, p.z), new Vector3(0.08f, 1.1f, 0.08f), wood, false);
                        var post = new Vector3(p.x, y, p.z);
                        if (prevPost.HasValue)
                        {
                            var a = prevPost.Value;
                            var d = post - a;
                            var yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                            foreach (var hgt in new[] { 0.25f, 0.75f })
                                mb.Box((a + post) * 0.5f + Vector3.up * hgt, new Vector3(0.012f, 0.012f, d.magnitude), Materials.Metal, false, Quaternion.Euler(0f, yaw, 0f));
                        }
                        prevPost = post;
                    }
                    else
                        mb.Box(new Vector3(p.x, y + 0.38f, p.z), new Vector3(0.06f, 0.85f, 0.02f), wood, false, Quaternion.Euler(tilt, (float)(i * 11 % 360), 0f));
                }
                n++;
            }
            mb.Build("Sand fences", root, Vector3.zero, 0f);
            Count += n;
        }

        private static void Driftwood(Transform root, System.Random rng)
        {
            var mb = new MeshBuilder();
            var wood = Materials.Flat("driftwood", new Color(0.62f, 0.57f, 0.5f));
            var n = 0;
            for (var i = 0; i < 9; i++)
            {
                var t = 0.05f + i * 0.105f + (float)rng.NextDouble() * 0.04f;
                var p0 = Layout.BeachPoint(t, 0f);
                var p = Layout.BeachPoint(t, Layout.BeachWidthAt(p0.x, p0.z) * (0.45f + (float)rng.NextDouble() * 0.25f));
                if (!Site.IsFree(p.x, p.z, 1.5f))
                    continue;
                var y = Site.GroundAt(p.x, p.z);
                var yaw = (float)rng.NextDouble() * MathF.PI * 2f;
                var len = 1.8f + (float)rng.NextDouble() * 1.6f;
                var r = 0.11f + (float)rng.NextDouble() * 0.1f;
                var dir = new Vector3(MathF.Cos(yaw), 0.04f, MathF.Sin(yaw));
                var a = new Vector3(p.x, y + r * 0.6f, p.z) - dir * (len / 2f);
                var b = a + dir * len;
                mb.Cylinder(a, b, r, r * 0.7f, 7, wood, true, false);
                mb.Cylinder(Vector3.Lerp(a, b, 0.35f), Vector3.Lerp(a, b, 0.35f) + new Vector3(-dir.z, 0.35f, dir.x) * 0.7f, r * 0.45f, r * 0.2f, 5, wood, true, false);
                n++;
            }
            mb.Build("Driftwood", root, Vector3.zero, 0f);
            Count += n;
        }

        /// <summary>Umbrellas with towels or loungers, and surfboards stuck in the sand.</summary>
        private static void BeachSpots(Transform root, System.Random rng)
        {
            var palette = new[]
            {
                new Color(0.86f, 0.25f, 0.2f), new Color(0.15f, 0.47f, 0.66f), new Color(0.95f, 0.72f, 0.15f), new Color(0.18f, 0.6f, 0.52f), new Color(0.9f, 0.45f, 0.6f),
            };
            var white = Materials.Flat("canvas white", new Color(0.95f, 0.94f, 0.9f));
            var n = 0;
            foreach (var t in new[] { 0.14f, 0.24f, 0.38f, 0.47f, 0.56f, 0.69f, 0.79f, 0.9f })
            {
                var p0 = Layout.BeachPoint(t, 0f);
                var w = Layout.BeachWidthAt(p0.x, p0.z);
                var p = Layout.BeachPoint(t, w * 0.48f);
                if (!Site.IsFree(p.x, p.z, 2.5f))
                    continue;
                var sea = Layout.Seaward(t);
                var seaYaw = Mathf.Atan2(sea.x, sea.z) * Mathf.Rad2Deg;
                var colour = Materials.Flat("beach colour " + n % palette.Length, palette[n % palette.Length]);
                var mb = new MeshBuilder();
                var y = Site.GroundAt(p.x, p.z);
                // umbrella: a striped cone on a pole, leaning a little
                var lean = Quaternion.Euler(6f, 0f, 4f);
                var poleTop = lean * new Vector3(0f, 2.45f, 0f);
                mb.Cylinder(new Vector3(0f, -0.3f, 0f), poleTop, 0.03f, 0.03f, 6, white, true, false);
                const int segs = 10;
                for (var s = 0; s < segs; s++)
                {
                    var a0 = s * MathF.PI * 2f / segs;
                    var a1 = (s + 1) * MathF.PI * 2f / segs;
                    var rim0 = poleTop + lean * new Vector3(MathF.Cos(a0) * 1.3f, -0.42f, MathF.Sin(a0) * 1.3f);
                    var rim1 = poleTop + lean * new Vector3(MathF.Cos(a1) * 1.3f, -0.42f, MathF.Sin(a1) * 1.3f);
                    mb.Tri(s % 2 == 0 ? colour : white, poleTop + lean * Vector3.up * 0.05f, rim0, rim1, lean * Vector3.up, true);
                }
                // towels or loungers either side, facing the water
                var towel = rng.Next(2) == 0;
                foreach (var side in new[] { -1f, 1f })
                {
                    var off = new Vector3(side * 1.1f, 0f, 0.3f);
                    if (towel)
                    {
                        var m = side < 0 ? colour : Materials.Flat("beach colour " + (n + 2) % palette.Length, palette[(n + 2) % palette.Length]);
                        mb.Box(off + new Vector3(0f, 0.01f, 0f), new Vector3(0.85f, 0.02f, 1.8f), m, false);
                        mb.Box(off + new Vector3(0f, 0.022f, 0.45f), new Vector3(0.85f, 0.006f, 0.18f), white, false);
                    }
                    else
                    {
                        mb.Box(off + new Vector3(0f, 0.32f, -0.25f), new Vector3(0.7f, 0.06f, 1.5f), white, true);
                        mb.Box(off + new Vector3(0f, 0.6f, 0.62f), new Vector3(0.7f, 0.06f, 0.8f), white, false, Quaternion.Euler(-55f, 0f, 0f));
                        foreach (var (lx, lz) in new[] { (-0.3f, -0.9f), (0.3f, -0.9f), (-0.3f, 0.4f), (0.3f, 0.4f) })
                            mb.Box(off + new Vector3(lx, 0.15f, lz), new Vector3(0.04f, 0.32f, 0.04f), white, false);
                    }
                }
                // a surfboard stuck in the sand behind
                var board = Materials.Flat("surfboard " + n % palette.Length, Color.Lerp(palette[(n + 1) % palette.Length], Color.white, 0.35f));
                mb.Sphere(new Vector3(0.4f, 0.75f, 1.9f), new Vector3(0.26f, 1.05f, 0.04f), 5, 10, board, Quaternion.Euler(-8f, 15f, 0f));
                var go = mb.Build("Beach spot", root, new Vector3(p.x, y, p.z), seaYaw + 180f);
                n++;
            }
            Count += n;
        }

        private static void Kayaks(Transform root, float t)
        {
            var colours = new[] { new Color(0.95f, 0.45f, 0.12f), new Color(0.96f, 0.82f, 0.18f), new Color(0.12f, 0.6f, 0.62f) };
            var mb = new MeshBuilder();
            var p0 = Layout.BeachPoint(t, 0f);
            var sea = Layout.Seaward(t);
            var yaw = Mathf.Atan2(sea.x, sea.z) * Mathf.Rad2Deg;
            for (var i = 0; i < colours.Length; i++)
            {
                var p = Layout.BeachPoint(t + i * 0.006f, 3f + i * 0.4f);
                var y = Site.GroundAt(p.x, p.z);
                var m = Materials.Flat("kayak " + i, colours[i]);
                mb.Sphere(new Vector3(p.x, y + 0.14f, p.z), new Vector3(0.34f, 0.17f, 1.75f), 5, 10, m, Quaternion.Euler(0f, yaw + i * 9f, 0f));
                mb.Sphere(new Vector3(p.x, y + 0.27f, p.z), new Vector3(0.24f, 0.05f, 0.4f), 3, 8, Materials.Metal, Quaternion.Euler(0f, yaw + i * 9f, 0f));
            }
            mb.Build("Kayaks", root, Vector3.zero, 0f);
            Count += colours.Length;
        }

        // ------------------------------------------------------------------------------------------ structures

        /// <summary>Wooden boardwalks from the streets over the dune banks down onto the sand.</summary>
        private static void Boardwalks(Transform root)
        {
            var routes = new List<(Vector2 From, float Yaw)>
            {
                (new Vector2(51.5f, Town.NorthZ + Town.RoadHalf), 0f),                   // north: beside the Estate to the north beach
                (new Vector2(Town.WestX - Town.RoadHalf, 117f), 270f),                  // west: from Sunset Drive to the channel beach
                (new Vector2(Town.EastX + Town.RoadHalf, Town.SouthZ + 2.5f), 90f),    // east: past 15 Shore Drive to the east beach
            };
            foreach (var (from, yaw) in routes)
            {
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                // find where the sand begins along the way
                var length = 4f;
                while (length < 60f && Layout.IsLand(from.x + dir.x * length, from.y + dir.z * length, 1f))
                    length += 1f;
                length += 6.5f; // over the bank and onto the sand
                var mb = new MeshBuilder();
                const float step = 1.2f, width = 1.8f;
                var deckY = 0.3f;
                for (var s = 0f; s < length; s += step)
                {
                    var x0 = from.x + dir.x * s;
                    var z0 = from.y + dir.z * s;
                    var x1 = from.x + dir.x * (s + step);
                    var z1 = from.y + dir.z * (s + step);
                    var g0 = Math.Max(Site.GroundAt(x0, z0), Layout.WaterY + 1f);
                    var g1 = Math.Max(Site.GroundAt(x1, z1), Layout.WaterY + 1f);
                    var y0 = g0 + deckY;
                    var y1 = g1 + deckY;
                    var mid = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
                    var pitch = -Mathf.Atan2(y1 - y0, step) * Mathf.Rad2Deg;
                    mb.Box(mid, new Vector3(width, 0.1f, step + 0.02f), Materials.Deck, true, Quaternion.Euler(pitch, yaw, 0f));
                    if (((int)(s / step)) % 2 == 0)
                    {
                        var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (width / 2f - 0.1f);
                        mb.Box(mid + side + Vector3.down * 0.4f, new Vector3(0.12f, 0.8f, 0.12f), Materials.Deck, false);
                        mb.Box(mid - side + Vector3.down * 0.4f, new Vector3(0.12f, 0.8f, 0.12f), Materials.Deck, false);
                    }
                }
                mb.Build("Boardwalk", root, Vector3.zero, 0f);
                Site.Take(new Vector2(from.x + dir.x * length / 2f, from.y + dir.z * length / 2f), new Vector2(width + 0.6f, length), yaw);
                Count++;
            }
        }

        /// <summary>
        /// The little park between the loop and the wharf: an octagonal gazebo, picnic tables and a path from
        /// Sunset Drive.
        /// </summary>
        private static void Park(Transform root)
        {
            var c = new Vector3(80f, 0f, 120f);
            var y = Site.GroundAt(c.x, c.z);
            var mb = new MeshBuilder();
            var white = Materials.White;
            var roof = Materials.Tinted(Materials.Shingles, new Color(0.36f, 0.46f, 0.47f));
            mb.Cylinder(new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0.35f, 0f), 3.2f, 3.2f, 8, Materials.Deck);
            for (var k = 0; k < 8; k++)
            {
                var a = (k + 0.5f) * MathF.PI / 4f;
                var p = new Vector3(MathF.Cos(a) * 2.95f, 0.35f, MathF.Sin(a) * 2.95f);
                mb.Cylinder(p, p + Vector3.up * 2.6f, 0.1f, 0.1f, 8, white);
                if (k != 6)
                {
                    var a2 = (k + 1.5f) * MathF.PI / 4f;
                    var q = new Vector3(MathF.Cos(a2) * 2.95f, 0.35f, MathF.Sin(a2) * 2.95f);
                    mb.Box((p + q) * 0.5f + Vector3.up * 0.9f, new Vector3(0.08f, 0.08f, (q - p).magnitude), white, true, Quaternion.LookRotation(q - p));
                }
            }
            mb.Cylinder(new Vector3(0f, 2.95f, 0f), new Vector3(0f, 3.1f, 0f), 3.4f, 3.4f, 8, white);
            mb.Cylinder(new Vector3(0f, 3.1f, 0f), new Vector3(0f, 4.9f, 0f), 3.6f, 0.08f, 8, roof, true, false);
            mb.Cylinder(new Vector3(0f, 4.85f, 0f), new Vector3(0f, 5.4f, 0f), 0.06f, 0.02f, 6, white);
            // picnic tables either side
            var wood = Materials.Flat("picnic wood", new Color(0.55f, 0.4f, 0.27f));
            foreach (var (tx, tz) in new[] { (-6.5f, 2f), (6f, -2.5f) })
            {
                mb.Block(new Vector3(tx - 0.9f, 0.72f, tz - 0.4f), new Vector3(tx + 0.9f, 0.78f, tz + 0.4f), wood);
                mb.Block(new Vector3(tx - 0.9f, 0.42f, tz - 0.85f), new Vector3(tx + 0.9f, 0.47f, tz - 0.6f), wood, false);
                mb.Block(new Vector3(tx - 0.9f, 0.42f, tz + 0.6f), new Vector3(tx + 0.9f, 0.47f, tz + 0.85f), wood, false);
                foreach (var sx in new[] { -0.7f, 0.7f })
                    mb.Block(new Vector3(tx + sx - 0.05f, 0f, tz - 0.85f), new Vector3(tx + sx + 0.05f, 0.75f, tz + 0.85f), wood, false);
            }
            mb.Build("Park", root, new Vector3(c.x, y, c.z), 0f);
            // a path from Sunset Drive
            var path = new MeshBuilder();
            var x0 = Town.WestX + Town.RoadHalf;
            path.Block(new Vector3(x0, -0.04f, c.z - 1f), new Vector3(c.x - 3f, 0.03f, c.z + 1f), Materials.Concrete, false);
            path.Build("Park path", root, new Vector3(0f, y, 0f), 0f);
            Site.Take(new Vector2(c.x, c.z), new Vector2(17f, 9f));
            Site.Take(new Vector2((x0 + c.x) / 2f, c.z), new Vector2(c.x - x0, 2.6f));
            Count++;
        }

        /// <summary>A lifeguard tower on the sand, its window toward the water and its ramp toward land.</summary>
        private static void LifeguardTower(Transform root, float t)
        {
            var c0 = Layout.BeachPoint(t, 0f);
            var at = Layout.BeachPoint(t, Layout.BeachWidthAt(c0.x, c0.z) * 0.55f);
            var sea = Layout.Seaward(t);
            var yaw = Mathf.Atan2(sea.x, sea.z) * Mathf.Rad2Deg;
            var ground = Site.GroundAt(at.x, at.z);
            var b = new MeshBuilder();
            const float deckY = 2.4f;
            var red = Materials.Flat("lifeguard red", new Color(0.8f, 0.2f, 0.17f));
            foreach (var (x, z) in new[] { (-1.3f, -1.3f), (1.3f, -1.3f), (-1.3f, 1.3f), (1.3f, 1.3f) })
                b.Block(new Vector3(x - 0.12f, -1f, z - 0.12f), new Vector3(x + 0.12f, deckY, z + 0.12f), Materials.White);
            b.Block(new Vector3(-1.8f, deckY, -1.8f), new Vector3(1.8f, deckY + 0.2f, 1.8f), Materials.Deck);
            b.Block(new Vector3(-1.2f, deckY + 0.2f, -1.2f), new Vector3(1.2f, deckY + 1.2f, 0.9f), Materials.White);
            b.Block(new Vector3(-1.2f, deckY + 1.2f, -1.2f), new Vector3(-1f, deckY + 2.1f, 0.9f), Materials.White);
            b.Block(new Vector3(1f, deckY + 1.2f, -1.2f), new Vector3(1.2f, deckY + 2.1f, 0.9f), Materials.White);
            b.Block(new Vector3(-1.2f, deckY + 1.2f, -1.2f), new Vector3(1.2f, deckY + 2.1f, -1f), Materials.White);
            b.Block(new Vector3(-1f, deckY + 1.2f, 0.85f), new Vector3(1f, deckY + 2.1f, 0.9f), Materials.Glass, false);
            b.Block(new Vector3(-1.5f, deckY + 2.1f, -1.5f), new Vector3(1.5f, deckY + 2.35f, 1.4f), red);
            b.Block(new Vector3(-1.8f, deckY + 0.2f, 1.72f), new Vector3(1.8f, deckY + 1.1f, 1.8f), Materials.White);
            b.Box(new Vector3(0f, deckY / 2f - 0.2f, -3.3f), new Vector3(1.2f, 0.15f, 4.1f), Materials.Deck, true, Quaternion.Euler(-34f, 0f, 0f));
            b.Cylinder(new Vector3(1.6f, deckY + 0.2f, 1.6f), new Vector3(1.6f, deckY + 4.6f, 1.6f), 0.04f, 0.04f, 6, Materials.White, true, false);
            b.Box(new Vector3(1.6f, deckY + 4.3f, 1.95f), new Vector3(0.02f, 0.5f, 0.7f), red, false);
            b.Build("Lifeguard tower", root, new Vector3(at.x, ground, at.z), yaw);
            Site.Take(new Vector2(at.x, at.z), new Vector2(4f, 8f), yaw);
            Count++;
        }

        private static void VolleyballNet(Transform root, float t)
        {
            var c0 = Layout.BeachPoint(t, 0f);
            var at = Layout.BeachPoint(t, Layout.BeachWidthAt(c0.x, c0.z) * 0.5f);
            if (!Site.IsFree(at.x, at.z, 5f))
                return;
            var sea = Layout.Seaward(t);
            var yaw = Mathf.Atan2(sea.x, sea.z) * Mathf.Rad2Deg + 90f;
            var ground = Site.GroundAt(at.x, at.z);
            var mb = new MeshBuilder();
            var net = Materials.Flat("net", new Color(0.12f, 0.12f, 0.13f));
            foreach (var x in new[] { -4.5f, 4.5f })
                mb.Cylinder(new Vector3(x, -0.4f, 0f), new Vector3(x, 2.45f, 0f), 0.05f, 0.05f, 8, Materials.White, true, false);
            mb.Block(new Vector3(-4.5f, 2.38f, -0.02f), new Vector3(4.5f, 2.45f, 0.02f), Materials.White, false);
            for (var y = 1.45f; y < 2.4f; y += 0.12f)
                mb.Block(new Vector3(-4.5f, y, -0.006f), new Vector3(4.5f, y + 0.012f, 0.006f), net, false);
            for (var x = -4.5f; x <= 4.5f; x += 0.12f)
                mb.Block(new Vector3(x, 1.45f, -0.006f), new Vector3(x + 0.012f, 2.4f, 0.006f), net, false);
            mb.Sphere(new Vector3(1.6f, 0.11f, 2.1f), new Vector3(0.11f, 0.11f, 0.11f), 5, 8, Materials.Flat("volleyball", new Color(0.96f, 0.94f, 0.86f)));
            mb.Build("Volleyball net", root, new Vector3(at.x, ground, at.z), yaw);
            Site.Take(new Vector2(at.x, at.z), new Vector2(10f, 2f), yaw);
            Count++;
        }

        private static void FirePit(Transform root, float t)
        {
            var c0 = Layout.BeachPoint(t, 0f);
            var at = Layout.BeachPoint(t, Layout.BeachWidthAt(c0.x, c0.z) * 0.6f);
            if (!Site.IsFree(at.x, at.z, 2f))
                return;
            var ground = Site.GroundAt(at.x, at.z);
            var mb = new MeshBuilder();
            var stone = Materials.Flat("fire pit stone", new Color(0.47f, 0.46f, 0.44f));
            for (var k = 0; k < 9; k++)
            {
                var a = k * MathF.PI * 2f / 9f;
                mb.Sphere(new Vector3(MathF.Cos(a) * 0.75f, 0.1f, MathF.Sin(a) * 0.75f), new Vector3(0.22f, 0.16f, 0.2f), 3, 6, stone, Quaternion.Euler(0f, k * 40f, 0f));
            }
            mb.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.02f, 0f), 0.62f, 0.62f, 12, Materials.Flat("ash", new Color(0.2f, 0.19f, 0.18f)), true, false);
            var log = Materials.Flat("charred log", new Color(0.27f, 0.2f, 0.15f));
            for (var k = 0; k < 3; k++)
            {
                var a = k * MathF.PI * 2f / 3f;
                mb.Cylinder(new Vector3(MathF.Cos(a) * 0.5f, 0.05f, MathF.Sin(a) * 0.5f), new Vector3(0f, 0.38f, 0f), 0.07f, 0.05f, 6, log, true, false);
            }
            // a log bench either side
            var driftwood = Materials.Flat("driftwood", new Color(0.62f, 0.57f, 0.5f));
            mb.Cylinder(new Vector3(-1.2f, 0.18f, -2f), new Vector3(1.2f, 0.18f, -2f), 0.2f, 0.18f, 8, driftwood);
            mb.Cylinder(new Vector3(-2.1f, 0.18f, -1f), new Vector3(-2.1f, 0.18f, 1.3f), 0.2f, 0.19f, 8, driftwood);
            mb.Build("Fire pit", root, new Vector3(at.x, ground, at.z), 0f);
            Site.Take(new Vector2(at.x, at.z), new Vector2(5f, 5f));
            Count++;
        }

        // ------------------------------------------------------------------------------------------ the game's own props

        /// <summary>Rocks on the points and along the waterline: the game's own boulders, each copied from a different one.</summary>
        private static int Rocks(Transform root, System.Random rng)
        {
            var source = GameObject.Find("Map/Hyland Point/Rocks");
            if (source == null)
                return 0;
            var pool = Enumerable.Range(0, source.transform.childCount).Select(i => source.transform.GetChild(i).gameObject)
                .Where(g => g.activeInHierarchy && g.name.StartsWith("Rock")).ToList();
            var parent = new GameObject("Rocks").transform;
            parent.SetParent(root, false);
            var next = 0;
            var placed = 0;
            foreach (var (t, count) in new[] { (0.16f, 9), (0.33f, 4), (0.58f, 7), (0.88f, 9), (0.97f, 6) })
            {
                for (var i = 0; i < count && next < pool.Count; i++)
                {
                    var p = Layout.BeachPoint(t + (i - count / 2f) * 0.004f, -1.5f + (float)rng.NextDouble() * 4.5f);
                    if (!Site.IsFree(p.x, p.z, 1f))
                        continue;
                    var y = Site.GroundAt(p.x, p.z);
                    var scale = 0.8f + (float)rng.NextDouble() * 1.4f;
                    var rot = Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f - 10f);
                    var rock = ObjectCloner.NextFree(pool, ref next);
                    if (rock == null)
                        break;
                    ObjectCloner.Clone(rock, new Vector3(p.x, y - 0.35f * scale, p.z), rot, parent, "Rock", null, scale);
                    placed++;
                }
            }
            return placed;
        }

        /// <summary>The game's lamp posts, benches, bins and shrubs along the streets and at the beach accesses.</summary>
        private static int StreetFurniture(Transform root, System.Random rng)
        {
            var parent = new GameObject("Street").transform;
            parent.SetParent(root, false);
            var placed = 0;
            var lamps = Pool("Lamp post");
            var benches = Pool("OutdoorBench");
            var shrubs = Pool("Shrub");
            var bins = Pool("Rubbish bin");
            var planters = Pool("WoodPlanter");
            var li = 0;
            void Lamp(float x, float z, float yaw)
            {
                var lamp = ObjectCloner.NextFree(lamps, ref li);
                if (lamp == null)
                    return;
                ObjectCloner.Clone(lamp, new Vector3(x, Town.RoadY + 0.1f, z), Quaternion.Euler(0f, yaw, 0f), parent, "Lamp post", go => ObjectCloner.StripGameplay(go));
                placed++;
            }
            // lamp posts on the outer sidewalks of the loop and down Sunset Drive
            for (var z = 106f; z <= 166f; z += 20f)
                Lamp(Town.WestX - Town.RoadHalf + 0.6f, z, 90f);
            for (var z = 146f; z <= 166f; z += 20f)
                Lamp(Town.EastX + Town.RoadHalf - 0.6f, z, 270f);
            // (the north side's stand clear of the Estate's loading docks: one in front of its steps, one each side)
            foreach (var (north, south) in new[] { (62f, 74f), (81f, 94f), (100f, 114f) })
            {
                Lamp(north, Town.NorthZ + Town.RoadHalf - 0.6f, 180f);
                Lamp(south, Town.SouthZ - Town.RoadHalf + 0.6f, 0f);
            }
            // benches: by the boardwalk heads and on the dune tops looking at the water
            var bi = 0;
            foreach (var (pos, yaw) in new[]
            {
                (new Vector3(55f, 0f, 178.6f), 180f), (new Vector3(Town.Forecourt.xMin + 3f, 0f, Town.Forecourt.yMax + 1.6f), 0f),
                (new Vector3(Town.EastX + Town.RoadHalf + 1.5f, 0f, Town.SouthZ - 1f), 270f),
            })
            {
                var bench = ObjectCloner.NextFree(benches, ref bi);
                if (bench == null)
                    break;
                ObjectCloner.Clone(bench, new Vector3(pos.x, Site.GroundAt(pos.x, pos.z), pos.z), Quaternion.Euler(0f, yaw, 0f), parent, "Bench", go => ObjectCloner.StripGameplay(go));
                placed++;
            }
            foreach (var t in new[] { 0.28f, 0.52f, 0.8f })
            {
                if (bi >= benches.Count)
                    break;
                var c0 = Layout.BeachPoint(t, 0f);
                var p = Layout.BeachPoint(t, Layout.BeachWidthAt(c0.x, c0.z) + 1.2f);
                if (!Site.IsFree(p.x, p.z, 1f))
                    continue;
                var sea = Layout.Seaward(t);
                var seat = ObjectCloner.NextFree(benches, ref bi);
                if (seat == null)
                    break;
                ObjectCloner.Clone(seat, new Vector3(p.x, Site.GroundAt(p.x, p.z), p.z), Quaternion.Euler(0f, Mathf.Atan2(sea.x, sea.z) * Mathf.Rad2Deg + 180f, 0f), parent, "Bench", go => ObjectCloner.StripGameplay(go));
                placed++;
            }
            // bins at the forecourt and the boardwalk heads (each from a different one of the game's)
            var bi2 = 0;
            foreach (var pos in new[] { new Vector3(Town.Forecourt.xMin + 1f, 0f, Town.Forecourt.yMin + 3f), new Vector3(53.6f, 0f, 178.6f), new Vector3(Town.WestX - Town.RoadHalf - 0.8f, 0f, 114.5f) })
            {
                var bin = ObjectCloner.NextFree(bins, ref bi2);
                if (bin == null)
                    break;
                ObjectCloner.Clone(bin, new Vector3(pos.x, Site.GroundAt(pos.x, pos.z), pos.z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), parent, "Bin", go => ObjectCloner.StripGameplay(go));
                placed++;
            }
            // the game's wooden planters along the Shore Stop's north walk, between its windows and doors
            var pi = 0;
            foreach (var x in new[] { 7.5f, 14.5f, 31f })
            {
                var original = ObjectCloner.NextFree(planters, ref pi);
                if (original == null)
                    break;
                var at = new Vector3(Town.Store.xMin + x, Town.RoadY - 0.03f, Town.Store.yMax + 0.75f);
                ObjectCloner.Clone(original, at, Quaternion.Euler(0f, PlanterYaw(original), 0f), parent, "Planter", go => ObjectCloner.StripGameplay(go));
                placed++;
            }
            // shrubs round the Estate's court (each from a different one of the game's)
            var si = 0;
            // (the two by the front steps are small, to keep clear of the loading docks either side)
            foreach (var (s, small) in new List<(Vector2, bool)>
                     {
                         (new(Town.Estate.xMin + 20.75f, Town.Estate.yMin - 5.2f), true), (new(Town.Estate.xMin + 25.25f, Town.Estate.yMin - 5.2f), true),
                         (new(Town.EstateCourt.xMin + 0.8f, Town.EstateCourt.yMin + 3f), false), (new(Town.EstateCourt.xMax - 0.8f, Town.EstateCourt.yMin + 3f), false),
                     })
            {
                var shrub = ObjectCloner.NextFree(shrubs, ref si);
                if (shrub == null)
                    break;
                var size = 0.8f + (float)rng.NextDouble() * 0.4f;
                ObjectCloner.Clone(shrub, new Vector3(s.x, Site.GroundAt(s.x, s.y), s.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), parent, "Shrub", go => ObjectCloner.StripGameplay(go), small ? 0.55f : size);
                placed++;
            }
            return placed;
        }

        /// <summary>The turn that lays one of the game's planters lengthwise along x (its box is longer one way).</summary>
        private static float PlanterYaw(GameObject planter)
        {
            var r = planter.GetComponentInChildren<Renderer>();
            if (r == null)
                return 0f;
            var size = r.bounds.size;
            var yaw = planter.transform.eulerAngles.y;
            // keep its own turn if it already runs along x, else turn it a quarter further
            return size.x >= size.z ? yaw : yaw + 90f;
        }

        /// <summary>Every active object of a name (the original and its numbered copies), to copy each once.</summary>
        private static List<GameObject> Pool(string name) =>
            Object.FindObjectsOfType<Transform>().Where(t => t.gameObject.activeInHierarchy && !Ours(t) && (t.name == name || t.name.StartsWith(name + " (")) && t.parent != null && !t.parent.name.StartsWith(name))
                .Select(t => t.gameObject).ToList();

        /// <summary>Copies made by MapPlus are never copied again (a copy of a copy would share the original's batch slice).</summary>
        private static bool Ours(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name == SunsetShores.RootName)
                    return true;
            return false;
        }

        private static GameObject FindFirst(string name) =>
            Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.gameObject.activeInHierarchy && !Ours(t) && (t.name == name || t.name.StartsWith(name + " (")) && t.GetComponentInChildren<Renderer>() != null)?.gameObject;
    }
}
