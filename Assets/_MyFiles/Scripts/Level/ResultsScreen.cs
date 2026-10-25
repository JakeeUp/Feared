using System.Collections.Generic;
using System.Text;
using Brawler.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// End-of-run card: the grade, time, deaths, longest streak, best time and every split, plus "Run it again" and
    /// "Keep exploring". Pauses the game while open, like the upgrade menu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResultsScreen : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [SerializeField] private GameObject _panel;

        [SerializeField] private Text _gradeText;
        [SerializeField] private Text _timeText;
        [SerializeField] private Text _statsText;
        [SerializeField] private Text _splitsText;
        [SerializeField] private Text _bestText;

        [SerializeField] private Button _againButton;
        [SerializeField] private Button _continueButton;

        [Tooltip("Components disabled while open (player input, the other menus).")]
        [SerializeField] private Behaviour[] _disableWhileOpen = new Behaviour[0];

        [Tooltip("Grade colours, S first.")]
        [SerializeField] private Color[] _gradeColors =
        {
            new Color(1f, 0.82f, 0.3f, 1f),
            new Color(0.75f, 0.9f, 1f, 1f),
            new Color(0.7f, 1f, 0.75f, 1f),
            new Color(0.85f, 0.8f, 0.9f, 1f),
        };

        // ============ Runtime ============

        private readonly StringBuilder _text = new StringBuilder();
        private bool _open;

        // ============ Properties ============

        /// <summary>True while the card is showing (and the game paused).</summary>
        public bool IsOpen => _open;

        // ============ Lifecycle ============

        private void Awake()
        {
            if (_againButton != null)
            {
                _againButton.onClick.AddListener(RunTimer.Restart);
            }

            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(Close);
            }

            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (_open)
            {
                Close(); // never leave the game paused
            }
        }

        // ============ API ============

        /// <summary>Fills in <paramref name="result"/> and opens the card.</summary>
        public void Show(in RunResult result, IReadOnlyList<RunSplit> splits)
        {
            if (_open || _panel == null)
            {
                return;
            }

            int grade = (int)result.Grade;
            if (_gradeText != null)
            {
                _gradeText.text = result.Grade.ToString();
                if (grade < _gradeColors.Length)
                {
                    _gradeText.color = _gradeColors[grade];
                }
            }

            if (_timeText != null)
            {
                _timeText.text = RunRank.FormatTime(result.Seconds);
            }

            if (_statsText != null)
            {
                _statsText.text = $"DEATHS  {result.Deaths}\nLONGEST STREAK  {result.BestCombo}\nRELICS  {result.Relics}/{result.RelicTotal}\n" +
                                  $"GRADED TIME  {RunRank.FormatTime(result.AdjustedSeconds)}";
            }

            if (_splitsText != null)
            {
                _text.Clear();
                foreach (RunSplit split in splits)
                {
                    _text.Append(split.Name).Append("   ").Append(RunRank.FormatTime(split.Seconds)).Append('\n');
                }

                _splitsText.text = _text.ToString();
            }

            if (_bestText != null)
            {
                _bestText.text = result.IsNewBest ? "NEW BEST TIME" : $"BEST  {RunRank.FormatTime(result.BestSeconds)}";
            }

            _open = true;
            _panel.SetActive(true);
            Time.timeScale = 0f;
            GameplayLock.Acquire(this, _disableWhileOpen);

            if (EventSystem.current != null && _againButton != null)
            {
                EventSystem.current.SetSelectedGameObject(_againButton.gameObject);
            }
        }

        /// <summary>Closes the card and lets the player keep exploring.</summary>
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

            Time.timeScale = 1f;
            GameplayLock.Release(this);
        }
    }
}
