using System;
using System.Collections.Generic;
using Brawler.Combat;
using Brawler.Core;
using UnityEngine;

namespace Brawler.Enemy
{
    /// <summary>
    /// Scene-level brain shared by every enemy: who to fight (<see cref="Target"/>), which camera sprites face, the
    /// <see cref="AttackDirector"/> that makes the group take turns, and a registry that hands each enemy its own
    /// waiting spot so the ones not attacking spread around the target instead of clumping. Enemies receive it from
    /// the spawner (prefabs can't reference scene objects). It also tracks how afraid the group is of the player
    /// (<see cref="DreadChangedEvent"/>): every dread rank makes attacks come further apart, and at the top rank the
    /// light enemies break and flee (<see cref="IsBroken"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCoordinator : MonoBehaviour
    {
        // ============ Constants ============

        /// <summary>Depth offsets (units) of the waiting spots, assigned by registration order.</summary>
        private static readonly float[] WaitLaneOffsets = { 0f, 1.1f, -1.1f, 2f, -2f, 0.55f, -0.55f };

        // ============ Serialized Fields ============

        [Tooltip("What enemies chase and attack (the player root).")]
        [SerializeField] private Transform _target;

        [Tooltip("Camera transform handed to enemy billboards and health bars.")]
        [SerializeField] private Transform _cameraTransform;

        [Tooltip("How many enemies may close in / attack at once. 1 = strict turns.")]
        [SerializeField, Min(1)] private int _maxAttackers = 1;

        [Tooltip("Minimum seconds between two attacks starting, across the whole group (the fight's rhythm).")]
        [SerializeField, Min(0f)] private float _minAttackInterval = 0.9f;

        [Header("Fear")]
        [Tooltip("Shared event bus: listens for DreadChangedEvent.")]
        [SerializeField] private EventBusAsset _eventBus;

        [Tooltip("Extra gap between attacks per dread rank (0.35 = rank 2 waits 1.7x as long).")]
        [SerializeField, Min(0f)] private float _hesitationPerRank = 0.35f;

        // ============ State ============

        private AttackDirector _director;
        private readonly List<EnemyController> _registered = new List<EnemyController>(16);
        private Action<DreadChangedEvent> _onDread;

        // ============ Properties ============

        /// <summary>The enemies' target.</summary>
        public Transform Target => _target;

        /// <summary>Camera for billboards.</summary>
        public Transform CameraTransform => _cameraTransform;

        /// <summary>Turn-taking.</summary>
        public AttackDirector Director => _director ??= new AttackDirector(_maxAttackers, _minAttackInterval);

        /// <summary>The player's dread rank, as last published (0 = unafraid).</summary>
        public int FearRank { get; private set; }

        /// <summary>True at the top dread rank (FEARED): light enemies flee instead of fighting.</summary>
        public bool IsBroken { get; private set; }

        // ============ Lifecycle ============

        private void Awake()
        {
            _onDread = OnDreadChanged;
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _eventBus.Subscribe(_onDread);
            }
        }

        private void OnDisable()
        {
            if (_eventBus != null)
            {
                _eventBus.Unsubscribe(_onDread);
            }

            SetFear(0, false);
            _director?.Clear();
            _registered.Clear();
        }

        // ============ API ============

        /// <summary>Adds an enemy to the group (on spawn).</summary>
        public void Register(EnemyController enemy)
        {
            if (enemy != null && !_registered.Contains(enemy))
            {
                _registered.Add(enemy);
            }
        }

        /// <summary>Removes an enemy from the group (on despawn).</summary>
        public void Unregister(EnemyController enemy)
        {
            _registered.Remove(enemy);
            Director.Withdraw(enemy);
        }

        /// <summary>Applies a dread rank: hesitation between attacks, and whether the weak break.</summary>
        public void SetFear(int rank, bool broken)
        {
            FearRank = Mathf.Max(0, rank);
            IsBroken = broken;
            Director.IntervalScale = 1f + FearRank * _hesitationPerRank;
        }

        /// <summary>Depth offset of this enemy's waiting spot, so waiting enemies fan out across lanes.</summary>
        public float WaitLaneOffset(EnemyController enemy)
        {
            int index = _registered.IndexOf(enemy);
            return index < 0 ? 0f : WaitLaneOffsets[index % WaitLaneOffsets.Length];
        }

        // ============ Helpers ============

        private void OnDreadChanged(DreadChangedEvent evt)
        {
            SetFear(evt.Rank, evt.IsFeared);
        }
    }
}
