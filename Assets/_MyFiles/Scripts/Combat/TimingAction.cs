namespace Brawler.Combat
{
    /// <summary>What a timed press in battle was for.</summary>
    public enum TimingAction
    {
        /// <summary>One press of the hero's timed strike string.</summary>
        Strike,

        /// <summary>Meeting an enemy blow with the blade.</summary>
        Parry,

        /// <summary>Stepping out of an enemy blow.</summary>
        Dodge,
    }
}
