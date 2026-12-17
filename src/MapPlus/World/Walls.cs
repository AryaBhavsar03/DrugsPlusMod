using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// Straight walls with openings (doors, windows, shop glass, dock doors), built into a <see cref="MeshBuilder"/>
    /// in the structure's own frame: the solid parts become boxes with colliders, windows get a pane and a frame.
    /// </summary>
    internal static class Walls
    {
        public enum Kind { Door, Window, Shopfront, Dock }

        public readonly struct Opening
        {
            public readonly float From, To, Bottom, Top;
            public readonly Kind Kind;

            public Opening(float from, float to, float bottom, float top, Kind kind)
            {
                From = from;
                To = to;
                Bottom = bottom;
                Top = top;
                Kind = kind;
            }
        }

        public sealed class Style
        {
            public Material Wall, Frame, Glass, Shutter, Shutters;
            public float Thickness = 0.3f;
            /// <summary>Colour of window shutters either side of windows (none if null).</summary>
            public bool ShuttersOnWindows;
        }

        /// <summary>
        /// A wall from <paramref name="a"/> to <paramref name="b"/> (floor plan points, along x or z), from
        /// <paramref name="y0"/> to <paramref name="y1"/>; openings are measured in metres from <paramref name="a"/>.
        /// <paramref name="outward"/> is the side windows' frames and shutters stand out on.
        /// </summary>
        public static void Build(MeshBuilder mb, Vector2 a, Vector2 b, float y0, float y1, Style style, Vector2 outward, params Opening[] openings)
        {
            var length = (b - a).magnitude;
            var dir = (b - a) / length;
            var t = style.Thickness;
            var o = new Vector3(outward.x, 0f, outward.y);
            var yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg - 90f; // box x runs along the wall
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float s, float y) => new(a.x + dir.x * s, y, a.y + dir.y * s);

            void Solid(float s0, float s1, float ya, float yb)
            {
                if (s1 - s0 < 0.01f || yb - ya < 0.01f)
                    return;
                var c = At((s0 + s1) / 2f, (ya + yb) / 2f);
                mb.Box(c, new Vector3(s1 - s0, yb - ya, t), style.Wall, true, rot);
            }

            // Split the wall at every opening edge; each piece is solid, or solid above and below an opening
            var cuts = new SortedSet<float> { 0f, length };
            foreach (var op in openings)
            {
                cuts.Add(Math.Max(0f, op.From));
                cuts.Add(Math.Min(length, op.To));
            }
            var edges = cuts.ToList();
            for (var i = 0; i < edges.Count - 1; i++)
            {
                var s0 = edges[i];
                var s1 = edges[i + 1];
                // every opening over this stretch (windows stacked storey above storey), solid between them
                var mid = (s0 + s1) / 2f;
                var y = y0;
                foreach (var hole in openings.Where(op => mid > op.From && mid < op.To).OrderBy(op => op.Bottom))
                {
                    Solid(s0, s1, y, Math.Max(y, hole.Bottom));
                    y = Math.Max(y, hole.Top);
                }
                Solid(s0, s1, y, y1);
            }

            foreach (var op in openings)
            {
                var w = op.To - op.From;
                var h = op.Top - op.Bottom;
                var center = At((op.From + op.To) / 2f, (op.Bottom + op.Top) / 2f);
                switch (op.Kind)
                {
                    case Kind.Window:
                    case Kind.Shopfront:
                    {
                        mb.Box(center, new Vector3(w, h, 0.04f), style.Glass, true, rot);
                        // frame: sill, head, jambs (and mullions on shop glass), standing out a little
                        var f = 0.09f;
                        var face = center + o * (t / 2f);
                        mb.Box(face + Vector3.up * (h / 2f), new Vector3(w + 2f * f, f, 0.12f), style.Frame, false, rot);
                        mb.Box(face - Vector3.up * (h / 2f), new Vector3(w + 2f * f, f * 1.4f, 0.18f), style.Frame, false, rot);
                        var side = new Vector3(dir.x, 0f, dir.y);
                        mb.Box(face + side * (w / 2f), new Vector3(f, h, 0.12f), style.Frame, false, rot);
                        mb.Box(face - side * (w / 2f), new Vector3(f, h, 0.12f), style.Frame, false, rot);
                        var bars = op.Kind == Kind.Shopfront ? Math.Max(1, (int)(w / 1.6f)) : 1;
                        for (var k = 1; k < bars + (op.Kind == Kind.Window ? 1 : 0); k++)
                            mb.Box(face + side * (-w / 2f + w * k / (op.Kind == Kind.Window ? 2f : bars)), new Vector3(f * 0.7f, h, 0.08f), style.Frame, false, rot);
                        if (op.Kind == Kind.Window)
                            mb.Box(face, new Vector3(w, f * 0.7f, 0.08f), style.Frame, false, rot);
                        if (op.Kind == Kind.Window && style.ShuttersOnWindows && style.Shutters != null)
                        {
                            var sw = Math.Min(0.55f, w * 0.45f);
                            mb.Box(face + o * 0.03f + side * (w / 2f + f + sw / 2f), new Vector3(sw, h, 0.05f), style.Shutters, false, rot);
                            mb.Box(face + o * 0.03f - side * (w / 2f + f + sw / 2f), new Vector3(sw, h, 0.05f), style.Shutters, false, rot);
                        }
                        break;
                    }
                    case Kind.Dock:
                    {
                        // a closed roll-up door: ribbed slats, a hood, rubber bumpers and a dock light
                        var slats = (int)(h / 0.3f);
                        for (var k = 0; k < slats; k++)
                            mb.Box(At((op.From + op.To) / 2f, op.Bottom + (k + 0.5f) * h / slats) + o * 0.02f, new Vector3(w, h / slats - 0.03f, 0.06f), style.Shutter, false, rot);
                        mb.Box(At((op.From + op.To) / 2f, op.Bottom + (h / 2f)), new Vector3(w, h, 0.05f), style.Shutter, true, rot);
                        mb.Box(At((op.From + op.To) / 2f, op.Top + 0.25f) + o * (t / 2f + 0.15f), new Vector3(w + 0.3f, 0.5f, 0.3f), style.Frame, false, rot);
                        var side = new Vector3(dir.x, 0f, dir.y);
                        foreach (var sgn in new[] { -1f, 1f })
                        {
                            mb.Box(At((op.From + op.To) / 2f, op.Bottom - 0.35f) + side * (sgn * (w / 2f - 0.3f)) + o * (t / 2f + 0.06f), new Vector3(0.25f, 0.35f, 0.12f), Materials.Metal, false, rot);
                            mb.Box(At((op.From + op.To) / 2f, op.Bottom + h / 2f) + side * (sgn * (w / 2f + 0.12f)) + o * (t / 2f + 0.1f), new Vector3(0.22f, h + 0.4f, 0.2f), Materials.Metal, false, rot);
                        }
                        break;
                    }
                }
            }
        }
    }
}
