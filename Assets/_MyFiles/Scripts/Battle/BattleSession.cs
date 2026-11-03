using System.Collections.Generic;
using Brawler.Combat;
using UnityEngine;

namespace Brawler.Battle
{
    /// <summary>
    /// The rules of one turn-based battle, with no Unity scene in it: who acts, what it costs, what it does. The runtime
    /// (BattleDirector) plays it out with sprites, the camera and timed presses, and asks this what happened.
    /// </summary>
    /// <remarks>
    /// Rounds: every living combatant takes one turn per round, fastest first (ties go to the hero). On the hero's turn
    /// they spend turn icons on actions, one a turn, but a perfect string turns its icon blinking instead of using it
    /// up: ONE MORE. On an enemy's turn it throws one blow, which the hero parries or dodges; parrying every blow since
    /// the hero's last turn earns an extra icon. An Advantage opener gives the hero the first turn and an extra icon; an
    /// Ambushed one puts every enemy ahead of the hero in the first round. The battle is won when every enemy is down and
    /// lost when the hero is; <see cref="Rewind"/> starts it over. Pure C#, seeded: EditMode-testable.
    /// </remarks>
    public sealed class BattleSession
    {
        // ============ Constants ============

        /// <summary>The hero's entry in <see cref="TurnOrder"/> (enemies are their index).</summary>
        public const int HeroSlot = -1;

        // ============ State ============

        private readonly BattleRules _rules;
        private readonly EnemyBrain _brain;
        private readonly TurnIcons _icons = new TurnIcons();
        private readonly List<Combatant> _enemies = new List<Combatant>();
        private readonly List<int> _enemyStartHp = new List<int>();
        private readonly List<int> _order = new List<int>();
        private readonly List<int> _preview = new List<int>();
        private readonly List<EnemyMove> _intents = new List<EnemyMove>();
        private Combatant _hero;
        private int _orderIndex;
        private int _strikeTarget = -1;
        private int _strikeHit;
        private bool _strikeAllPerfect;
        private int _pendingAttacker = -1;
        private bool _parriedEveryBlow;
        private int _blowsSinceHeroTurn;
        private int _openerBonus;
        private bool _ambushRound;

        // ============ Construction ============

        /// <summary>Creates a session with <paramref name="rules"/>; enemies' moves come from <paramref name="seed"/>.</summary>
        public BattleSession(in BattleRules rules, int seed)
        {
            _rules = rules;
            _brain = new EnemyBrain(seed);
        }

        // ============ Properties ============

        /// <summary>Whose move it is, or how it ended.</summary>
        public BattlePhase Phase { get; private set; }

        /// <summary>How the battle opened (Neutral after a rewind).</summary>
        public BattleOpener Opener { get; private set; }

        /// <summary>The hero's icons this turn.</summary>
        public TurnIcons Icons => _icons;

        /// <summary>The hero.</summary>
        public Combatant Hero => _hero;

        /// <summary>The enemies, in stage order.</summary>
        public IReadOnlyList<Combatant> Enemies => _enemies;

        /// <summary>The rules in play.</summary>
        public BattleRules Rules => _rules;

        /// <summary>1 in the first round, counting up.</summary>
        public int Round { get; private set; }

        /// <summary>This round's turn order: <see cref="HeroSlot"/> or an enemy index, fastest first.</summary>
        public IReadOnlyList<int> TurnOrder => _order;

        /// <summary>Index into <see cref="TurnOrder"/> of whoever is acting.</summary>
        public int TurnIndex => _orderIndex;

        /// <summary>Whoever is acting: <see cref="HeroSlot"/> or an enemy index.</summary>
        public int Actor => _orderIndex < _order.Count ? _order[_orderIndex] : HeroSlot;

        /// <summary>How many times the battle was lost and started over.</summary>
        public int Rewinds { get; private set; }

        /// <summary>True between <see cref="BeginStrike"/> and the string's last hit.</summary>
        public bool IsStriking => _strikeTarget >= 0;

        /// <summary>Presses in the strike string.</summary>
        public int StrikeLength => _rules.StrikeDamage != null ? _rules.StrikeDamage.Length : 0;

        /// <summary>Which press of the string comes next (0-based).</summary>
        public int StrikeHitIndex => _strikeHit;

        /// <summary>Damage a parry deals back.</summary>
        public int CounterDamage => _rules.ParryCounterDamage;

        /// <summary>
        /// The blow enemy <paramref name="enemy"/> will throw this round, rolled when the round starts so it can be shown
        /// ahead of time (Slay the Spire-style intent).
        /// </summary>
        public EnemyMove IntentOf(int enemy)
        {
            return enemy >= 0 && enemy < _intents.Count ? _intents[enemy] : EnemyMove.Sword;
        }

        // ============ Setup ============

