namespace Brawler.Combat
{
    /// <summary>
    /// The hero's two sprite sets, made into the game's moral axis: be feared or be loved. Dark hits harder and breaks
    /// enemies' resolve so they can be executed; Light calms them so they can be spared.
    /// </summary>
    public enum HeroForm
    {
        /// <summary>Mercy: soothe enemies and spare them.</summary>
        Light,

        /// <summary>Fear: intimidate enemies and execute them.</summary>
        Dark,
    }
}
