using System.Linq;
using MapPlus.Region;
using S1API.Economy;
using S1API.GameTime;
using S1API.Products;
using UnityEngine;
using static MapPlus.Npcs.RoutineStep;

namespace MapPlus.Npcs
{
    /// <summary>
    /// The people of Sunset Shores: five couples, three singles and the region's dealer (who lives in the fourth small
    /// house). Rich and image-conscious, so they spend the most in town and expect the best. Looks avoid the
    /// combinations the game's own NPCs use. IDs are permanent (S1API keys saved customer and dealer state on them).
    /// </summary>
    internal static class Residents
    {
        // ------------------------------------------------------------------------------------------ places

        /// <summary>A spot on the beach: t runs round the coast (0 the wharf end, 1 the Uptown cliffs), inland metres from the water.</summary>
        private static Vector3 Beach(float t, float inland = 7f) => Layout.BeachPoint(t, inland);

        /// <summary>The resident's back yard, between the house and the beach.</summary>
        private static Vector3 Yard(string home)
        {
            var lot = Town.Lots.First(l => l.Name == home);
            var back = Quaternion.Euler(0f, lot.Facing, 0f) * Vector3.back;
            var p = new Vector2(lot.Front.x + back.x * 16f, lot.Front.y + back.z * 16f);
            return new Vector3(p.x, Layout.TargetY(p.x, p.y) ?? Layout.GroundY, p.y);
        }

        private static readonly Vector3 GasMart = new(Town.Store.xMin - 3.5f, Layout.GroundY, Town.Store.yMin + 6f);
        private static readonly Vector3 Park = new(80f, Layout.GroundY, 129.5f);
        private static readonly Vector3 Tower = Beach(0.6f, 4f);
        private static readonly Vector3 Steps = new(52.5f, Layout.GroundY, 180f);
        private static readonly Vector3 WharfEnd = new(48f, 0.05f, 107f);
        private static readonly Vector3 EstateGate = new(Town.EstateCourt.xMin - 2f, Layout.GroundY, Town.NorthZ + Town.RoadHalf + 1f);

        // ------------------------------------------------------------------------------------------ looks

        private const string Hair = "Avatar/Hair/";
        private const string Layer = "Avatar/Layers/";
        private const string Acc = "Avatar/Accessories/";

        private static Color C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

        // ------------------------------------------------------------------------------------------ the couples

        public static readonly ResidentSpec BrookeWhitmore = new()
        {
            Id = "mapplus_brooke_whitmore", FirstName = "Brooke", LastName = "Whitmore", Home = "3 Shore Drive",
            Bio = "Lifestyle influencer; films everything for her followers.",
            Gender = 1f, Height = 0.95f, Weight = 0.22f, Skin = C(232, 190, 160),
            Hair = Hair + "highbun/HighBun", HairColor = C(236, 220, 168), Face = Layer + "Face/Face_SmugPout",
            FaceExtra = (Layer + "Face/EyeShadow", C(120, 70, 110)),
            Top = (Layer + "Top/Tucked T-Shirt", C(242, 150, 178)), Skirt = (Acc + "Bottom/MediumSkirt/MediumSkirt", C(245, 245, 240)),
            Head = (Acc + "Head/LegendSunglasses/LegendSunglasses", C(25, 25, 25)), Feet = (Acc + "Feet/Sandals/Sandals", C(196, 160, 120)),
            Voice = "female-1", Pitch = 1.1f,
            MinSpend = 1800f, MaxSpend = 2800f, MinOrders = 2, MaxOrders = 6, OrderDay = Day.Saturday, OrderTime = 1330,
            DirectApproach = true, PoliceChance = 0.35f,
            Affinities = new[] { (DrugType.Cocaine, 0.92f), (DrugType.MDMA, 0.7f), (DrugType.Marijuana, 0.2f), (DrugType.Methamphetamine, -0.8f), (DrugType.Shrooms, 0.35f), (DrugType.Heroin, -0.5f) },
            Properties = new[] { "Energizing", "Glowie", "Euphoric" },
            Connections = new[] { "mapplus_chad_whitmore", "mapplus_skyler_vance", "mapplus_naomi_sterling" },
        };

