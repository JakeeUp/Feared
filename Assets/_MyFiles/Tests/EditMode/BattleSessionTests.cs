using System.Collections.Generic;
using Brawler.Battle;
using Brawler.Combat;
using NUnit.Framework;

namespace Brawler.Tests
{
    public sealed class BattleSessionTests
    {
        private static BattleRules Rules => BattleRules.Default;

        private static Combatant Hero => new Combatant(new CombatantSpec("Hero", 100, 0));

        private static Combatant Foe(int hp = 60, int damage = 10, float skull = 0f) => new Combatant(new CombatantSpec("Foe", hp, damage, skull));

        private static BattleSession Begin(BattleOpener opener, params Combatant[] enemies)
        {
            var session = new BattleSession(Rules, 7);
            session.Begin(Hero, enemies, opener);
            return session;
        }

        // ============ Turn icons ============

        [Test]
        public void Icons_HalfCostBlinks_AndNormalActionsUseBlinkingFirst()
        {
            var icons = new TurnIcons();
            icons.Begin(3);
            icons.Spend(IconCost.Half);
            Assert.That((icons.Full, icons.Blinking), Is.EqualTo((2, 1)));
            icons.Spend(IconCost.Full);
            Assert.That((icons.Full, icons.Blinking), Is.EqualTo((2, 0)));
            icons.Spend(IconCost.Double);
            Assert.That(icons.IsEmpty, Is.True);
        }

        [Test]
        public void Icons_HalfOnABlinkingIcon_UsesItUp()
        {
            var icons = new TurnIcons();
            icons.Begin(1);
            icons.Spend(IconCost.Half);
            icons.Spend(IconCost.Half);
            Assert.That(icons.IsEmpty, Is.True);
        }

        [Test]
        public void Icons_AllEndsTheTurn()
        {
            var icons = new TurnIcons();
            icons.Begin(4);
            icons.Spend(IconCost.All);
            Assert.That(icons.Remaining, Is.Zero);
        }

        // ============ Timing ============

        [Test]
        public void Grade_PerfectGoodMiss()
        {
            Assert.That(TimingWindow.Grade(1.02f, 1f, Rules), Is.EqualTo(TimingGrade.Perfect));
            Assert.That(TimingWindow.Grade(0.9f, 1f, Rules), Is.EqualTo(TimingGrade.Good));
            Assert.That(TimingWindow.Grade(1.5f, 1f, Rules), Is.EqualTo(TimingGrade.Miss));
            Assert.That(TimingWindow.Grade(float.NaN, 1f, Rules), Is.EqualTo(TimingGrade.Miss));
        }

        [Test]
        public void Defend_ParryIsTighterThanDodge_AndNeverWorksOnASkull()
        {
            Assert.That(TimingWindow.Defend(DefenseMove.Parry, 0.9f, 1f, EnemyMove.Sword, Rules), Is.EqualTo(DefenseResult.Parried));
            Assert.That(TimingWindow.Defend(DefenseMove.Parry, 0.75f, 1f, EnemyMove.Sword, Rules), Is.EqualTo(DefenseResult.Hit));
            Assert.That(TimingWindow.Defend(DefenseMove.Dodge, 0.75f, 1f, EnemyMove.Sword, Rules), Is.EqualTo(DefenseResult.Dodged));
            Assert.That(TimingWindow.Defend(DefenseMove.Parry, 0.95f, 1f, EnemyMove.Skull, Rules), Is.EqualTo(DefenseResult.Hit));
            Assert.That(TimingWindow.Defend(DefenseMove.Dodge, 0.95f, 1f, EnemyMove.Skull, Rules), Is.EqualTo(DefenseResult.Dodged));
        }

        [Test]
        public void Defend_LateOrNoPress_IsAHit()
        {
            Assert.That(TimingWindow.Defend(DefenseMove.Parry, 1.01f, 1f, EnemyMove.Sword, Rules), Is.EqualTo(DefenseResult.Hit));
            Assert.That(TimingWindow.Defend(DefenseMove.None, 0.95f, 1f, EnemyMove.Sword, Rules), Is.EqualTo(DefenseResult.Hit));
        }

        // ============ Turn order ============

        [Test]
        public void Openers_SetWhoGoesFirst_AndTheIconCount()
        {
            BattleSession neutral = Begin(BattleOpener.Neutral, Foe());
            Assert.That(neutral.Phase, Is.EqualTo(BattlePhase.HeroTurn));
            Assert.That(neutral.Icons.Remaining, Is.EqualTo(1), "one action a turn");
            Assert.That(Begin(BattleOpener.Advantage, Foe()).Icons.Remaining, Is.EqualTo(2));

            BattleSession ambushed = Begin(BattleOpener.Ambushed, Foe(), Foe());
            Assert.That(ambushed.Phase, Is.EqualTo(BattlePhase.EnemyTurn));
            Assert.That(ambushed.TurnOrder, Is.EqualTo(new[] { 0, 1, BattleSession.HeroSlot }), "ambushed: every enemy goes first");
            for (int i = 0; i < 2; i++)
            {
                Assert.That(ambushed.TryNextEnemyAction(out EnemyAction blow), Is.True);
                ambushed.ResolveEnemyAction(blow, DefenseResult.Hit);
            }

            Assert.That(ambushed.Phase, Is.EqualTo(BattlePhase.HeroTurn));
            Assert.That(ambushed.Icons.Remaining, Is.EqualTo(1));
        }

