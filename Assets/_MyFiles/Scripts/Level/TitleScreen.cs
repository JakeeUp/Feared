using Brawler.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// Opening card over the live grounds diorama: the title, a "demo, in development" line and a pulsing "press any
    /// key" prompt. Gameplay input, the menus and the HUD stay off until any key, click or gamepad button. In a browser
    /// that first press is also what lets audio start and gives the game keyboard focus. A restart skips the card.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TitleScreen : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private CanvasGroup _group;

        [Tooltip("Pulses while waiting for a press.")]
        [SerializeField] private Text _prompt;

        [Tooltip("Components disabled while the card shows (player input, abilities, pause and upgrade menus).")]
        [SerializeField] private Behaviour[] _disableWhileShowing = new Behaviour[0];

        [Tooltip("Canvases hidden while the card shows (the HUD). Only the Canvas is switched off, so the HUD keeps listening.")]
        [SerializeField] private Canvas[] _hideWhileShowing = new Canvas[0];

        [Tooltip("Ignore presses for this long after loading, so a held key doesn't skip the card.")]
        [SerializeField, Min(0f)] private float _inputDelay = 0.4f;

        [SerializeField, Min(0.05f)] private float _fadeSeconds = 0.6f;

        // ============ Runtime ============

        private bool _showing;
        private float _shownAt;

        // ============ Properties ============

        /// <summary>Set by a restart so the reloaded level starts straight into play. Consumed on the next load.</summary>
        public static bool SkipNext { get; set; }

        /// <summary>True until the player dismisses the card.</summary>
        public bool IsShowing => _showing;

        // ============ Lifecycle ============

        /// <summary>Clears the skip flag on entering Play Mode (domain reload is disabled in this project).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SkipNext = false;
        }

        private void Start()
        {
            if (SkipNext)
            {
                SkipNext = false;
                SetVisible(false);
                if (RunTimer.Instance != null)
                {
                    RunTimer.Instance.Begin();
                }

                return;
            }

            _showing = true;
            _shownAt = Time.unscaledTime;
            SetVisible(true);
            GameplayLock.Acquire(this, _disableWhileShowing);
            SetHidden(true);
        }

        private void OnDisable()
        {
            GameplayLock.Release(this); // never strand the player's input behind a card that is gone
        }

        private void Update()
        {
            if (_showing)
            {
                if (Time.unscaledTime - _shownAt >= _inputDelay && AnyPress())
                {
                    Dismiss();
                }

                if (_prompt != null)
                {
                    Color c = _prompt.color;
                    c.a = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
                    _prompt.color = c;
                }
            }
            else if (_group != null && _group.alpha > 0f)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, 0f, Time.unscaledDeltaTime / _fadeSeconds);
                if (_group.alpha <= 0f)
                {
                    _group.gameObject.SetActive(false);
                }
            }
        }

        // ============ API ============

        /// <summary>Hides the card, hands control to the player and starts the run clock.</summary>
        public void Dismiss()
        {
            if (!_showing)
            {
                return;
            }

            _showing = false;
            GameplayLock.Release(this);
            SetHidden(false);
            if (_group != null)
            {
                _group.blocksRaycasts = false;
            }

            if (RunTimer.Instance != null)
            {
                RunTimer.Instance.Begin();
            }
        }

        // ============ Helpers ============

        /// <summary>Any key, a mouse click or a face/start button this frame.</summary>
        private static bool AnyPress()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                                   || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
                                   || pad.startButton.wasPressedThisFrame);
        }

        private void SetVisible(bool visible)
        {
            if (_group == null)
            {
                return;
            }

            _group.gameObject.SetActive(visible);
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
        }

        private void SetHidden(bool hidden)
        {
            foreach (Canvas canvas in _hideWhileShowing)
            {
                if (canvas != null)
                {
                    canvas.enabled = !hidden;
                }
            }
        }
    }
}
