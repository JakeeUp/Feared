using Brawler.Combat;
using Brawler.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// Test-level shortcuts for the Proving Grounds: jump the dread meter to FEARED or empty it, heal, and clear every
    /// enemy, so each system can be checked without playing up to it. Shows the keys and the live dread in a corner.
    /// Never built into the Cathedral.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProvingGroundsKeys : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private Dread _dread;
        [SerializeField] private Health _playerHealth;

        [Tooltip("Corner readout: the keys and the live dread value.")]
        [SerializeField] private Text _legend;

        // ============ Constants ============

        private const int KillDamage = 99999;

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
            }

            if (_legend != null && _dread != null)
            {
                DreadMeter meter = _dread.Meter;
                _legend.text = $"PROVING GROUNDS\nF2 FEARED   F3 calm   F4 heal   F5 clear enemies\n" +
                               $"dread {meter.Value:0}  rank {meter.Rank}/{meter.MaxRank}  peak {meter.PeakRank}";
            }
        }

        // ============ Helpers ============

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
