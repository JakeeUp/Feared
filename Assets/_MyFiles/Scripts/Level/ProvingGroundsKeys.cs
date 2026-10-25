using System.Collections.Generic;
using Brawler.Combat;
using Brawler.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// Test-level shortcuts for the Proving Grounds: jump the dread meter to FEARED or empty it, heal, clear every
    /// enemy, and start, ambush or win a battle with the nearest enemies, so each system can be checked without playing
    /// up to it. Shows the keys and the live dread in a corner.
    /// Never built into the Cathedral.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProvingGroundsKeys : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private Dread _dread;
        [SerializeField] private Health _playerHealth;

        [Tooltip("Starts the debug battles (F6, F9) and wins them (F8).")]
        [SerializeField] private BattleDirector _battle;

        [Tooltip("Corner readout: the keys and the live dread value.")]
        [SerializeField] private Text _legend;

        // ============ Constants ============

        private const int KillDamage = 99999;

        /// <summary>Enemies this close to the hero join a debug battle (the nearest few).</summary>
        private const float BattleRange = 10f;

        private const int BattleSize = 3;

        // ============ State ============

        private readonly List<EnemyController> _nearby = new List<EnemyController>();

        // ============ Lifecycle ============

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f2Key.wasPressedThisFrame && _dread != null)
                {
                    _dread.Meter.Add(float.MaxValue, Time.time);
                }

                if (keyboard.f3Key.wasPressedThisFrame && _dread != null)
                {
                    _dread.Meter.Reset();
                }

                if (keyboard.f4Key.wasPressedThisFrame && _playerHealth != null)
                {
                    _playerHealth.ResetToMax();
                }

                if (keyboard.f5Key.wasPressedThisFrame)
                {
                    KillAll();
                }

                if (keyboard.f6Key.wasPressedThisFrame || keyboard.f9Key.wasPressedThisFrame)
                {
                    StartBattle(keyboard.f9Key.wasPressedThisFrame ? BattleOpener.Ambushed : BattleOpener.Neutral);
                }

                if (keyboard.f8Key.wasPressedThisFrame && _battle != null)
                {
                    _battle.ForceWin();
                }
            }

            if (_legend != null && _dread != null)
            {
                DreadMeter meter = _dread.Meter;
                _legend.text = $"PROVING GROUNDS\nF2 FEARED   F3 calm   F4 heal   F5 clear enemies\n" +
                               $"F6 battle nearest   F9 battle (ambushed)   F8 win battle\n" +
                               $"dread {meter.Value:0}  rank {meter.Rank}/{meter.MaxRank}  peak {meter.PeakRank}";
            }
        }

        // ============ API ============

        /// <summary>Starts a battle with the nearest enemies (F6, or F9 ambushed). False when none are in range.</summary>
        public bool StartBattle(BattleOpener opener)
        {
            return _battle != null && _battle.StartBattle(Nearest(), opener);
        }

        /// <summary>Wins the battle under way (F8).</summary>
        public void WinBattle()
        {
            if (_battle != null)
            {
                _battle.ForceWin();
            }
        }

        // ============ Helpers ============

        /// <summary>The living enemies nearest the hero, closest first.</summary>
        private List<EnemyController> Nearest()
        {
            _nearby.Clear();
            Vector3 hero = _playerHealth != null ? _playerHealth.transform.position : transform.position;
            foreach (EnemyController enemy in FindObjectsByType<EnemyController>())
            {
                if (enemy.isActiveAndEnabled && !enemy.Health.IsDead && Vector3.Distance(enemy.transform.position, hero) <= BattleRange)
                {
                    _nearby.Add(enemy);
                }
            }

            _nearby.Sort((a, b) => Vector3.Distance(a.transform.position, hero).CompareTo(Vector3.Distance(b.transform.position, hero)));
            if (_nearby.Count > BattleSize)
            {
                _nearby.RemoveRange(BattleSize, _nearby.Count - BattleSize);
            }

            return _nearby;
        }

        private static void KillAll()
        {
            foreach (EnemyController enemy in FindObjectsByType<EnemyController>())
            {
                if (enemy.isActiveAndEnabled)
                {
                    enemy.TryApplyDamage(new DamageInfo(KillDamage, Vector3.zero, 0, enemy.transform.position, null));
                }
            }
        }
    }
}
