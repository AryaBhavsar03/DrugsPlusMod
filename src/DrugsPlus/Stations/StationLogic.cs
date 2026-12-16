using System;
using DrugsPlus.Content;
using Il2CppScheduleOne.ItemFramework;
using UnityEngine;
using Random = System.Random;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Curing &amp; Scraping Table. Loads the most advanced pods the player carries:
    /// Cured Pods go straight to scraping, Scored Pods straight to curing, Fresh Green Pods need lancing first.
    /// </summary>
    internal static class CuringTableLogic
    {
        public static string Status(StationState s) => s.Stage switch
        {
            TableStage.NeedsLancing => $"{s.Count} fresh pods - ready to lance",
            TableStage.Curing => $"{s.Count} scored pods curing - {GameClock.FormatRemaining(s.FinishAt)} left",
            TableStage.NeedsScraping => $"{s.Count} cured pods - ready to scrape",
            _ => "Empty",
        };

        /// <summary>The pod item the player would load next, or null if they carry none.</summary>
        public static string NextLoadable()
        {
            if (InventoryOps.Count(Ids.CuredPods) > 0) return Ids.CuredPods;
            if (InventoryOps.Count(Ids.ScoredPods) > 0) return Ids.ScoredPods;
            if (InventoryOps.Count(Ids.FreshPods) > 0) return Ids.FreshPods;
            return null;
        }

        public static bool Load(StationState s, string guid)
        {
            if (s.Stage != TableStage.Empty)
                return false;
            var id = NextLoadable();
            if (id == null)
                return false;

            s.Count = InventoryOps.Take(id, Config.PodsPerBatch.Value, out var quality);
            s.Quality = (int)quality;
            if (id == Ids.FreshPods)
                s.Stage = TableStage.NeedsLancing;
            else if (id == Ids.ScoredPods)
                StartCuring(s, guid);
            else
                s.Stage = TableStage.NeedsScraping;
            return s.Count > 0;
        }

        public static void CompleteLancing(StationState s, string guid, float score)
        {
            if (s.Stage != TableStage.NeedsLancing)
                return;
            s.Score = score;
            StartCuring(s, guid);
        }

        /// <summary>Moves curing pods on once their time is up. Returns true when the stage changed.</summary>
        public static bool Tick(StationState s)
        {
            if (s.Stage != TableStage.Curing || GameClock.Now < s.FinishAt)
                return false;
            s.Stage = TableStage.NeedsScraping;
            return true;
        }

        /// <summary>How much Raw Opium Gum a scrape at this precision (0-1) gives.</summary>
        public static int GumFor(int pods, float precision)
        {
            if (pods <= 0)
                return 0;
            var multiplier = Mathf.Lerp(1f, Config.MaxScrapeYieldMultiplier.Value, Mathf.Clamp01(precision));
            var gum = (int)Math.Floor(pods * multiplier / Math.Max(1, Config.CuredPodsPerGum.Value) + 0.0001);
            return Math.Max(1, gum);
        }

        public static int CompleteScraping(StationState s, float precision)
        {
            if (s.Stage != TableStage.NeedsScraping)
                return 0;
            var gum = GumFor(s.Count, precision);
            s.Score = precision;
            InventoryOps.GiveOrPark(s, Ids.RawOpiumGum, gum, (EQuality)s.Quality);
            Reset(s);
            return gum;
        }

        /// <summary>Hands the pods back as items of their current stage (curing stops).</summary>
        public static void TakeBack(StationState s)
        {
            var id = s.Stage switch
            {
                TableStage.NeedsLancing => Ids.FreshPods,
                TableStage.Curing => Ids.ScoredPods,
                TableStage.NeedsScraping => Ids.CuredPods,
                _ => null,
            };
            if (id != null && s.Count > 0)
                InventoryOps.GiveOrPark(s, id, s.Count, (EQuality)s.Quality);
            Reset(s);
        }

        private static void StartCuring(StationState s, string guid)
        {
            // Deterministic per station and start time, so the same batch always cures in the same time.
            var seed = unchecked(guid.GetStableHash() * 31 + (int)GameClock.Now);
            var hours = Mathf.Lerp(Config.CureMinHours.Value, Config.CureMaxHours.Value, (float)new Random(seed).NextDouble());
            s.Stage = TableStage.Curing;
            s.FinishAt = GameClock.Now + (long)Math.Round(hours * 60);
        }

        private static void Reset(StationState s)
        {
            s.Stage = TableStage.Empty;
            s.Count = 0;
            s.FinishAt = 0;
        }
    }

    /// <summary>Refinery: Raw Opium Gum + Acid, fuelled by Gasoline, cooks into Base Powder.</summary>
    internal static class RefineryLogic
    {
        public static string Status(StationState s) => s.Stage switch
        {
            RefineryStage.Cooking => $"Refining {s.Count} Base Powder - {GameClock.FormatRemaining(s.FinishAt)} left",
            RefineryStage.Done => $"{s.Count} Base Powder ready",
            _ => "Idle",
        };

        public static string Requirements =>
            $"Needs {Config.RefineryGumPerBatch.Value} Raw Opium Gum + 1 Acid, and 1 Gasoline as fuel.";

        /// <summary>What is missing for a batch, or null if the player can start one.</summary>
        public static string Missing()
        {
            var gum = InventoryOps.Count(Ids.RawOpiumGum);
            var parts = new System.Collections.Generic.List<string>();
            if (gum < Config.RefineryGumPerBatch.Value) parts.Add($"{Config.RefineryGumPerBatch.Value - gum} Raw Opium Gum");
            if (InventoryOps.Count(Ids.Game.Acid) < 1) parts.Add("Acid");
            if (InventoryOps.Count(Ids.Game.Gasoline) < 1) parts.Add("Gasoline");
            return parts.Count == 0 ? null : "Missing: " + string.Join(", ", parts);
        }

        /// <summary>Takes the inputs and starts cooking. <paramref name="score"/> (0-1) is the temperature minigame
        /// result: a perfect run gives the full batch, a poor one half.</summary>
        public static bool Start(StationState s, float score)
        {
            if (s.Stage != RefineryStage.Empty || Missing() != null)
                return false;

            InventoryOps.Take(Ids.RawOpiumGum, Config.RefineryGumPerBatch.Value, out var quality);
            InventoryOps.Take(Ids.Game.Acid, 1);
            InventoryOps.Take(Ids.Game.Gasoline, 1);

            s.Score = score;
            s.Quality = (int)quality;
            s.Count = Math.Max(1, (int)Math.Round(Config.RefineryPowderPerBatch.Value * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(score))));
            s.Stage = RefineryStage.Cooking;
            s.FinishAt = GameClock.Now + Config.RefineryCookMinutes.Value;
            return true;
        }

        public static bool Tick(StationState s)
        {
            if (s.Stage != RefineryStage.Cooking || GameClock.Now < s.FinishAt)
                return false;
            s.Stage = RefineryStage.Done;
            return true;
        }

        public static int Collect(StationState s)
        {
            if (s.Stage != RefineryStage.Done)
                return 0;
            var count = s.Count;
            InventoryOps.GiveOrPark(s, Ids.BasePowder, count, (EQuality)s.Quality);
            s.Stage = RefineryStage.Empty;
            s.Count = 0;
            s.FinishAt = 0;
            return count;
        }
    }

    /// <summary>Pill Press: each lever pull turns 1 Base Powder + 1 Paracetamol into Percocet pills.</summary>
    internal static class PillPressLogic
    {
        public static string Requirements => $"Each press: 1 Base Powder + 1 Paracetamol -> {Config.PillsPerPowder.Value} Percocet.";

        public static int PressesAvailable() =>
            Math.Min(InventoryOps.Count(Ids.BasePowder), InventoryOps.Count(Ids.Game.Paracetamol));

        public static int Press(StationState s)
        {
            if (PressesAvailable() < 1)
                return 0;
            InventoryOps.Take(Ids.BasePowder, 1, out var quality);
            InventoryOps.Take(Ids.Game.Paracetamol, 1);

            var pills = Config.PillsPerPowder.Value;
            InventoryOps.GiveOrPark(s, Ids.Percocet, pills, quality);
            Percocet.EnsureDiscovered();
            return pills;
        }
    }

    internal static class StableHashExtensions
    {
        /// <summary>FNV-1a; string.GetHashCode is randomised per process.</summary>
        public static int GetStableHash(this string text)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var c in text ?? string.Empty)
                    hash = (hash ^ c) * 16777619u;
                return (int)hash;
            }
        }
    }
}
