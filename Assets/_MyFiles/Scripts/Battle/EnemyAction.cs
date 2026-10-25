namespace Brawler.Battle
{
    /// <summary>An enemy blow about to come in: who throws it, what it telegraphs, and what it does if it lands.</summary>
    public readonly struct EnemyAction
    {
        // ============ Fields ============

        /// <summary>Index of the attacker in <see cref="Battle.Enemies"/>.</summary>
        public readonly int Attacker;

        /// <summary>The cue it shows.</summary>
        public readonly EnemyMove Move;

        /// <summary>Damage if it lands.</summary>
        public readonly int Damage;

        // ============ Construction ============

        /// <summary>Creates the action.</summary>
        public EnemyAction(int attacker, EnemyMove move, int damage)
        {
            Attacker = attacker;
            Move = move;
            Damage = damage;
        }
    }
}
