using System;
using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>Tuning for <see cref="DreadMeter"/>.</summary>
    [Serializable]
    public struct DreadRules
    {
        [Tooltip("Dread at which each rank starts (rank 1 first), ascending. The last rank is FEARED.")]
        public float[] RankThresholds;

        [Tooltip("Dread never goes above this.")]
        [Min(1f)] public float MaxDread;

        [Tooltip("Dread for each StyleVerb, in enum order, before the repetition falloff.")]
        public float[] VerbGains;

        [Tooltip("Dread for every enemy that falls (never falls off with repetition).")]
        [Min(0f)] public float KillGain;

        [Tooltip("How many recent verbs count as 'repeated'.")]
        [Min(1)] public int Memory;

        [Tooltip("Gain is multiplied by this once for every time the verb appears in the recent memory.")]
        [Range(0f, 1f)] public float RepeatFalloff;

        [Tooltip("Seconds after the last gain before dread starts draining.")]
        [Min(0f)] public float DecayDelay;

        [Tooltip("Dread drained per second at rank 0. Higher ranks drain faster (see DecayPerRank).")]
        [Min(0f)] public float DecayPerSecond;

        [Tooltip("Extra drain per rank, as a fraction of DecayPerSecond (0.5 = rank 2 drains twice as fast as rank 0).")]
        [Min(0f)] public float DecayPerRank;

        /// <summary>
        /// Starting values: a jab string alone stalls around rank 1; weaving in the chain climbs to FEARED, which then holds
        /// for about six seconds without another hit (2.5 s pause, then the 10-point band drains at 3/s).
        /// </summary>
        public static DreadRules Default => new DreadRules
        {
            RankThresholds = new[] { 15f, 40f, 65f, 90f },
            MaxDread = 100f,

            // Strike, Finisher, Launcher, Aerial, Yank, Zip, Slam, Parry, Ability
            VerbGains = new[] { 6f, 9f, 8f, 8f, 12f, 12f, 16f, 14f, 6f },
            KillGain = 5f,
            Memory = 6,
            RepeatFalloff = 0.5f,
            DecayDelay = 2.5f,
            DecayPerSecond = 3f,
            DecayPerRank = 0f,
        };
    }

    /// <summary>
    /// How afraid the enemies are of the player: a style meter (Devil May Cry, ULTRAKILL) whose rank also changes how
    /// enemies fight (see <c>EnemyCoordinator</c>). Landing a verb adds dread, but every time that verb already appears
    /// in the last few, it earns <c>RepeatFalloff</c> less, so the 1-2-3 alone barely moves it while mixing in the chain
    /// climbs fast. Kills add a flat amount. It drains after a pause (faster at high rank), and getting hit knocks it
    /// down a whole rank: enemies take heart when they draw blood.
    /// </summary>
    /// <remarks>Pure C#, time is passed in, allocation-free after construction, so it is EditMode-testable.</remarks>
    public sealed class DreadMeter
    {
        // ============ State ============

        private readonly DreadRules _rules;
        private readonly int[] _recent;
        private int _recentCount;
        private int _recentHead;
        private float _lastGainTime = float.NegativeInfinity;

        // ============ Construction ============

        /// <summary>Creates an empty meter.</summary>
        public DreadMeter(in DreadRules rules)
        {
            _rules = rules;
            _recent = new int[Mathf.Max(1, rules.Memory)];
        }

        // ============ Properties ============

        /// <summary>Current dread, 0..MaxDread.</summary>
        public float Value { get; private set; }

        /// <summary>Current rank: 0 (unafraid) up to <see cref="MaxRank"/> (FEARED).</summary>
        public int Rank { get; private set; }

        /// <summary>Highest rank reached since the last <see cref="Reset"/>.</summary>
        public int PeakRank { get; private set; }

        /// <summary>
        /// While true the meter doesn't drain (a battle: turns take time the player isn't wasting), and the pause before
        /// draining starts over when it is cleared.
        /// </summary>
        public bool HoldDecay { get; set; }

        /// <summary>The top rank.</summary>
        public int MaxRank => _rules.RankThresholds != null ? _rules.RankThresholds.Length : 0;

        /// <summary>How far through the current rank's band the value is, 0..1 (1 at the top rank's cap).</summary>
        public float RankProgress
        {
            get
            {
                float start = RankStart(Rank);
                float end = Rank < MaxRank ? RankStart(Rank + 1) : _rules.MaxDread;
                return end > start ? Mathf.Clamp01((Value - start) / (end - start)) : 1f;
            }
        }

        // ============ API ============

        /// <summary>Scores a landed verb at time <paramref name="now"/>. Returns the dread it earned.</summary>
        public float Register(StyleVerb verb, float now)
        {
            int index = (int)verb;
            float gain = _rules.VerbGains != null && index >= 0 && index < _rules.VerbGains.Length ? _rules.VerbGains[index] : 0f;
            gain *= Mathf.Pow(_rules.RepeatFalloff, CountRecent(index));
            Remember(index);
            Add(gain, now);
            return gain;
        }

        /// <summary>An enemy fell at time <paramref name="now"/>.</summary>
        public void RegisterKill(float now)
        {
            Add(_rules.KillGain, now);
        }

        /// <summary>The player was hit: drop to the start of the rank below.</summary>
        public void Hurt()
        {
            int rank = Mathf.Max(0, Rank - 1);
            Value = RankStart(rank);
            Rank = rank;
        }

        /// <summary>Drains dread once the pause after the last gain has passed.</summary>
        public void Tick(float now, float deltaTime)
        {
            if (HoldDecay)
            {
                _lastGainTime = Mathf.Max(_lastGainTime, now);
                return;
            }

            if (Value <= 0f || deltaTime <= 0f || now - _lastGainTime < _rules.DecayDelay)
            {
                return;
            }

            float drain = _rules.DecayPerSecond * (1f + _rules.DecayPerRank * Rank) * deltaTime;
            Value = Mathf.Max(0f, Value - drain);
            Rank = RankFor(Value);
        }

        /// <summary>Empties the meter, its memory and its peak.</summary>
        public void Reset()
        {
            Value = 0f;
            Rank = 0;
            PeakRank = 0;
            _recentCount = 0;
            _recentHead = 0;
            _lastGainTime = float.NegativeInfinity;
        }

        /// <summary>The rank a given amount of dread falls in.</summary>
        public int RankFor(float value)
        {
            int rank = 0;
            while (rank < MaxRank && value >= _rules.RankThresholds[rank])
            {
                rank++;
            }

            return rank;
        }

        // ============ Helpers ============

        private float RankStart(int rank)
        {
            return rank <= 0 ? 0f : _rules.RankThresholds[rank - 1];
        }

        /// <summary>Adds raw dread at time <paramref name="now"/> (kills, debug keys); ignores repetition.</summary>
        public void Add(float gain, float now)
        {
            if (gain <= 0f)
            {
                return;
            }

            _lastGainTime = now;
            Value = Mathf.Min(_rules.MaxDread, Value + gain);
            Rank = RankFor(Value);
            PeakRank = Mathf.Max(PeakRank, Rank);
        }

        private int CountRecent(int verb)
        {
            int count = 0;
            for (int i = 0; i < _recentCount; i++)
            {
                if (_recent[i] == verb)
                {
                    count++;
                }
            }

            return count;
        }

        private void Remember(int verb)
        {
            _recent[_recentHead] = verb;
            _recentHead = (_recentHead + 1) % _recent.Length;
            _recentCount = Mathf.Min(_recentCount + 1, _recent.Length);
        }
    }
}