        public static readonly ResidentSpec ChadWhitmore = new()
        {
            Id = "mapplus_chad_whitmore", FirstName = "Chad", LastName = "Whitmore", Home = "3 Shore Drive",
            Bio = "Made a fortune in crypto and has not stopped talking about it.",
            Gender = 0f, Height = 1.05f, Weight = 0.45f, Skin = C(214, 164, 124),
            Hair = Hair + "peaked/Peaked", HairColor = C(92, 64, 38), Face = Layer + "Face/Face_SmugPout",
            FacialHair = (Layer + "Face/FacialHair_Stubble", C(70, 50, 30)),
            Top = (Layer + "Top/V-Neck", C(240, 240, 236)), Pants = (Layer + "Bottom/Jorts", C(120, 160, 205)),
            Head = (Acc + "Head/Oakleys/Oakleys", C(30, 30, 34)), Neck = (Acc + "Neck/GoldChain/GoldChain", C(230, 190, 80)),
            Feet = (Acc + "Feet/Sneakers/Sneakers", C(245, 245, 245)),
            Voice = "tyler", Pitch = 1.0f,
            MinSpend = 2000f, MaxSpend = 3200f, MinOrders = 2, MaxOrders = 6, OrderDay = Day.Friday, OrderTime = 2200,
            DirectApproach = true, PoliceChance = 0.3f,
            Affinities = new[] { (DrugType.Cocaine, 1f), (DrugType.Methamphetamine, 0.25f), (DrugType.Marijuana, 0.45f), (DrugType.MDMA, 0.6f), (DrugType.Shrooms, -0.4f), (DrugType.Heroin, -0.3f) },
            Properties = new[] { "Energizing", "Athletic", "Explosive" },
            Connections = new[] { "mapplus_brooke_whitmore", "mapplus_naomi_sterling", "mapplus_dex_holloway" },
        };

        public static readonly ResidentSpec VanessaDelgado = new()
        {
            Id = "mapplus_vanessa_delgado", FirstName = "Vanessa", LastName = "Delgado", Home = "7 Shore Drive",
            Bio = "Sells the houses on Shore Drive, and knows what everyone paid.",
            Gender = 1f, Height = 0.98f, Weight = 0.3f, Skin = C(198, 148, 112),
            Hair = Hair + "sidepartbob/SidePartBob", HairColor = C(22, 16, 14), Face = Layer + "Face/Face_SlightSmile",
            FaceExtra = (Layer + "Face/EyeShadow", C(70, 50, 60)),
            Top = (Layer + "Top/Buttonup", C(250, 250, 250)), Jacket = (Acc + "Chest/Blazer/Blazer", C(38, 52, 92)),
            Skirt = (Acc + "Bottom/MediumSkirt/MediumSkirt", C(30, 30, 34)), Feet = (Acc + "Feet/Flats/Flats", C(20, 20, 22)),
            Voice = "female-2", Pitch = 1.0f,
            MinSpend = 1600f, MaxSpend = 2600f, OrderDay = Day.Tuesday, OrderTime = 1915,
            PoliceChance = 0.55f,
            Affinities = new[] { (DrugType.Cocaine, 0.75f), (DrugType.Marijuana, -0.2f), (DrugType.Methamphetamine, -0.7f), (DrugType.MDMA, 0.3f), (DrugType.Shrooms, 0.1f), (DrugType.Heroin, 0.4f) },
            Properties = new[] { "Focused", "Sneaky", "Calming" },
            Connections = new[] { "mapplus_rafael_delgado", "mapplus_naomi_sterling", "mapplus_gloria_feldman" },
        };

        public static readonly ResidentSpec RafaelDelgado = new()
        {
            Id = "mapplus_rafael_delgado", FirstName = "Rafael", LastName = "Delgado", Home = "7 Shore Drive",
            Bio = "Owns two restaurants he never seems to be at.",
            Gender = 0f, Height = 1.02f, Weight = 0.55f, Skin = C(184, 134, 98),
            Hair = Hair + "longslicked/LongSlicked", HairColor = C(44, 40, 38), Face = Layer + "Face/Face_Smile",
            Moustache = (Acc + "FacialHair/Chevron/Chevron", C(48, 42, 40)),
            Top = (Layer + "Top/RolledButtonUp", C(128, 30, 40)), Pants = (Layer + "Bottom/Jeans", C(40, 44, 60)),
            Hands = (Acc + "Hands/Polex/Polex", C(220, 180, 80)), Feet = (Acc + "Feet/DressShoes/DressShoes", C(92, 56, 32)),
            Voice = "joel", Pitch = 0.95f,
            MinSpend = 1800f, MaxSpend = 2800f, OrderDay = Day.Sunday, OrderTime = 1430,
            PoliceChance = 0.4f,
            Affinities = new[] { (DrugType.Marijuana, 0.6f), (DrugType.Cocaine, 0.5f), (DrugType.Heroin, 0.65f), (DrugType.Methamphetamine, -0.5f), (DrugType.MDMA, -0.2f), (DrugType.Shrooms, 0.3f) },
            Properties = new[] { "Calming", "Munchies", "Sedating" },
            Connections = new[] { "mapplus_vanessa_delgado", "mapplus_dex_holloway", "mapplus_stanley_feldman" },
        };

