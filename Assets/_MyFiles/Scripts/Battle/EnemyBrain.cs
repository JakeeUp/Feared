using System;

namespace Brawler.Battle
{
    /// <summary>Picks enemies' moves. Seeded, so a battle replays the same way from the same seed (tests, rewinds).</summary>
    public sealed class EnemyBrain
    {
        // ============ State ============

        private readonly int _seed;
        private Random _random;

        // ============ Construction ============

        /// <summary>Creates a brain from <paramref name="seed"/>.</summary>
        public EnemyBrain(int seed)
        {
            _seed = seed;
            _random = new Random(seed);
        }

        // ============ API ============

        /// <summary>The next blow for an enemy with <paramref name="spec"/>.</summary>
        public EnemyMove Choose(in CombatantSpec spec)
        {
            return _random.NextDouble() < spec.SkullChance ? EnemyMove.Skull : EnemyMove.Sword;
        }

        /// <summary>Starts the sequence over from the seed.</summary>
        public void Reset()
        {
            _random = new Random(_seed);
        }
    }
}
