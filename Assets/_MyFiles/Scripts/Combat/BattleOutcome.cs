namespace Brawler.Combat
{
    /// <summary>How a battle ended.</summary>
    public enum BattleOutcome
    {
        /// <summary>Every enemy was defeated, executed or spared.</summary>
        Won,

        /// <summary>Called off without a result (debug keys, the level unloading).</summary>
        Abandoned,
    }
}