        public static readonly ResidentSpec HarperKensington = new()
        {
            Id = "mapplus_harper_kensington", FirstName = "Harper", LastName = "Kensington", Home = "9 Shore Drive",
            Bio = "Runs a sunrise yoga class on the beach. Strictly organic, mostly.",
            Gender = 1f, Height = 0.97f, Weight = 0.18f, Skin = C(240, 206, 182),
            Hair = Hair + "fringeponytail/FringePonyTail", HairColor = C(196, 120, 72), Face = Layer + "Face/Face_Smile",
            FaceExtra = (Layer + "Face/Freckles", C(160, 100, 70)),
            Top = (Layer + "Top/Tucked T-Shirt", C(156, 180, 142)), Pants = (Layer + "Bottom/Jeans", C(180, 184, 192)),
            Feet = (Acc + "Feet/Sandals/Sandals", C(120, 90, 60)),
            Voice = "female-1", Pitch = 0.95f,
            MinSpend = 1500f, MaxSpend = 2400f, OrderDay = Day.Wednesday, OrderTime = 1800,
            PoliceChance = 0.45f,
            Affinities = new[] { (DrugType.Shrooms, 0.95f), (DrugType.Marijuana, 0.8f), (DrugType.MDMA, 0.4f), (DrugType.Cocaine, -0.3f), (DrugType.Methamphetamine, -1f), (DrugType.Heroin, -0.8f) },
            Properties = new[] { "Calming", "Refreshing", "ThoughtProvoking" },
            Connections = new[] { "mapplus_reid_kensington", "mapplus_skyler_vance", "mapplus_naomi_sterling" },
        };

        public static readonly ResidentSpec ReidKensington = new()
        {
            Id = "mapplus_reid_kensington", FirstName = "Reid", LastName = "Kensington", Home = "9 Shore Drive",
            Bio = "Sold his app for an eye-watering sum; still wears the free T-shirts.",
            Gender = 0f, Height = 1f, Weight = 0.32f, Skin = C(226, 182, 150),
            Hair = Hair + "midfringe/MidFringe", HairColor = C(140, 106, 62), Face = Layer + "Face/Face_Neutral",
            Top = (Layer + "Top/T-Shirt", C(28, 28, 30)), Jacket = (Acc + "Chest/CollarJacket/CollarJacket", C(110, 110, 116)),
            Pants = (Layer + "Bottom/Jeans", C(52, 62, 90)), Head = (Acc + "Head/RectangleFrameGlasses/RectangleFrameGlasses", C(20, 20, 20)),
            Feet = (Acc + "Feet/Sneakers/Sneakers", C(130, 130, 136)),
            Voice = "monotone", Pitch = 1.0f,
            MinSpend = 2200f, MaxSpend = 3400f, OrderDay = Day.Thursday, OrderTime = 2330,
            PoliceChance = 0.5f,
            Affinities = new[] { (DrugType.MDMA, 0.85f), (DrugType.Shrooms, 0.7f), (DrugType.Cocaine, 0.55f), (DrugType.Marijuana, 0.1f), (DrugType.Methamphetamine, -0.2f), (DrugType.Heroin, -0.9f) },
            Properties = new[] { "Focused", "ThoughtProvoking", "Electrifying" },
            Connections = new[] { "mapplus_harper_kensington", "mapplus_dex_holloway", "mapplus_tyrell_monroe" },
        };

