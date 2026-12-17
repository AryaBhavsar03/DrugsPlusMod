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
    /// Marisol Reyes runs the Sunset Shores Gas-Mart counter, like the game's own Gas-Mart cashiers: talk to her and
    /// pick "Let me see what you've got" to open the shop. Not a customer.
    /// </summary>
    public sealed class GasMartClerk : NPC
    {
        public const string NpcId = "mapplus_marisol_reyes";

        /// <summary>The Westville store's "Gas station worker stand point" (local -4.85, 0.35, -2.25), turned with the copy.</summary>
        public static Vector3 Counter
        {
            get
            {
                var local = new Vector3(-4.85f, 0.35f, -2.25f);
                return SunsetShores.GasMartPosition + Quaternion.Euler(0f, SunsetShores.GasMartYaw, 0f) * local;
            }
        }

        public override bool IsPhysical => true;

        protected override void ConfigurePrefab(NPCPrefabBuilder builder)
        {
            builder.WithIdentity(NpcId, "Marisol", "Reyes")
                .WithRegion((S1API.Map.Region)(int)RegionRegistration.RegionId)
                .WithSpawnPosition(Counter)
                .WithVoice("female-2", 0.95f)
                .WithRelationshipDefaults(r => r.WithDelta(2f).SetUnlocked(true));
            var icon = Portraits.Load("marisol_reyes.png");
            if (icon != null)
                builder.WithIcon(icon);
            // Behind the counter all day and night, as the game's cashiers are
            builder.WithSchedule(plan => plan.LocationBased(Counter, 0, 1439));
        }

        protected override void OnCreated()
        {
            Appearance
                .Set<Gender>(1f)
                .Set<Height>(0.96f)
                .Set<Weight>(0.4f)
                .Set<SkinColor>(new Color(0.72f, 0.52f, 0.38f))
                .Set<HairColor>(new Color(0.12f, 0.08f, 0.06f))
                .Set<HairStyle>("Avatar/Hair/fringeponytail/FringePonyTail")
                .WithFaceLayer<Face>("Avatar/Layers/Face/Face_Smile", Color.black)
                .WithBodyLayer<Shirts>("Avatar/Layers/Top/GasStation T-Shirt", Color.white)
                .WithBodyLayer<Pants>("Avatar/Layers/Bottom/Jeans", new Color(0.2f, 0.24f, 0.36f))
                .WithAccessoryLayer<Head>("Avatar/Accessories/Head/Cap/Cap", new Color(0.82f, 0.18f, 0.16f))
                .WithAccessoryLayer<Feet>("Avatar/Accessories/Feet/Sneakers/Sneakers", new Color(0.95f, 0.95f, 0.95f))
                .Build();
            base.OnCreated();

            Dialogue.BuildAndRegisterContainer("MapPlusGasMart", c =>
            {
                c.AddNode("ENTRY", "Hey, welcome to Gas-Mart. What can I get you?", ch => ch
                    .Add("BROWSE", "Let me see what you've got", "BROWSING")
                    .Add("LEAVE", "Nothing, thanks", "BYE"));
                c.AddNode("BROWSING", "Sure, take a look.");
                c.AddNode("BYE", "Have a good one.");
            });
            Dialogue.OnChoiceSelected("BROWSE", () =>
            {
                Dialogue.StopOverride();
                GasMartShop.Open();
            });
            Dialogue.UseContainerOnInteract("MapPlusGasMart");
        }
    }
}
