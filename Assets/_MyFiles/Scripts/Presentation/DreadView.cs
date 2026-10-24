using System;
using Brawler.Combat;
using Brawler.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Brawler.Presentation
{
    /// <summary>
    /// HUD for <see cref="Dread"/>: the rank name (NOTICED, UNNERVING, DREADED, FEARED) with a bar filling toward the next,
    /// and the last verb with the dread it earned, bright when fresh and grey when repeated, so players can see that
    /// mixing moves is what scares enemies. Punches on every rank up; FEARED pulses red.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DreadView : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [Tooltip("The scene's dread meter.")]
        [SerializeField] private Dread _dread;

        [Tooltip("Shared event bus. Listens for DreadChangedEvent to punch rank changes.")]
        [SerializeField] private EventBusAsset _eventBus;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Text _rankText;
        [SerializeField] private Image _fill;
        [SerializeField] private Text _verbText;

        [Tooltip("Rank names, rank 0 first (rank 0 shows nothing).")]
        [SerializeField] private string[] _rankNames = { string.Empty, "NOTICED", "UNNERVING", "DREADED", "FEARED" };

        [Tooltip("Rank colours, rank 0 first.")]
        [SerializeField] private Color[] _rankColors =
        {
            new Color(0.8f, 0.8f, 0.85f, 1f),
            new Color(0.8f, 0.8f, 0.85f, 1f),
            new Color(0.95f, 0.85f, 0.55f, 1f),
            new Color(1f, 0.55f, 0.25f, 1f),
            new Color(1f, 0.18f, 0.15f, 1f),
        };

        [Tooltip("Seconds the last verb stays readable.")]
        [SerializeField, Min(0.1f)] private float _verbSeconds = 1.2f;

        [Tooltip("A verb that earned at least this much dread reads as fresh (bright).")]
        [SerializeField, Min(0f)] private float _freshGain = 5f;

        [SerializeField, Min(1f)] private float _punchScale = 1.5f;

        // ============ State ============

        private Action<DreadChangedEvent> _onChanged;
        private float _punch;
        private StyleVerb _shownVerb;
        private float _shownVerbTime = float.NaN;

        // ============ Lifecycle ============

        private void Awake()
        {
            _onChanged = OnChanged;
            if (_group != null)
            {
                _group.alpha = 0f;
            }
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _eventBus.Subscribe(_onChanged);
            }
        }

        private void OnDisable()
        {
            if (_eventBus != null)
            {
                _eventBus.Unsubscribe(_onChanged);
            }
        }

        private void Update()
        {
            if (_dread == null)
            {
                return;
            }

            DreadMeter meter = _dread.Meter;
            int rank = meter.Rank;
            bool feared = rank >= meter.MaxRank && meter.MaxRank > 0;
            float dt = Time.unscaledDeltaTime;
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 3f);

            if (_group != null)
            {
                bool show = meter.Value > 0f;
                _group.alpha = Mathf.MoveTowards(_group.alpha, show ? 1f : 0f, dt * (show ? 8f : 1.5f));
            }

            Color color = rank < _rankColors.Length ? _rankColors[rank] : Color.white;
            if (feared)
            {
                color = Color.Lerp(color, Color.white, 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)));
            }

            if (_rankText != null)
            {
                _rankText.text = rank < _rankNames.Length ? _rankNames[rank] : string.Empty;
                _rankText.color = color;
                _rankText.rectTransform.localScale = Vector3.one * (1f + (_punchScale - 1f) * _punch);
            }

            if (_fill != null)
            {
                _fill.fillAmount = meter.RankProgress;
                _fill.color = color;
            }

            UpdateVerb();
        }

        // ============ Helpers ============

        private void OnChanged(DreadChangedEvent evt)
        {
            if (evt.Rank > evt.Previous)
            {
                _punch = 1f;
            }
        }

        private void UpdateVerb()
        {
            if (_verbText == null)
            {
                return;
            }

            if (_dread.LastVerbTime != _shownVerbTime || _dread.LastVerb != _shownVerb)
            {
                _shownVerb = _dread.LastVerb;
                _shownVerbTime = _dread.LastVerbTime;
                _verbText.text = $"{VerbName(_shownVerb)}  +{Mathf.RoundToInt(_dread.LastGain)}";
            }

            float age = Time.time - _dread.LastVerbTime;
            float alpha = Mathf.Clamp01(1f - age / _verbSeconds);
            Color tint = _dread.LastGain >= _freshGain ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            tint.a = alpha;
            _verbText.color = tint;
        }

        private static string VerbName(StyleVerb verb)
        {
            switch (verb)
            {
                case StyleVerb.Strike: return "STRIKE";
                case StyleVerb.Finisher: return "FINISHER";
                case StyleVerb.Launcher: return "LAUNCHER";
                case StyleVerb.Aerial: return "AERIAL";
                case StyleVerb.Yank: return "YANK";
                case StyleVerb.Zip: return "ZIP";
                case StyleVerb.Slam: return "SLAM";
                case StyleVerb.Parry: return "PARRY";
                case StyleVerb.Ability: return "BLADE RING";
                default: return verb.ToString().ToUpperInvariant();
            }
        }
    }
}