        public static readonly ResidentSpec GloriaFeldman = new()
        {
            Id = "mapplus_gloria_feldman", FirstName = "Gloria", LastName = "Feldman", Home = "11 Shore Drive",
            Bio = "Starred in films nobody remembers; she remembers every line.",
            Gender = 1f, Height = 0.92f, Weight = 0.35f, Skin = C(236, 196, 170),
            Hair = Hair + "bun/Bun", HairColor = C(226, 224, 232), Face = Layer + "Face/Face_SlightSmile",
            FaceExtra = (Layer + "Face/OldPersonWrinkles", C(150, 110, 90)),
            Top = (Layer + "Top/Buttonup", C(180, 150, 214)), Skirt = (Acc + "Bottom/LongSkirt/LongSkirt", C(246, 244, 236)),
            Head = (Acc + "Head/BucketHat/BucketHat", C(236, 226, 200)), Neck = (Acc + "Neck/GoldChain/GoldChain", C(225, 190, 90)),
            Feet = (Acc + "Feet/Flats/Flats", C(205, 165, 80)),
            Voice = "female-2", Pitch = 0.85f,
            MinSpend = 1400f, MaxSpend = 2200f, MinOrders = 1, MaxOrders = 4, OrderDay = Day.Monday, OrderTime = 1100,
            PoliceChance = 0.65f,
            Affinities = new[] { (DrugType.Heroin, 0.6f), (DrugType.Marijuana, 0.7f), (DrugType.Cocaine, 0.3f), (DrugType.Shrooms, -0.4f), (DrugType.MDMA, -0.6f), (DrugType.Methamphetamine, -0.9f) },
            Properties = new[] { "Sedating", "Calming", "Euphoric" },
            Connections = new[] { "mapplus_stanley_feldman", "mapplus_vanessa_delgado", "mapplus_jade_monroe" },
        };

        public static readonly ResidentSpec StanleyFeldman = new()
        {
            Id = "mapplus_stanley_feldman", FirstName = "Stanley", LastName = "Feldman", Home = "11 Shore Drive",
            Bio = "Retired film producer. Still takes calls from the deck.",
            Gender = 0f, Height = 0.96f, Weight = 0.6f, Skin = C(224, 184, 158),
            Hair = Hair + "balding/Balding", HairColor = C(222, 222, 222), Face = Layer + "Face/Face_SlightFrown",
            FaceExtra = (Layer + "Face/OldPersonWrinkles", C(140, 100, 80)), Moustache = (Acc + "FacialHair/Chevron/Chevron", C(230, 230, 230)),
            Top = (Layer + "Top/Buttonup", C(46, 146, 150)), Pants = (Layer + "Bottom/CargoPants", C(178, 160, 116)),
            Head = (Acc + "Head/PorkpieHat/PorkpieHat", C(214, 192, 128)), Feet = (Acc + "Feet/Sandals/Sandals", C(100, 70, 46)),
            Voice = "cold", Pitch = 0.85f,
            MinSpend = 1600f, MaxSpend = 2600f, MinOrders = 1, MaxOrders = 4, OrderDay = Day.Wednesday, OrderTime = 1600,
            PoliceChance = 0.5f,
            Affinities = new[] { (DrugType.Cocaine, 0.65f), (DrugType.Heroin, 0.45f), (DrugType.Marijuana, 0.35f), (DrugType.Methamphetamine, -0.6f), (DrugType.MDMA, -0.5f), (DrugType.Shrooms, 0.2f) },
            Properties = new[] { "Calming", "Sneaky", "Balding" },
            Connections = new[] { "mapplus_gloria_feldman", "mapplus_rafael_delgado", "mapplus_tyrell_monroe" },
        };

        public static readonly ResidentSpec JadeMonroe = new()
        {
            Id = "mapplus_jade_monroe", FirstName = "Jade", LastName = "Monroe", Home = "15 Shore Drive",
            Bio = "Fashion designer. Her next collection is \"inspired by the beach\".",
            Gender = 1f, Height = 1f, Weight = 0.24f, Skin = C(118, 78, 56),
            Hair = Hair + "doubletopknot/DoubleTopKnot", HairColor = C(52, 22, 60), Face = Layer + "Face/Face_NeutralPout",
            FaceExtra = (Layer + "Face/EyeShadow", C(190, 120, 60)),
            Top = (Layer + "Top/V-Neck", C(240, 116, 90)), Skirt = (Acc + "Bottom/LongSkirt/LongSkirt", C(24, 24, 28)),
            Neck = (Acc + "Neck/GoldChain/GoldChain", C(232, 196, 96)), Feet = (Acc + "Feet/Flats/Flats", C(246, 246, 246)),
            Voice = "female-1", Pitch = 1.0f,
            MinSpend = 1800f, MaxSpend = 3000f, OrderDay = Day.Friday, OrderTime = 2045,
            PoliceChance = 0.4f,
            Affinities = new[] { (DrugType.MDMA, 0.9f), (DrugType.Cocaine, 0.8f), (DrugType.Marijuana, 0.3f), (DrugType.Shrooms, 0.5f), (DrugType.Methamphetamine, -0.7f), (DrugType.Heroin, -0.6f) },
            Properties = new[] { "Glowie", "Euphoric", "Shrinking" },
            Connections = new[] { "mapplus_tyrell_monroe", "mapplus_gloria_feldman", "mapplus_brooke_whitmore" },
        };

