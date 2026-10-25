using Brawler.Core;
using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>Published once when an enemy is spared instead of defeated: no XP, and it leaves the fight in peace.</summary>
    public readonly struct EnemySparedEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>Where the enemy was spared (world space).</summary>
        public readonly Vector3 Position;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public EnemySparedEvent(Vector3 position)
        {
            Position = position;
        }
    }
}
