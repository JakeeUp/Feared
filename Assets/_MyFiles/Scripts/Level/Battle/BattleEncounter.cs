using System.Collections.Generic;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Player;
using UnityEngine;

namespace Brawler.Level
{
    /// <summary>
    /// A stretch of field where fights become turn-based battles, opened by whoever lands the first blow (Metaphor:
    /// ReFantazio): strike an enemy inside the box first and the battle starts with the Advantage; get hit by one first
    /// and you're Ambushed. The enemies in the box nearest the hero join.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class BattleEncounter : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private EventBusAsset _eventBus;
        [SerializeField] private BattleDirector _battle;

        [Tooltip("Most enemies that join one battle (the nearest).")]
        [SerializeField, Range(1, 6)] private int _maxEnemies = 3;

        // ============ State ============

        private readonly List<EnemyController> _joining = new List<EnemyController>();
        private System.Action<HitEvent> _onHit;
        private BoxCollider _box;
        private Transform _hero;
        private BattleOpener? _pending;

        // ============ Lifecycle ============

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
            _onHit = OnHit;
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _eventBus.Subscribe(_onHit);
            }
        }

        private void OnDisable()
        {
            if (_eventBus != null)
            {
                _eventBus.Unsubscribe(_onHit);
            }
        }

        private void Update()
        {
            // Started a frame after the blow, so the hit (its hitstop, damage number and dread) lands on the field first.
            if (_pending.HasValue && _battle != null && !_battle.InBattle && _hero != null)
            {
                _battle.StartBattle(Nearest(_hero.position), _pending.Value);
            }

            _pending = null;
        }

        // ============ Events ============

        private void OnHit(HitEvent hit)
        {
            if (_battle == null || _battle.InBattle || _pending.HasValue || hit.Target == null)
            {
                return;
            }

            Transform source = hit.Damage.Source;
            bool heroStruck = source != null && source.GetComponentInParent<PlayerController>() != null;
            EnemyController target = hit.Target.GetComponentInParent<EnemyController>();
            if (heroStruck && target != null && Inside(target.transform.position))
            {
                _hero = source.GetComponentInParent<PlayerController>().transform;
                _pending = BattleOpener.Advantage;
                return;
            }

            PlayerController hero = hit.Target.GetComponentInParent<PlayerController>();
            EnemyController attacker = source != null ? source.GetComponentInParent<EnemyController>() : null;
            if (hero != null && attacker != null && Inside(attacker.transform.position))
            {
                _hero = hero.transform;
                _pending = BattleOpener.Ambushed;
            }
        }

        // ============ Helpers ============

        private bool Inside(Vector3 point)
        {
            return _box != null && _box.bounds.Contains(point);
        }

        /// <summary>The living enemies in the box, nearest <paramref name="hero"/> first, at most <see cref="_maxEnemies"/>.</summary>
        private List<EnemyController> Nearest(Vector3 hero)
        {
            _joining.Clear();
            foreach (EnemyController enemy in FindObjectsByType<EnemyController>())
            {
                if (enemy.isActiveAndEnabled && !enemy.Health.IsDead && Inside(enemy.transform.position))
                {
                    _joining.Add(enemy);
                }
            }

            _joining.Sort((a, b) => Vector3.Distance(a.transform.position, hero).CompareTo(Vector3.Distance(b.transform.position, hero)));
            if (_joining.Count > _maxEnemies)
            {
                _joining.RemoveRange(_maxEnemies, _joining.Count - _maxEnemies);
            }

            return _joining;
        }
    }
}
