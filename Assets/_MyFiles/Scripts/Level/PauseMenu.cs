using System;
using Brawler.Core;
using Brawler.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// Pause menu (Esc / P / gamepad Start): resume, restart the run, master volume and the controls list. Pauses the
    /// game (timeScale 0) and disables gameplay input while open. Refuses to open over another overlay or mid-hitstop,
    /// which both own timeScale. The volume is remembered between sessions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenu : MonoBehaviour
    {
        // ============ Constants ============

        private const string VolumeKey = "Feared.Volume";

        // ============ Serialized Fields ============

        [Tooltip("Gameplay/Pause (Esc, P, gamepad Start).")]
        [SerializeField] private InputActionReference _toggleAction;

        [Tooltip("Components disabled while the menu is open (player input, abilities, the upgrade menu).")]
        [SerializeField] private Behaviour[] _disableWhileOpen = new Behaviour[0];

        [Header("UI")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Slider _volumeSlider;

        [Tooltip("Filled from Controls Template with the current bindings each time the menu opens.")]
        [SerializeField] private Text _controlsText;

        [Tooltip("Control list; {Action} tokens become the bound key or button.")]
        [SerializeField, TextArea] private string _controlsTemplate =
            "{Move} move    {Jump} jump    {Dash} dash    {Attack} attack\n{Grapple} chain    {Parry} parry    {Menu} upgrades    {Pause} pause";

        // ============ Runtime ============

        private Action<InputAction.CallbackContext> _onToggle;
        private bool _open;

        // ============ Properties ============

        /// <summary>True while the menu is showing (and the game paused).</summary>
        public bool IsOpen => _open;

        // ============ Lifecycle ============

        private void Awake()
        {
            _onToggle = OnToggle;
            if (_resumeButton != null)
            {
                _resumeButton.onClick.AddListener(Close);
            }

            if (_restartButton != null)
            {
                _restartButton.onClick.AddListener(RunTimer.Restart);
            }

            AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
            if (_volumeSlider != null)
            {
                _volumeSlider.minValue = 0f;
                _volumeSlider.maxValue = 1f;
                _volumeSlider.SetValueWithoutNotify(AudioListener.volume);
                _volumeSlider.onValueChanged.AddListener(SetVolume);
            }

            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_toggleAction != null && _toggleAction.action != null)
            {
                _toggleAction.action.performed += _onToggle;
                _toggleAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (_toggleAction != null && _toggleAction.action != null)
            {
                _toggleAction.action.performed -= _onToggle;
            }

            if (_open)
            {
                Close(); // never leave the game paused
            }
        }

        // ============ API ============

        /// <summary>Opens the menu and pauses the game.</summary>
        public void Open()
        {
            // A hitstop or another overlay owns timeScale while it is below 1.
            if (_open || _panel == null || Time.timeScale < 1f)
            {
                return;
            }

            _open = true;
            _panel.SetActive(true);
            Time.timeScale = 0f;
            GameplayLock.Acquire(this, _disableWhileOpen);
            if (_controlsText != null)
            {
                _controlsText.text = ControlHints.Format(_controlsTemplate);
            }

            if (EventSystem.current != null && _resumeButton != null)
            {
                EventSystem.current.SetSelectedGameObject(_resumeButton.gameObject);
            }
        }

        /// <summary>Closes the menu and resumes the game.</summary>
        public void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            PlayerPrefs.Save();
            Time.timeScale = 1f;
            GameplayLock.Release(this);
        }

        // ============ Helpers ============

        private void OnToggle(InputAction.CallbackContext context)
        {
            if (_open)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private static void SetVolume(float volume)
        {
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat(VolumeKey, volume);
        }
    }
}
