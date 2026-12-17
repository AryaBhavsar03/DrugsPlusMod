using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Money;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.World
{
    /// <summary>
    /// The Shore Stop: a gas station and a hardware store in one building in the middle of the loop. The Gas-Mart
    /// half faces Sunset Drive across the game's own canopy and pumps; the Handy Hank's half has its own door on
    /// the north side and four loading docks on the south. Inside: the game's Gas-Mart shelving, warehouse racks
    /// for the hardware, two counters and one of the game's ATMs.
    /// </summary>
    internal static class ShoreStop
    {
        /// <summary>Where each clerk stands (world) and which way they face.</summary>
        public static Vector3 GasMartClerk => World(4.6f, 0.05f, 15.3f);
        public const float GasMartClerkYaw = 180f;
        public static Vector3 HardwareClerk => World(18.4f, 0.05f, 14.6f);
        public const float HardwareClerkYaw = 90f;

        public static ATM Atm { get; private set; }

        /// <summary>The loading bays' vehicle detector (all four bays): both shops put bought goods into a vehicle parked there.</summary>
        public static Il2CppScheduleOne.DevUtilities.VehicleDetector LoadingBayDetector { get; private set; }
        public static GameObject Root { get; private set; }

        // The building's own frame: origin at the south-west corner of the store, x east, z north
        private static Vector3 Origin => new(Town.Store.xMin, Layout.GroundY, Town.Store.yMin);
        private static Vector3 World(float x, float y, float z) => Origin + new Vector3(x, y, z);
        private static Rect Local(Rect world) => new(world.x - Town.Store.xMin, world.y - Town.Store.yMin, world.width, world.height);

        private const float W = 33f, D = 17f, GasH = 5f, HardH = 6.6f, Split = 17f, DockZ = 6.4f;

        public static void Build(Transform parent, MelonLogger.Instance log)
        {
            Root = new GameObject("Shore Stop");
            Root.transform.SetParent(parent, false);
            BuildShell();
            BuildShelves();
            var copied = 0;
            copied += CopyCanopy(log);
            copied += CopySigns(log);
            copied += CopyInterior(log);
            CopyAtm(log);
            copied += CopyLoadingBays(log);
            log.Msg($"Shore Stop built ({copied} parts of the game's copied, ATM {(Atm != null ? "ready" : "missing")}).");
        }

        public static void Reset()
        {
            Atm = null;
            LoadingBayDetector = null;
            Root = null;
        }

        // ------------------------------------------------------------------------------------------ the building

        private static void BuildShell()
        {
            var mb = new MeshBuilder { UvMetres = 2.5f };
            var stucco = Materials.OffWhite;
            var red = Materials.Flat("gas-mart red", new Color(0.66f, 0.17f, 0.14f));
            var navy = Materials.Flat("hank's navy", new Color(0.13f, 0.19f, 0.29f));
            var steel = Materials.Flat("dock door steel", new Color(0.72f, 0.74f, 0.75f), 0.3f);
            var style = new Walls.Style { Wall = stucco, Frame = Materials.White, Glass = Materials.Glass, Shutter = steel };
            var hardStyle = new Walls.Style { Wall = Materials.Flat("hank's siding", new Color(0.82f, 0.78f, 0.66f)), Frame = Materials.Metal, Glass = Materials.Glass, Shutter = steel };

            // Gas-Mart half: shop glass and the doors on Sunset Drive (west)
            Walls.Build(mb, new Vector2(0f, 0f), new Vector2(0f, D), 0f, GasH, style, Vector2.left,
                new Walls.Opening(1.6f, 6.9f, 0.6f, 3.3f, Walls.Kind.Shopfront),
                new Walls.Opening(7f, 10f, 0f, 2.9f, Walls.Kind.Door),
                new Walls.Opening(10.1f, 15.4f, 0.6f, 3.3f, Walls.Kind.Shopfront));
            Walls.Build(mb, new Vector2(0f, D), new Vector2(Split, D), 0f, GasH, style, Vector2.up,
                new Walls.Opening(3f, 5f, 1.1f, 2.6f, Walls.Kind.Window), new Walls.Opening(10f, 12f, 1.1f, 2.6f, Walls.Kind.Window));
            Walls.Build(mb, new Vector2(0f, 0f), new Vector2(Split, 0f), 0f, GasH, style, Vector2.down,
                new Walls.Opening(3f, 5f, 1.1f, 2.6f, Walls.Kind.Window), new Walls.Opening(9f, 11f, 1.1f, 2.6f, Walls.Kind.Window));
            Walls.Build(mb, new Vector2(Split, 0f), new Vector2(Split, DockZ), 0f, GasH, style, Vector2.right);
            // Inside: the way through to the hardware hall
            Walls.Build(mb, new Vector2(Split, DockZ), new Vector2(Split, D), 0f, GasH, style, Vector2.left,
                new Walls.Opening(2.6f, 6.6f, 0f, 3f, Walls.Kind.Door));

            // Handy Hank's half: taller, its door on the north side, the docks on the south
            Walls.Build(mb, new Vector2(Split, D), new Vector2(W, D), 0f, HardH, hardStyle, Vector2.up,
                new Walls.Opening(2f, 4.5f, 1f, 2.8f, Walls.Kind.Window),
                new Walls.Opening(5.6f, 8.2f, 0f, 2.9f, Walls.Kind.Door),
                new Walls.Opening(9.3f, 11.8f, 1f, 2.8f, Walls.Kind.Window));
            Walls.Build(mb, new Vector2(W, DockZ), new Vector2(W, D), 0f, HardH, hardStyle, Vector2.right,
                new Walls.Opening(0.4f, 1.6f, 0f, 2.3f, Walls.Kind.Door));
            Walls.Build(mb, new Vector2(Split, DockZ), new Vector2(W, DockZ), 0f, HardH, hardStyle, Vector2.down,
                new Walls.Opening(1.1f, 4.1f, 0f, 3.6f, Walls.Kind.Dock),
                new Walls.Opening(4.8f, 7.8f, 0f, 3.6f, Walls.Kind.Dock),
                new Walls.Opening(8.5f, 11.5f, 0f, 3.6f, Walls.Kind.Dock),
                new Walls.Opening(12.2f, 15.2f, 0f, 3.6f, Walls.Kind.Dock));

            // Floors, roofs, parapets, base band
            mb.Block(new Vector3(0.15f, -0.05f, 0.15f), new Vector3(Split, 0.06f, D - 0.15f), Materials.Tile);
            mb.Block(new Vector3(Split, -0.05f, DockZ + 0.15f), new Vector3(W - 0.15f, 0.06f, D - 0.15f), Materials.Concrete);
            mb.Block(new Vector3(-0.15f, GasH, -0.15f), new Vector3(Split + 0.15f, GasH + 0.25f, D + 0.15f), Materials.DarkConcrete);
            mb.Block(new Vector3(Split - 0.15f, HardH, DockZ - 0.15f), new Vector3(W + 0.15f, HardH + 0.25f, D + 0.15f), Materials.DarkConcrete);
            Parapet(mb, new Vector2(-0.15f, -0.15f), new Vector2(Split + 0.15f, D + 0.15f), GasH, red);
            Parapet(mb, new Vector2(Split - 0.15f, DockZ - 0.15f), new Vector2(W + 0.15f, D + 0.15f), HardH, navy);
            mb.Block(new Vector3(-0.2f, 0f, -0.2f), new Vector3(Split + 0.2f, 0.5f, -0.1f), Materials.DarkConcrete, false);
            mb.Block(new Vector3(-0.2f, 0f, -0.2f), new Vector3(-0.1f, 0.5f, 1.6f), Materials.DarkConcrete, false);

            // A canopy over the Gas-Mart doors, a sign band for the logo
            mb.Block(new Vector3(-1.6f, 3.3f, 6f), new Vector3(0f, 3.5f, 11f), red);
            mb.Block(new Vector3(-0.35f, 3.5f, 1.5f), new Vector3(-0.15f, 4.8f, 15.5f), red, false);

            // Counters: the Gas-Mart by its doors, Handy Hank's by the way through
            mb.Block(new Vector3(2.3f, 0f, 13.7f), new Vector3(6.9f, 1.05f, 14.6f), Materials.Flat("counter front", new Color(0.55f, 0.16f, 0.13f)));
            mb.Block(new Vector3(2.2f, 1.05f, 13.6f), new Vector3(7f, 1.12f, 14.7f), Materials.White);
            mb.Block(new Vector3(19.1f, 0f, 12.9f), new Vector3(20f, 1.05f, 16.3f), navy);
            mb.Block(new Vector3(19f, 1.05f, 12.8f), new Vector3(20.1f, 1.12f, 16.4f), Materials.White);

            // The whole block is paved out to the sidewalks: the forecourt from Sunset Drive to the store front,
            // walks along the south and north walls, a service lane down the east side
            var block = Local(Town.Block);
            var forecourt = Local(Town.Forecourt);
            mb.Block(new Vector3(forecourt.xMin, -0.04f, forecourt.yMin), new Vector3(forecourt.xMax, 0.02f, forecourt.yMax), Materials.Concrete, false);
            mb.Block(new Vector3(0f, -0.04f, block.yMin), new Vector3(Split, 0.02f, 0f), Materials.Concrete, false);
            mb.Block(new Vector3(0f, -0.04f, D), new Vector3(block.xMax, 0.02f, block.yMax), Materials.Concrete, false);

            // The dock apron: asphalt from the road (the sidewalk gives way to a driveway) to the docks and on up the
            // service lane, level with the road (the bays on it are the game's own, see CopyLoadingBays)
            var apron = Local(Town.DockApron);
            mb.Block(new Vector3(apron.xMin, -0.04f, apron.yMin), new Vector3(apron.xMax, 0.05f, DockZ), Materials.Asphalt, false);
            mb.Block(new Vector3(W, -0.04f, DockZ), new Vector3(block.xMax, 0.05f, D), Materials.Asphalt, false);

            // Rooftop units
            var unit = Materials.Flat("rooftop unit", new Color(0.66f, 0.67f, 0.66f), 0.3f);
            mb.Block(new Vector3(5f, GasH + 0.25f, 4f), new Vector3(7.4f, GasH + 1.3f, 6f), unit);
            mb.Block(new Vector3(10f, GasH + 0.25f, 9f), new Vector3(12.4f, GasH + 1.3f, 11f), unit);
            mb.Block(new Vector3(24f, HardH + 0.25f, 10f), new Vector3(27f, HardH + 1.5f, 12.5f), unit);

            mb.Build("Building", Root.transform, Origin, 0f);
        }

        private static void Parapet(MeshBuilder mb, Vector2 min, Vector2 max, float y, Material cap)
        {
            const float h = 0.8f, t = 0.3f;
            mb.Block(new Vector3(min.x, y, min.y), new Vector3(max.x, y + h, min.y + t), cap);
            mb.Block(new Vector3(min.x, y, max.y - t), new Vector3(max.x, y + h, max.y), cap);
            mb.Block(new Vector3(min.x, y, min.y), new Vector3(min.x + t, y + h, max.y), cap);
            mb.Block(new Vector3(max.x - t, y, min.y), new Vector3(max.x, y + h, max.y), cap);
        }

        // ------------------------------------------------------------------------------------------ copies of the game's

        private const string Central = "Map/Hyland Point/Region_Downtown/Gas Station/gas station/";

        /// <summary>The Downtown Gas-Mart's canopy, its supports and its pumps, on the forecourt (island along Sunset Drive).</summary>
        private static int CopyCanopy(MelonLogger.Instance log)
        {
            var platform = GameObject.Find(Central + "Platform");
            if (platform == null)
            {
                log.Warning("Gas-Mart canopy not found.");
                return 0;
            }
            var pivot = platform.transform.position;
            // the island's long side (its own z) runs north-south here
            var turn = -platform.transform.eulerAngles.y;
            // same height above the ground as at Downtown (its ground is at 0.05)
            var target = new Vector3(Town.Forecourt.center.x - 0.5f, Layout.GroundY + pivot.y - 0.05f, Town.Forecourt.center.y);
            var count = 0;
            foreach (var name in new[] { "Cover", "Support", "Support (1)", "Support (2)", "Platform", "Bowser", "Bowser (1)" })
            {
                var part = GameObject.Find(Central + name);
                if (part == null)
                    continue;
                ObjectCloner.CloneMoved(part, pivot, target, turn, Root.transform, "Canopy " + name,
                    go => ObjectCloner.StripGameplay(go));
                count++;
            }
            return count;
        }

        /// <summary>The Gas-Mart pole sign by the road, the Gas-Mart logo board over the doors, Handy Hank's board and lettering on the north side.</summary>
        private static int CopySigns(MelonLogger.Instance log)
        {
            var count = 0;
            var pole = GameObject.Find(Central + "Sign (1)");
            if (pole != null)
            {
                ObjectCloner.CloneMoved(pole, pole.transform.position, new Vector3(Town.WestX + Town.RoadHalf + 1.2f, pole.transform.position.y - 0.1f, Town.Forecourt.yMax - 1.5f), 0f, Root.transform, "Gas-Mart sign",
                    go => ObjectCloner.StripGameplay(go));
                count++;
            }
            var board = GameObject.Find("Map/Hyland Point/Region_Downtown/HardwardStore/Store/Sign (1)");
            if (board != null)
            {
                ObjectCloner.CloneMoved(board, board.transform.position, World(25f, 4.4f, D + 0.25f), 90f, Root.transform, "Handy Hank's sign", go => ObjectCloner.StripGameplay(go), 1.6f);
                count++;
            }
            return count;
        }

        /// <summary>The Downtown Gas-Mart's shelving and fridges (normally switched on when the player is near), in the Gas-Mart half.</summary>
        private static int CopyInterior(MelonLogger.Instance log)
        {
            var interior = GameObject.Find("Map/Hyland Point/Region_Downtown/Gas Station/gas station")?.transform.Find("Interior");
            if (interior == null)
            {
                log.Warning("Gas-Mart interior not found.");
                return 0;
            }
            var renderers = interior.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return 0;
            var b = renderers[0].bounds;
            foreach (var r in renderers)
                b.Encapsulate(r.bounds);
            var pivot = new Vector3(b.center.x, interior.position.y, b.center.z);
            // The Downtown store's front faces about yaw 150; this one faces west (270)
            var copy = ObjectCloner.CloneMoved(interior.gameObject, pivot, World(8.6f, 0.1f, 6.6f), 120f, Root.transform, "Gas-Mart interior", go => ObjectCloner.StripGameplay(go));
            copy.SetActive(true);
            return 1;
        }

        /// <summary>
        /// The hardware hall's shelving: three gondola runs of stock (paint, boxed tools, bags, fixings) and a lumber
        /// rack along the back wall, in the game's flat colours.
        /// </summary>
        private static void BuildShelves()
        {
            var mb = new MeshBuilder();
            var steel = Materials.Flat("shelving", new Color(0.32f, 0.36f, 0.42f), 0.3f);
            var board = Materials.Flat("shelf board", new Color(0.78f, 0.78f, 0.76f));
            var goods = new[]
            {
                Materials.Flat("stock red", new Color(0.74f, 0.2f, 0.16f)), Materials.Flat("stock yellow", new Color(0.92f, 0.74f, 0.18f)),
                Materials.Flat("stock blue", new Color(0.2f, 0.4f, 0.66f)), Materials.Flat("stock green", new Color(0.26f, 0.52f, 0.3f)),
                Materials.Flat("stock cardboard", new Color(0.66f, 0.52f, 0.36f)), Materials.Flat("stock white", new Color(0.9f, 0.9f, 0.88f)),
                Materials.Flat("stock orange", new Color(0.9f, 0.5f, 0.16f)),
            };
            var rng = new System.Random(42);
            foreach (var z in new[] { 9.4f, 12.1f, 14.8f })
            {
                const float x0 = 21.6f, x1 = 30.6f, depth = 0.9f, top = 2.1f;
                for (var x = x0; x <= x1 + 0.01f; x += 1.5f)
                    foreach (var side in new[] { -1f, 1f })
                        mb.Block(new Vector3(x - 0.04f, 0.06f, z + side * depth / 2f - 0.04f), new Vector3(x + 0.04f, top, z + side * depth / 2f + 0.04f), steel);
                mb.Block(new Vector3(x0, 0.06f, z - 0.03f), new Vector3(x1, top, z + 0.03f), steel);
                foreach (var y in new[] { 0.18f, 0.66f, 1.14f, 1.62f })
                {
                    mb.Block(new Vector3(x0, y, z - depth / 2f), new Vector3(x1, y + 0.04f, z + depth / 2f), board, y < 0.2f);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var x = x0 + 0.08f;
                        while (x < x1 - 0.3f)
                        {
                            var m = goods[rng.Next(goods.Length)];
                            var kind = rng.Next(3);
                            var cz = z + side * depth / 4f;
                            if (kind == 0)
                            {
                                // a row of paint cans
                                for (var k = 0; k < 3 && x < x1 - 0.3f; k++, x += 0.27f)
                                    mb.Cylinder(new Vector3(x + 0.12f, y + 0.04f, cz), new Vector3(x + 0.12f, y + 0.26f, cz), 0.11f, 0.11f, 8, m, true, false);
                            }
                            else
                            {
                                var w = 0.25f + (float)rng.NextDouble() * 0.35f;
                                var h = 0.15f + (float)rng.NextDouble() * 0.27f;
                                mb.Block(new Vector3(x, y + 0.04f, cz - 0.17f), new Vector3(x + w, y + 0.04f + h, cz + 0.17f), m, false);
                                x += w + 0.05f;
                            }
                            x += 0.04f;
                        }
                    }
                }
            }
            // lumber rack on the east wall: posts, arms and long boards
            var wood = Materials.Flat("lumber", new Color(0.78f, 0.64f, 0.44f));
            for (var z = 8.6f; z <= 16.3f; z += 1.9f)
            {
                mb.Block(new Vector3(W - 0.6f, 0.06f, z - 0.06f), new Vector3(W - 0.48f, 3f, z + 0.06f), steel);
                foreach (var y in new[] { 0.6f, 1.4f, 2.2f })
                    mb.Block(new Vector3(W - 1.4f, y, z - 0.04f), new Vector3(W - 0.48f, y + 0.06f, z + 0.04f), steel);
            }
            foreach (var y in new[] { 0.66f, 1.46f, 2.26f })
                for (var k = 0; k < 4; k++)
                    mb.Block(new Vector3(W - 1.35f + k * 0.2f, y, 8.4f), new Vector3(W - 1.2f + k * 0.2f, y + 0.09f + (k % 2) * 0.05f, 16.4f), wood);
            mb.Build("Hardware shelving", Root.transform, Origin, 0f);
        }

        /// <summary>
        /// One of the game's ATMs, inside by the doors. It keeps its ATM component (deposits and withdrawals are the
        /// game's own), with a new GUID; it is not networked, so it cannot be broken open.
        /// </summary>
        private const string DowntownGasStation = "Map/Hyland Point/Region_Downtown/Gas Station/gas station/";

        /// <summary>
        /// The game's own loading bays, one in front of each dock door: the painted bay with its vehicle detector, as
        /// beside the Downtown Gas-Mart, and two of its stocked pallet stands at the end of the row. One detector
        /// covers all four bays; both shops load what is bought into a vehicle parked in any of them.
        /// </summary>
        private static int CopyLoadingBays(MelonLogger.Instance log)
        {
            var bay = GameObject.Find(DowntownGasStation + "LoadingBay");
            if (bay == null)
            {
                log.Warning("The game's loading bay (Downtown Gas-Mart) was not found.");
                return 0;
            }
            var copied = 0;
            var centres = new[] { 2.6f, 6.3f, 10f, 13.7f }; // the dock doors, metres along the dock wall
            const float bayZ = DockZ - 2.65f;
            for (var i = 0; i < centres.Length; i++)
            {
                var copy = ObjectCloner.Clone(bay, World(Split + centres[i], 0.05f, bayZ), Quaternion.identity, Root.transform, $"Loading bay {i + 1}",
                    go => ObjectCloner.StripGameplay(go, "VehicleDetector"));
                var detector = copy.GetComponentInChildren<Il2CppScheduleOne.DevUtilities.VehicleDetector>(true);
                if (detector == null)
                    continue;
                if (LoadingBayDetector == null)
                {
                    LoadingBayDetector = detector;
                    var box = detector.GetComponent<BoxCollider>();
                    if (box != null)
                    {
                        box.center = detector.transform.InverseTransformPoint(World(Split + (centres[0] + centres[3]) / 2f, 1.05f, bayZ));
                        box.size = new Vector3(centres[3] - centres[0] + 2.6f, Mathf.Max(box.size.y, 2f), 5.2f);
                    }
                }
                else
                    Object.Destroy(detector.gameObject);
                copied++;
            }
            for (var i = 1; i <= 2; i++)
            {
                var stand = GameObject.Find(DowntownGasStation + $"PalletStand ({i})");
                if (stand == null)
                    continue;
                ObjectCloner.Clone(stand, World(W + 0.4f + (i - 1) * 1.95f, 0.05f, DockZ - 1.05f), Quaternion.identity, Root.transform, $"Pallet stand {i}",
                    go => ObjectCloner.StripGameplayParts(go));
                copied++;
            }
            return copied;
        }

        private static void CopyAtm(MelonLogger.Instance log)
        {
            var original = Object.FindObjectsOfType<ATM>().OrderBy(a => a.name).FirstOrDefault();
            if (original == null)
            {
                log.Warning("No ATM found to copy.");
                return;
            }
            ATM atm = null;
            var go = ObjectCloner.Clone(original.gameObject, World(0.75f, HeightAboveBase(original.transform) + 0.06f, 4.3f), Quaternion.Euler(0f, 90f, 0f), ObjectCloner.StagingRoot, "Shore Stop ATM",
                copy =>
                {
                    atm = copy.GetComponent<ATM>();
                    if (atm != null)
                        atm.BakedGUID = SunsetShores.StableGuid("mapplus:atm:shore-stop").ToString();
                    var rb = copy.GetComponent<Rigidbody>();
                    if (rb != null)
                        rb.isKinematic = true;
                },
                keep: c => c.GetIl2CppType().Name == "ATM");
            go.transform.SetParent(Root.transform, true);
            Atm = atm;
            ShoreStopAtmPatches.Ours = atm;
        }

        /// <summary>How far an object's origin is above the bottom of its model.</summary>
        private static float HeightAboveBase(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            var bottom = renderers.Length == 0 ? t.position.y : renderers.Min(r => r.bounds.min.y);
            return t.position.y - bottom;
        }
    }

    /// <summary>
    /// The Shore Stop's ATM is a local copy of the game's: breaking it open goes through the network, which a copy
    /// is not part of, so that one thing is switched off for it.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(ATM), "Impacted")]
    internal static class ShoreStopAtmPatches
    {
        public static ATM Ours;

        private static bool Prefix(ATM __instance) => Ours == null || __instance == null || __instance.Pointer != Ours.Pointer;
    }
}
