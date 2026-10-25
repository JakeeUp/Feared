using System;
using System.Collections.Generic;
using Brawler.Player;
using Brawler.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// The run clock. Counts game time (it stops while paused and during hitstop) from the title screen to the boss's
    /// death, records a split each time a section title shows, counts deaths and reads the longest hit streak. When the
    /// boss falls it grades the run, saves the best time and opens the <see cref="ResultsScreen"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunTimer : MonoBehaviour
    {
        // ============ Constants ============

        private const string BestSecondsKey = "Feared.BestSeconds";
        private const string BestGradeKey = "Feared.BestGrade";

        // ============ Serialized Fields ============

        [Header("Sources")]
        [Tooltip("Deaths are counted from its Respawned event.")]
        [SerializeField] private PlayerController _player;

        [Tooltip("The run ends when this boss is defeated.")]
        [SerializeField] private BossArena _arena;

        [Tooltip("Longest hit streak (Best).")]
        [SerializeField] private ComboCounter _combo;

        [SerializeField] private ResultsScreen _results;

        [Header("UI")]
        [SerializeField] private Text _clockText;

        [Tooltip("Shows the section name and time for a few seconds after each split.")]
        [SerializeField] private Text _splitText;

        [SerializeField] private CanvasGroup _splitGroup;

        [Header("Rules")]
        [SerializeField] private RankRules _rules = RankRules.Default;

        [Tooltip("Seconds after the boss dies before the results open (lets the victory title play).")]
        [SerializeField, Min(0f)] private float _resultsDelay = 4f;

        [SerializeField, Min(0.1f)] private float _splitSeconds = 3f;

        // ============ Runtime ============

        private readonly List<RunSplit> _splits = new List<RunSplit>();
        private Action _onRespawned;
        private Action _onWon;
        private float _elapsed;
        private bool _running;
        private bool _finished;
        private int _deaths;
        private int _relics;
        private int _relicTotal;
        private int _shownTenths = -1;
        private float _splitUntil;
        private float _resultsAt = -1f;
        private RunResult _result;

        // ============ Properties ============

        /// <summary>The scene's run clock (null when the scene has none).</summary>
        public static RunTimer Instance { get; private set; }

        /// <summary>Seconds of game time since the run began.</summary>
        public float Elapsed => _elapsed;

        /// <summary>Deaths so far this run.</summary>
        public int Deaths => _deaths;

        /// <summary>Relics found this run.</summary>
        public int Relics => _relics;

        /// <summary>Relics hidden in the level.</summary>
        public int RelicTotal => _relicTotal;

        /// <summary>True between <see cref="Begin"/> and the boss's death.</summary>
        public bool IsRunning => _running;

        /// <summary>Sections reached so far, in order.</summary>
        public IReadOnlyList<RunSplit> Splits => _splits;

        // ============ Lifecycle ============

        /// <summary>Clears the instance on entering Play Mode (domain reload is disabled in this project).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            _onRespawned = OnRespawned;
            _onWon = OnWon;
            if (_splitGroup != null)
            {
                _splitGroup.alpha = 0f;
            }

            _relicTotal = FindObjectsByType<Relic>(FindObjectsInactive.Include).Length;

            // Hidden behind the title card until the run begins.
            if (_clockText != null)
            {
                _clockText.enabled = false;
            }

            RefreshClock();
        }

        private void OnEnable()
        {
            Instance = this;
            if (_player != null)
            {
                _player.Respawned += _onRespawned;
            }

            if (_arena != null)
            {
                _arena.Won += _onWon;
            }
        }

        private void OnDisable()
        {
            if (_player != null)
            {
                _player.Respawned -= _onRespawned;
            }

            if (_arena != null)
            {
                _arena.Won -= _onWon;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_running)
            {
                _elapsed += Time.deltaTime;
                RefreshClock();
            }

            if (_splitGroup != null)
            {
                float target = Time.unscaledTime < _splitUntil ? 1f : 0f;
                _splitGroup.alpha = Mathf.MoveTowards(_splitGroup.alpha, target, Time.unscaledDeltaTime * 4f);
            }

            // Wait out pauses and hitstop: the results take over timeScale.
            if (_resultsAt >= 0f && Time.unscaledTime >= _resultsAt && Time.timeScale >= 1f)
            {
                _resultsAt = -1f;
                if (_results != null)
                {
                    _results.Show(_result, _splits);
                }
            }
        }

        // ============ API ============

        /// <summary>Starts the clock (the title screen calls this once it is dismissed). Does nothing if already started.</summary>
        public void Begin()
        {
            if (_running || _finished)
            {
                return;
            }

            _running = true;
            if (_clockText != null)
            {
                _clockText.enabled = true;
            }
        }

        /// <summary>Records reaching a section. Repeats of a section already reached are ignored.</summary>
        public void Split(string sectionName)
        {
            if (!_running || string.IsNullOrEmpty(sectionName))
            {
                return;
            }

            for (int i = 0; i < _splits.Count; i++)
            {
                if (_splits[i].Name == sectionName)
                {
                    return;
                }
            }

            _splits.Add(new RunSplit(sectionName, _elapsed));
            if (_splitText != null)
            {
                _splitText.text = $"{sectionName}   {RunRank.FormatTime(_elapsed)}";
            }

            _splitUntil = Time.unscaledTime + _splitSeconds;
        }

        /// <summary>Counts a relic the player picked up.</summary>
        public void CollectRelic()
        {
            _relics = Mathf.Min(_relics + 1, Mathf.Max(_relicTotal, 1));
        }

        /// <summary>Counts a death that didn't go through a respawn (a lost battle rewinds in place).</summary>
        public void AddDeath()
        {
            OnRespawned();
        }

        /// <summary>Reloads the level for a fresh run, skipping the title screen.</summary>
        public static void Restart()
        {
            Time.timeScale = 1f;
            TitleScreen.SkipNext = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ============ Helpers ============

        private void OnRespawned()
        {
            if (_running)
            {
                _deaths++;
            }
        }

        private void OnWon()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            _finished = true;
            RefreshClock();

            int bestCombo = _combo != null ? _combo.Best : 0;
            float adjusted = RunRank.AdjustedSeconds(_elapsed, _deaths, bestCombo, _relics, _rules);
            RunGrade grade = RunRank.Grade(adjusted, _rules);

            float previousBest = PlayerPrefs.GetFloat(BestSecondsKey, float.MaxValue);
            bool isNewBest = _elapsed < previousBest;
            float best = Mathf.Min(_elapsed, previousBest);
            PlayerPrefs.SetFloat(BestSecondsKey, best);
            if (grade < (RunGrade)PlayerPrefs.GetInt(BestGradeKey, (int)RunGrade.C + 1))
            {
                PlayerPrefs.SetInt(BestGradeKey, (int)grade);
            }

            PlayerPrefs.Save(); // WebGL only writes PlayerPrefs to IndexedDB on Save

            _result = new RunResult(_elapsed, _deaths, bestCombo, _relics, _relicTotal, adjusted, grade, best, isNewBest);
            _resultsAt = Time.unscaledTime + _resultsDelay;
        }

        private void RefreshClock()
        {
            // Only re-format when the shown tenth changes (no per-frame string garbage).
            int tenths = Mathf.FloorToInt(_elapsed * 10f);
            if (_clockText == null || tenths == _shownTenths)
            {
                return;
            }

            _shownTenths = tenths;
            _clockText.text = RunRank.FormatTenths(tenths);
        }
    }
}
