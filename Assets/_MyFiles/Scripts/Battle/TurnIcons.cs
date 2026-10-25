using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>
    /// The hero's actions left this turn: full icons and blinking icons. A <see cref="IconCost.Half"/> action turns a
    /// full icon into a blinking one instead of using it up, so a perfect string or a weakness hit earns another action.
    /// Normal actions use blinking icons first.
    /// </summary>
    public sealed class TurnIcons
    {
        // ============ Properties ============

        /// <summary>Icons that haven't been touched.</summary>
        public int Full { get; private set; }

        /// <summary>Icons that are blinking: each is one more action.</summary>
        public int Blinking { get; private set; }

        /// <summary>Actions left this turn.</summary>
        public int Remaining => Full + Blinking;

        /// <summary>True when no actions are left.</summary>
        public bool IsEmpty => Remaining <= 0;

        // ============ API ============

        /// <summary>Starts a turn with <paramref name="count"/> full icons.</summary>
        public void Begin(int count)
        {
            Full = Mathf.Max(0, count);
            Blinking = 0;
        }

        /// <summary>Pays for an action.</summary>
        public void Spend(IconCost cost)
        {
            switch (cost)
            {
                case IconCost.Half:
                    if (Full > 0)
                    {
                        Full--;
                        Blinking++;
                    }
                    else
                    {
                        SpendOne();
                    }

                    break;
                case IconCost.Double:
                    SpendOne();
                    SpendOne();
                    break;
                case IconCost.All:
                    Full = 0;
                    Blinking = 0;
                    break;
                default:
                    SpendOne();
                    break;
            }
        }

        // ============ Helpers ============

        private void SpendOne()
        {
            if (Blinking > 0)
            {
                Blinking--;
            }
            else if (Full > 0)
            {
                Full--;
            }
        }
    }
}
