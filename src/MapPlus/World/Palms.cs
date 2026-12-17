using System;
using System.Collections.Generic;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// Palm trees, made in the low-poly style of the game's own trees: a curved, ringed trunk and a crown of
    /// faceted fronds that droop at the tips, with coconuts under the crown. Six shapes, drawn many times.
    /// </summary>
    internal static class Palms
    {
        public static readonly List<Vector3> Planted = new();
        private static List<(Mesh Mesh, Material[] Materials, float Height, float Lean)> _variants;

        public static void Reset()
        {
            Planted.Clear();
            _variants = null;
        }

        /// <summary>Plants a palm at (x, z) on the ground, if the spot is free. Returns whether it was planted.</summary>
        public static bool Plant(Transform parent, float x, float z, System.Random rng, int variant = -1, float margin = 1.2f)
        {
            if (!Site.IsFree(x, z, margin))
                return false;
            foreach (var p in Planted)
                if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < 3f * 3f)
                    return false;
            _variants ??= MakeVariants();
            var v = _variants[variant >= 0 ? variant % _variants.Count : rng.Next(_variants.Count)];
            var y = Site.GroundAt(x, z) - 0.15f;
            var yaw = (float)rng.NextDouble() * 360f;
            var go = MeshBuilder.Instance("Palm", parent, v.Mesh, v.Materials, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one * (0.9f + (float)rng.NextDouble() * 0.2f));
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = v.Height * 0.75f;
            capsule.center = new Vector3(v.Lean * 0.2f, v.Height * 0.375f, 0f);
            Planted.Add(new Vector3(x, y, z));
            return true;
        }

        private static List<(Mesh, Material[], float, float)> MakeVariants()
        {
            var bark = Materials.Flat("palm bark", new Color(0.47f, 0.39f, 0.3f));
            var barkDark = Materials.Flat("palm bark rings", new Color(0.36f, 0.3f, 0.23f));
            var leafA = Materials.Flat("palm frond", new Color(0.29f, 0.46f, 0.2f));
            var leafB = Materials.Flat("palm frond light", new Color(0.37f, 0.53f, 0.24f));
            var dead = Materials.Flat("palm frond dry", new Color(0.56f, 0.47f, 0.31f));
            var nut = Materials.Flat("coconut", new Color(0.34f, 0.26f, 0.15f));
            var list = new List<(Mesh, Material[], float, float)>();
            var shapes = new[] { (6.5f, 0.7f, 9), (7.6f, 1.6f, 10), (8.6f, 1.1f, 11), (9.6f, 2.2f, 10), (10.8f, 0.9f, 12), (12f, 1.8f, 11) };
            var rng = new System.Random(1955);
            for (var i = 0; i < shapes.Length; i++)
            {
                var (height, lean, fronds) = shapes[i];
                var mb = new MeshBuilder { UvMetres = 1f };
                var top = Trunk(mb, height, lean, bark, barkDark);
                // a swollen crown shaft under the fronds
                mb.Cylinder(top - Vector3.up * 0.5f, top + Vector3.up * 0.25f, 0.2f, 0.26f, 8, leafA, true, false);
                for (var f = 0; f < fronds; f++)
                {
                    var az = f * 360f / fronds + (float)rng.NextDouble() * 18f;
                    var upper = f % 2 == 0;
                    var elevation = (upper ? 38f : 18f) + (float)rng.NextDouble() * 10f;
                    var length = 3.7f + (float)rng.NextDouble() * 1.1f + height * 0.04f;
                    Frond(mb, top + Vector3.up * 0.15f, az, elevation, length, upper ? leafA : leafB, 0.55f);
                }
                // one or two dry fronds hanging down
                for (var d = 0; d < 1 + i % 2; d++)
                    Frond(mb, top - Vector3.up * 0.2f, (float)rng.NextDouble() * 360f, -50f, 1.7f, dead, 0.4f, 0.45f);
                // coconuts
                for (var c = 0; c < 4 + i % 3; c++)
                {
                    var a = c * 2.4f + i;
                    var p = top + new Vector3(MathF.Cos(a) * 0.28f, -0.45f - (c % 2) * 0.12f, MathF.Sin(a) * 0.28f);
                    mb.Sphere(p, new Vector3(0.15f, 0.17f, 0.15f), 4, 6, nut);
                }
                var (mesh, materials) = mb.BuildMesh($"MapPlus palm {i + 1}");
                list.Add((mesh, materials, height, lean));
            }
            return list;
        }

        /// <summary>The trunk: rings of slightly different girth along a gentle curve. Returns the top.</summary>
        private static Vector3 Trunk(MeshBuilder mb, float height, float lean, Material bark, Material rings)
        {
            const int n = 14;
            Vector3 Spine(float t) => new(lean * MathF.Pow(t, 1.7f), height * t, 0f);
            for (var k = 0; k < n; k++)
            {
                var t0 = k / (float)n;
                var t1 = (k + 1) / (float)n;
                var r0 = 0.31f - 0.13f * t0 + (k == 0 ? 0.08f : 0f);
                var r1 = 0.31f - 0.13f * t1;
                mb.Cylinder(Spine(t0), Spine(t1), r0 + 0.02f, r1, 8, k % 2 == 0 ? bark : rings, false, true);
            }
            return Spine(1f);
        }

        /// <summary>
        /// A frond: a midrib arching out and down, with leaflets hanging either side as a serrated, faceted blade.
        /// </summary>
        private static void Frond(MeshBuilder mb, Vector3 start, float azimuth, float elevation, float length, Material m, float droop, float widthScale = 1f)
        {
            const int segments = 9;
            var a = azimuth * MathF.PI / 180f;
            var e = elevation * MathF.PI / 180f;
            var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            var side = new Vector3(-dir.z, 0f, dir.x);
            Vector3 Rib(float s) => start + dir * (length * MathF.Cos(e) * s) + Vector3.up * (length * (MathF.Sin(e) * s - droop * s * s));
            var prevRib = Rib(0f);
            var prevL = prevRib;
            var prevR = prevRib;
            for (var i = 1; i <= segments; i++)
            {
                var s = i / (float)segments;
                var rib = Rib(s);
                var w = 0.62f * widthScale * MathF.Pow(MathF.Sin(MathF.PI * Math.Min(1f, s * 1.08f)), 0.75f);
                if (i % 2 == 1)
                    w *= 0.62f; // serrated outline: leaflet tips and gaps
                var hang = Vector3.down * (w * 0.45f);
                var l = rib + side * w + hang;
                var r = rib - side * w + hang;
                var up = Vector3.up + (rib - prevRib) * 0.01f;
                mb.Quad(m, prevRib, rib, l, prevL, up, true);
                mb.Quad(m, prevRib, prevR, r, rib, up, true);
                prevRib = rib;
                prevL = l;
                prevR = r;
            }
        }
    }
}
