namespace Brawler.Combat
{
    /// <summary>
    /// What kind of move landed a hit. <see cref="DreadMeter"/> scores variety: the same verb over and over earns less
    /// each time, so mixing the blade with the chain is what makes enemies afraid.
    /// </summary>
    public enum StyleVerb
    {
        /// <summary>A plain blade swing (jabs).</summary>
        Strike,

        /// <summary>The last swing of the ground string.</summary>
        Finisher,

        /// <summary>The upward swing.</summary>
        Launcher,

        /// <summary>A swing made in the air.</summary>
        Aerial,

        /// <summary>Hooking a light foe and dragging it onto the blade.</summary>
        Yank,

        /// <summary>Riding the chain into a heavy foe, boots first.</summary>
        Zip,

        /// <summary>Jumping off a hooked flier and slamming it down.</summary>
        Slam,

        /// <summary>Deflecting a blow.</summary>
        Parry,

        /// <summary>A spent ability (blade ring).</summary>
        Ability,
    }
}