        public static readonly ResidentSpec TyrellMonroe = new()
        {
            Id = "mapplus_tyrell_monroe", FirstName = "Tyrell", LastName = "Monroe", Home = "15 Shore Drive",
            Bio = "Music producer with a studio in the basement and a gold record by the door.",
            Gender = 0f, Height = 1.06f, Weight = 0.5f, Skin = C(96, 62, 46),
            Hair = Hair + "closebuzzcut/CloseBuzzCut", HairColor = C(20, 16, 14), Face = Layer + "Face/Face_Neutral",
            FacialHair = (Layer + "Face/FacialHair_Goatee", C(20, 16, 14)),
            Top = (Layer + "Top/T-Shirt", C(246, 246, 246)), Jacket = (Acc + "Chest/CollarJacket/CollarJacket", C(88, 96, 62)),
            Pants = (Layer + "Bottom/Jeans", C(24, 24, 28)), Neck = (Acc + "Neck/GoldChain/GoldChain", C(232, 196, 96)),
            Hands = (Acc + "Hands/Polex/Polex", C(232, 196, 96)), Feet = (Acc + "Feet/Sneakers/Sneakers", C(190, 36, 40)),
            Voice = "joel", Pitch = 0.9f,
            MinSpend = 2000f, MaxSpend = 3200f, MinOrders = 2, MaxOrders = 6, OrderDay = Day.Saturday, OrderTime = 2315,
            DirectApproach = true, PoliceChance = 0.25f,
            Affinities = new[] { (DrugType.Marijuana, 0.95f), (DrugType.Cocaine, 0.6f), (DrugType.MDMA, 0.5f), (DrugType.Shrooms, 0.3f), (DrugType.Methamphetamine, -0.4f), (DrugType.Heroin, -0.2f) },
            Properties = new[] { "Munchies", "Euphoric", "Gingeritis" },
            Connections = new[] { "mapplus_jade_monroe", "mapplus_reid_kensington", "mapplus_rory_calloway" },
        };

        // ------------------------------------------------------------------------------------------ the singles

        public static readonly ResidentSpec SkylerVance = new()
        {
            Id = "mapplus_skyler_vance", FirstName = "Skyler", LastName = "Vance", Home = "1 Shore Drive",
            Bio = "Pro surfer between sponsors. First in the water, last out.",
            Gender = 0f, Height = 1.04f, Weight = 0.28f, Skin = C(206, 150, 104),
            Hair = Hair + "shoulderlength/ShoulderLength", HairColor = C(218, 190, 124), Face = Layer + "Face/Face_OpenMouthSmile",
            Top = (Layer + "Top/T-Shirt", C(52, 168, 180)), Pants = (Layer + "Bottom/Jorts", C(230, 128, 52)),
            Feet = (Acc + "Feet/Sandals/Sandals", C(28, 28, 28)),
            Voice = "hippie", Pitch = 1.0f,
            MinSpend = 1500f, MaxSpend = 2500f, MinOrders = 2, MaxOrders = 6, OrderDay = Day.Thursday, OrderTime = 1700,
            Standards = CustomerStandard.High, DirectApproach = true, PoliceChance = 0.2f,
            Affinities = new[] { (DrugType.Marijuana, 1f), (DrugType.Shrooms, 0.8f), (DrugType.MDMA, 0.45f), (DrugType.Cocaine, 0.1f), (DrugType.Methamphetamine, -0.6f), (DrugType.Heroin, -0.9f) },
            Properties = new[] { "Athletic", "Refreshing", "TropicThunder" },
            Connections = new[] { "mapplus_brooke_whitmore", "mapplus_harper_kensington", "mapplus_rory_calloway" },
        };

