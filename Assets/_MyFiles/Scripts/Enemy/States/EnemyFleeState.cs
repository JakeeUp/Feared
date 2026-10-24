using Brawler.Core;
using UnityEngine;

namespace Brawler.Enemy
{
    /// <summary>
    /// Broken by the player's dread (<see cref="EnemyCoordinator.IsBroken"/>): runs away instead of fighting, faster than
    /// it chases, and cowers when a ledge or wall stops it. Fliers climb and pull away. Leaves the attack queue on entry
    /// and goes back to chasing as soon as the dread rank drops. The chain is how the player catches it.
    /// </summary>
    public sealed class EnemyFleeState : IState<EnemyContext>
    {
        // ============ Constants ============

        /// <summary>Fleeing speed as a multiple of MoveSpeed: panic is faster than pursuit.</summary>
        private const float PanicSpeed = 1.25f;

        /// <summary>How far above its hover height a fleeing flier climbs (units).</summary>
        private const float FlierClimb = 2.5f;

        /// <summary>Below this speed a grounded runner counts as cornered.</summary>
        private const float CorneredSpeed = 0.4f;

        // ============ Properties ============

        /// <summary>True while cornered (against a wall or at a ledge) and cringing in place.</summary>
        public bool IsCowering { get; private set; }

        // ============ IState ============

        /// <inheritdoc />
        public void Enter(EnemyContext context)
        {
            IsCowering = false;
            context.WithdrawFromQueue();
        }

        /// <inheritdoc />
        public void Tick(EnemyContext context, float deltaTime)
        {
            if (!context.IsBroken || context.Target == null)
            {
                context.Machine.ChangeState(context.States.Chase);
                return;
            }

            EnemySettings settings = context.Settings;
            Vector3 toTarget = context.ToTarget();
            float away = toTarget.x > 0f ? -1f : 1f;
            context.FacingSign = (int)away;

            if (context.IsFlying)
            {
                Vector3 desiredPlanar = new Vector3(away * settings.MoveSpeed * PanicSpeed, 0f, 0f);
                context.Velocity = Vector3.MoveTowards(context.Velocity, desiredPlanar, settings.Acceleration * deltaTime);
                float height = context.Target.position.y + settings.HoverHeight + FlierClimb - context.Position.y;
                float climb = Mathf.Clamp(height * 3f, -settings.MoveSpeed, settings.MoveSpeed);
                context.VerticalVelocity = Mathf.MoveTowards(context.VerticalVelocity, climb, settings.HoverAcceleration * deltaTime);
                context.Move(context.Velocity, deltaTime);
                IsCowering = false;
                return;
            }

            if (!context.IsGrounded && context.VerticalVelocity < -3f)
            {
                context.Machine.ChangeState(context.States.Air);
                return;
            }

            // Run straight away along X, drifting back toward the middle lane.
            Vector3 desired = new Vector3(away * settings.MoveSpeed * PanicSpeed, 0f, -context.Position.z * settings.DepthSpeedMultiplier);
            bool safe = context.IsSafeStep(desired);
            if (!safe)
            {
                desired = Vector3.zero;
                context.Velocity = Vector3.zero;
            }

            context.Velocity = Vector3.MoveTowards(context.Velocity, desired, settings.Acceleration * deltaTime);
            context.Move(context.Velocity, deltaTime);

            bool blocked = (context.LastCollision & CollisionFlags.Sides) != 0;
            IsCowering = !safe || (blocked && Mathf.Abs(context.Controller.velocity.x) < CorneredSpeed);
        }

        /// <inheritdoc />
        public void FixedTick(EnemyContext context, float fixedDeltaTime)
        {
        }

        /// <inheritdoc />
        public void Exit(EnemyContext context)
        {
            IsCowering = false;
        }
    }
}
