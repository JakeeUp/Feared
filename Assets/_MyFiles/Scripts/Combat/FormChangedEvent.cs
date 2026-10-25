using Brawler.Core;

namespace Brawler.Combat
{
    /// <summary>Published when the hero changes form. The sprite set, the dread labels and enemies' reactions follow it.</summary>
    public readonly struct FormChangedEvent : IEvent
    {
        // ============ Fields ============

        /// <summary>The new form.</summary>
        public readonly HeroForm Form;

        /// <summary>The form before the change.</summary>
        public readonly HeroForm Previous;

        // ============ Construction ============

        /// <summary>Creates the event.</summary>
        public FormChangedEvent(HeroForm form, HeroForm previous)
        {
            Form = form;
            Previous = previous;
        }
    }
}
