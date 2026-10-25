namespace Brawler.Battle
{
    /// <summary>What an action costs from the turn icons (Shin Megami Tensei's press turns).</summary>
    public enum IconCost
    {
        /// <summary>A normal action: one icon.</summary>
        Full,

        /// <summary>A weakness hit or a perfect string: a full icon turns into a blinking one (an extra action).</summary>
        Half,

        /// <summary>A miss or a nulled hit: two icons.</summary>
        Double,

        /// <summary>A repelled hit: the turn is over.</summary>
        All,
    }
}
