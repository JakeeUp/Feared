namespace Brawler.Combat
{
    /// <summary>
    /// What a character's sprite shows during a battle, set from outside its state machine (the character is suspended
    /// while the battle plays it). <see cref="None"/> hands the sprite back to the state machine.
    /// </summary>
    public enum BattlePose
    {
        /// <summary>No override: the state machine drives the sprite.</summary>
        None,

        /// <summary>Standing ready.</summary>
        Idle,

        /// <summary>A swing (the variant picks which one in a string).</summary>
        Attack,

        /// <summary>Flinching from a hit.</summary>
        Hurt,

        /// <summary>Meeting a blow with the blade.</summary>
        Guard,

        /// <summary>Rolling out of a blow.</summary>
        Dodge,

        /// <summary>On the ground.</summary>
        Down,

        /// <summary>Running (stepping in to strike, or back to place).</summary>
        Run,
    }
}
