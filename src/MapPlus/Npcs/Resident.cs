using System.Linq;
using MapPlus.Region;
using S1API.Economy;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Entities.Schedule;
using S1API.Map;
using UnityEngine;

namespace MapPlus.Npcs
{
    /// <summary>
    /// A Sunset Shores resident built on S1API's custom NPC support, so customer deals, dealer recruitment, phone
    /// messages and saving are the game's own systems. Each resident is a small subclass naming its spec.
    /// </summary>
    public abstract class SunsetShoresResident : NPC
    {
        internal abstract ResidentSpec Spec { get; }

        public override bool IsPhysical => true;
        public override bool IsCustomer => !Spec.IsDealer;
        public override bool IsDealer => Spec.IsDealer;

        protected override void ConfigurePrefab(NPCPrefabBuilder builder)
        {
            var s = Spec;
            builder.WithIdentity(s.Id, s.FirstName, s.LastName)
                .WithRegion((S1API.Map.Region)(int)RegionRegistration.RegionId)
                .WithSpawnPosition(HomeDoor(s.Home))
                .WithVoice(s.Voice, s.Pitch);
            var icon = Portraits.Load(s.Id.Replace("mapplus_", "") + ".png");
            if (icon != null)
                builder.WithIcon(icon);

            builder.WithRelationshipDefaults(r => r
                .WithDelta(s.IsDealer ? 2f : 1.5f)
                .SetUnlocked(false)
                .SetUnlockType(s.IsDealer || s.DirectApproach ? NPCRelationship.UnlockType.DirectApproach : NPCRelationship.UnlockType.Recommendation)
                .WithConnectionsById(s.Connections));

            if (s.IsDealer)
            {
                builder.WithDealerDefaults(d => d
                    .WithSigningFee(s.SigningFee)
                    .WithCut(s.Cut)
                    .WithDealerType(DealerType.PlayerDealer)
                    .WithHomeName(s.Home)
                    .AllowInsufficientQuality(false)
                    .AllowExcessQuality(true));
            }
            else
            {
                builder.WithCustomerDefaults(c => c
                    .WithSpending(s.MinSpend, s.MaxSpend)
                    .WithOrdersPerWeek(s.MinOrders, s.MaxOrders)
                    .WithPreferredOrderDay(s.OrderDay)
                    .WithOrderTime(s.OrderTime)
                    .WithStandards(s.Standards)
                    .AllowDirectApproach(s.DirectApproach)
                    .GuaranteeFirstSample(false)
                    .WithMutualRelationRequirement(3f, 5f)
                    .WithCallPoliceChance(s.PoliceChance)
                    .WithDependence(0f, 1f)
                    .WithAffinities(s.Affinities)
                    .WithPreferredPropertiesByName(s.Properties));
            }

            builder.WithSchedule(plan =>
            {
                foreach (var step in s.Routine.OrderBy(r => r.Start))
                {
                    switch (step.Kind)
                    {
                        case StepKind.Home:
                            plan.Add(new StayInBuildingSpec { BuildingName = s.Home, StartTime = step.Start, DurationMinutes = step.Minutes });
                            break;
                        case StepKind.Hangout:
                            plan.LocationBased(step.Place, step.Start, step.Minutes);
                            break;
                        case StepKind.Chat:
                            plan.LocationDialogue(step.Place, step.Start, false, 1f, true, -1, -1, null);
                            break;
                    }
                }
            });
        }

