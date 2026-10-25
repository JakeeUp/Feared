using System;
using Brawler.Core;
using UnityEngine;

namespace Brawler.Combat
{
    /// <summary>
    /// The scene's <see cref="DreadMeter"/>, fed from the event bus: the player's hits (by <see cref="StyleVerb"/>),
    /// parries and kills raise it, hits on the player knock it down. Publishes <see cref="DreadChangedEvent"/> when the
    /// rank changes, so enemies and the HUD react without knowing about each other.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Dread : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [Tooltip("Shared event bus: listens for hits, parries and kills; publishes DreadChangedEvent.")]
        [SerializeField] private EventBusAsset _eventBus;

        [Tooltip("The player root: its hits raise dread, hits on it lower dread.")]
        [SerializeField] private Transform _player;

        [SerializeField] private DreadRules _rules = DreadRules.Default;

        // ============ State ============

        private DreadMeter _meter;
        private Action<HitEvent> _onHit;
        private Action<ParryEvent> _onParry;
        private Action<EnemyDefeatedEvent> _onDefeated;
        private int _publishedRank;

        // ============ Properties ============

        /// <summary>The meter (value, rank, progress, peak).</summary>
        public DreadMeter Meter => _meter ??= new DreadMeter(_rules);

        /// <summary>Stops the meter draining while true (see <see cref="DreadMeter.HoldDecay"/>).</summary>
        public bool HoldDecay
        {
            get => Meter.HoldDecay;
            set => Meter.HoldDecay = value;
        }

        /// <summary>The last verb that scored, and when (scaled time), for the HUD.</summary>
        public StyleVerb LastVerb { get; private set; }

        /// <summary>Dread the last verb earned (lower when it repeated).</summary>
        public float LastGain { get; private set; }

        /// <summary>Time.time of the last verb, or -infinity.</summary>
        public float LastVerbTime { get; private set; } = float.NegativeInfinity;

        // ============ Lifecycle ============

        private void Awake()
        {
            _onHit = OnHit;
            _onParry = OnParry;
            _onDefeated = OnDefeated;
        }

        private void OnEnable()
        {
            if (_eventBus == null)
            {
                return;
            }

            _eventBus.Subscribe(_onHit);
            _eventBus.Subscribe(_onParry);
            _eventBus.Subscribe(_onDefeated);
        }

        private void OnDisable()
        {
            if (_eventBus == null)
            {
                return;
            }

            _eventBus.Unsubscribe(_onHit);
            _eventBus.Unsubscribe(_onParry);
            _eventBus.Unsubscribe(_onDefeated);
        }

        private void Update()
        {
            Meter.Tick(Time.time, Time.deltaTime);
            PublishIfChanged();
        }

        // ============ Helpers ============

        private void OnHit(HitEvent evt)
        {
            if (_player == null)
            {
                return;
            }

            if (evt.Target == _player)
            {
                if (evt.Damage.Amount > 0)
                {
                    Meter.Hurt();
                    PublishIfChanged();
                }

                return;
            }

            if (evt.Damage.Source == _player)
            {
                Score(evt.Verb);
            }
        }

        private void OnParry(ParryEvent evt)
        {
            if (_player != null && evt.Defender == _player)
            {
                Score(StyleVerb.Parry);
            }
        }

        private void OnDefeated(EnemyDefeatedEvent evt)
        {
            Meter.RegisterKill(Time.time);
            PublishIfChanged();
        }

        private void Score(StyleVerb verb)
        {
            LastGain = Meter.Register(verb, Time.time);
            LastVerb = verb;
            LastVerbTime = Time.time;
            PublishIfChanged();
        }

        private void PublishIfChanged()
        {
            int rank = Meter.Rank;
            if (rank == _publishedRank)
            {
                return;
            }

            int previous = _publishedRank;
            _publishedRank = rank;
            if (_eventBus != null)
            {
                _eventBus.Publish(new DreadChangedEvent(rank, previous, Meter.MaxRank));
            }
        }
    }
}
