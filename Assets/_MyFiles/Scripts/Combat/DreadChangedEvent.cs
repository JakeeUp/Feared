using Brawler.Core;

namespace Brawler.Combat
{
    /// <summary>
    /// Published by <see cref="Dread"/> whenever the dread rank changes. Enemies hesitate more at each rank and the
    /// weak ones break and flee at the top one; the HUD punches the new rank.
    /// </summary>
    public readonly struct DreadChangedEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>The new rank (0 = unafraid).</summary>
        public readonly int Rank;

        /// <summary>The rank before the change.</summary>
        public readonly int Previous;

        /// <summary>The top rank (FEARED).</summary>
        public readonly int MaxRank;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public DreadChangedEvent(int rank, int previous, int maxRank)
        {
            Rank = rank;
            Previous = previous;
            MaxRank = maxRank;
        }

        // ============ Properties ============

        /// <summary>True at the top rank.</summary>
        public bool IsFeared => Rank >= MaxRank && MaxRank > 0;
    }
}