        protected override void OnCreated()
        {
            // Appearance first: base.OnCreated applies it to the world avatar (see DrugsPlus' Walter Greene).
            var s = Spec;
            var look = Appearance
                .Set<Gender>(s.Gender)
                .Set<Height>(s.Height)
                .Set<Weight>(s.Weight)
                .Set<SkinColor>(s.Skin) // a Color: S1API ignores Color32 here
                .Set<HairColor>(s.HairColor)
                .Set<HairStyle>(s.Hair)
                .WithFaceLayer<Face>(s.Face, Color.black)
                .WithBodyLayer<Shirts>(s.Top.Path, s.Top.Color)
                .WithAccessoryLayer<Feet>(s.Feet.Path, s.Feet.Color);
            if (s.FaceExtra is { } extra)
                look = extra.Path.EndsWith("EyeShadow") ? look.WithFaceLayer<Eyes>(extra.Path, extra.Color) : look.WithFaceLayer<FaceTattoos>(extra.Path, extra.Color);
            if (s.FacialHair is { } facial)
                look = look.WithFaceLayer<FacialHair>(facial.Path, facial.Color);
            if (s.Moustache is { } moustache)
                look = look.WithAccessoryLayer<FacialHairAccessory>(moustache.Path, moustache.Color);
            if (s.Pants is { } pants)
                look = look.WithBodyLayer<Pants>(pants.Path, pants.Color);
            if (s.Skirt is { } skirt)
                look = look.WithAccessoryLayer<Bottom>(skirt.Path, skirt.Color);
            if (s.Jacket is { } jacket)
                look = look.WithAccessoryLayer<Chest>(jacket.Path, jacket.Color);
            if (s.Head is { } head)
                look = look.WithAccessoryLayer<Head>(head.Path, head.Color);
            if (s.Neck is { } neck)
                look = look.WithAccessoryLayer<Neck>(neck.Path, neck.Color);
            if (s.Hands is { } hands)
                look = look.WithAccessoryLayer<Hands>(hands.Path, hands.Color);
            look.Build();

            base.OnCreated();
        }

        /// <summary>Just outside the resident's front door (the lots and designs are fixed data).</summary>
        internal static Vector3 HomeDoorFor(ResidentSpec spec) => HomeDoor(spec.Home);

        internal static Vector3 HomeDoor(string home)
        {
            var lot = SunsetShores.Lots.First(l => l.Name == home);
            var design = World.HouseDesign.Build(lot.Kind, lot.Width, lot.Variant);
            return new Vector3(lot.CenterX + design.Door.x, 0f, SunsetShores.LotFrontZ + design.Door.z - 1.2f);
        }
    }

    // One class per resident: S1API creates an NPC per subclass.
    public sealed class BrookeWhitmore : SunsetShoresResident { internal override ResidentSpec Spec => Residents.BrookeWhitmore; }
    public sealed class ChadWhitmore : SunsetShoresResident { internal override ResidentSpec Spec => Residents.ChadWhitmore; }
    public sealed class VanessaDelgado : SunsetShoresResident { internal override ResidentSpec Spec => Residents.VanessaDelgado; }
    public sealed class RafaelDelgado : SunsetShoresResident { internal override ResidentSpec Spec => Residents.RafaelDelgado; }
    public sealed class HarperKensington : SunsetShoresResident { internal override ResidentSpec Spec => Residents.HarperKensington; }
    public sealed class ReidKensington : SunsetShoresResident { internal override ResidentSpec Spec => Residents.ReidKensington; }
    public sealed class GloriaFeldman : SunsetShoresResident { internal override ResidentSpec Spec => Residents.GloriaFeldman; }
    public sealed class StanleyFeldman : SunsetShoresResident { internal override ResidentSpec Spec => Residents.StanleyFeldman; }
    public sealed class JadeMonroe : SunsetShoresResident { internal override ResidentSpec Spec => Residents.JadeMonroe; }
    public sealed class TyrellMonroe : SunsetShoresResident { internal override ResidentSpec Spec => Residents.TyrellMonroe; }
    public sealed class SkylerVance : SunsetShoresResident { internal override ResidentSpec Spec => Residents.SkylerVance; }
    public sealed class NaomiSterling : SunsetShoresResident { internal override ResidentSpec Spec => Residents.NaomiSterling; }
    public sealed class DexHolloway : SunsetShoresResident { internal override ResidentSpec Spec => Residents.DexHolloway; }
    public sealed class RoryCalloway : SunsetShoresResident { internal override ResidentSpec Spec => Residents.RoryCalloway; }
}