        public static readonly ResidentSpec NaomiSterling = new()
        {
            Id = "mapplus_naomi_sterling", FirstName = "Naomi", LastName = "Sterling", Home = "5 Shore Drive",
            Bio = "Cosmetic surgeon to half of Shore Drive. Works long hours; unwinds hard.",
            Gender = 1f, Height = 0.99f, Weight = 0.2f, Skin = C(220, 172, 142),
            Hair = Hair + "lowbun/LowBun", HairColor = C(116, 40, 22), Face = Layer + "Face/Face_Neutral",
            Top = (Layer + "Top/Buttonup", C(250, 250, 250)), Jacket = (Acc + "Chest/Blazer/Blazer", C(230, 222, 204)),
            Skirt = (Acc + "Bottom/MediumSkirt/MediumSkirt", C(120, 120, 126)), Head = (Acc + "Head/SmallRoundGlasses/SmallRoundGlasses", C(200, 170, 90)),
            Feet = (Acc + "Feet/Flats/Flats", C(24, 24, 26)),
            Voice = "female-2", Pitch = 1.05f,
            MinSpend = 2200f, MaxSpend = 3500f, OrderDay = Day.Friday, OrderTime = 2130,
            PoliceChance = 0.6f,
            Affinities = new[] { (DrugType.Cocaine, 0.85f), (DrugType.Heroin, 0.3f), (DrugType.Marijuana, 0.2f), (DrugType.MDMA, 0.25f), (DrugType.Shrooms, -0.5f), (DrugType.Methamphetamine, -0.3f) },
            Properties = new[] { "Focused", "Energizing", "Sedating" },
            Connections = new[] { "mapplus_chad_whitmore", "mapplus_vanessa_delgado", "mapplus_harper_kensington" },
        };

        public static readonly ResidentSpec DexHolloway = new()
        {
            Id = "mapplus_dex_holloway", FirstName = "Dex", LastName = "Holloway", Home = "13 Shore Drive",
            Bio = "Day trader. Three screens, no sleep, always buying the dip.",
            Gender = 0f, Height = 1f, Weight = 0.38f, Skin = C(240, 210, 186),
            Hair = Hair + "tony/Tony", HairColor = C(26, 22, 20), Face = Layer + "Face/Face_Agitated",
            FacialHair = (Layer + "Face/FacialHair_Stubble", C(40, 32, 28)), FaceExtra = (Layer + "Face/TiredEyes", C(120, 90, 90)),
            Top = (Layer + "Top/Tucked T-Shirt", C(120, 122, 128)), Jacket = (Acc + "Chest/Blazer/Blazer", C(48, 48, 54)),
            Pants = (Layer + "Bottom/Jeans", C(30, 34, 48)), Hands = (Acc + "Hands/Polex/Polex", C(200, 200, 206)),
            Feet = (Acc + "Feet/DressShoes/DressShoes", C(20, 20, 20)),
            Voice = "tyler", Pitch = 1.1f,
            MinSpend = 2400f, MaxSpend = 3600f, MinOrders = 3, MaxOrders = 7, OrderDay = Day.Monday, OrderTime = 2345,
            DirectApproach = true, PoliceChance = 0.35f,
            Affinities = new[] { (DrugType.Methamphetamine, 0.7f), (DrugType.Cocaine, 0.95f), (DrugType.MDMA, 0.2f), (DrugType.Marijuana, -0.3f), (DrugType.Shrooms, -0.5f), (DrugType.Heroin, 0.1f) },
            Properties = new[] { "Energizing", "Focused", "Electrifying" },
            Connections = new[] { "mapplus_chad_whitmore", "mapplus_reid_kensington", "mapplus_rory_calloway" },
        };

        // ------------------------------------------------------------------------------------------ the dealer

