using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>
    /// A hookable enemy the player can swing from while both are in the air (a flier). Hooked mid-air it hangs still
    /// like a ring; when the player jumps off, it is slammed into the ground. On the ground it is yanked as usual.
    /// </summary>
    public interface ISwingTarget : IChainTarget
    {
        /// <summary>True while it can take the player's weight: alive, hookable and flying.</summary>
        bool CanBeSwungFrom { get; }

        /// <summary>Hooked as a pivot: stop dead in the air and stay stunned until <see cref="Release"/> or <see cref="Slam"/>.</summary>
        /// <param name="source">The player.</param>
        void Hold(Transform source);

        /// <summary>The player let go without slamming: a short stun, then back to the fight.</summary>
        void Release();

        /// <summary>Thrown down: take <paramref name="damage"/>, lose flight and drop at <paramref name="speed"/>, stunned on landing.</summary>
        /// <param name="damage">Slam damage.</param>
        /// <param name="speed">Downward speed (units/s).</param>
        /// <param name="stunFrames">Hitstun frames, counted from the slam (long enough to land and be comboed).</param>
        /// <param name="source">The player (DamageInfo source).</param>
        /// <returns>True if the slam connected.</returns>
        bool Slam(int damage, float speed, int stunFrames, Transform source);
    }
}
