using System;
using System.Collections;
using System.Collections.Generic;
using Brawler.Battle;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Player;
using Brawler.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Brawler.Level
{
    /// <summary>
    /// Turns a field fight into a turn-based battle in place (Metaphor: ReFantazio, Persona): no scene load, no fade.
    /// The hero and the enemies are suspended and lined up on a stage where they stand, the camera frames the stage, and
    /// a <see cref="BattleSession"/> is played out with sprites, timed presses and the usual hit feedback (every blow is
    /// a <see cref="HitEvent"/>, so hitstop, shake, damage numbers and dread all just work). Winning kills the enemies
    /// through their normal death (XP, encounters); losing rewinds the battle and counts a death.
    /// </summary>
    /// <remarks>
    /// The turn loop is a coroutine on scaled time at timeScale 1: sprites keep animating, and hitstop and the pause
    /// menu freeze the battle the same way they freeze the field. Presses are timestamped with <see cref="Time.time"/>,
    /// so a press made during a hitstop freeze is graded against the frozen clock.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class BattleDirector : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [Header("References")]
        [Tooltip("Shared event bus: battle events, and every blow as a HitEvent / ParryEvent.")]
        [SerializeField] private EventBusAsset _eventBus;

        [SerializeField] private PlayerController _player;
        [SerializeField] private Health _playerHealth;
        [SerializeField] private PlayerAnimationDriver _heroSprite;
        [SerializeField] private CameraRig _rig;

        [Tooltip("Dread holds (stops draining) while a battle is on.")]
        [SerializeField] private Dread _dread;

        [SerializeField] private BattleHud _hud;

        [Tooltip("Presses are ignored while it is open.")]
        [SerializeField] private PauseMenu _pause;

        [Tooltip("Switched off for the battle (abilities, the upgrade menu). Not the input reader: its actions are read here.")]
        [SerializeField] private Behaviour[] _disableWhileInBattle = new Behaviour[0];

        [Header("Input")]
        [SerializeField] private InputActionReference _moveAction;

        [Tooltip("Confirms a command, and is the strike press.")]
        [SerializeField] private InputActionReference _confirmAction;

        [SerializeField] private InputActionReference _parryAction;

        [Tooltip("The dodge press.")]
        [SerializeField] private InputActionReference _dodgeAction;

        [Header("Tuning")]
        [SerializeField] private BattleRules _rules = BattleRules.Default;

        [Tooltip("Hero's distance left of the stage centre.")]
        [SerializeField, Min(0.5f)] private float _heroOffset = 2.4f;

        [Tooltip("First enemy's distance right of the stage centre; the rest step back from it.")]
        [SerializeField, Min(0.5f)] private float _enemyOffset = 1.8f;

        [SerializeField, Min(0.5f)] private float _enemySpacing = 1.5f;

        [Tooltip("How far the camera pulls back from its usual distance to frame the stage.")]
        [SerializeField] private float _cameraPullBack = 1.5f;

        [Tooltip("Seconds from the timing ring appearing to the first strike beat; later beats come quicker.")]
        [SerializeField, Min(0.1f)] private float _firstBeat = 0.6f;

        [SerializeField, Min(0.1f)] private float _nextBeat = 0.42f;

        [Tooltip("Seconds an enemy winds up (telegraph shown) before its blow lands.")]
        [SerializeField, Min(0.2f)] private float _windup = 0.8f;

        [Tooltip("Turn-order speed of light enemies (the hero's is in the rules, 10 by default).")]
        [SerializeField] private int _lightSpeed = 8;

        [Tooltip("Turn-order speed of heavy enemies.")]
        [SerializeField] private int _heavySpeed = 5;

        [Tooltip("Turn-order speed of fliers: they act before the hero.")]
        [SerializeField] private int _flierSpeed = 12;

        [Tooltip("Seconds the new turn's headline holds before anyone moves.")]
        [SerializeField, Min(0f)] private float _turnPause = 0.45f;

        [SerializeField, Range(0, 30)] private int _hitStopFrames = 4;
        [SerializeField, Range(0, 30)] private int _perfectHitStopFrames = 8;

        [Header("Feel")]
        [Tooltip("Ticks when a timing window opens: the moment the ring turns gold.")]
        [SerializeField] private AudioClip _beatSound;

        [Tooltip("The battle's first enemy blow winds up this much slower, so the timing can be learned.")]
        [SerializeField, Min(1f)] private float _firstBlowSlowdown = 1.6f;

        [Tooltip("Camera zoom punch on a strike hit, a Perfect one, and the finisher or a parry (fraction of the view).")]
        [SerializeField, Range(0f, 0.3f)] private float _hitPunch = 0.04f;

        [SerializeField, Range(0f, 0.3f)] private float _perfectPunch = 0.07f;
        [SerializeField, Range(0f, 0.3f)] private float _bigPunch = 0.12f;

        [Tooltip("How far the camera leans from the stage centre toward the fight during a strike (0 = stays put).")]
        [SerializeField, Range(0f, 1f)] private float _strikeLean = 0.6f;

        // ============ Constants ============

        private const float StepSeconds = 0.22f;
        private const float StrikeReach = 1.1f;
        private const float LethalDamage = 99999f;
        private static readonly string[] Commands = { "STRIKE", "PASS" };
        private static readonly Color SwordCue = new Color(1f, 0.95f, 0.8f, 1f);
        private static readonly Color SkullCue = new Color(1f, 0.25f, 0.2f, 1f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.35f, 1f);

        // ============ State ============

        private readonly List<EnemyController> _enemies = new List<EnemyController>();
        private readonly List<EnemyAnimationDriver> _enemySprites = new List<EnemyAnimationDriver>();
        private readonly List<string> _names = new List<string>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _enemyHomes = new List<Vector3>();
        private readonly List<EnemyController> _frozen = new List<EnemyController>();
        private readonly List<Sprite> _portraits = new List<Sprite>();
        private readonly List<int> _upcoming = new List<int>();
        private readonly List<Sprite> _barSprites = new List<Sprite>();
        private readonly List<string> _barNames = new List<string>();
        private readonly List<bool> _barHeroes = new List<bool>();
        private readonly List<bool> _barTargeted = new List<bool>();
        private readonly List<EnemyMove?> _intents = new List<EnemyMove?>();
        private readonly List<Vector3> _intentPoints = new List<Vector3>();
        private AudioSource _audio;
        private Vector3 _stageCenter;
        private int _blows;
        private Sprite _heroPortrait;
        private int _shownRound = -1;
        private int _shownTurn = -1;
        private BattleSession _session;
        private Vector3 _heroHome;
        private Transform _stage;
        private Coroutine _run;
        private bool _forceWin;
        private int _command;
        private int _target;
        private float _lastMoveY;
        private float _lastMoveX;
        private float _nextFreezeSweep;

        // ============ Properties ============

        /// <summary>True from <see cref="StartBattle"/> until the field has control back.</summary>
        public bool InBattle => _run != null;

        /// <summary>The battle being played, or null.</summary>
        public BattleSession Session => InBattle ? _session : null;

        /// <summary>Raised when a battle is over and the field has control back.</summary>
        public event Action<BattleOutcome> Ended;

        // ============ Lifecycle ============

        private void Update()
        {
            // Spawners keep working during a battle; anything new on the field waits too.
            if (InBattle && Time.time >= _nextFreezeSweep)
            {
                _nextFreezeSweep = Time.time + 0.25f;
                FreezeField();
            }
        }

        private void OnDisable()
        {
            if (_run != null)
            {
                StopCoroutine(_run);
                Finish(BattleOutcome.Abandoned);
            }
        }

        // ============ API ============

        /// <summary>
        /// Starts a battle against <paramref name="enemies"/> (living, on the field), opened by <paramref name="opener"/>.
        /// False when a battle is already on or none of them can fight.
        /// </summary>
        public bool StartBattle(IReadOnlyList<EnemyController> enemies, BattleOpener opener)
        {
            if (InBattle || _player == null || enemies == null)
            {
                return false;
            }

            _enemies.Clear();
            foreach (EnemyController enemy in enemies)
            {
                if (enemy != null && enemy.isActiveAndEnabled && !enemy.Health.IsDead && !enemy.IsSuspended && !_enemies.Contains(enemy))
                {
                    _enemies.Add(enemy);
                }
            }

            if (_enemies.Count == 0)
            {
                return false;
            }

            _forceWin = false;
            _run = StartCoroutine(Run(opener));
            return true;
        }

        /// <summary>Ends the current battle as won at the next step (debug keys).</summary>
        public void ForceWin()
        {
            if (InBattle)
            {
                _forceWin = true;
            }
        }

        // ============ Battle ============

        private IEnumerator Run(BattleOpener opener)
        {
            Setup(opener);
            _hud.Banner(opener == BattleOpener.Ambushed ? "AMBUSHED!" : opener == BattleOpener.Advantage ? "ADVANTAGE!" : "BATTLE", 1.1f);
            yield return Slide(0.35f);

            while (true)
            {
                if (_forceWin)
                {
                    _session.ForceWin();
                }

                RefreshHud();
                if (_session.Phase == BattlePhase.Won)
                {
                    break;
                }

                if (_session.Round != _shownRound || _session.TurnIndex != _shownTurn)
                {
                    yield return AnnounceTurn();
                }

                if (_session.Phase == BattlePhase.HeroTurn)
                {
                    yield return HeroTurn();
                }
                else if (_session.Phase == BattlePhase.EnemyTurn)
                {
                    yield return EnemyTurn();
                }
                else if (_session.Phase == BattlePhase.Lost)
                {
                    yield return Rewind();
                }
                else
                {
                    yield return null;
                }
            }

            _hud.Banner("VICTORY", 1.2f);
            SetEnemyPoses(BattlePose.Down);
            yield return Wait(0.6f);
            Finish(BattleOutcome.Won);
        }

        private void Setup(BattleOpener opener)
        {
            GameplayLock.Acquire(this, _disableWhileInBattle);
            EnableActions();
            _player.Suspend();
            if (_dread != null)
            {
                _dread.HoldDecay = true;
            }

            // The stage: the hero on the left, the enemies on the right in a shallow wedge, on the hero's floor.
            Vector3 hero = _player.transform.position;
            Vector3 center = (hero + _enemies[0].transform.position) * 0.5f;
            center.y = hero.y;
            _heroHome = center + Vector3.left * _heroOffset;
            _enemyHomes.Clear();
            _enemySprites.Clear();
            _names.Clear();
            _portraits.Clear();
            _heroPortrait = PortraitOf(_player.transform);
            _shownRound = _shownTurn = -1;
            var combatants = new List<Combatant>();
            for (int i = 0; i < _enemies.Count; i++)
            {
                EnemyController enemy = _enemies[i];
                enemy.Suspend();
                float depth = i == 0 ? 0f : (i % 2 == 1 ? 0.9f : -0.9f);
                _enemyHomes.Add(center + new Vector3(_enemyOffset + _enemySpacing * ((i + 1) / 2), 0f, depth));
                _enemySprites.Add(enemy.GetComponentInChildren<EnemyAnimationDriver>());
                _names.Add(NameOf(enemy));
                _portraits.Add(PortraitOf(enemy.transform));
                combatants.Add(new Combatant(SpecFor(enemy), enemy.Health.Current));
            }

            FreezeField();
            if (_stage == null)
            {
                _stage = new GameObject("BattleStage").transform;
                _stage.SetParent(transform, false);
            }

            _stage.position = center;
            _stageCenter = center;
            _blows = 0;
            if (_rig != null)
            {
                _rig.PushFocus(_stage, _cameraPullBack);
            }

            var heroSpec = new CombatantSpec("HERO", _playerHealth != null ? _playerHealth.Max : 100, 0);
            var heroCombatant = new Combatant(heroSpec, _playerHealth != null ? _playerHealth.Current : -1);
            _session = new BattleSession(_rules, Environment.TickCount);
            _session.Begin(heroCombatant, combatants, opener);
            _target = 0;
            _command = 0;
            _hud.Show(true);
            _hud.SetHint(string.Empty);
            SetHeroPose(BattlePose.Idle);
            SetEnemyPoses(BattlePose.Idle);
            Publish(new BattleStartedEvent(center, opener, _enemies.Count));
        }

        private IEnumerator HeroTurn()
        {
            _target = NextLivingTarget(_target, 0);
            RefreshTurnOrder();
            _hud.SetHint(ControlHints.Format("{Move} choose     {Attack} confirm"));
            _lastMoveX = _lastMoveY = 0f;
            while (_session.Phase == BattlePhase.HeroTurn && !_forceWin)
            {
                Vector2 move = Read(_moveAction);
                if (Paused())
                {
                    yield return null;
                    continue;
                }

                if (Edge(move.y, ref _lastMoveY, out int dy))
                {
                    _command = (_command - dy + Commands.Length) % Commands.Length;
                }

                if (Edge(move.x, ref _lastMoveX, out int dx))
                {
                    _target = NextLivingTarget(_target, dx);
                    RefreshTurnOrder();
                }

                _hud.SetCommands(Commands, _command);
                RefreshHud();
                if (Pressed(_confirmAction))
                {
                    _hud.SetCommands(null, 0);
                    if (_command == 0 && _session.CanStrike(_target))
                    {
                        yield return Strike(_target);
                    }
                    else if (_command == 1)
                    {
                        _session.Pass();
                    }
                }

                yield return null;
            }

            _hud.SetCommands(null, 0);
        }

        private IEnumerator Strike(int target)
        {
            _session.BeginStrike(target);
            EnemyController enemy = _enemies[target];
            Vector3 front = _enemyHomes[target] + Vector3.left * StrikeReach;
            SetHeroPose(BattlePose.Run);
            Lean(Vector3.Lerp(front, _enemyHomes[target], 0.5f));
            yield return Step(_heroHome, front);
            SetHeroPose(BattlePose.Idle);
            _hud.SetHint(ControlHints.Format("{Attack} when the ring turns gold"));

            float beat = Time.time + _firstBeat;
            float lead = _firstBeat;
            while (_session.IsStriking && !_forceWin)
            {
                int hit = _session.StrikeHitIndex;
                float pressTime = float.NaN;
                bool ticked = false;
                while (Time.time < beat + _rules.GoodWindow)
                {
                    bool now = Mathf.Abs(beat - Time.time) <= _rules.PerfectWindow;
                    ticked |= now && Tick(ticked);
                    _hud.ShowRing(enemy.ChainPoint, Mathf.Clamp01((beat - Time.time) / lead), now ? Gold : Color.white);
                    if (!Paused() && Pressed(_confirmAction))
                    {
                        pressTime = Time.time;
                        break;
                    }

                    yield return null;
                }

                _hud.HideRing();
                TimingGrade grade = TimingWindow.Grade(pressTime, beat, _rules);
                bool last = hit == _session.StrikeLength - 1;
                SetHeroPose(BattlePose.Attack, hit);
                yield return Wait(0.06f);

                int damage = _session.StrikeHit(grade);
                var info = new DamageInfo(damage, Vector3.right * 2f, 0, enemy.ChainPoint, _player.transform);
                int stop = grade == TimingGrade.Perfect ? _perfectHitStopFrames : _hitStopFrames;
                Publish(new HitEvent(info, enemy.transform, stop, last ? 0.35f : 0.15f, last ? StyleVerb.Finisher : StyleVerb.Strike));
                Publish(new TimingEvent(TimingAction.Strike, grade, enemy.ChainPoint));
                Punch(last ? _bigPunch : grade == TimingGrade.Perfect ? _perfectPunch : _hitPunch);
                _hud.Pop(enemy.ChainPoint + Vector3.up * 0.6f, GradeWord(grade), grade == TimingGrade.Perfect ? Gold : Color.white);
                SetEnemyPose(target, _session.Enemies[target].IsDead ? BattlePose.Down : BattlePose.Hurt);
                SyncEnemyHealth(target);
                ShowHealthBar(target, !_session.Enemies[target].IsDead);
                RefreshHud();

                lead = _nextBeat;
                beat = Time.time + lead;
                yield return Wait(0.12f);
            }

            _hud.HideRing();
            _hud.SetHint(string.Empty);
            if (_session.LastStrikeEarnedMore && _session.Phase == BattlePhase.HeroTurn)
            {
                _hud.Banner("ONE MORE!", 0.9f);
            }

            yield return Wait(0.2f);
            SetHeroPose(BattlePose.Run);
            Lean(_stageCenter);
            yield return Step(front, _heroHome);
            SetHeroPose(BattlePose.Idle);
            if (!_session.Enemies[target].IsDead)
            {
                SetEnemyPose(target, BattlePose.Idle);
            }
        }

        /// <summary>The acting enemy throws its one blow; the session passes the turn on when it is resolved.</summary>
        private IEnumerator EnemyTurn()
        {
            _hud.SetIcons(0, 0);
            if (!_forceWin && _session.TryNextEnemyAction(out EnemyAction action))
            {
                yield return EnemyBlow(action);
            }
            else
            {
                yield return null;
            }
        }

        /// <summary>Puts up whose turn it is and the order after it, and holds a moment so the hand-over reads.</summary>
        private IEnumerator AnnounceTurn()
        {
            _shownRound = _session.Round;
            _shownTurn = _session.TurnIndex;
            RefreshTurnOrder();
            yield return Wait(_turnPause);
        }

        private void RefreshTurnOrder()
        {
            _session.UpcomingTurns(8, _upcoming);
            _barSprites.Clear();
            _barNames.Clear();
            _barHeroes.Clear();
            _barTargeted.Clear();
            bool aiming = _session.Phase == BattlePhase.HeroTurn;
            foreach (int slot in _upcoming)
            {
                bool hero = slot == BattleSession.HeroSlot;
                _barTargeted.Add(aiming && slot == _target);
                _barSprites.Add(hero ? _heroPortrait : _portraits[slot]);
                _barNames.Add(hero ? "HERO" : _names[slot]);
                _barHeroes.Add(hero);
            }

            int actor = _session.Actor;
            string whose = actor == BattleSession.HeroSlot ? "YOUR TURN" : "ENEMY TURN";
            _hud.SetTurnOrder(_barSprites, _barNames, _barHeroes, $"ROUND {_session.Round}  -  {whose}", _barTargeted);
        }

        private IEnumerator EnemyBlow(EnemyAction action)
        {
            int index = action.Attacker;
            EnemyController enemy = _enemies[index];
            bool skull = action.Move == EnemyMove.Skull;
            Vector3 home = _enemyHomes[index];
            Vector3 front = _heroHome + Vector3.right * StrikeReach;
            Vector3 heroPoint = _heroHome + Vector3.up * 0.9f;

            SetEnemyPose(index, BattlePose.Run);
            Lean(Vector3.Lerp(front, _heroHome, 0.5f));
            yield return Step(home, front, enemy);
            SetEnemyPose(index, BattlePose.Idle);
            _hud.SetHint(ControlHints.Format(skull
                ? "Skull: can't be parried - {Dash} dodge when the ring turns gold"
                : "When the ring turns gold: {Parry} parry, or {Dash} dodge (a little earlier works too)"));

            // Wind-up: the cue over the attacker and a ring closing on the hero; the first defensive press counts. The
            // ring turns gold (and ticks) when the window for the best answer opens: parry for a sword, dodge for a skull.
            // The battle's first blow comes slower, so the rhythm can be learned.
            float windup = _windup * (_blows++ == 0 ? _firstBlowSlowdown : 1f);
            float window = skull ? _rules.DodgeWindow : _rules.ParryWindow;
            float impact = Time.time + windup;
            bool ticked = false;
            bool swung = false;
            DefenseMove move = DefenseMove.None;
            float pressTime = float.NaN;
            while (Time.time < impact)
            {
                _hud.ShowCue(enemy.ChainPoint + Vector3.up * 0.9f, skull, skull ? "DODGE ONLY" : "PARRY / DODGE", skull ? SkullCue : SwordCue);
                bool open = impact - Time.time <= window;
                ticked |= open && Tick(ticked);
                _hud.ShowRing(heroPoint, Mathf.Clamp01((impact - Time.time) / windup), open ? Gold : skull ? SkullCue : SwordCue);
                if (!swung && impact - Time.time <= 0.25f)
                {
                    swung = true;
                    SetEnemyPose(index, BattlePose.Attack);
                }

                if (move == DefenseMove.None && !Paused())
                {
                    if (Pressed(_parryAction))
                    {
                        move = DefenseMove.Parry;
                        pressTime = Time.time;
                    }
                    else if (Pressed(_dodgeAction))
                    {
                        move = DefenseMove.Dodge;
                        pressTime = Time.time;
                    }

                    // Only the first press counts, so say at once when it came too soon.
                    float early = move == DefenseMove.Parry ? _rules.ParryWindow : _rules.DodgeWindow;
                    if (move != DefenseMove.None && impact - pressTime > early)
                    {
                        _hud.Pop(heroPoint + Vector3.up * 0.8f, "TOO EARLY", Color.white);
                    }
                }

                yield return null;
            }

            _hud.HideRing();
            _hud.HideCue();
            _hud.SetHint(string.Empty);
            DefenseResult result = TimingWindow.Defend(move, pressTime, impact, action.Move, _rules);
            int taken = _session.ResolveEnemyAction(action, result);
            Vector3 point = heroPoint + Vector3.right * 0.3f;
            switch (result)
            {
                case DefenseResult.Parried:
                    SetHeroPose(BattlePose.Guard);
                    SetEnemyPose(index, BattlePose.Hurt);
                    Publish(new ParryEvent(point, _player.transform, enemy.transform, _perfectHitStopFrames, 0.25f));
                    var counter = new DamageInfo(_session.CounterDamage, Vector3.zero, 0, enemy.ChainPoint, null);
                    Publish(new HitEvent(counter, enemy.transform, 0, 0f, StyleVerb.Parry));
                    _hud.Pop(point + Vector3.up * 0.5f, "PERFECT PARRY!", Gold);
                    Punch(_bigPunch);
                    SyncEnemyHealth(index);
                    break;
                case DefenseResult.Dodged:
                    SetHeroPose(BattlePose.Dodge);
                    _hud.Pop(point + Vector3.up * 0.5f, "DODGE", Color.white);
                    break;
                default:
                    SetHeroPose(BattlePose.Hurt);
                    var hitInfo = new DamageInfo(taken, Vector3.left * 2f, 0, point, enemy.transform);
                    Publish(new HitEvent(hitInfo, _player.transform, _hitStopFrames + 2, 0.3f));
                    Punch(_hitPunch);
                    SyncHeroHealth();
                    break;
            }

            TimingGrade grade = result == DefenseResult.Parried ? TimingGrade.Perfect : result == DefenseResult.Dodged ? TimingGrade.Good : TimingGrade.Miss;
            Publish(new TimingEvent(move == DefenseMove.Dodge ? TimingAction.Dodge : TimingAction.Parry, grade, point));
            RefreshHud();
            yield return Wait(0.45f);

            bool down = _session.Enemies[index].IsDead;
            ShowHealthBar(index, !down);
            Lean(_stageCenter);
            SetEnemyPose(index, down ? BattlePose.Down : BattlePose.Run);
            if (!down)
            {
                yield return Step(front, home, enemy);
                SetEnemyPose(index, BattlePose.Idle);
            }

            if (_session.Phase != BattlePhase.Lost)
            {
                SetHeroPose(BattlePose.Idle);
            }
        }

        private IEnumerator Rewind()
        {
            _hud.Banner("REWIND", 1.2f);
            SetHeroPose(BattlePose.Down);
            yield return Wait(1.1f);
            _session.Rewind();
            if (RunTimer.Instance != null)
            {
                RunTimer.Instance.AddDeath();
            }

            if (_playerHealth != null)
            {
                _playerHealth.ResetToMax();
            }

            for (int i = 0; i < _enemies.Count; i++)
            {
                SyncEnemyHealth(i);
                ShowHealthBar(i, true);
            }

            SetHeroPose(BattlePose.Idle);
            SetEnemyPoses(BattlePose.Idle);
            yield return Slide(0.25f);
        }

        private void Finish(BattleOutcome outcome)
        {
            _run = null;
            _hud.Show(false);
            if (_rig != null)
            {
                _rig.PopFocus();
            }

            int executed = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                EnemyController enemy = _enemies[i];
                if (enemy == null)
                {
                    continue;
                }

                SetEnemyPose(i, BattlePose.None);
                ShowHealthBar(i, true);
                enemy.Resume();
                if (outcome == BattleOutcome.Won && _session != null && _session.Enemies[i].IsDead)
                {
                    // The normal death: fall, XP, encounter bookkeeping, despawn.
                    enemy.TryApplyDamage(new DamageInfo((int)LethalDamage, Vector3.right * 2f, 0, enemy.transform.position, _player.transform));
                    executed++;
                }
            }

            foreach (EnemyController enemy in _frozen)
            {
                if (enemy != null)
                {
                    enemy.Resume();
                }
            }

            _frozen.Clear();
            SetHeroPose(BattlePose.None);
            SyncHeroHealth();
            _player.Resume();
            if (_dread != null)
            {
                _dread.HoldDecay = false;
            }

            GameplayLock.Release(this);
            Publish(new BattleEndedEvent(outcome, executed, 0));
            _enemies.Clear();
            Ended?.Invoke(outcome);
        }

        // ============ Staging ============

        /// <summary>Everyone slides from where they are to their stage marks.</summary>
        private IEnumerator Slide(float seconds)
        {
            Vector3 heroFrom = _player.transform.position;
            var from = new Vector3[_enemies.Count];
            for (int i = 0; i < from.Length; i++)
            {
                from[i] = _enemies[i].transform.position;
            }

            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                PlaceHero(Vector3.Lerp(heroFrom, _heroHome, k));
                for (int i = 0; i < from.Length; i++)
                {
                    _enemies[i].Teleport(Vector3.Lerp(from[i], _enemyHomes[i], k), -1);
                }

                yield return null;
            }

            PlaceHero(_heroHome);
            for (int i = 0; i < from.Length; i++)
            {
                _enemies[i].Teleport(_enemyHomes[i], -1);
            }
        }

        /// <summary>The hero (or <paramref name="enemy"/>) runs from one mark to another.</summary>
        private IEnumerator Step(Vector3 from, Vector3 to, EnemyController enemy = null)
        {
            int facing = to.x >= from.x ? 1 : -1;
            for (float t = 0f; t < StepSeconds; t += Time.deltaTime)
            {
                Vector3 p = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / StepSeconds));
                if (enemy != null)
                {
                    enemy.Teleport(p, facing);
                }
                else
                {
                    PlaceHero(p, facing);
                }

                yield return null;
            }

            if (enemy != null)
            {
                enemy.Teleport(to, -1);
            }
            else
            {
                PlaceHero(to);
            }
        }

        private void PlaceHero(Vector3 position, int facing = 1)
        {
            _player.Teleport(position);
            _player.Context.FacingSign = facing;
        }

        /// <summary>Suspends every other enemy on the field so nothing interrupts the battle.</summary>
        private void FreezeField()
        {
            foreach (EnemyController enemy in FindObjectsByType<EnemyController>())
            {
                if (enemy.isActiveAndEnabled && !enemy.IsSuspended && !_enemies.Contains(enemy))
                {
                    enemy.Suspend();
                    _frozen.Add(enemy);
                }
            }
        }

        // ============ Helpers ============

        private void RefreshHud()
        {
            _hud.SetIcons(_session.Phase == BattlePhase.HeroTurn ? _session.Icons.Full : 0, _session.Phase == BattlePhase.HeroTurn ? _session.Icons.Blinking : 0);
            _points.Clear();
            foreach (EnemyController enemy in _enemies)
            {
                _points.Add(enemy.ChainPoint + Vector3.up * 0.9f);
            }

            _hud.SetStatus(_session, _points, _session.Phase == BattlePhase.HeroTurn ? _target : -1);

            // Intents show while you plan: what each enemy will throw on its turn this round, beside its head.
            _intents.Clear();
            _intentPoints.Clear();
            bool planning = _session.Phase == BattlePhase.HeroTurn && !_session.IsStriking;
            for (int i = 0; i < _enemies.Count; i++)
            {
                _intents.Add(planning && !_session.Enemies[i].IsDead ? _session.IntentOf(i) : (EnemyMove?)null);
                _intentPoints.Add(_enemies[i].ChainPoint + Vector3.up * 0.9f + Vector3.right * 0.6f);
            }

            _hud.SetIntents(_intentPoints, _intents);
        }

        /// <summary>Plays the beat tick unless <paramref name="already"/> played it. Always true, to latch the caller's flag.</summary>
        private bool Tick(bool already)
        {
            if (!already && _beatSound != null)
            {
                if (_audio == null)
                {
                    _audio = gameObject.AddComponent<AudioSource>();
                    _audio.playOnAwake = false;
                    _audio.spatialBlend = 0f;
                }

                _audio.PlayOneShot(_beatSound);
            }

            return true;
        }

        private void Punch(float amount)
        {
            if (_rig != null && amount > 0f)
            {
                _rig.Punch(amount, 0.35f);
            }
        }

        /// <summary>Moves the camera's anchor part way toward <paramref name="point"/>; the camera's damping eases it over.</summary>
        private void Lean(Vector3 point)
        {
            if (_stage != null)
            {
                Vector3 to = Vector3.Lerp(_stageCenter, point, _strikeLean);
                to.y = _stageCenter.y;
                _stage.position = to;
            }
        }

        private CombatantSpec SpecFor(EnemyController enemy)
        {
            EnemySettings settings = enemy.Context != null ? enemy.Context.Settings : null;
            int damage = settings != null && settings.Attack != null ? Mathf.Max(4, settings.Attack.Damage) : 8;
            bool heavy = settings != null && settings.ChainWeight == ChainWeight.Heavy;
            bool flier = settings != null && settings.Behaviour == EnemyBehaviour.Flyer;
            int speed = flier ? _flierSpeed : heavy ? _heavySpeed : _lightSpeed;
            return new CombatantSpec(NameOf(enemy), enemy.Health.Max, damage, heavy ? 0.35f : 0.15f, speed);
        }

        /// <summary>The character's current sprite frame (taken as the battle starts), for the turn-order bar.</summary>
        private static Sprite PortraitOf(Transform character)
        {
            SpriteAnimator animator = character.GetComponentInChildren<SpriteAnimator>();
            return animator != null && animator.Renderer != null ? animator.Renderer.sprite : null;
        }

        private static string NameOf(EnemyController enemy)
        {
            string name = enemy.name.Replace("(Clone)", string.Empty).Trim();
            int space = name.IndexOf(' ');
            return (space > 0 ? name.Substring(0, space) : name).ToUpperInvariant();
        }

        private int NextLivingTarget(int from, int step)
        {
            int count = _session.Enemies.Count;
            for (int i = 0; i < count; i++)
            {
                int candidate = ((from + step * (i + (step == 0 ? 0 : 1))) % count + count) % count;
                if (!_session.Enemies[candidate].IsDead)
                {
                    return candidate;
                }
            }

            return from;
        }

        /// <summary>The model's health mirrored onto the enemy (kept at 1 or more: its real death comes at the end).</summary>
        private void SyncEnemyHealth(int index)
        {
            Mirror(_enemies[index].Health, Mathf.Max(1, _session.Enemies[index].Hp));
        }

        private void SyncHeroHealth()
        {
            if (_playerHealth != null && _session != null)
            {
                Mirror(_playerHealth, Mathf.Max(1, _session.Hero.Hp));
            }
        }

        private static void Mirror(Health health, int hp)
        {
            if (hp < health.Current)
            {
                health.TakeDamage(health.Current - hp);
            }
            else if (hp > health.Current)
            {
                health.Heal(hp - health.Current);
            }
        }

        private void SetHeroPose(BattlePose pose, int variant = 0)
        {
            if (_heroSprite != null)
            {
                _heroSprite.SetPose(pose, variant);
            }
        }

        /// <summary>A beaten enemy's health bar goes with it (it sits at 1 HP until the battle's real deaths).</summary>
        private void ShowHealthBar(int index, bool shown)
        {
            if (index < _enemies.Count && _enemies[index] != null)
            {
                foreach (WorldHealthBar bar in _enemies[index].GetComponentsInChildren<WorldHealthBar>(true))
                {
                    bar.gameObject.SetActive(shown);
                }
            }
        }

        private void SetEnemyPose(int index, BattlePose pose)
        {
            if (index < _enemySprites.Count && _enemySprites[index] != null)
            {
                _enemySprites[index].SetPose(pose);
            }
        }

        private void SetEnemyPoses(BattlePose pose)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                SetEnemyPose(i, _session != null && _session.Enemies[i].IsDead && pose != BattlePose.None ? BattlePose.Down : pose);
            }
        }

        private void Publish<T>(in T evt) where T : struct, IEvent
        {
            if (_eventBus != null)
            {
                _eventBus.Publish(evt);
            }
        }

        private static string GradeWord(TimingGrade grade)
        {
            return grade == TimingGrade.Perfect ? "PERFECT" : grade == TimingGrade.Good ? "GOOD" : "OK";
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        private bool Paused()
        {
            return _pause != null && _pause.IsOpen;
        }

        private void EnableActions()
        {
            foreach (InputActionReference reference in new[] { _moveAction, _confirmAction, _parryAction, _dodgeAction })
            {
                if (reference != null && reference.action != null)
                {
                    reference.action.Enable();
                }
            }
        }

        private static bool Pressed(InputActionReference reference)
        {
            return reference != null && reference.action != null && reference.action.WasPressedThisFrame();
        }

        private static Vector2 Read(InputActionReference reference)
        {
            return reference != null && reference.action != null ? reference.action.ReadValue<Vector2>() : Vector2.zero;
        }

        /// <summary>True once each time a stick axis is pushed past half way (menu navigation).</summary>
        private static bool Edge(float value, ref float last, out int direction)
        {
            direction = value > 0.5f ? 1 : value < -0.5f ? -1 : 0;
            bool edge = direction != 0 && Mathf.Abs(last) <= 0.5f;
            last = value;
            return edge;
        }
    }
}
