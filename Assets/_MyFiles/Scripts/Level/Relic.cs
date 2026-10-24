using Brawler.Player;
using UnityEngine;

namespace Brawler.Level
{
    /// <summary>
    /// A hidden relic on a hard chain route (hanging under a ring, reached by climbing the rope). Touching it collects it
    /// for the rest of the run; the results card shows how many were found, and each one takes time off the graded time.
    /// </summary>
    public sealed class Relic : PlayerTrigger
    {
        // ============ Serialized Fields ============

        [Tooltip("Spins and bobs; hidden once collected.")]
        [SerializeField] private Transform _visual;

        [SerializeField, Min(0f)] private float _spinSpeed = 90f;

        [SerializeField, Min(0f)] private float _bobHeight = 0.12f;

        // ============ Runtime ============

        private Vector3 _visualStart;
        private bool _collected;

        // ============ Properties ============

        /// <summary>True once the player has picked it up.</summary>
        public bool IsCollected => _collected;

        // ============ Lifecycle ============

        private void Awake()
        {
            if (_visual != null)
            {
                _visualStart = _visual.localPosition;
            }
        }

        private void Update()
        {
            if (_collected || _visual == null)
            {
                return;
            }

            _visual.Rotate(0f, _spinSpeed * Time.deltaTime, 0f, Space.World);
            _visual.localPosition = _visualStart + Vector3.up * (Mathf.Sin(Time.time * 2f) * _bobHeight);
        }

        // ============ PlayerTrigger ============

        /// <inheritdoc />
        protected override void OnPlayerEnter(PlayerController player)
        {
            if (_collected)
            {
                return;
            }

            _collected = true;
            if (_visual != null)
            {
                _visual.gameObject.SetActive(false);
            }

            int found = 1;
            int total = 1;
            if (RunTimer.Instance != null)
            {
                RunTimer.Instance.CollectRelic();
                found = RunTimer.Instance.Relics;
                total = RunTimer.Instance.RelicTotal;
            }

            if (LevelBanner.Instance != null)
            {
                LevelBanner.Instance.ShowToast($"RELIC FOUND  {found}/{total}", 2.5f);
            }
        }
    }
}
