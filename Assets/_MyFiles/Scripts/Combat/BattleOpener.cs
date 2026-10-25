namespace Brawler.Combat
{
    /// <summary>
    /// How a battle starts, decided by what touched first on the field. Never random: a first strike always pays.
    /// </summary>
    public enum BattleOpener
    {
        /// <summary>Nobody got the jump (bosses always start here).</summary>
        Neutral,

        /// <summary>The hero struck first: an extra turn icon on turn one.</summary>
        Advantage,

        /// <summary>Yanked or zipped into: the enemy starts with its resolve half broken.</summary>
        Staggered,

        /// <summary>Slammed out of the air: the enemy starts down.</summary>
        Downed,

        /// <summary>The enemy hit the hero first: it acts first and the hero gets fewer icons.</summary>
        Ambushed,
    }
}
