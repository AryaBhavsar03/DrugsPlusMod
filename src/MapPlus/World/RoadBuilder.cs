using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// Lays roads out of copies of the game's own road pieces (Map/Hyland Point/Roads). Pieces are 10 m wide
    /// (6 m of asphalt and a 2 m sidewalk each side) and sit on a 10 m grid. In a piece's own frame a straight runs
    /// along z; a T-intersection is open to +x, -x and -z; a cap closes the road toward +z (its open side is -z)
    /// and is 5 m long; a bend joins +x and -z.
    /// </summary>
    internal sealed class RoadBuilder
    {
        public enum Piece { Straight, T, Cap, X, Bend }

        private static readonly Dictionary<Piece, string> TemplatePaths = new()
        {
            [Piece.Straight] = "Map/Hyland Point/Roads/Road straight 10m",
            [Piece.T] = "Map/Hyland Point/Roads/T-Intersection",
            [Piece.Cap] = "Map/Hyland Point/Roads/Road Cap",
            [Piece.X] = "Map/Hyland Point/Roads/X-Intersection",
            [Piece.Bend] = "Map/Hyland Point/Roads/Road bend 10m",
        };

        private readonly Transform _parent;
        private readonly MelonLogger.Instance _log;
        private readonly Dictionary<Piece, List<GameObject>> _templates = new();
        private readonly Dictionary<Piece, int> _next = new();

        /// <summary>Every placed piece: kind, centre, yaw (for the map art and the navmesh).</summary>
        public readonly List<(Piece Kind, Vector3 Center, float Yaw)> Placed = new();

        /// <summary>
        /// Every complete piece of each kind lying square on the grid is a template; copies take them in turn. The
        /// copy maths takes out each original's own position and turn, and <see cref="CopyDrawer"/> draws the copies.
        /// </summary>
        public RoadBuilder(Transform parent, MelonLogger.Instance log)
        {
            _parent = parent;
            _log = log;
            var roads = GameObject.Find("Map/Hyland Point/Roads");
            foreach (var (piece, path) in TemplatePaths)
            {
                var name = path.Substring(path.LastIndexOf('/') + 1);
                var pool = roads == null ? new List<Transform>() : Enumerable.Range(0, roads.transform.childCount)
                    .Select(i => roads.transform.GetChild(i))
                    .Where(t => t.gameObject.activeInHierarchy && (t.name == name || t.name.StartsWith(name + " (")))
                    .ToList();
                // Only complete, plain pieces: many originals lack a sidewalk (where a plaza meets the road) or carry
                // extras (single sidewalk slabs, ramps, parking lines), and those made the roads look patched. The
                // usual make-up of each kind is the most common set of parts among its pieces.
                var signatures = pool.ToDictionary(t => t.Pointer, Signature);
                var usual = pool.Count == 0 ? null : pool.GroupBy(t => signatures[t.Pointer]).OrderByDescending(g => g.Count()).First().Key;
                var templates = pool.Where(t => signatures[t.Pointer] == usual && Square(t)).Select(t => t.gameObject).ToList();
                if (pool.Count == 0)
                    log.Warning($"Road template '{name}' not found.");
                else
                    log.Msg($"Road pieces '{name}': {templates.Count} of {pool.Count} complete and laid out the usual way ({(templates.Count > 0 ? Signature(templates[0].transform, false) : "-")}).");
                _templates[piece] = templates;
                _next[piece] = 0;
            }
        }

        /// <summary>
        /// Only pieces lying square on the town's grid: level, unscaled and turned a whole number of right angles.
        /// Copies of the game's diagonal and sloped pieces came out turned (their baked geometry does not follow
        /// their transforms the way the grid pieces' does).
        /// </summary>
        private static bool Square(Transform t)
        {
            var e = t.eulerAngles;
            var s = t.lossyScale;
            static bool Near(float a, float b, float tolerance) => System.Math.Abs(a - b) < tolerance;
            var yaw = e.y % 90f;
            return (Near(e.x, 0f, 0.5f) || Near(e.x, 360f, 0.5f)) && (Near(e.z, 0f, 0.5f) || Near(e.z, 360f, 0.5f)) &&
                   (yaw < 0.5f || yaw > 89.5f) && Near(s.x, 1f, 0.01f) && Near(s.y, 1f, 0.01f) && Near(s.z, 1f, 0.01f);
        }

        /// <summary>
        /// A piece's make-up: its drawn parts, leaving out crack decals, low-detail meshes and guard rails, with
        /// where each sits in the piece (some of the game's diagonal roads turn the mesh inside the piece rather
        /// than the piece itself, and copies of those came out crooked).
        /// </summary>
        private static string Signature(Transform piece) => Signature(piece, true);

        private static string Signature(Transform piece, bool withLayout)
        {
            var parts = new List<string>();
            var inverse = Quaternion.Inverse(piece.rotation);
            foreach (var r in piece.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled)
                    continue;
                var path = r.name;
                for (var p = r.transform.parent; p != null && p != piece; p = p.parent)
                    path = p.name + "/" + path;
                if (path.Contains("/Cracks/") || path.Contains("_lowres") || path.Contains("_LOD") || path.Contains("Road safety barrier"))
                    continue;
                if (withLayout)
                {
                    var at = piece.InverseTransformPoint(r.transform.position);
                    var turn = (inverse * r.transform.rotation).eulerAngles;
                    path += $" @{Tidy(at.x, 10f)},{Tidy(at.y, 10f)},{Tidy(at.z, 10f)} {Tidy(Mathf.Round(turn.x) % 360f, 1f)},{Tidy(Mathf.Round(turn.y) % 360f, 1f)},{Tidy(Mathf.Round(turn.z) % 360f, 1f)}";
                }
                parts.Add(path);
            }
            parts.Sort(string.CompareOrdinal);
            var s = piece.lossyScale;
            return (withLayout ? $"scale {Tidy(s.x, 100f)},{Tidy(s.y, 100f)},{Tidy(s.z, 100f)}: " : "") + string.Join(", ", parts);
        }

        /// <summary>A number rounded to 1/<paramref name="per"/>, written without a minus on zero.</summary>
        private static string Tidy(float v, float per)
        {
            var r = Mathf.Round(v * per) / per;
            return (r == 0f ? 0f : r).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Takes away one sidewalk of a placed piece (renderer and collider), on the side where
        /// <paramref name="side"/> says true for its centre: where a driveway crosses it.
        /// </summary>
        public int RemoveSidewalk(GameObject piece, System.Func<Vector3, bool> side)
        {
            var removed = 0;
            foreach (var r in piece.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("SideWalk", System.StringComparison.OrdinalIgnoreCase) || !side(r.transform.position))
                    continue;
                r.enabled = false;
                foreach (var c in r.GetComponentsInChildren<Collider>(true))
                    c.enabled = false;
                removed++;
            }
            return removed;
        }

        public GameObject Place(Piece piece, Vector3 center, float yaw)
        {
            if (!_templates.TryGetValue(piece, out var pool) || pool.Count == 0)
                return null;
            // The next original that is still on (the straight Sunset Drive's T replaces is not)
            var index = _next[piece];
            var template = ObjectCloner.NextFree(pool, ref index);
            _next[piece] = index;
            if (template == null)
            {
                _log.Warning($"Road pieces: no free '{piece}' left for ({center.x:0}, {center.z:0}).");
                return null;
            }
            var go = ObjectCloner.Clone(template, center, Quaternion.Euler(0f, yaw, 0f), _parent, $"{piece} {center.x:0},{center.z:0}", PrepareCopy);
            Placed.Add((piece, center, yaw));
            return go;
        }

        /// <summary>Flat pieces only, and none of the guard rails some bends carry (they stand by cliffs).</summary>
        private static void PrepareCopy(GameObject go)
        {
            ObjectCloner.FlattenLods(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("Road safety barrier")).ToArray())
                t.gameObject.SetActive(false);
        }

        /// <summary>Straights from <paramref name="from"/> to <paramref name="to"/> (piece centres, 10 m apart, along x or z).</summary>
        public void Run(Vector3 from, Vector3 to)
        {
            var d = to - from;
            var steps = Mathf.RoundToInt(d.magnitude / 10f);
            var yaw = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? 90f : 0f;
            for (var i = 0; i <= steps; i++)
                Place(Piece.Straight, Vector3.Lerp(from, to, steps == 0 ? 0f : i / (float)steps), yaw);
        }
    }
}
