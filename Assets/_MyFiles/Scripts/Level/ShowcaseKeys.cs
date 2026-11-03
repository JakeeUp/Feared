using Brawler.Player;
using Brawler.Presentation;
using Brawler.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// Recording shortcuts for the Showcase greybox level: warp between its bays ([ and ], or PageUp / PageDown),
    /// hide every overlay for a clean take (H), and unlock all abilities (F10). The bay the hero stands in becomes the
    /// respawn point, so a fall puts you back at the start of the clip you're shooting.
    /// Never built into the Cathedral.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShowcaseKeys : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private PlayerController _player;
        [SerializeField] private CameraRig _rig;
        [SerializeField] private AbilityLoadout _loadout;

        [Tooltip("Where each bay starts, west to east. The object's name is the bay's title.")]
        [SerializeField] private Transform[] _bays = new Transform[0];

        [Tooltip("Corner readout: the bay and the keys. Hidden with H.")]
        [SerializeField] private Text _legend;

        [Tooltip("Canvases hidden with H for a clean take (the HUD, the run UI).")]
        [SerializeField] private Canvas[] _overlays = new Canvas[0];

        // ============ State ============

        private int _bay;
        private bool _clean;

        // ============ Lifecycle ============

        private void Update()
        {
            int current = BayAt(_player != null ? _player.transform.position.x : 0f);
            if (current != _bay && _player != null)
            {
                _bay = current;
                _player.RespawnPoint = _bays[_bay].position;
                ShowLegend();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.rightBracketKey.wasPressedThisFrame || keyboard.pageDownKey.wasPressedThisFrame)
                {
                    Warp(_bay + 1);
                }

                if (keyboard.leftBracketKey.wasPressedThisFrame || keyboard.pageUpKey.wasPressedThisFrame)
                {
                    Warp(_bay - 1);
                }

                if (keyboard.hKey.wasPressedThisFrame)
                {
                    SetClean(!_clean);
                }

                if (keyboard.f10Key.wasPressedThisFrame)
                {
                    UnlockAbilities();
                }
            }

        }

        private void Start()
        {
            ShowLegend();
        }

        // ============ API ============

        /// <summary>Puts the hero at the start of bay <paramref name="index"/> (clamped) and cuts the camera there.</summary>
        public void Warp(int index)
        {
            if (_player == null || _bays.Length == 0)
            {
                return;
            }

            _bay = Mathf.Clamp(index, 0, _bays.Length - 1);
            Vector3 spawn = _bays[_bay].position;
            _player.Teleport(spawn);
            _player.RespawnPoint = spawn;
            ShowLegend();
            if (_rig != null)
            {
                _rig.SnapToTarget();
            }
        }

        /// <summary>Hides (or shows) the legend and every overlay canvas.</summary>
        public void SetClean(bool clean)
        {
            _clean = clean;
            if (_legend != null)
            {
                _legend.enabled = !clean;
            }

            foreach (Canvas canvas in _overlays)
            {
                if (canvas != null)
                {
                    canvas.enabled = !clean;
                }
            }
        }

        // ============ Helpers ============

        /// <summary>Writes the readout; only when the bay changes, so there's no new string every frame.</summary>
        private void ShowLegend()
        {
            if (_legend != null && _bays.Length > 0)
            {
                _legend.text = $"SHOWCASE  {_bay + 1}/{_bays.Length}  {_bays[_bay].name}\n" +
                               "[ ] warp bays   H hide all UI   F10 unlock abilities\n" +
                               "F2 FEARED   F3 calm   F4 heal   F5 clear / reset dummies   F6 battle   F8 win";
            }
        }

        /// <summary>The last bay that starts west of <paramref name="x"/>.</summary>
        private int BayAt(float x)
        {
            int bay = 0;
            for (int i = 1; i < _bays.Length; i++)
            {
                if (x >= _bays[i].position.x - 1f)
                {
                    bay = i;
                }
            }

            return bay;
        }

        private void UnlockAbilities()
        {
            if (_loadout == null || _loadout.Wallet == null)
            {
                return;
            }

            // Pays exactly what each one costs, so the score on screen doesn't jump.
            foreach (AbilityType type in System.Enum.GetValues(typeof(AbilityType)))
            {
                AbilityDefinition ability = _loadout.Get(type);
                if (ability != null && !_loadout.IsUnlocked(type))
                {
                    _loadout.Wallet.Add(ability.Cost);
                    _loadout.TryBuy(type);
                }
            }
        }
    }
}
