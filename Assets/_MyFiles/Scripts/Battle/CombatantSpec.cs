using System;
using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>Who a combatant is in battle: its numbers, before any fighting.</summary>
    [Serializable]
    public struct CombatantSpec
    {
        [Tooltip("Shown on the battle HUD.")]
        public string Name;

        [Tooltip("Full health in battle.")]
        [Min(1)] public int MaxHp;

        [Tooltip("Damage of one of its blows when it lands.")]
        [Min(0)] public int AttackDamage;

        [Tooltip("Chance (0..1) that a blow is a red-skull one that can only be dodged.")]
        [Range(0f, 1f)] public float SkullChance;

        [Tooltip("Place in the turn order: faster acts earlier in each round.")]
        public int Speed;

        /// <summary>Creates a spec.</summary>
        public CombatantSpec(string name, int maxHp, int attackDamage, float skullChance = 0f, int speed = 0)
        {
            Name = name;
            MaxHp = maxHp;
            AttackDamage = attackDamage;
            SkullChance = skullChance;
            Speed = speed;
        }
    }
}
