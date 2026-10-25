using Brawler.Combat;
using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>Grades timed presses. Pure: times are passed in, in whatever clock the caller uses (scaled time).</summary>
    public static class TimingWindow
    {
        /// <summary>
        /// Grades a press at <paramref name="pressTime"/> against the beat at <paramref name="beatTime"/>. A NaN press
        /// (none) is a miss.
        /// </summary>
        public static TimingGrade Grade(float pressTime, float beatTime, in BattleRules rules)
        {
            if (float.IsNaN(pressTime))
            {
                return TimingGrade.Miss;
            }

            float offset = Mathf.Abs(pressTime - beatTime);
            if (offset <= rules.PerfectWindow)
            {
                return TimingGrade.Perfect;
            }

            return offset <= rules.GoodWindow ? TimingGrade.Good : TimingGrade.Miss;
        }

        /// <summary>
        /// Resolves the hero's defence against a blow landing at <paramref name="impactTime"/>. The press counts when it
        /// came in the window just before impact; a parry's window is shorter than a dodge's, and a skull can't be parried.
        /// </summary>
        public static DefenseResult Defend(DefenseMove move, float pressTime, float impactTime, EnemyMove blow, in BattleRules rules)
        {
            if (move == DefenseMove.None || float.IsNaN(pressTime) || pressTime > impactTime)
            {
                return DefenseResult.Hit;
            }

            float early = impactTime - pressTime;
            if (move == DefenseMove.Parry)
            {
                return blow != EnemyMove.Skull && early <= rules.ParryWindow ? DefenseResult.Parried : DefenseResult.Hit;
            }

            return early <= rules.DodgeWindow ? DefenseResult.Dodged : DefenseResult.Hit;
        }
    }
}
