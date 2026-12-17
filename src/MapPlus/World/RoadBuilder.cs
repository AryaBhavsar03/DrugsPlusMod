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
    /// and is 5 m long.
    /// </summary>
    internal sealed class RoadBuilder
    {
        public enum Piece { Straight, T, Cap, X }

        private static readonly Dictionary<Piece, string> TemplatePaths = new()
        {
            [Piece.Straight] = "Map/Hyland Point/Roads/Road straight 10m",
            [Piece.T] = "Map/Hyland Point/Roads/T-Intersection",
            [Piece.Cap] = "Map/Hyland Point/Roads/Road Cap",
            [Piece.X] = "Map/Hyland Point/Roads/X-Intersection",
        };

        private readonly Transform _parent;
        private readonly Dictionary<Piece, GameObject> _templates = new();

        /// <summary>Every placed piece: kind, centre, yaw (for the map art and the navmesh).</summary>
        public readonly List<(Piece Kind, Vector3 Center, float Yaw)> Placed = new();

        public RoadBuilder(Transform parent, MelonLogger.Instance log)
        {
            _parent = parent;
            var roads = GameObject.Find("Map/Hyland Point/Roads");
            foreach (var (piece, path) in TemplatePaths)
            {
                var name = path.Substring(path.LastIndexOf('/') + 1);
                // The first child with this exact name or "name (n)" that is active (some originals are disabled)
                var template = roads == null ? null : Enumerable.Range(0, roads.transform.childCount)
                    .Select(i => roads.transform.GetChild(i))
                    .FirstOrDefault(t => t.gameObject.activeInHierarchy && (t.name == name || t.name.StartsWith(name + " (")));
                if (template == null)
                    log.Warning($"Road template '{name}' not found.");
                else
                    _templates[piece] = template.gameObject;
            }
        }

        public GameObject Place(Piece piece, Vector3 center, float yaw)
        {
            if (!_templates.TryGetValue(piece, out var template))
                return null;
            var go = ObjectCloner.Clone(template, center, Quaternion.Euler(0f, yaw, 0f), _parent, $"{piece} {center.x:0},{center.z:0}");
            ObjectCloner.FlattenLods(go);
            Placed.Add((piece, center, yaw));
            return go;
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
