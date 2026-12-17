using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Doors;
using Il2CppScheduleOne.Map;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// The beach houses are the game's own houses (Suburbia's clapboard houses with their porches and dormers,
    /// a Westville cottage, a cabin), each copied once to its lot, turned to face its street and repainted in
    /// beach colours: the siding, trim and roof materials are tinted the way the game makes its own colour
    /// variants. Each copy becomes a building of its own (its address, a new GUID, its own front door).
    /// </summary>
    internal static class HouseCopier
    {
        public sealed class Built
        {
            public Town.Lot Lot;
            public NPCEnterableBuilding Building;
            public GameObject Root;
            /// <summary>The house's footprint (world centre, size along its own axes, yaw) for the map.</summary>
            public Vector2 Center, Size;
            public float Yaw;
            public Vector3 Door;
            /// <summary>The whole lot the copy covers, yard things included (world centre, size along its axes): kept level.</summary>
            public Vector2 PlotCenter, PlotSize;
        }

        public static readonly List<Built> Houses = new();

        // Parts of a lot that are not the house: they stay behind (fences belong to the old lot lines)
        private static readonly string[] Hidden = { "Fence", "Graffiti", "Grime", "Basketball hoop" };
        private static readonly string[] NotHouse = { "Fence", "Mailbox", "Impostor", "Area Light", "Round Outdoor Set", "Basketball", "Collider", "Graffiti", "Grime" };

        public static void Build(Transform parent, MelonLogger.Instance log)
        {
            Houses.Clear();
            foreach (var lot in Town.Lots)
            {
                try
                {
                    var built = BuildOne(lot, parent);
                    if (built != null)
                        Houses.Add(built);
                    else
                        log.Warning($"{lot.Name}: the game's house {lot.Template} was not found.");
                }
                catch (Exception e)
                {
                    log.Error($"{lot.Name}: {e}");
                }
            }
        }

        public static void Reset() => Houses.Clear();

        // Things in a yard (by name): the copies came from lots whose ground lay higher or lower than here
        private static readonly string[] YardWords =
        {
            "chair", "table", "bench", "outdoor", "grill", "bbq", "barbecue", "lounger", "umbrella", "parasol", "planter", "pot",
            "bin", "trash", "cooler", "bike", "bicycle", "swing", "toy", "hose", "wheelbarrow", "mower", "crate", "barrel", "bucket",
            "flamingo", "gnome", "firepit", "fire pit", "hammock", "tire", "wagon", "picnic", "plant", "bush", "shrub", "rock", "log",
        };

        // ... but never wall lights, signs, windows or doors, which hang above the ground on purpose
        private static readonly string[] NotYard = { "light", "lamp", "spot", "sign", "window", "door", "wall", "roof", "gutter", "logo", "clock" };

        /// <summary>
        /// Once the land is raised: every yard thing of every house that stands on the ground (nothing of the house
        /// under it, its own colliders aside) is set down on it, so no garden chair floats or sinks.
        /// </summary>
        public static void SettleYards(MelonLogger.Instance log)
        {
            var terrain = LayerMask.NameToLayer("Terrain");
            var moved = 0;
            foreach (var h in Houses)
            {
                var settled = new List<Transform>();
                foreach (var t in h.Root.GetComponentsInChildren<Transform>(false))
                {
                    if (t == h.Root.transform || settled.Any(s => t.IsChildOf(s)))
                        continue;
                    var n = t.name.ToLowerInvariant();
                    if (!YardWords.Any(n.Contains) || NotYard.Any(n.Contains))
                        continue;
                    var renderers = t.GetComponentsInChildren<Renderer>(false);
                    if (renderers.Length == 0)
                        continue;
                    var b = renderers[0].bounds;
                    foreach (var r in renderers)
                        b.Encapsulate(r.bounds);
                    if (b.extents.x > 3f || b.extents.z > 3f || b.extents.y > 3f)
                        continue;
                    var own = new HashSet<IntPtr>(t.GetComponentsInChildren<Collider>(true).Select(c => c.Pointer));
                    RaycastHit? under = null;
                    foreach (var hit in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 1.5f, b.center.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!own.Contains(hit.collider.Pointer) && (under == null || hit.distance < under.Value.distance))
                            under = hit;
                    if (under == null || under.Value.collider.gameObject.layer != terrain)
                        continue;
                    var gap = b.min.y - under.Value.point.y;
                    if (Math.Abs(gap) < 0.06f || Math.Abs(gap) > 2f)
                        continue;
                    ObjectCloner.MovePart(t, Vector3.down * gap);
                    settled.Add(t);
                    moved++;
                }
            }
            log.Msg($"Sunset Shores yards: {moved} yard things set down on the ground.");
        }

        private static Built BuildOne(Town.Lot lot, Transform parent)
        {
            var original = GameObject.Find(lot.Template);
            if (original == null)
                return null;
            var root = original.transform;

            // The house's footprint and front door in its own frame, measured on the original
            var min = new Vector3(float.MaxValue, 0f, float.MaxValue);
            var max = new Vector3(float.MinValue, 0f, float.MinValue);
            foreach (var r in original.GetComponentsInChildren<Renderer>(true))
            {
                if (NotHouse.Any(n => r.name.Contains(n) || Ancestors(r.transform, root).Any(a => a.name.Contains(n))))
                    continue;
                var b = r.bounds;
                if (b.size.y < 0.5f || b.size.x > 40f || b.size.z > 40f)
                    continue;
                foreach (var corner in Corners(b))
                {
                    var l = root.InverseTransformPoint(corner);
                    min = new Vector3(Math.Min(min.x, l.x), 0f, Math.Min(min.z, l.z));
                    max = new Vector3(Math.Max(max.x, l.x), 0f, Math.Max(max.z, l.z));
                }
            }
            var doorOriginal = original.GetComponentsInChildren<StaticDoor>(true).FirstOrDefault();
            var center = (min + max) * 0.5f;
            var half = (max - min) * 0.5f;
            var doorLocal = doorOriginal != null ? root.InverseTransformPoint(doorOriginal.transform.position) : center + Vector3.forward * half.z;
            // The front is the side the door is on
            var dx = (doorLocal.x - center.x) / Math.Max(half.x, 0.1f);
            var dz = (doorLocal.z - center.z) / Math.Max(half.z, 0.1f);
            Vector3 frontDir;
            if (Math.Abs(dx) > Math.Abs(dz))
                frontDir = dx > 0f ? Vector3.right : Vector3.left;
            else
                frontDir = dz > 0f ? Vector3.forward : Vector3.back;
            var frontYaw = Mathf.Atan2(frontDir.x, frontDir.z) * Mathf.Rad2Deg;
            var frontFace = center + Vector3.Scale(frontDir, half);

            // Place it: its front faces the street, its front face on the lot's front line
            var yaw = lot.Facing - frontYaw;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var position = new Vector3(lot.Front.x, Layout.GroundY, lot.Front.y) - rotation * new Vector3(frontFace.x, 0f, frontFace.z);

            NPCEnterableBuilding building = null;
            var copy = ObjectCloner.Clone(original, position, rotation, ObjectCloner.StagingRoot, lot.Name, go =>
            {
                ObjectCloner.StripGameplay(go, "NPCEnterableBuilding", "StaticDoor");
                foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && Hidden.Any(h => t.name.StartsWith(h))).ToArray())
                    t.gameObject.SetActive(false);
                Repaint(go, lot);

                building = go.GetComponent<NPCEnterableBuilding>() ?? go.AddComponent<NPCEnterableBuilding>();
                building.BuildingName = lot.Name;
                building.BakedGUID = SunsetShores.StableGuid("mapplus:building:" + lot.Name).ToString();
                var doors = go.GetComponentsInChildren<StaticDoor>(true).ToArray();
                building.Doors = new Il2CppReferenceArray<StaticDoor>(doors);
                foreach (var door in doors)
                    door.Building = building;
            });
            copy.transform.SetParent(parent, true); // wakes it up

            var doorWorld = copy.GetComponentsInChildren<StaticDoor>(true).FirstOrDefault()?.transform.position ?? new Vector3(lot.Front.x, 0f, lot.Front.y);
            var c = position + rotation * center;
            var (plotCenter, plotSize) = Plot(copy, center, half);
            return new Built
            {
                Lot = lot,
                Building = building,
                Root = copy,
                Center = new Vector2(c.x, c.z),
                Size = new Vector2(half.x * 2f, half.z * 2f),
                Yaw = yaw,
                Door = doorWorld,
                PlotCenter = plotCenter,
                PlotSize = plotSize,
            };
        }

        /// <summary>Everything the placed copy draws (porches, steps, yard furniture), as a rectangle in its own frame.</summary>
        private static (Vector2 Center, Vector2 Size) Plot(GameObject copy, Vector3 houseCenter, Vector3 houseHalf)
        {
            var root = copy.transform;
            var min = houseCenter - houseHalf;
            var max = houseCenter + houseHalf;
            foreach (var r in copy.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r.name.Contains("Impostor") || r.name.Contains("Area Light"))
                    continue;
                var b = r.bounds;
                if (b.size.x > 40f || b.size.z > 40f)
                    continue;
                foreach (var corner in Corners(b))
                {
                    var l = root.InverseTransformPoint(corner);
                    min = new Vector3(Math.Min(min.x, l.x), 0f, Math.Min(min.z, l.z));
                    max = new Vector3(Math.Max(max.x, l.x), 0f, Math.Max(max.z, l.z));
                }
            }
            var c = root.TransformPoint((min + max) * 0.5f);
            return (new Vector2(c.x, c.z), new Vector2(max.x - min.x, max.z - min.z));
        }

        /// <summary>Beach colours: siding, trim and roof materials become tinted copies.</summary>
        private static void Repaint(GameObject go, Town.Lot lot)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (m == null)
                        continue;
                    var n = m.name;
                    Color? color = null;
                    if (n.StartsWith("Walls") || n.StartsWith("Planks") || n.StartsWith("Siding") || n.StartsWith("Bricks"))
                        color = lot.Walls;
                    else if (n.StartsWith("Miscellaneous") || n.StartsWith("Wood_Shutters") || n.StartsWith("Trim"))
                        color = lot.Trim;
                    else if (n.StartsWith("Roof"))
                        color = lot.Roof;
                    if (color == null)
                        continue;
                    materials[i] = Materials.Tinted(m, color.Value);
                    changed = true;
                }
                if (changed)
                    r.sharedMaterials = materials;
            }
        }

        private static IEnumerable<Transform> Ancestors(Transform t, Transform root)
        {
            for (var p = t.parent; p != null && p != root; p = p.parent)
                yield return p;
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            var mn = b.min;
            var mx = b.max;
            yield return new Vector3(mn.x, 0f, mn.z);
            yield return new Vector3(mx.x, 0f, mn.z);
            yield return new Vector3(mn.x, 0f, mx.z);
            yield return new Vector3(mx.x, 0f, mx.z);
        }
    }
}
