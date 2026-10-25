namespace Brawler.Battle
{
    /// <summary>How an enemy blow against the hero turned out.</summary>
    public enum DefenseResult
    {
        /// <summary>It landed: full damage.</summary>
        Hit,

        /// <summary>Parried: no damage, and a counter.</summary>
        Parried,

        /// <summary>Dodged: no damage.</summary>
        Dodged,
    }
}
