using System;
using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>Tuning for <see cref="BattleSession"/>. Starting numbers, to be tuned in play-tests.</summary>
    [Serializable]
    public struct BattleRules
    {
        [Tooltip("Actions the hero gets on each of their turns.")]
        [Min(1)] public int IconsPerTurn;

        [Tooltip("Actions never go above this (an Advantage opener or parrying every blow since the last turn adds one).")]
        [Min(1)] public int MaxIcons;

        [Tooltip("The hero's speed in the turn order. Faster combatants act earlier in each round; ties go to the hero.")]
        public int HeroSpeed;

        [Tooltip("Damage of each press of the timed strike string, in order.")]
        public int[] StrikeDamage;

        [Tooltip("Damage multiplier for a Perfect press. Good and Miss both deal the base damage: timing only ever adds.")]
        [Min(1f)] public float PerfectMultiplier;

        [Tooltip("Seconds either side of the beat that grade Perfect.")]
        [Min(0f)] public float PerfectWindow;

        [Tooltip("Seconds either side of the beat that grade Good.")]
        [Min(0f)] public float GoodWindow;

        [Tooltip("Seconds before an enemy blow lands in which a parry press meets it.")]
        [Min(0f)] public float ParryWindow;

        [Tooltip("Seconds before an enemy blow lands in which a dodge press steps out of it.")]
        [Min(0f)] public float DodgeWindow;

        [Tooltip("Damage a parry deals straight back to the attacker.")]
        [Min(0)] public int ParryCounterDamage;

        /// <summary>One action a turn (a perfect string earns ONE MORE), an 8/8/14 string, a 0.15 s parry and a 0.35 s dodge.</summary>
        public static BattleRules Default => new BattleRules
        {
            IconsPerTurn = 1,
            MaxIcons = 3,
            HeroSpeed = 10,
            StrikeDamage = new[] { 8, 8, 14 },
            PerfectMultiplier = 1.3f,
            PerfectWindow = 0.06f,
            GoodWindow = 0.16f,
            ParryWindow = 0.15f,
            DodgeWindow = 0.35f,
            ParryCounterDamage = 6,
        };
    }
}
