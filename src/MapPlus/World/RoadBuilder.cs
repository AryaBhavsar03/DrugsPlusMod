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
        private readonly Dictionary<Piece, List<GameObject>> _templates = new();
        private readonly Dictionary<Piece, int> _next = new();

        /// <summary>Every placed piece: kind, centre, yaw (for the map art and the navmesh).</summary>
        public readonly List<(Piece Kind, Vector3 Center, float Yaw)> Placed = new();

        /// <summary>
        /// Every active piece of each kind is a template, and each copy is made from a different one: copies of the
        /// same static-batched piece share one slice of the combined mesh, and the renderer draws such a slice only
        /// once (all but a few straights vanished). The copy maths takes out each original's own turn and slope.
        /// </summary>
        public RoadBuilder(Transform parent, MelonLogger.Instance log)
        {
            _parent = parent;
            var roads = GameObject.Find("Map/Hyland Point/Roads");
            foreach (var (piece, path) in TemplatePaths)
            {
                var name = path.Substring(path.LastIndexOf('/') + 1);
                var pool = roads == null ? new List<Transform>() : Enumerable.Range(0, roads.transform.childCount)
                    .Select(i => roads.transform.GetChild(i))
                    .Where(t => t.gameObject.activeInHierarchy && (t.name == name || t.name.StartsWith(name + " (")))
                    .ToList();
                // Only plain pieces: some originals carry extras (single sidewalk slabs, barriers) that would come along
                var plain = pool.Count == 0 ? 0 : pool.GroupBy(t => t.childCount).OrderByDescending(g => g.Count()).First().Key;
                var templates = pool.Where(t => t.childCount == plain).Select(t => t.gameObject)
                    .ToList();
                if (pool.Count == 0)
                    log.Warning($"Road template '{name}' not found.");
                _templates[piece] = templates;
                _next[piece] = 0;
            }
        }

        public GameObject Place(Piece piece, Vector3 center, float yaw)
        {
            if (!_templates.TryGetValue(piece, out var pool) || pool.Count == 0)
                return null;
            // (skipping any original switched off since, such as the straight Sunset Drive's T replaces)
            GameObject template = null;
            for (var tries = 0; tries < pool.Count && (template == null || !template.activeInHierarchy); tries++)
                template = pool[_next[piece]++ % pool.Count];
            if (template == null || !template.activeInHierarchy)
                return null;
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
