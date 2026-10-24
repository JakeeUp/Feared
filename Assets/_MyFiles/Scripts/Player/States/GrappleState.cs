using Brawler.Combat;
using Brawler.Core;
using UnityEngine;

namespace Brawler.Player
{
    /// <summary>
    /// Swinging from a ring the chain has hooked, or from a flier hooked mid-air (it hangs still like a ring; jumping off
    /// slams it into the ground). The throw itself happens outside any state (see <see cref="Chain"/>),
    /// so this starts the moment the hook lands, with whatever momentum the player had: no reel-in, no forced facing.
    /// A pendulum in the X/Y plane with hand-written position-based maths, not a physics joint: integrate gravity, stick
    /// pump and drag, step, then project back onto the rope circle (slack inside it). Speed is capped so the swing never
    /// gains runaway energy, and the controller's collisions still apply. Holding up climbs the rope, down lets it out.
    /// </summary>
    /// <remarks>
    /// Transitions (Tick, priority order): 1. Jump -&gt; release with an upward boost (Air); 2. Chain again -&gt; let go
    /// (Air); 3. Dash -&gt; air dash out; 4. Attack -&gt; air attack out; 5. landed -&gt; locomotion. Exit always hands the swing
    /// velocity to the context, so every way out (including Hitstun) carries the momentum.
    /// Latching refills air jumps/dashes and lifts the wall-jump block, so swing -&gt; double jump -&gt; swing chains work.
    /// </remarks>
    public sealed class GrappleState : IState<PlayerContext>
    {
        // ============ Constants ============

        /// <summary>Minimum |swing X speed| that turns the player to face the swing direction.</summary>
        private const float FacingSpeed = 0.5f;

        /// <summary>How fast the player is drawn onto the ring's depth lane (units/s).</summary>
        private const float DepthAlignSpeed = 8f;

        /// <summary>Seconds after latching before touching the ground lets go (so latching from a standstill can lift off).</summary>
        private const float GroundReleaseGrace = 0.3f;

        /// <summary>Stick Y beyond which the player climbs the rope (a sideways pump never changes the length).</summary>
        private const float ClimbDeadZone = 0.5f;

        // ============ State ============

        private GrappleAnchor _anchor;
        private ISwingTarget _flier;
        private bool _slam;
        private float _ropeLength;
        private float _attachedTime;
        private Vector3 _swingVelocity;

        // ============ Properties ============

        /// <summary>Ring being swung from (null outside this state, or when swinging from a flier).</summary>
        public GrappleAnchor Anchor => _anchor;

        /// <summary>Flier being swung from (null outside this state, or when swinging from a ring).</summary>
        public ISwingTarget Flier => _flier;

        /// <summary>True while swinging from either a ring or a flier.</summary>
        public bool HasPivot => _anchor != null || _flier != null;

        /// <summary>The point the rope hangs from: the ring, or the flier's hook point.</summary>
        public Vector3 Pivot => _anchor != null ? _anchor.Position : _flier != null ? _flier.ChainPoint : Vector3.zero;

        /// <summary>Current rope length (units).</summary>
        public float RopeLength => _ropeLength;

        /// <summary>Current swing velocity (units/s). Drives the swing pose.</summary>
        public Vector3 SwingVelocity => _swingVelocity;

        // ============ IState ============

        /// <inheritdoc />
        public void Enter(PlayerContext context)
        {
            _anchor = context.PendingAnchor;
            _flier = _anchor == null ? context.PendingSwingTarget : null;
            context.PendingAnchor = null;
            context.PendingSwingTarget = null;
            _slam = false;
            if (!HasPivot)
            {
                context.ChangeToLocomotion();
                return;
            }

            PlayerMovementSettings movement = context.Movement;
            if (_anchor != null)
            {
                _anchor.IsTargeted = true;
            }
            else
            {
                _flier.Hold(context.Owner.transform);
            }

            _attachedTime = 0f;
            _swingVelocity = new Vector3(context.Velocity.x, context.VerticalVelocity, 0f);

            Vector3 offset = context.RopeOrigin - Pivot;
            offset.z = 0f;
            // The rope starts exactly as long as the throw. Snapping it shorter would drag the player across in one frame
            // (a huge fake velocity: the fling); a long latch reels in smoothly instead (see Swing).
            _ropeLength = Mathf.Max(offset.magnitude, movement.GrappleMinLength);

            // The rope catches: drop only the part of the velocity pulling away from the ring, keep the rest (momentum in).
            Vector3 radial = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector3.down;
            float outward = Vector3.Dot(_swingVelocity, radial);
            if (outward > 0f)
            {
                _swingVelocity -= radial * outward;
            }

            context.RefillAirMoves();
            context.ResetWallUse();
            context.IsDoubleJumping = false;
        }

        /// <inheritdoc />
        public void Tick(PlayerContext context, float deltaTime)
        {
            if (!HasPivot || deltaTime <= 0f)
            {
                return;
            }

            // The flier died or broke free: nothing to hang from.
            if (_flier != null && !_flier.CanBeChained)
            {
                context.Machine.ChangeState(context.States.Air);
                return;
            }

            if (TryExit(context))
            {
                return;
            }

            _attachedTime += deltaTime;
            Swing(context, deltaTime);

            if (_attachedTime > GroundReleaseGrace && context.IsGrounded && _swingVelocity.y <= 0f)
            {
                context.ChangeToLocomotion();
            }
        }

        /// <inheritdoc />
        public void FixedTick(PlayerContext context, float fixedDeltaTime)
        {
        }