        /// <summary>Starts the battle. Enemies keep the health they bring in; the opener decides who goes first.</summary>
        public void Begin(Combatant hero, IEnumerable<Combatant> enemies, BattleOpener opener)
        {
            _hero = hero;
            _enemies.Clear();
            _enemyStartHp.Clear();
            foreach (Combatant enemy in enemies)
            {
                _enemies.Add(enemy);
                _enemyStartHp.Add(enemy.Hp);
            }

            Rewinds = 0;
            Start(opener);
        }

        /// <summary>After a loss: the hero back at full health, enemies as they came in, a neutral start.</summary>
        public void Rewind()
        {
            _hero.SetHp(_hero.MaxHp);
            for (int i = 0; i < _enemies.Count; i++)
            {
                _enemies[i].SetHp(_enemyStartHp[i]);
            }

            _brain.Reset();
            Rewinds++;
            Start(BattleOpener.Neutral);
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the next <paramref name="count"/> turns from now (<see cref="HeroSlot"/> or
        /// an enemy index): the rest of this round, then the rounds after as they stand.
        /// </summary>
        public void UpcomingTurns(int count, List<int> into)
        {
            into.Clear();
            for (int i = _orderIndex; i < _order.Count && into.Count < count; i++)
            {
                if (IsLiving(_order[i]))
                {
                    into.Add(_order[i]);
                }
            }

            if (into.Count == 0)
            {
                return;
            }

            BuildOrder(_preview, false, false);
            while (into.Count < count && _preview.Count > 0)
            {
                foreach (int slot in _preview)
                {
                    if (into.Count >= count)
                    {
                        break;
                    }

                    into.Add(slot);
                }
            }
        }

        // ============ Hero turn ============

        /// <summary>True when the hero can start a strike on enemy <paramref name="target"/>.</summary>
        public bool CanStrike(int target)
        {
            return Phase == BattlePhase.HeroTurn && !IsStriking && !_icons.IsEmpty && IsAlive(target) && StrikeLength > 0;
        }

        /// <summary>Starts the timed strike string on enemy <paramref name="target"/>. False when it can't.</summary>
        public bool BeginStrike(int target)
        {
            if (!CanStrike(target))
            {
                return false;
            }

            _strikeTarget = target;
            _strikeHit = 0;
            _strikeAllPerfect = true;
            return true;
        }

        /// <summary>Damage press <paramref name="hitIndex"/> of the string deals at <paramref name="grade"/>.</summary>
        public int StrikeDamage(int hitIndex, TimingGrade grade)
        {
            if (_rules.StrikeDamage == null || hitIndex < 0 || hitIndex >= _rules.StrikeDamage.Length)
            {
                return 0;
            }

            float damage = _rules.StrikeDamage[hitIndex];
            if (grade == TimingGrade.Perfect)
            {
                damage *= _rules.PerfectMultiplier;
            }

            return Mathf.RoundToInt(damage);
        }

        /// <summary>
        /// Lands the next press of the string, graded <paramref name="grade"/>. Returns the damage dealt. The string ends
        /// after its last press or when the target falls; all-perfect costs half an icon (ONE MORE), anything else a full
        /// one.
        /// </summary>
        public int StrikeHit(TimingGrade grade)
        {
            if (!IsStriking)
            {
                return 0;
            }

            Combatant target = _enemies[_strikeTarget];
            int dealt = target.Damage(StrikeDamage(_strikeHit, grade));
            _strikeAllPerfect &= grade == TimingGrade.Perfect;
            _strikeHit++;
            if (_strikeHit >= StrikeLength || target.IsDead)
            {
                bool full = _strikeHit >= StrikeLength;
                _strikeTarget = -1;
                LastStrikeEarnedMore = full && _strikeAllPerfect;
                _icons.Spend(LastStrikeEarnedMore ? IconCost.Half : IconCost.Full);
                AfterHeroAction();
            }

            return dealt;
        }

        /// <summary>True when the last finished strike string was all perfect and earned ONE MORE.</summary>
        public bool LastStrikeEarnedMore { get; private set; }

        /// <summary>Ends the hero's turn early, giving up the icons left.</summary>
        public void Pass()
        {
            if (Phase != BattlePhase.HeroTurn || IsStriking)
            {
                return;
            }

            _icons.Spend(IconCost.All);
            AfterHeroAction();
        }

        // ============ Enemy turn ============

        /// <summary>
        /// The acting enemy's blow. False when it isn't an enemy's turn, or the last blow hasn't been resolved yet.
        /// </summary>
        public bool TryNextEnemyAction(out EnemyAction action)
        {
            action = default;
            if (Phase != BattlePhase.EnemyTurn || _pendingAttacker >= 0)
            {
                return false;
            }

            _pendingAttacker = Actor;
            Combatant attacker = _enemies[_pendingAttacker];
            action = new EnemyAction(_pendingAttacker, IntentOf(_pendingAttacker), attacker.Spec.AttackDamage);
            return true;
        }

        /// <summary>
        /// Settles the blow from <see cref="TryNextEnemyAction"/> and passes the turn on. Returns the damage the hero
        /// took. A parry deals the counter to the attacker instead.
        /// </summary>
        public int ResolveEnemyAction(in EnemyAction action, DefenseResult result)
        {
            if (Phase != BattlePhase.EnemyTurn || _pendingAttacker != action.Attacker)
            {
                return 0;
            }

            _pendingAttacker = -1;
            _blowsSinceHeroTurn++;
            _parriedEveryBlow &= result == DefenseResult.Parried;
            int taken = 0;
            if (result == DefenseResult.Hit)
            {
                taken = _hero.Damage(action.Damage);
                if (_hero.IsDead)
                {
                    Phase = BattlePhase.Lost;
                    return taken;
                }
            }
            else if (result == DefenseResult.Parried)
            {
                _enemies[action.Attacker].Damage(_rules.ParryCounterDamage);
                if (AllEnemiesDead())
                {
                    Phase = BattlePhase.Won;
                    return taken;
                }
            }

            NextTurn();
            return taken;
        }

        // ============ Debug ============

        /// <summary>Ends the battle as won at once (debug keys).</summary>
        public void ForceWin()
        {
            foreach (Combatant enemy in _enemies)
            {
                enemy.SetHp(0);
            }

            _strikeTarget = -1;
            _pendingAttacker = -1;
            Phase = BattlePhase.Won;
        }

        // ============ Helpers ============

        private void Start(BattleOpener opener)
        {
            Opener = opener;
            Round = 0;
            _strikeTarget = -1;
            _pendingAttacker = -1;
            _parriedEveryBlow = false;
            _blowsSinceHeroTurn = 0;
            _openerBonus = opener == BattleOpener.Advantage ? 1 : 0;
            _ambushRound = opener == BattleOpener.Ambushed;
            StartRound();
        }

        private void StartRound()
        {
            Round++;
            BuildOrder(_order, _ambushRound, Round == 1 && Opener == BattleOpener.Advantage);
            _ambushRound = false;
            _intents.Clear();
            foreach (Combatant enemy in _enemies)
            {
                _intents.Add(_brain.Choose(enemy.Spec));
            }

            _orderIndex = 0;
            BeginTurn();
        }

        /// <summary>
        /// The living enemies by speed, fastest first, with the hero placed by speed (first on ties), or forced first
        /// (Advantage) or last (Ambushed).
        /// </summary>
        private void BuildOrder(List<int> order, bool heroLast, bool heroFirst)
        {
            order.Clear();
            for (int i = 0; i < _enemies.Count; i++)
            {
                if (!_enemies[i].IsDead)
                {
                    order.Add(i);
                }
            }

            order.Sort((a, b) =>
            {
                int bySpeed = _enemies[b].Spec.Speed.CompareTo(_enemies[a].Spec.Speed);
                return bySpeed != 0 ? bySpeed : a.CompareTo(b);
            });

            int at = 0;
            if (heroLast)
            {
                at = order.Count;
            }
            else if (!heroFirst)
            {
                while (at < order.Count && _enemies[order[at]].Spec.Speed > _rules.HeroSpeed)
                {
                    at++;
                }
            }

            order.Insert(at, HeroSlot);
        }

        /// <summary>Starts the turn at the current place in the order, skipping anyone who fell this round.</summary>
        private void BeginTurn()
        {
            while (_orderIndex < _order.Count && !IsLiving(_order[_orderIndex]))
            {
                _orderIndex++;
            }

            if (_orderIndex >= _order.Count)
            {
                StartRound();
                return;
            }

            if (Actor == HeroSlot)
            {
                int bonus = _openerBonus + (_parriedEveryBlow && _blowsSinceHeroTurn > 0 ? 1 : 0);
                _openerBonus = 0;
                _parriedEveryBlow = true;
                _blowsSinceHeroTurn = 0;
                _icons.Begin(Mathf.Min(_rules.IconsPerTurn + bonus, _rules.MaxIcons));
                Phase = BattlePhase.HeroTurn;
            }
            else
            {
                _pendingAttacker = -1;
                Phase = BattlePhase.EnemyTurn;
            }
        }

        private void NextTurn()
        {
            _orderIndex++;
            BeginTurn();
        }

        private void AfterHeroAction()
        {
            if (AllEnemiesDead())
            {
                Phase = BattlePhase.Won;
            }
            else if (_icons.IsEmpty)
            {
                NextTurn();
            }
        }

        private bool IsLiving(int slot)
        {
            return slot == HeroSlot ? !_hero.IsDead : IsAlive(slot);
        }

        private bool IsAlive(int index)
        {
            return index >= 0 && index < _enemies.Count && !_enemies[index].IsDead;
        }

        private bool AllEnemiesDead()
        {
            foreach (Combatant enemy in _enemies)
            {
                if (!enemy.IsDead)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
