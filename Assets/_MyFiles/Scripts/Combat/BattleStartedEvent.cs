using Brawler.Core;
using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>Published when a field encounter turns into a turn-based battle, in place, before the first turn.</summary>
    public readonly struct BattleStartedEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>The middle of the battle stage (world space).</summary>
        public readonly Vector3 Center;

        /// <summary>How the battle opened.</summary>
        public readonly BattleOpener Opener;

        /// <summary>How many enemies joined.</summary>
        public readonly int EnemyCount;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public BattleStartedEvent(Vector3 center, BattleOpener opener, int enemyCount)
        {
            Center = center;
            Opener = opener;
            EnemyCount = enemyCount;
        }
    }
}
