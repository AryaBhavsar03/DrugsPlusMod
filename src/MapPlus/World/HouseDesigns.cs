using UnityEngine;

namespace MapPlus.World
{
    /// <summary>
    /// Modern beach houses (flat roofs, white render, wood cladding, glass to the sea), drawn in a house's own
    /// frame: origin at the middle of the lot's street edge at ground level, +z toward the beach, the lot spanning
    /// x -Width/2..Width/2. Each design returns its boxes and where its front door goes.
    /// </summary>
    internal sealed class HouseDesign
    {
        public BoxBuilder Boxes = new();
        /// <summary>Front door position (bottom middle, on the street-facing wall) in the house frame.</summary>
        public Vector3 Door;
        /// <summary>Where the region's map art should draw the building (house frame, x/z min and max).</summary>
        public Rect Footprint;

        public enum Kind { Single, Couple, Mansion }

        /// <summary>The estate gate, in the mansion's frame: where Shore Drive ends (x 159 on a lot centred at 166).</summary>
        public const float MansionGateX = -7f;

        public static HouseDesign Build(Kind kind, float width, int variant) => kind switch
        {
            Kind.Single => Single(width, variant),
            Kind.Couple => Couple(width, variant),
            _ => Mansion(width),
        };

        private static Material Walls(int variant) => (variant % 3) switch
        {
            0 => Materials.White,
            1 => Materials.OffWhite,
            _ => Materials.Sand,
        };

        // ------------------------------------------------------------------------------------------ pieces

