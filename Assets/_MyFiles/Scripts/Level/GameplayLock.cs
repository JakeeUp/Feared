using UnityEngine;

namespace Brawler.Level
{
    /// <summary>Turns a set of gameplay components (player input, menus) off while a full-screen overlay is up.</summary>
    public static class GameplayLock
    {
        /// <summary>Enables or disables every non-null behaviour in <paramref name="behaviours"/>.</summary>
        public static void Set(Behaviour[] behaviours, bool enabled)
        {
            if (behaviours == null)
            {
                return;
            }

            foreach (Behaviour behaviour in behaviours)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = enabled;
                }
            }
        }
    }
}
