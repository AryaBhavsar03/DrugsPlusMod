using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Entities.Voices;
using S1API.Map;
using UnityEngine;

namespace DrugsPlus.Npcs
{
    /// <summary>
    /// Walter Greene, a soft-spoken retired florist in Suburbia who grows "ornamental" poppies: the Poppy Seed
    /// supplier. Built on S1API's custom NPC + supplier support, so meetups, dead drops, debt, the phone shop and
    /// the delivery vehicle are the game's own supplier systems.
    ///
    /// Like the game's suppliers he is unlocked by recommendation: connected Suburbia customers pass on his
    /// number once you know them well, so he can't be reached before Suburbia is unlocked (Block Boss I).
    /// Like them he stays hidden between meetups (no roaming schedule).
    /// </summary>
    public sealed class WalterGreene : NPC
    {
        /// <summary>Permanent: S1API derives the supplier's saved stash/shop/vehicle identity from it.</summary>
        public const string NpcId = "walter_greene";

        /// <summary>Suburbia customers who know him and can recommend him.</summary>
        public static readonly string[] Connections = { "karen_kennedy", "harold_colt", "jackie_stevenson" };

        // The game's own suppliers all rest hidden at this holding spot between meetups (from the Phase 4 dump);
        // for a meetup they are warped to a supplier stand point and shown.
        private static readonly Vector3 SpawnPosition = new(68.1f, 0f, -182.4f);

        public override bool IsPhysical => true;
        public override bool IsSupplier => true;

        protected override void ConfigurePrefab(NPCPrefabBuilder builder)
        {
            builder.WithIdentity(NpcId, "Walter", "Greene")
                .WithRegion(Region.Suburbia)
                .WithIcon(Portraits.Load("walter_greene.png"))
                .WithSpawnPosition(SpawnPosition)
                .WithVoice(NPCVoiceCatalog.Timid, 0.86f)
                .WithRelationshipDefaults(r => r
                    .WithDelta(1f)
                    .SetUnlocked(false)
                    .SetUnlockType(NPCRelationship.UnlockType.Recommendation)
                    .WithConnectionsById(Connections))
                .WithSupplierDefaults(s => s
                    .WithOrderLimits(minimum: 360f, maximum: 3600f)
                    .WithDeliveryItem(Ids.PoppySeed)
                    // The game shows these word for word (it fills no placeholders), so they name him outright; worded
                    // and highlighted (<h1>...</h>) like the game's own supplier texts.
                    .WithRecommendationMessage(
                        "Thanks. My neighbour Walter is a retired florist who grows 'ornamental' poppies. " +
                        "He can hook you up with poppy seeds. I've passed your number on to him.")
                    .WithUnlockHint(
                        "You can now order <h1>poppy seeds</h> from <h1>Walter Greene</h>. " +
                        "Poppy plants yield <h1>poppy pods</h>, the raw material for <h1>Percocet</h>."));
        }

        protected override void OnCreated()
        {
            // Appearance first: base.OnCreated applies it to his world avatar. With an explicit phone portrait,
            // S1API applies it nowhere later (only after generating a mugshot), so setting it afterwards left him a
            // bald, undressed default avatar in the world.
            Appearance
                .Set<Gender>(0f)
                .Set<Height>(0.97f)
                .Set<Weight>(0.28f)
                // A light tone from the game's own NPC palette (e.g. Robert Carter). Must be a Color: S1API ignores a
                // Color32 here (he kept the base avatar's dark default skin).
                .Set<SkinColor>((Color)new Color32(230, 174, 140, 255))
                .Set<HairColor>(new Color(0.8f, 0.8f, 0.78f))
                .Set<HairStyle>("Avatar/Hair/receding/Receding")
                .Set<EyebrowScale>(1.05f)
                .Set<EyebrowThickness>(0.7f)
                .WithFaceLayer<Face>("Avatar/Layers/Face/Face_SlightSmile", Color.black)
                .WithAccessoryLayer<FacialHairAccessory>("Avatar/Accessories/FacialHair/Chevron/Chevron", new Color(0.82f, 0.82f, 0.8f))
                .WithBodyLayer<Shirts>("Avatar/Layers/Top/FlannelButtonUp", new Color(0.47f, 0.56f, 0.42f))
                .WithBodyLayer<Pants>("Avatar/Layers/Bottom/Jeans", new Color(0.55f, 0.49f, 0.38f))
                .WithAccessoryLayer<Chest>("Avatar/Accessories/Chest/OpenVest/OpenVest", new Color(0.58f, 0.47f, 0.33f))
                .WithAccessoryLayer<Waist>("Avatar/Accessories/Waist/Apron/Apron", new Color(0.26f, 0.42f, 0.3f))
                .WithAccessoryLayer<Head>("Avatar/Accessories/Head/SmallRoundGlasses/SmallRoundGlasses", new Color(0.18f, 0.18f, 0.18f))
                .WithAccessoryLayer<Feet>("Avatar/Accessories/Feet/DressShoes/DressShoes", new Color(0.32f, 0.21f, 0.13f))
                .Build();

            base.OnCreated();
        }
    }
}