        /// <inheritdoc />
        public void Exit(PlayerContext context)
        {
            context.Velocity = new Vector3(_swingVelocity.x, 0f, 0f);
            context.VerticalVelocity = _swingVelocity.y;

            if (_anchor != null)
            {
                _anchor.IsTargeted = false;
                _anchor.BlockFor(context.Movement.GrappleRegrabDelay);
            }

            if (_flier != null)
            {
                ReleaseFlier(context);
            }

            _anchor = null;
            _flier = null;
        }

        // ============ Swing ============

        /// <summary>One pendulum step: forces, cap, step, project onto the rope, collide.</summary>
        private void Swing(PlayerContext context, float deltaTime)
        {
            PlayerMovementSettings movement = context.Movement;
            Vector3 anchor = Pivot;
            Vector3 origin = context.RopeOrigin;

            Vector3 radial = origin - anchor;
            radial.z = 0f;
            Vector3 radialDir = radial.sqrMagnitude > 0.0001f ? radial.normalized : Vector3.down;
            Vector3 tangent = new Vector3(-radialDir.y, radialDir.x, 0f);

            // Gravity, then pump: push along the tangent in the direction the stick points.
            _swingVelocity.y += movement.Gravity * deltaTime;
            float stick = context.GetMoveInputWorld().x;
            _swingVelocity += tangent * (Vector3.Dot(tangent, Vector3.right) * stick * movement.SwingPumpAcceleration * deltaTime);
            _swingVelocity *= Mathf.Max(0f, 1f - movement.SwingDamping * deltaTime);
            _swingVelocity = Vector3.ClampMagnitude(_swingVelocity, movement.SwingMaxSpeed);

            // Reel a long latch in toward the max length at a steady speed; otherwise the stick climbs the rope.
            float climb = context.Input != null ? context.Input.Move.y : 0f;
            if (_ropeLength > movement.GrappleMaxLength)
            {
                _ropeLength = Mathf.Max(movement.GrappleMaxLength, _ropeLength - movement.GrappleReelSpeed * deltaTime);
            }
            else if (Mathf.Abs(climb) > ClimbDeadZone)
            {
                _ropeLength = Mathf.Clamp(_ropeLength - Mathf.Sign(climb) * movement.SwingClimbSpeed * deltaTime,
                    movement.GrappleMinLength, movement.GrappleMaxLength);
            }

            // Step, then project back onto the circle: the rope is rigid while taut, slack inside it.
            Vector3 next = origin + _swingVelocity * deltaTime;
            Vector3 fromAnchor = next - anchor;
            fromAnchor.z = 0f;
            if (fromAnchor.magnitude > _ropeLength)
            {
                fromAnchor = fromAnchor.normalized * _ropeLength;
            }

            Vector3 desired = new Vector3(anchor.x + fromAnchor.x, anchor.y + fromAnchor.y, origin.z);
            desired.z = Mathf.MoveTowards(origin.z, anchor.z, DepthAlignSpeed * deltaTime);

            Vector3 displacement = desired - origin;
            Vector3 before = context.Controller.transform.position;
            CollisionFlags flags = context.MoveDirect(displacement, deltaTime);
            Vector3 moved = context.Controller.transform.position - before;

            // The velocity is whatever actually happened: the projection removes the radial part, walls kill the rest.
            // Capped again: whatever the projection did, it never becomes a fling.
            _swingVelocity = flags == CollisionFlags.None
                ? new Vector3(displacement.x, displacement.y, 0f) / deltaTime
                : new Vector3(moved.x, moved.y, 0f) / deltaTime;
            _swingVelocity = Vector3.ClampMagnitude(_swingVelocity, movement.SwingMaxSpeed);

            if (Mathf.Abs(_swingVelocity.x) > FacingSpeed)
            {
                context.FacingSign = _swingVelocity.x > 0f ? 1 : -1;
            }
        }

        /// <summary>Lets go of the flier: a jump off slams it into the ground, any other exit just frees it.</summary>
        private void ReleaseFlier(PlayerContext context)
        {
            if (!_slam)
            {
                _flier.Release();
                return;
            }

            PlayerMovementSettings movement = context.Movement;
            Vector3 point = _flier.ChainPoint;
            Transform player = context.Owner.transform;
            if (_flier.Slam(movement.SlamDamage, movement.SlamSpeed, movement.SlamStunFrames, player))
            {
                var info = new DamageInfo(movement.SlamDamage, Vector3.down * movement.SlamSpeed, movement.SlamStunFrames, point, player);
                Transform target = _flier is Component component ? component.transform : null;
                context.Owner.PublishHit(info, target, movement.SlamHitStopFrames, movement.SlamScreenShake, StyleVerb.Slam);
            }
        }

        // ============ Transitions ============

        private bool TryExit(PlayerContext context)
        {
            InputBuffer buffer = context.Buffer;
            float now = context.Time;

            if (buffer.TryConsume(BufferedCommand.Jump, now))
            {
                _slam = _flier != null; // jumping off a flier drives it into the ground
                PlayerMovementSettings movement = context.Movement;
                _swingVelocity.x *= movement.SwingReleaseCarry;
                _swingVelocity.y = Mathf.Max(_swingVelocity.y, 0f) + movement.SwingReleaseJumpBoost;
                context.Machine.ChangeState(context.States.Air);
                return true;
            }

            // Chain again: let go and leave the press buffered, so the chain flies at the next ring (this one is blocked
            // for a moment) on the same press. Ring to ring is one fluid input; with nothing in reach it just lets go.
            if (buffer.Peek(BufferedCommand.Grapple, now))
            {
                context.Machine.ChangeState(context.States.Air);
                return true;
            }

            return context.TryStartDash() || context.TryStartAttack();
        }
    }
}