        [Test]
        public void Speed_SetsTheOrder_HeroWinsTies()
        {
            Combatant fast = new Combatant(new CombatantSpec("Fast", 60, 5, 0f, 12));
            Combatant even = new Combatant(new CombatantSpec("Even", 60, 5, 0f, 10));
            Combatant slow = new Combatant(new CombatantSpec("Slow", 60, 5, 0f, 4));
            BattleSession session = Begin(BattleOpener.Neutral, slow, fast, even);
            Assert.That(session.TurnOrder, Is.EqualTo(new[] { 1, BattleSession.HeroSlot, 2, 0 }));
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.EnemyTurn), "the fast one acts before the hero");
            Assert.That(session.Actor, Is.EqualTo(1));
        }

        [Test]
        public void Advantage_PutsTheHeroFirst_EvenAgainstFasterFoes()
        {
            Combatant fast = new Combatant(new CombatantSpec("Fast", 60, 5, 0f, 20));
            BattleSession session = Begin(BattleOpener.Advantage, fast);
            Assert.That(session.Actor, Is.EqualTo(BattleSession.HeroSlot));
            session.Pass();
            session.TryNextEnemyAction(out EnemyAction blow);
            session.ResolveEnemyAction(blow, DefenseResult.Dodged);
            Assert.That(session.Round, Is.EqualTo(2));
            Assert.That(session.Actor, Is.EqualTo(0), "from round two, speed decides");
        }

        [Test]
        public void EveryoneActsOncePerRound()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe(), Foe());
            Assert.That(session.TurnOrder, Is.EqualTo(new[] { BattleSession.HeroSlot, 0, 1 }));
            session.Pass();
            var attackers = new List<int>();
            while (session.TryNextEnemyAction(out EnemyAction blow))
            {
                attackers.Add(blow.Attacker);
                Assert.That(session.ResolveEnemyAction(blow, DefenseResult.Hit), Is.EqualTo(10));
            }

            Assert.That(attackers, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(session.Hero.Hp, Is.EqualTo(80));
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.HeroTurn));
            Assert.That(session.Round, Is.EqualTo(2));
        }

        [Test]
        public void UpcomingTurns_RunsIntoTheNextRound()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe(), Foe());
            var turns = new List<int>();
            session.UpcomingTurns(5, turns);
            Assert.That(turns, Is.EqualTo(new[] { BattleSession.HeroSlot, 0, 1, BattleSession.HeroSlot, 0 }));
        }

        // ============ Strike ============

        [Test]
        public void Strike_TimingOnlyAdds_AndAPerfectStringEarnsOneMore()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe(500));
            Assert.That(session.BeginStrike(0), Is.True);
            int dealt = session.StrikeHit(TimingGrade.Perfect) + session.StrikeHit(TimingGrade.Perfect) + session.StrikeHit(TimingGrade.Perfect);
            Assert.That(dealt, Is.EqualTo(10 + 10 + 18));
            Assert.That(session.LastStrikeEarnedMore, Is.True);
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.HeroTurn), "ONE MORE");
            Assert.That(session.Icons.Blinking, Is.EqualTo(1));

            session.BeginStrike(0);
            dealt = session.StrikeHit(TimingGrade.Miss) + session.StrikeHit(TimingGrade.Good) + session.StrikeHit(TimingGrade.Miss);
            Assert.That(dealt, Is.EqualTo(30), "8 + 8 + 14 whatever the timing");
            Assert.That(session.LastStrikeEarnedMore, Is.False);
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.EnemyTurn), "the turn passes on");
            Assert.That(session.CanStrike(0), Is.False);
        }

        [Test]
        public void KillingTheLastEnemy_WinsMidString()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe(10));
            session.BeginStrike(0);
            session.StrikeHit(TimingGrade.Good);
            Assert.That(session.IsStriking, Is.True);
            session.StrikeHit(TimingGrade.Good);
            Assert.That(session.IsStriking, Is.False);
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.Won));
        }

        [Test]
        public void DeadEnemies_LoseTheirTurns_AndCantBeTargeted()
        {
            Combatant weak = Foe(5);
            Combatant strong = Foe(500);
            BattleSession session = Begin(BattleOpener.Neutral, weak, strong);
            session.BeginStrike(0);
            session.StrikeHit(TimingGrade.Good);
            Assert.That(weak.IsDead, Is.True);
            Assert.That(session.Actor, Is.EqualTo(1), "the fallen foe's turn is skipped");
            Assert.That(session.TryNextEnemyAction(out EnemyAction blow), Is.True);
            Assert.That(blow.Attacker, Is.EqualTo(1));
            session.ResolveEnemyAction(blow, DefenseResult.Dodged);
            Assert.That(session.CanStrike(0), Is.False);
            Assert.That(session.TurnOrder, Is.EqualTo(new[] { BattleSession.HeroSlot, 1 }));
        }

        // ============ Enemy turn ============

        [Test]
        public void ParryingEveryBlow_Counters_AndEarnsAnIcon()
        {
            Combatant foe = Foe(60);
            BattleSession session = Begin(BattleOpener.Neutral, foe);
            session.Pass();
            session.TryNextEnemyAction(out EnemyAction blow);
            Assert.That(session.ResolveEnemyAction(blow, DefenseResult.Parried), Is.Zero);
            Assert.That(foe.Hp, Is.EqualTo(60 - Rules.ParryCounterDamage));
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.HeroTurn));
            Assert.That(session.Icons.Remaining, Is.EqualTo(2));
        }

        [Test]
        public void DodgingIsSafe_ButEarnsNoIcon()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe());
            session.Pass();
            session.TryNextEnemyAction(out EnemyAction blow);
            Assert.That(session.ResolveEnemyAction(blow, DefenseResult.Dodged), Is.Zero);
            Assert.That(session.Icons.Remaining, Is.EqualTo(1));
        }

        [Test]
        public void ANextBlow_WaitsUntilThePendingOneIsResolved()
        {
            BattleSession session = Begin(BattleOpener.Neutral, Foe(), Foe());
            session.Pass();
            session.TryNextEnemyAction(out _);
            Assert.That(session.TryNextEnemyAction(out _), Is.False);
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.EnemyTurn));
        }

        // ============ Losing ============

        [Test]
        public void Losing_ThenRewind_RestoresEveryoneAndStartsNeutral()
        {
            Combatant foe = Foe(60, 150);
            var session = new BattleSession(Rules, 7);
            session.Begin(new Combatant(new CombatantSpec("Hero", 100, 0), 40), new[] { foe }, BattleOpener.Neutral);
            session.Pass();
            session.TryNextEnemyAction(out EnemyAction blow);
            session.ResolveEnemyAction(blow, DefenseResult.Hit);
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.Lost));

            session.Rewind();
            Assert.That(session.Hero.Hp, Is.EqualTo(100), "a rewind is a fresh start at full health");
            Assert.That(foe.Hp, Is.EqualTo(60));
            Assert.That(session.Opener, Is.EqualTo(BattleOpener.Neutral));
            Assert.That(session.Icons.Remaining, Is.EqualTo(1));
            Assert.That(session.Round, Is.EqualTo(1));
            Assert.That(session.Rewinds, Is.EqualTo(1));
        }

        [Test]
        public void FieldDamage_CarriesIntoBattle()
        {
            Combatant foe = new Combatant(new CombatantSpec("Foe", 100, 10), 35);
            Assert.That(foe.Hp, Is.EqualTo(35));
        }

        // ============ Determinism ============

        [Test]
        public void SameSeed_SameMoves()
        {
            Assert.That(Moves(11), Is.EqualTo(Moves(11)));
            Assert.That(Moves(11), Has.Some.EqualTo(EnemyMove.Skull).And.Some.EqualTo(EnemyMove.Sword));
        }

        [Test]
        public void Intent_IsTheBlowThatComes()
        {
            var session = new BattleSession(Rules, 11);
            session.Begin(new Combatant(new CombatantSpec("Hero", 10000, 0)), new[] { Foe(500, 1, 0.5f) }, BattleOpener.Neutral);
            for (int turn = 0; turn < 12; turn++)
            {
                EnemyMove shown = session.IntentOf(0);
                session.Pass();
                session.TryNextEnemyAction(out EnemyAction blow);
                Assert.That(blow.Move, Is.EqualTo(shown), $"turn {turn}");
                session.ResolveEnemyAction(blow, DefenseResult.Dodged);
            }
        }

        private static List<EnemyMove> Moves(int seed)
        {
            var session = new BattleSession(Rules, seed);
            session.Begin(new Combatant(new CombatantSpec("Hero", 10000, 0)), new[] { Foe(500, 1, 0.5f) }, BattleOpener.Neutral);
            var moves = new List<EnemyMove>();
            for (int turn = 0; turn < 12; turn++)
            {
                session.Pass();
                session.TryNextEnemyAction(out EnemyAction blow);
                moves.Add(blow.Move);
                session.ResolveEnemyAction(blow, DefenseResult.Dodged);
            }

            return moves;
        }
    }
}
