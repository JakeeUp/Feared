namespace Brawler.Battle
{
    /// <summary>Whose move it is, or how the battle ended.</summary>
    public enum BattlePhase
    {
        /// <summary>Not begun.</summary>
        None,

        /// <summary>The hero spends turn icons.</summary>
        HeroTurn,

        /// <summary>Enemies attack one after another; the hero defends.</summary>
        EnemyTurn,

        /// <summary>Every enemy is down for good.</summary>
        Won,

        /// <summary>The hero fell (the runtime rewinds).</summary>
        Lost,
    }
}
