using System.Collections.Generic;
using UnityEngine;

namespace Brawler.Core
{
    /// <summary>
    /// Turns gameplay components (player input, menus) off while something owns the screen: a full-screen overlay or a
    /// battle. Holds are counted per behaviour, so two owners can overlap (pause opened mid-battle) and a behaviour only
    /// comes back once every owner has let go, in the enabled state it had before the first hold.
    /// </summary>
    public static class GameplayLock
    {
        // ============ State ============

        private static readonly Dictionary<object, Behaviour[]> s_owners = new Dictionary<object, Behaviour[]>();
        private static readonly Dictionary<Behaviour, int> s_counts = new Dictionary<Behaviour, int>();
        private static readonly Dictionary<Behaviour, bool> s_wasEnabled = new Dictionary<Behaviour, bool>();

        // ============ API ============

        /// <summary>
        /// Disables every non-null behaviour in <paramref name="behaviours"/> on behalf of <paramref name="owner"/>.
        /// Acquiring again with the same owner replaces its previous hold.
        /// </summary>
        public static void Acquire(object owner, Behaviour[] behaviours)
        {
            if (owner == null)
            {
                return;
            }

            Release(owner);
            Behaviour[] held = behaviours != null ? (Behaviour[])behaviours.Clone() : new Behaviour[0];
            s_owners[owner] = held;
            foreach (Behaviour behaviour in held)
            {
                if (behaviour == null)
                {
                    continue;
                }

                s_counts.TryGetValue(behaviour, out int count);
                if (count == 0)
                {
                    s_wasEnabled[behaviour] = behaviour.enabled;
                    behaviour.enabled = false;
                }

                s_counts[behaviour] = count + 1;
            }
        }

        /// <summary>Lets go of everything <paramref name="owner"/> holds. A no-op when it holds nothing.</summary>
        public static void Release(object owner)
        {
            if (owner == null || !s_owners.TryGetValue(owner, out Behaviour[] held))
            {
                return;
            }

            s_owners.Remove(owner);
            foreach (Behaviour behaviour in held)
            {
                // A destroyed behaviour still works as a key (instance id), so its count is cleared either way.
                if (ReferenceEquals(behaviour, null) || !s_counts.TryGetValue(behaviour, out int count))
                {
                    continue;
                }

                if (count > 1)
                {
                    s_counts[behaviour] = count - 1;
                    continue;
                }

                s_counts.Remove(behaviour);
                s_wasEnabled.Remove(behaviour, out bool wasEnabled);
                if (behaviour != null)
                {
                    behaviour.enabled = wasEnabled;
                }
            }
        }

        /// <summary>True while any owner holds <paramref name="behaviour"/>.</summary>
        public static bool IsHeld(Behaviour behaviour)
        {
            return !ReferenceEquals(behaviour, null) && s_counts.ContainsKey(behaviour);
        }

        /// <summary>True while <paramref name="owner"/> holds anything.</summary>
        public static bool Holds(object owner)
        {
            return owner != null && s_owners.ContainsKey(owner);
        }

        // ============ Helpers ============

        /// <summary>Clears every hold (domain reload is off, so statics outlive a play session).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            s_owners.Clear();
            s_counts.Clear();
            s_wasEnabled.Clear();
        }
    }
}
