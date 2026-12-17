using MapPlus.Region;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;

namespace MapPlus.Npcs
{
    /// <summary>
    /// Wade Pruitt runs the Handy Hank's counter at the Shore Stop, like the game's own hardware clerks: talk to him
    /// and pick "Let me see what you've got" to open the shop. Not a customer.
    /// </summary>
    public sealed class HardwareClerk : NPC
    {
        public const string NpcId = "mapplus_wade_pruitt";

        /// <summary>Behind the Handy Hank's counter, by the way through from the Gas-Mart.</summary>
        public static Vector3 Counter => World.ShoreStop.HardwareClerk;

        public override bool IsPhysical => true;

        protected override void ConfigurePrefab(NPCPrefabBuilder builder)
        {
            builder.WithIdentity(NpcId, "Wade", "Pruitt")
                .WithRegion((S1API.Map.Region)(int)RegionRegistration.RegionId)
                .WithSpawnPosition(Counter)
                .WithVoice("redneck", 0.95f)
                .WithRelationshipDefaults(r => r.WithDelta(2f).SetUnlocked(true));
            var icon = Portraits.Load("wade_pruitt.png");
            if (icon != null)
                builder.WithIcon(icon);
            // Behind the counter all day and night, as the game's cashiers are
            builder.WithSchedule(plan => plan.LocationBased(Counter, 0, 1439));
        }

        protected override void OnCreated()
        {
            Appearance
                .Set<Gender>(0f)
                .Set<Height>(1.02f)
                .Set<Weight>(0.62f)
                .Set<SkinColor>(new Color(0.86f, 0.68f, 0.56f))
                .Set<HairColor>(new Color(0.62f, 0.6f, 0.56f))
                .Set<HairStyle>("Avatar/Hair/balding/Balding")
                .WithFaceLayer<Face>("Avatar/Layers/Face/Face_Neutral", Color.black)
                .WithFaceLayer<FacialHair>("Avatar/Layers/Face/FacialHair_Goatee", new Color(0.6f, 0.58f, 0.54f))
                .WithBodyLayer<Shirts>("Avatar/Layers/Top/RolledButtonUp", new Color(0.2f, 0.32f, 0.5f))
                .WithBodyLayer<Pants>("Avatar/Layers/Bottom/Jeans", new Color(0.34f, 0.3f, 0.26f))
                .WithAccessoryLayer<Chest>("Avatar/Accessories/Chest/CollarJacket/CollarJacket", new Color(0.66f, 0.14f, 0.12f))
                .WithAccessoryLayer<Feet>("Avatar/Accessories/Feet/DressShoes/DressShoes", new Color(0.32f, 0.24f, 0.16f))
                .Build();
            base.OnCreated();

            Dialogue.BuildAndRegisterContainer("MapPlusHardware", c =>
            {
                c.AddNode("ENTRY", "Afternoon. Need something for the house?", ch => ch
                    .Add("BROWSE", "Let me see what you've got", "BROWSING")
                    .Add("LEAVE", "Nothing, thanks", "BYE"));
                c.AddNode("BROWSING", "Have a look. If we don't have it, you don't need it.");
                c.AddNode("BYE", "Have a good one.");
            });
            Dialogue.OnChoiceSelected("BROWSE", () =>
            {
                Dialogue.StopOverride();
                StoreShops.Hardware.Open();
            });
            Dialogue.UseContainerOnInteract("MapPlusHardware");
        }
    }
}
