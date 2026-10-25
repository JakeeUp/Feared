namespace Brawler.Battle
{
    /// <summary>What the hero pressed against an enemy blow.</summary>
    public enum DefenseMove
    {
        /// <summary>Nothing (or nothing in time).</summary>
        None,

        /// <summary>The parry button: meet the blow with the blade.</summary>
        Parry,

        /// <summary>The dash button: step out of the blow.</summary>
        Dodge,
    }
}
