using Brawler.Combat;
using Brawler.Core;
using Brawler.Presentation;
using UnityEngine;

namespace Brawler.Enemy
{
    /// <summary>
    /// Maps the enemy's state to a <see cref="SpriteClip"/> each frame. The attack follows its frame data like the
    /// player's (wind-up held through the long startup, swing on the active frames) and flashes red once at the start
    /// of every wind-up as the telegraph. Knockdowns tumble, lie, then play the get-up; the dead body blinks before it
    /// despawns.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAnimationDriver : MonoBehaviour
    {
        // ============ Constants ============

        /// <summary>Blink rate of a dead body in its last moments (toggles per second).</summary>
        private const float DeathBlinkRate = 14f;

        /// <summary>Linger progress after which the dead body starts blinking.</summary>
        private const float DeathBlinkStart = 0.5f;

        /// <summary>How fast a body with no death art tips over onto the floor (a quarter turn in about 0.2 s).</summary>
        private const float FallDegreesPerSecond = 450f;

        /// <summary>Seconds a beaten enemy stays on the battle stage (death, then blinking) before it vanishes.</summary>
        private const float BattleVanishSeconds = 1.2f;

        // ============ Serialized Fields ============

        [Header("References")]
        [SerializeField] private EnemyController _enemy;
        [SerializeField] private SpriteAnimator _animator;
        [SerializeField] private BillboardSprite _billboard;

        [Tooltip("Used for the red attack telegraph.")]
        [SerializeField] private HitFlash _flash;

        [Header("Clips")]
        [SerializeField] private SpriteClip _idle;
        [SerializeField] private SpriteClip _run;
        [SerializeField] private SpriteClip _attack;

        [Tooltip("Clip frame where the blow lands / the shot leaves. 0 = default mapping (wind-up pose, hit pose, recovery).")]
        [SerializeField, Min(0)] private int _attackHitFrame;

        [Tooltip("Rising part of a jump.")]
        [SerializeField] private SpriteClip _jump;

        [Tooltip("Falling (after the jump's apex, or off a ledge).")]
        [SerializeField] private SpriteClip _fall;

        [Tooltip("Flinch pose during hitstun.")]
        [SerializeField] private SpriteClip _hurt;

        [Tooltip("Spinning in the air after a launch.")]
        [SerializeField] private SpriteClip _tumble;

        [Tooltip("Lying on the ground (also the dead body).")]
        [SerializeField] private SpriteClip _down;

        [Tooltip("Getting back up; spread over the get-up time.")]
        [SerializeField] private SpriteClip _getUp;

        [Tooltip("Optional one-shot death animation. Without it the tumble/down clips play.")]
        [SerializeField] private SpriteClip _death;

        [Header("Telegraph")]
        [SerializeField] private Color _telegraphColor = new Color(1f, 0.15f, 0.1f, 1f);

        [Tooltip("Fraction of the attack's startup the red flash lasts.")]
        [SerializeField, Range(0f, 1f)] private float _telegraphPortion = 0.7f;

        // ============ State ============

        private int _telegraphedActivation = -1;
        private int _shownFlinch = -1;
        private BattlePose _pose;
        private bool _poseRestart;
        private float _roll;
        private float _poseStart;
        private bool _vanished; // beaten on a battle stage and blinked out: its field death that follows stays unseen

        // ============ Lifecycle ============

        private void LateUpdate()
        {
            if (_enemy == null || _animator == null || _enemy.Context == null)
            {
                return;
            }

            EnemyContext context = _enemy.Context;
            EnemyStates states = context.States;
            IState<EnemyContext> state = _enemy.CurrentState;
            bool visible = true;
            float roll = 0f;
            if (_pose == BattlePose.None && !ReferenceEquals(state, states.Dead))
            {
                _vanished = false; // respawned from the pool
            }

            if (_pose != BattlePose.None)
            {
                ShowPose(ref visible, ref roll);
            }
            else if (ReferenceEquals(state, states.Attack))
            {
                ShowAttack(states.Attack);
            }
            else if (ReferenceEquals(state, states.Knockdown))
            {
                ShowKnockdown(states.Knockdown);
            }
            else if (ReferenceEquals(state, states.Dead))
            {
                if (_death != null || _down != null)
                {
                    Play(_death != null ? _death : states.Dead.HasLanded ? _down : Or(_tumble, _hurt));
                }
                else
                {
                    // No death or knockdown art: hold one frame and tip the body over backwards onto the floor.
                    _animator.ShowFrame(Or(_hurt, _idle), 0);
                    roll = Mathf.MoveTowards(_roll, context.FacingSign < 0 ? -90f : 90f, FallDegreesPerSecond * Time.deltaTime);
                }

                float linger = states.Dead.LingerProgress;
                visible = !_vanished && (linger < DeathBlinkStart || Mathf.Repeat(Time.time * DeathBlinkRate, 2f) < 1f);
            }
            else if (ReferenceEquals(state, states.Air))
            {
                Play(context.VerticalVelocity > 0.5f ? Or(_jump, _idle) : Or(_fall, _idle));
            }
            else if (ReferenceEquals(state, states.Hitstun))
            {
                // Every hit restarts the flinch from its first frame, so each one reads on contact.
                bool newHit = states.Hitstun.EntryCount != _shownFlinch;
                _shownFlinch = states.Hitstun.EntryCount;
                Play(_hurt != null ? _hurt : _idle, newHit);
            }
            else if (ReferenceEquals(state, states.Flee))
            {
                Play(states.Flee.IsCowering ? Or(_hurt, _idle) : _run);
            }
            else if (ReferenceEquals(state, states.Chase) && context.Velocity.sqrMagnitude > 0.05f)
            {
                Play(_run);
            }
            else
            {
                Play(_idle);
            }

            _roll = roll;
            if (_billboard != null)
            {
                _billboard.Roll = roll;
            }

            if (_animator.Renderer != null && _animator.Renderer.enabled != visible)
            {
                _animator.Renderer.enabled = visible;
            }
        }

        // ============ API ============

        /// <summary>
        /// Overrides the sprite for a battle (the enemy is suspended meanwhile). Setting a pose restarts its clip.
        /// <see cref="BattlePose.None"/> hands back to the states.
        /// </summary>
        public void SetPose(BattlePose pose, int variant = 0)
        {
            // Down plays once: setting it again (every beaten enemy at the victory) mustn't bring a body back.
            if (pose == BattlePose.Down && _pose == BattlePose.Down)
            {
                return;
            }

            if (pose != BattlePose.None)
            {
                _vanished = false; // back on stage (a rewind): seen again
            }

            _pose = pose;
            _poseRestart = true;
        }

        // ============ Helpers ============

        /// <summary>
        /// The battle pose. Down means beaten: the death clip (or the down clip, or a tip-over when the art has neither),
        /// then the same blink-out as a field death, gone after <see cref="BattleVanishSeconds"/>.
        /// </summary>
        private void ShowPose(ref bool visible, ref float roll)
        {
            if (_poseRestart)
            {
                _poseStart = Time.time;
            }

            if (_pose == BattlePose.Down)
            {
                float age = Time.time - _poseStart;
                if (_death != null || _down != null)
                {
                    Play(Or(_death, _down), _poseRestart);
                }
                else
                {
                    _animator.ShowFrame(Or(_hurt, _idle), 0);
                    roll = Mathf.MoveTowards(_roll, _enemy.Context.FacingSign < 0 ? -90f : 90f, FallDegreesPerSecond * Time.deltaTime);
                }

                float blink = age / BattleVanishSeconds;
                _vanished |= blink >= 1f;
                visible = !_vanished && (blink < DeathBlinkStart || Mathf.Repeat(Time.time * DeathBlinkRate, 2f) < 1f);
                _poseRestart = false;
                return;
            }

            SpriteClip clip = _pose switch
            {
                BattlePose.Attack => Or(_attack, _idle),
                BattlePose.Hurt => Or(_hurt, _idle),
                BattlePose.Run => Or(_run, _idle),
                _ => _idle,
            };

            Play(clip, _poseRestart);
            _poseRestart = false;
        }

        /// <summary>The clip, or the fallback when the art has no such animation.</summary>
        private static SpriteClip Or(SpriteClip clip, SpriteClip fallback)
        {
            return clip != null ? clip : fallback;
        }

        private void Play(SpriteClip clip, bool restart = false)
        {
            _animator.Play(clip, restart);
            if (_billboard != null && clip != null)
            {
                _billboard.Mirror = clip.Mirrored;
            }
        }

        private void ShowAttack(EnemyAttackState attackState)
        {
            AttackData attack = attackState.CurrentAttack;
            if (attack == null || _attack == null)
            {
                return;
            }

            AttackFrames frames = attack.Frames;
            int frame = attackState.CurrentFrame;
            _animator.ShowFrame(_attack, frames.GetAnimationFrame(frame, _attack.FrameCount, _attackHitFrame));
            if (_billboard != null)
            {
                _billboard.Mirror = _attack.Mirrored;
            }

            // One red flash per swing, as the wind-up begins.
            if (attackState.ActivationCount != _telegraphedActivation && _flash != null)
            {
                _telegraphedActivation = attackState.ActivationCount;
                _flash.Flash(_telegraphColor, FrameTime.ToSeconds(frames.Startup) * _telegraphPortion);
            }
        }

        private void ShowKnockdown(EnemyKnockdownState knockdown)
        {
            switch (knockdown.Phase)
            {
                case EnemyKnockdownState.KnockdownPhase.Airborne:
                    Play(Or(_tumble, _hurt));
                    break;
                case EnemyKnockdownState.KnockdownPhase.Down:
                    Play(Or(_down, _hurt));
                    break;
                default:
                    if (_getUp != null)
                    {
                        int frame = Mathf.Min(_getUp.FrameCount - 1, Mathf.FloorToInt(knockdown.PhaseProgress * _getUp.FrameCount));
                        _animator.ShowFrame(_getUp, frame);
                    }
                    else
                    {
                        Play(_idle);
                    }

                    break;
            }
        }
    }
}
