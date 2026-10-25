using Brawler.Core;

namespace Brawler.Combat
{
    /// <summary>Published when a battle is over and the field takes back control.</summary>
    public readonly struct BattleEndedEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>How it ended.</summary>
        public readonly BattleOutcome Outcome;

        /// <summary>Enemies executed in this battle.</summary>
        public readonly int Executed;

        /// <summary>Enemies spared in this battle.</summary>
        public readonly int Spared;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public BattleEndedEvent(BattleOutcome outcome, int executed, int spared)
        {
            Outcome = outcome;
            Executed = executed;
            Spared = spared;
        }
    }
}
