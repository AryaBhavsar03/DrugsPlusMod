using System.Collections.Generic;
using S1API.Economy;
using S1API.GameTime;
using S1API.Products;
using UnityEngine;

namespace MapPlus.Npcs
{
    /// <summary>Everything that makes one Sunset Shores resident: who, how they look, what they buy, their day.</summary>
    internal sealed class ResidentSpec
    {
        public string Id;
        public string FirstName;
        public string LastName;
        public string Home;
        public string Bio;
        public bool IsDealer;

        // Look
        public float Gender; // 0 male, 1 female
        public float Height = 1f;
        public float Weight = 0.35f;
        public Color Skin;
        public string Hair;
        public Color HairColor;
        public string Face = "Avatar/Layers/Face/Face_SlightSmile";
        public (string Path, Color Color)? FaceExtra;   // eyeshadow, freckles, wrinkles (FaceLayerFields.Eyes / FaceTattoos)
        public (string Path, Color Color)? FacialHair;  // stubble or goatee layer
        public (string Path, Color Color)? Moustache;   // the Chevron accessory
        public (string Path, Color Color) Top;
        public (string Path, Color Color)? Pants;
        public (string Path, Color Color)? Skirt;
        public (string Path, Color Color)? Jacket;
        public (string Path, Color Color)? Head;
        public (string Path, Color Color)? Neck;
        public (string Path, Color Color)? Hands;
        public (string Path, Color Color) Feet;
        public string Voice;
        public float Pitch = 1f;

        // Customer
        public float MinSpend, MaxSpend;
        public int MinOrders = 1, MaxOrders = 5;
        public Day OrderDay;
        public int OrderTime;
        public CustomerStandard Standards = CustomerStandard.VeryHigh;
        public float PoliceChance = 0.5f;
        public bool DirectApproach;
        public (DrugType Drug, float Affinity)[] Affinities;
        public string[] Properties;

        // Dealer
        public float SigningFee;
        public float Cut;

        public string[] Connections;
        public List<RoutineStep> Routine = new();
    }

    internal enum StepKind { Home, Hangout, Chat }

    /// <summary>One step of a resident's day: stay home, hang out at a place for a while, or stand and chat.</summary>
    internal sealed class RoutineStep
    {
        public int Start;      // hhmm
        public StepKind Kind;
        public Vector3 Place;
        public int Minutes;

        public static RoutineStep Home(int start, int minutes) => new() { Start = start, Kind = StepKind.Home, Minutes = minutes };
        public static RoutineStep Hangout(int start, Vector3 place, int minutes) => new() { Start = start, Kind = StepKind.Hangout, Place = place, Minutes = minutes };
        public static RoutineStep Chat(int start, Vector3 place) => new() { Start = start, Kind = StepKind.Chat, Place = place };
    }
}
