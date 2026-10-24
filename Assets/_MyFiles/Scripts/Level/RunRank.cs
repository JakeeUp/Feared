using System;
using UnityEngine;

namespace Brawler.Level
{
    /// <summary>End-of-run grade, best first.</summary>
    public enum RunGrade
    {
        S,
        A,
        B,
        C,
    }

    /// <summary>
    /// How a run is graded: every death adds time, every hit in the longest streak and every relic found takes some off
    /// (the streak bonus is capped), and the adjusted time is compared with par. S beats par, A is within <c>AMultiplier</c> × par, B within
    /// <c>BMultiplier</c> × par.
    /// </summary>
    [Serializable]
    public struct RankRules
    {
        [Tooltip("Adjusted seconds at or under this earn an S.")]
        [Min(1f)] public float ParSeconds;

        [Tooltip("A is at or under par × this.")]
        [Min(1f)] public float AMultiplier;

        [Tooltip("B is at or under par × this. Anything slower is a C.")]
        [Min(1f)] public float BMultiplier;

        [Tooltip("Seconds added per death.")]
        [Min(0f)] public float DeathPenaltySeconds;

        [Tooltip("Seconds taken off per hit in the longest streak.")]
        [Min(0f)] public float ComboBonusSeconds;

        [Tooltip("The streak bonus never takes off more than this.")]
        [Min(0f)] public float MaxComboBonusSeconds;

        [Tooltip("Seconds taken off per relic found.")]
        [Min(0f)] public float RelicBonusSeconds;

        /// <summary>Starting values; par needs tuning against real play-throughs.</summary>
        public static RankRules Default => new RankRules
        {
            ParSeconds = 420f,
            AMultiplier = 1.5f,
            BMultiplier = 2.25f,
            DeathPenaltySeconds = 10f,
            ComboBonusSeconds = 0.5f,
            MaxComboBonusSeconds = 30f,
            RelicBonusSeconds = 10f,
        };
    }

    /// <summary>A section of the run: its title and the clock when the player reached it.</summary>
    public readonly struct RunSplit
    {
        public readonly string Name;
        public readonly float Seconds;

        public RunSplit(string name, float seconds)
        {
            Name = name;
            Seconds = seconds;
        }
    }

    /// <summary>The numbers at the end of a run, as shown on the <see cref="ResultsScreen"/>.</summary>
    public readonly struct RunResult
    {
        public readonly float Seconds;
        public readonly int Deaths;
        public readonly int BestCombo;
        public readonly int Relics;
        public readonly int RelicTotal;
        public readonly float AdjustedSeconds;
        public readonly RunGrade Grade;
        public readonly float BestSeconds;
        public readonly bool IsNewBest;

        public RunResult(float seconds, int deaths, int bestCombo, int relics, int relicTotal, float adjustedSeconds, RunGrade grade,
                         float bestSeconds, bool isNewBest)
        {
            Seconds = seconds;
            Deaths = deaths;
            BestCombo = bestCombo;
            Relics = relics;
            RelicTotal = relicTotal;
            AdjustedSeconds = adjustedSeconds;
            Grade = grade;
            BestSeconds = bestSeconds;
            IsNewBest = isNewBest;
        }
    }

    /// <summary>Pure grading and time formatting for runs (no scene access, so it is unit tested directly).</summary>
    public static class RunRank
    {
        /// <summary>
        /// Run time with the death penalty added and the (capped) streak bonus and relic bonus taken off. Never negative.
        /// </summary>
        public static float AdjustedSeconds(float seconds, int deaths, int bestCombo, int relics, in RankRules rules)
        {
            float penalty = Mathf.Max(0, deaths) * rules.DeathPenaltySeconds;
            float bonus = Mathf.Min(Mathf.Max(0, bestCombo) * rules.ComboBonusSeconds, rules.MaxComboBonusSeconds);
            bonus += Mathf.Max(0, relics) * rules.RelicBonusSeconds;
            return Mathf.Max(0f, seconds + penalty - bonus);
        }

        /// <summary>The grade for an adjusted time.</summary>
        public static RunGrade Grade(float adjustedSeconds, in RankRules rules)
        {
            if (adjustedSeconds <= rules.ParSeconds)
            {
                return RunGrade.S;
            }

            if (adjustedSeconds <= rules.ParSeconds * rules.AMultiplier)
            {
                return RunGrade.A;
            }

            return adjustedSeconds <= rules.ParSeconds * rules.BMultiplier ? RunGrade.B : RunGrade.C;
        }

        /// <summary>"m:ss.t" (tenths), e.g. 83.46 → "1:23.4". Truncates, like a stopwatch.</summary>
        public static string FormatTime(float seconds)
        {
            int tenths = Mathf.FloorToInt(Mathf.Max(0f, seconds) * 10f);
            return FormatTenths(tenths);
        }

        /// <summary>"m:ss.t" for a whole number of tenths (lets callers skip re-formatting until it changes).</summary>
        public static string FormatTenths(int tenths)
        {
            int minutes = tenths / 600;
            int secs = tenths / 10 % 60;
            return $"{minutes}:{secs:00}.{tenths % 10}";
        }
    }
}
