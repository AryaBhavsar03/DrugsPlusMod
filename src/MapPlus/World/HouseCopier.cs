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
            return new Built
            {
                Lot = lot,
                Building = building,
                Root = copy,
                Center = new Vector2(c.x, c.z),
                Size = new Vector2(half.x * 2f, half.z * 2f),
                Yaw = yaw,
                Door = doorWorld,
            };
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