        public static readonly ResidentSpec RoryCalloway = new()
        {
            Id = "mapplus_rory_calloway", FirstName = "Rory", LastName = "Calloway", Home = "2 Sunset Drive",
            Bio = "Surf instructor in the small house at 15. Knows everyone on Shore Drive, and what they like.",
            IsDealer = true,
            Gender = 0f, Height = 1.03f, Weight = 0.32f, Skin = C(210, 160, 120),
            Hair = Hair + "longcurly/LongCurly", HairColor = C(104, 72, 46), Face = Layer + "Face/Face_SlightSmile",
            FacialHair = (Layer + "Face/FacialHair_Stubble", C(84, 58, 38)),
            Top = (Layer + "Top/T-Shirt", C(232, 206, 100)), Pants = (Layer + "Bottom/Jorts", C(38, 52, 100)),
            Head = (Acc + "Head/BucketHat/BucketHat", C(96, 108, 70)), Feet = (Acc + "Feet/Sandals/Sandals", C(70, 50, 34)),
            Voice = "hippie", Pitch = 0.9f,
            SigningFee = 7500f, Cut = 0.2f,
            Connections = new[] { "mapplus_skyler_vance", "mapplus_dex_holloway", "mapplus_tyrell_monroe" },
        };

        public static readonly ResidentSpec[] All =
        {
            BrookeWhitmore, ChadWhitmore, VanessaDelgado, RafaelDelgado, HarperKensington, ReidKensington,
            GloriaFeldman, StanleyFeldman, JadeMonroe, TyrellMonroe, SkylerVance, NaomiSterling, DexHolloway, RoryCalloway,
        };

        /// <summary>The first customer the player meets when the region opens (the game gives each region one).</summary>
        public const string StartingCustomer = "mapplus_skyler_vance";

        // ------------------------------------------------------------------------------------------ days

        static Residents()
        {
            // Couples share parts of their day; everyone is home overnight.
            Day2(BrookeWhitmore, Beach(0.16f, 9f), Tower, GasMart, Yard("3 Shore Drive"));
            Day2(ChadWhitmore, Beach(0.18f, 6f), GasMart, Park, Yard("3 Shore Drive"));
            Day2(VanessaDelgado, WharfEnd, Park, Beach(0.36f, 8f), Yard("7 Shore Drive"));
            Day2(RafaelDelgado, Yard("7 Shore Drive"), GasMart, EstateGate, Beach(0.38f, 8f));
            Day2(HarperKensington, Beach(0.5f, 10f), Beach(0.56f, 8f), Park, Yard("9 Shore Drive"));
            Day2(ReidKensington, Yard("9 Shore Drive"), Park, Beach(0.52f, 9f), Tower);
            Day2(GloriaFeldman, Yard("11 Shore Drive"), Beach(0.66f, 6f), Park, Yard("11 Shore Drive"));
            Day2(StanleyFeldman, Yard("11 Shore Drive"), WharfEnd, Beach(0.68f, 7f), Yard("11 Shore Drive"));
            Day2(JadeMonroe, Beach(0.8f, 9f), GasMart, Tower, Yard("15 Shore Drive"));
            Day2(TyrellMonroe, Yard("15 Shore Drive"), Beach(0.84f, 8f), GasMart, Tower);
            Day2(SkylerVance, Beach(0.08f, 12f), Steps, Beach(0.28f, 11f), Tower);
            Day2(NaomiSterling, Yard("5 Shore Drive"), WharfEnd, Beach(0.3f, 7f), Yard("5 Shore Drive"));
            Day2(DexHolloway, Yard("13 Shore Drive"), GasMart, Beach(0.74f, 7f), Park);
            // The dealer keeps to his house, like the game's dealers; deals take him out.
            RoryCalloway.Routine.Add(Home(0, 1440));
        }

        /// <summary>
        /// A day out of four places: morning, midday, afternoon (standing about, open to a chat) and evening, then
        /// home overnight. Times shift per person so the street is never empty or all at once.
        /// </summary>
        private static void Day2(ResidentSpec s, Vector3 morning, Vector3 midday, Vector3 afternoon, Vector3 evening)
        {
            var shift = (s.Id.GetHashCode() & 0x7fffffff) % 4 * 15; // 0, 15, 30 or 45 minutes
            int T(int hhmm) => AddMinutes(hhmm, shift);
            s.Routine.Add(Hangout(T(700), morning, 120));
            s.Routine.Add(Home(T(900), 150));
            s.Routine.Add(Hangout(T(1130), midday, 90));
            s.Routine.Add(Chat(T(1300), afternoon));
            s.Routine.Add(Hangout(T(1630), evening, 150));
            s.Routine.Add(Home(T(1900), 720)); // until the next morning
        }

        private static int AddMinutes(int hhmm, int minutes)
        {
            var total = hhmm / 100 * 60 + hhmm % 100 + minutes;
            total %= 1440;
            return total / 60 * 100 + total % 60;
        }
    }
}
