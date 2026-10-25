using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>One side of a battle (the hero or an enemy): its spec and how much it has left.</summary>
    public sealed class Combatant
    {
        // ============ Construction ============

        /// <summary>Creates a combatant at <paramref name="hp"/> (field damage carries in), or full health when negative.</summary>
        public Combatant(in CombatantSpec spec, int hp = -1)
        {
            Spec = spec;
            Hp = hp < 0 ? spec.MaxHp : Mathf.Clamp(hp, 0, spec.MaxHp);
        }

        // ============ Properties ============

        /// <summary>Its numbers.</summary>
        public CombatantSpec Spec { get; }

        /// <summary>Health left, 0..MaxHp.</summary>
        public int Hp { get; private set; }

        /// <summary>Full health.</summary>
        public int MaxHp => Spec.MaxHp;

        /// <summary>True at 0 health.</summary>
        public bool IsDead => Hp <= 0;

        // ============ API ============

        /// <summary>Takes up to <paramref name="amount"/> damage. Returns the damage actually taken.</summary>
        public int Damage(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, Hp);
            Hp -= taken;
            return taken;
        }

        /// <summary>Sets health (a rewind), clamped to 0..MaxHp.</summary>
        public void SetHp(int hp)
        {
            Hp = Mathf.Clamp(hp, 0, MaxHp);
        }
    }
}
