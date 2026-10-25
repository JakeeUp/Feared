using Brawler.Core;
using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>Published for every graded press in battle, so the HUD can flash PERFECT and feedback can punch it.</summary>
    public readonly struct TimingEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>What the press was for.</summary>
        public readonly TimingAction Action;

        /// <summary>How well it landed.</summary>
        public readonly TimingGrade Grade;

        /// <summary>Where to show it (world space): the hero for defence, the target for a strike.</summary>
        public readonly Vector3 Position;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public TimingEvent(TimingAction action, TimingGrade grade, Vector3 position)
        {
            Action = action;
            Grade = grade;
            Position = position;
        }
    }
}