        /// <summary>A storey: a wall box with a window band facing the beach (+z) and one facing the street.</summary>
        private static void Storey(BoxBuilder b, float x0, float x1, float z0, float z1, float y0, float height, Material walls,
            bool glassNorth = true, bool glassSouth = false, float southGlassFrom = 0f, float southGlassTo = 0f)
        {
            const float recess = 0.45f;
            // Walls, with the beach side recessed for the glass
            b.Block(new Vector3(x0, y0, z0), new Vector3(x1, y0 + height, glassNorth ? z1 - recess : z1), walls);
            if (glassNorth)
            {
                // dark interior behind the glass, then the glass and its frames
                b.Block(new Vector3(x0 + 0.25f, y0 + 0.15f, z1 - recess), new Vector3(x1 - 0.25f, y0 + height - 0.25f, z1 - 0.12f), Materials.Interior, false);
                b.Block(new Vector3(x0 + 0.25f, y0 + 0.15f, z1 - 0.1f), new Vector3(x1 - 0.25f, y0 + height - 0.25f, z1 - 0.06f), Materials.Glass, false);
                b.Block(new Vector3(x0, y0, z1 - recess), new Vector3(x0 + 0.25f, y0 + height, z1), walls);
                b.Block(new Vector3(x1 - 0.25f, y0, z1 - recess), new Vector3(x1, y0 + height, z1), walls);
                b.Block(new Vector3(x0, y0 + height - 0.25f, z1 - recess), new Vector3(x1, y0 + height, z1), walls);
                b.Block(new Vector3(x0 + 0.25f, y0, z1 - 0.2f), new Vector3(x1 - 0.25f, y0 + 0.15f, z1), Materials.Trim, false);
                var panes = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.8f));
                for (var i = 1; i < panes; i++)
                {
                    var x = Mathf.Lerp(x0, x1, i / (float)panes);
                    b.Block(new Vector3(x - 0.05f, y0 + 0.15f, z1 - 0.12f), new Vector3(x + 0.05f, y0 + height - 0.25f, z1 - 0.02f), Materials.Trim, false);
                }
            }
            if (glassSouth && southGlassTo > southGlassFrom)
            {
                b.Block(new Vector3(southGlassFrom, y0 + 0.9f, z0 - 0.06f), new Vector3(southGlassTo, y0 + height - 0.5f, z0 + 0.02f), Materials.Glass, false);
                b.Block(new Vector3(southGlassFrom - 0.08f, y0 + 0.82f, z0 - 0.1f), new Vector3(southGlassTo + 0.08f, y0 + 0.9f, z0), Materials.Trim, false);
                b.Block(new Vector3(southGlassFrom - 0.08f, y0 + height - 0.5f, z0 - 0.1f), new Vector3(southGlassTo + 0.08f, y0 + height - 0.42f, z0), Materials.Trim, false);
            }
        }

        /// <summary>A flat roof slab with a dark fascia band, overhanging the storey below.</summary>
        private static void Roof(BoxBuilder b, float x0, float x1, float z0, float z1, float y, float overhang = 0.4f)
        {
            b.Block(new Vector3(x0 - overhang, y, z0 - overhang), new Vector3(x1 + overhang, y + 0.35f, z1 + overhang), Materials.Trim);
            b.Block(new Vector3(x0 - overhang + 0.1f, y + 0.35f, z0 - overhang + 0.1f), new Vector3(x1 + overhang - 0.1f, y + 0.45f, z1 + overhang - 0.1f), Materials.Roof);
        }

        /// <summary>A deck with a glass balustrade on its open sides (beach side and ends).</summary>
        private static void Deck(BoxBuilder b, float x0, float x1, float z0, float z1, float y, bool railing = true)
        {
            b.Block(new Vector3(x0, y - 0.25f, z0), new Vector3(x1, y, z1), Materials.Deck);
            if (!railing)
                return;
            const float h = 1.05f;
            b.Block(new Vector3(x0, y, z1 - 0.06f), new Vector3(x1, y + h, z1), Materials.Glass, true);
            b.Block(new Vector3(x0, y, z0), new Vector3(x0 + 0.06f, y + h, z1), Materials.Glass, true);
            b.Block(new Vector3(x1 - 0.06f, y, z0), new Vector3(x1, y + h, z1), Materials.Glass, true);
            b.Block(new Vector3(x0, y + h, z1 - 0.08f), new Vector3(x1, y + h + 0.06f, z1 + 0.02f), Materials.Metal, false);
            b.Block(new Vector3(x0 - 0.02f, y + h, z0), new Vector3(x0 + 0.08f, y + h + 0.06f, z1), Materials.Metal, false);
            b.Block(new Vector3(x1 - 0.08f, y + h, z0), new Vector3(x1 + 0.02f, y + h + 0.06f, z1), Materials.Metal, false);
        }

        /// <summary>A garage door panel on a street-facing wall at z.</summary>
        private static void GarageDoor(BoxBuilder b, float x0, float x1, float z)
        {
            b.Block(new Vector3(x0 - 0.15f, 0f, z - 0.08f), new Vector3(x1 + 0.15f, 2.75f, z), Materials.Trim, false);
            b.Block(new Vector3(x0, 0f, z - 0.12f), new Vector3(x1, 2.6f, z - 0.05f), Materials.Concrete, false);
            for (var y = 0.65f; y < 2.6f; y += 0.65f)
                b.Block(new Vector3(x0, y - 0.03f, z - 0.14f), new Vector3(x1, y + 0.03f, z - 0.1f), Materials.DarkConcrete, false);
        }

        private static void Slab(BoxBuilder b, float x0, float x1, float z0, float z1, Material material, float top = 0.06f) =>
            b.Block(new Vector3(x0, -0.2f, z0), new Vector3(x1, top, z1), material, false);

        // ------------------------------------------------------------------------------------------ designs

        /// <summary>Small two-storey house for one person (lot ~11 m wide).</summary>
        private static HouseDesign Single(float width, int variant)
        {
            var d = new HouseDesign();
            var b = d.Boxes;
            var flip = variant % 2 == 1 ? -1f : 1f; // garage side
            var walls = Walls(variant);
            var x0 = -width / 2f + 0.8f;
            var x1 = width / 2f - 0.8f;

            // Driveway and path
            var gA = flip > 0 ? x0 + 0.2f : x1 - 3.4f;
            Slab(b, gA - 0.3f, gA + 3.5f, 0f, 5.6f, Materials.DarkConcrete);
            var doorX = flip > 0 ? x1 - 1.6f : x0 + 1.6f;
            Slab(b, doorX - 0.7f, doorX + 0.7f, 0f, 5.6f, Materials.Concrete);

            // Ground floor (5.5..15), upper floor cantilevered toward the beach (7..16.5)
            Storey(b, x0, x1, 5.5f, 15f, 0f, 3.3f, walls, true, false);
            GarageDoor(b, gA, gA + 3.0f, 5.5f);
            Roof(b, x0, x1, 5.5f, 7f, 3.3f, 0.3f);
            Storey(b, x0 - 0.3f, x1 + 0.3f, 7f, 16.5f, 3.75f, 3.1f, Materials.Cladding, true, true, x0 + 0.8f, x1 - 0.8f);
            Roof(b, x0 - 0.3f, x1 + 0.3f, 7f, 16.5f, 6.85f);
            Deck(b, x0 - 0.3f, x1 + 0.3f, 16.5f, 18.3f, 3.75f);

            // Beach deck and steps
            Deck(b, x0, x1, 15f, 20.5f, 0.35f, false);
            b.Block(new Vector3(-1.2f, -0.6f, 20.5f), new Vector3(1.2f, 0.12f, 21.4f), Materials.Deck);

            d.Door = new Vector3(doorX, 0f, 5.5f);
            d.Footprint = new Rect(x0, 5.5f, x1 - x0, 11f);
            return d;
        }

        /// <summary>Larger house for a couple (lot ~14 m wide): double garage, wide glass, roof terrace.</summary>
        private static HouseDesign Couple(float width, int variant)
        {
            var d = new HouseDesign();
            var b = d.Boxes;
            var flip = variant % 2 == 1 ? -1f : 1f;
            var walls = Walls(variant + 1);
            var x0 = -width / 2f + 0.8f;
            var x1 = width / 2f - 0.8f;
            var mid = (x0 + x1) / 2f;

            var gA = flip > 0 ? x0 + 0.2f : x1 - 6.2f;
            Slab(b, gA - 0.3f, gA + 6.3f, 0f, 5.6f, Materials.DarkConcrete);
            var doorX = flip > 0 ? x1 - 2f : x0 + 2f;
            Slab(b, doorX - 0.8f, doorX + 0.8f, 0f, 5.6f, Materials.Concrete);

            // Ground floor: full width
            Storey(b, x0, x1, 5.5f, 17f, 0f, 3.4f, walls, true, true, flip > 0 ? mid + 0.5f : x0 + 0.6f, flip > 0 ? x1 - 3f : mid - 0.5f);
            GarageDoor(b, gA, gA + 5.8f, 5.5f);
            // Upper floor: covers the garage side; the other half is a roof terrace
            var ux0 = flip > 0 ? x0 - 0.3f : mid - 0.5f;
            var ux1 = flip > 0 ? mid + 0.5f : x1 + 0.3f;
            Storey(b, ux0, ux1, 6.5f, 18.5f, 3.85f, 3.2f, Materials.Cladding, true, true, ux0 + 0.8f, ux1 - 0.8f);
            Roof(b, ux0, ux1, 6.5f, 18.5f, 7.05f);
            Deck(b, ux0, ux1, 18.5f, 20.2f, 3.85f);
            // Terrace on the other half of the ground floor roof
            var tx0 = flip > 0 ? mid + 0.5f : x0;
            var tx1 = flip > 0 ? x1 : mid - 0.5f;
            Roof(b, x0, x1, 5.5f, 17f, 3.4f, 0.3f);
            b.Block(new Vector3(tx0, 3.85f, 16.9f), new Vector3(tx1, 4.9f, 17f), Materials.Glass, true);
            b.Block(new Vector3(tx0, 4.9f, 16.88f), new Vector3(tx1, 4.96f, 17.02f), Materials.Metal, false);

            Deck(b, x0, x1, 17f, 22.5f, 0.35f, false);
            b.Block(new Vector3(mid - 1.5f, -0.6f, 22.5f), new Vector3(mid + 1.5f, 0.12f, 23.4f), Materials.Deck);

            d.Door = new Vector3(doorX, 0f, 5.5f);
            d.Footprint = new Rect(x0, 5.5f, x1 - x0, 11.5f);
            return d;
        }

        /// <summary>
        /// The mega-mansion (lot ~54 m wide): three stepped storeys, 46 x 22 m at the base and 14 m tall (the game's
        /// Modern Mansion is 35 x 26 m and 12 m tall), a pool terrace to the beach and a walled front court.
        /// </summary>
        private static HouseDesign Mansion(float width)
        {
            var d = new HouseDesign();
            var b = d.Boxes;
            var x0 = -23f;
            var x1 = 23f;

            // Front court: wall along the street with a gate where Shore Drive ends, driveway and a forecourt
            b.Block(new Vector3(-width / 2f + 1f, 0f, 0.6f), new Vector3(MansionGateX - 3.5f, 1.6f, 1f), Materials.White);
            b.Block(new Vector3(MansionGateX + 3.5f, 0f, 0.6f), new Vector3(width / 2f - 1f, 1.6f, 1f), Materials.White);
            b.Block(new Vector3(MansionGateX - 3.7f, 0f, 0.4f), new Vector3(MansionGateX - 3.3f, 2.2f, 1.2f), Materials.Trim);
            b.Block(new Vector3(MansionGateX + 3.3f, 0f, 0.4f), new Vector3(MansionGateX + 3.7f, 2.2f, 1.2f), Materials.Trim);
            Slab(b, MansionGateX - 3.3f, MansionGateX + 3.3f, 0f, 4f, Materials.DarkConcrete);
            Slab(b, -14f, 10f, 4f, 8f, Materials.DarkConcrete);

            // Ground floor 46 x 22, 4 m tall: glass to the beach and a glass entrance hall to the street
            Storey(b, x0, x1, 8f, 30f, 0f, 4f, Materials.White, true, true, -5f, 5f);
            GarageDoor(b, -20f, -14.5f, 8f);
            GarageDoor(b, -13.5f, -8f, 8f);
            // Entrance canopy over the door
            b.Block(new Vector3(-3f, 3.4f, 5.5f), new Vector3(3f, 3.75f, 8f), Materials.Trim);
            b.Block(new Vector3(-2.8f, 0f, 5.7f), new Vector3(-2.55f, 3.4f, 5.95f), Materials.Metal);
            b.Block(new Vector3(2.55f, 0f, 5.7f), new Vector3(2.8f, 3.4f, 5.95f), Materials.Metal);
            Roof(b, x0, x1, 8f, 30f, 4f, 0.5f);

            // Second floor 40 x 20, wood clad, with a full-width balcony to the beach
            Storey(b, x0 + 2f, x1 - 4f, 9.5f, 28.5f, 4.45f, 3.6f, Materials.Cladding, true, true, x0 + 4f, x1 - 6f);
            Roof(b, x0 + 2f, x1 - 4f, 9.5f, 28.5f, 8.05f);
            Deck(b, x0 + 2f, x1 - 4f, 28.5f, 30.3f, 4.45f);

            // Penthouse 24 x 14 with a roof terrace around it
            Storey(b, -14f, 10f, 12f, 26f, 8.5f, 3.6f, Materials.White, true, true, -12f, 8f);
            Roof(b, -14f, 10f, 12f, 26f, 12.1f, 0.6f);
            b.Block(new Vector3(x0 + 2f, 8.5f, 28.4f), new Vector3(x1 - 4f, 9.55f, 28.5f), Materials.Glass, true);
            b.Block(new Vector3(x0 + 2f, 9.55f, 28.38f), new Vector3(x1 - 4f, 9.61f, 28.52f), Materials.Metal, false);
            // Roof plant boxes (as on the game's flat roofs)
            b.Block(new Vector3(-8f, 12.55f, 16f), new Vector3(-5f, 13.6f, 19f), Materials.Concrete);
            b.Block(new Vector3(2f, 12.55f, 18f), new Vector3(4.5f, 13.4f, 20f), Materials.Concrete);

            // Pool terrace: deck, pool with white coping and the game's clear water
            Deck(b, x0, x1, 30f, 40f, 0.45f, false);
            b.Block(new Vector3(-14f, 0.2f, 32f), new Vector3(8f, 0.5f, 38f), Materials.White, true);
            b.Block(new Vector3(-13.5f, 0.2f, 32.5f), new Vector3(7.5f, 0.42f, 37.5f), Materials.PoolWater, false);
            b.Block(new Vector3(x0, 0.2f, 39.9f), new Vector3(x1, 1.25f, 40f), Materials.Glass, true);
            b.Block(new Vector3(-2f, -0.8f, 40f), new Vector3(2f, 0.2f, 41.5f), Materials.Deck);
            // Loungers by the pool
            for (var i = 0; i < 4; i++)
            {
                var x = 10f + i * 2.6f;
                b.Block(new Vector3(x, 0.45f, 33f), new Vector3(x + 0.8f, 0.8f, 35f), Materials.White, false);
                b.Block(new Vector3(x, 0.8f, 33f), new Vector3(x + 0.8f, 1.3f, 33.5f), Materials.White, false);
            }

            d.Door = new Vector3(0f, 0f, 8f);
            d.Footprint = new Rect(x0, 8f, x1 - x0, 22f);
            return d;
        }
    }
}
