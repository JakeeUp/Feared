using Brawler.Combat;
using Brawler.Enemy;
using NUnit.Framework;

namespace Brawler.Tests
{
    public sealed class DreadMeterTests
    {
        private static DreadRules Rules => new DreadRules
        {
            RankThresholds = new[] { 10f, 20f, 30f },
            MaxDread = 40f,
            VerbGains = new[] { 4f, 6f, 6f, 6f, 8f, 8f, 10f, 9f, 4f },
            KillGain = 3f,
            Memory = 3,
            RepeatFalloff = 0.5f,
            DecayDelay = 1f,
            DecayPerSecond = 2f,
            DecayPerRank = 0.5f,
        };

        [Test]
        public void HoldDecay_StopsTheDrain_AndThePauseStartsOverWhenReleased()
        {
            var meter = new DreadMeter(Rules);
            meter.Add(25f, 0f);
            meter.HoldDecay = true;
            meter.Tick(10f, 10f);
            Assert.That(meter.Value, Is.EqualTo(25f));

            meter.HoldDecay = false;
            meter.Tick(10.5f, 0.5f); // still inside the 1 s pause, counted from the end of the hold
            Assert.That(meter.Value, Is.EqualTo(25f));
            meter.Tick(11.5f, 1f);
            Assert.That(meter.Value, Is.LessThan(25f));
        }

        [Test]
        public void RepeatingAVerb_EarnsLessEachTime()
        {
            var meter = new DreadMeter(Rules);
            Assert.That(meter.Register(StyleVerb.Strike, 0f), Is.EqualTo(4f));
            Assert.That(meter.Register(StyleVerb.Strike, 0f), Is.EqualTo(2f));
            Assert.That(meter.Register(StyleVerb.Strike, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void ADifferentVerb_IsFresh()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Strike, 0f);
            meter.Register(StyleVerb.Strike, 0f);
            Assert.That(meter.Register(StyleVerb.Yank, 0f), Is.EqualTo(8f));
        }

        [Test]
        public void RepetitionIsForgotten_AfterMemoryFills()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Strike, 0f);
            meter.Register(StyleVerb.Yank, 0f);
            meter.Register(StyleVerb.Zip, 0f);
            meter.Register(StyleVerb.Slam, 0f); // pushes the strike out of a 3-verb memory
            Assert.That(meter.Register(StyleVerb.Strike, 0f), Is.EqualTo(4f));
        }

        [Test]
        public void MixingVerbs_OutscoresSpammingOne()
        {
            var spam = new DreadMeter(Rules);
            var mix = new DreadMeter(Rules);
            StyleVerb[] verbs = { StyleVerb.Strike, StyleVerb.Yank, StyleVerb.Finisher, StyleVerb.Slam, StyleVerb.Strike, StyleVerb.Zip };
            foreach (StyleVerb verb in verbs)
            {
                spam.Register(StyleVerb.Strike, 0f);
                mix.Register(verb, 0f);
            }

            Assert.That(mix.Value, Is.GreaterThan(spam.Value * 3f));
            Assert.That(mix.Rank, Is.GreaterThan(spam.Rank));
        }

        [TestCase(0f, 0)]
        [TestCase(9.99f, 0)]
        [TestCase(10f, 1)]
        [TestCase(29.99f, 2)]
        [TestCase(30f, 3)]
        [TestCase(999f, 3)]
        public void RankFor_UsesInclusiveThresholds(float value, int rank)
        {
            Assert.That(new DreadMeter(Rules).RankFor(value), Is.EqualTo(rank));
        }

        [Test]
        public void Value_IsCapped()
        {
            var meter = new DreadMeter(Rules);
            for (int i = 0; i < 20; i++)
            {
                meter.RegisterKill(0f);
            }

            Assert.That(meter.Value, Is.EqualTo(40f));
            Assert.That(meter.Rank, Is.EqualTo(meter.MaxRank));
            Assert.That(meter.RankProgress, Is.EqualTo(1f));
        }

        [Test]
        public void Kills_IgnoreRepetition()
        {
            var meter = new DreadMeter(Rules);
            meter.RegisterKill(0f);
            meter.RegisterKill(0f);
            Assert.That(meter.Value, Is.EqualTo(6f));
        }

        [Test]
        public void Decay_WaitsForTheDelay_ThenDrainsFasterAtHigherRank()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Slam, 0f);
            meter.Register(StyleVerb.Yank, 0f);
            meter.Register(StyleVerb.Zip, 0f); // 26: rank 2
            meter.Tick(0.5f, 1f);
            Assert.That(meter.Value, Is.EqualTo(26f), "no drain inside the delay");

            meter.Tick(2f, 1f); // rank 2 drains at 2 * (1 + 0.5 * 2) = 4/s
            Assert.That(meter.Value, Is.EqualTo(22f).Within(1e-4f));
        }

        [Test]
        public void Decay_LowersTheRankAndStopsAtZero()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Slam, 0f); // 10: rank 1
            meter.Tick(5f, 100f);
            Assert.That(meter.Value, Is.EqualTo(0f));
            Assert.That(meter.Rank, Is.EqualTo(0));
            Assert.That(meter.PeakRank, Is.EqualTo(1), "the peak is remembered");
        }

        [Test]
        public void Hurt_DropsToTheStartOfTheRankBelow()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Slam, 0f);
            meter.Register(StyleVerb.Yank, 0f);
            meter.Register(StyleVerb.Zip, 0f);
            meter.Register(StyleVerb.Parry, 0f); // 35: rank 3
            meter.Hurt();
            Assert.That(meter.Rank, Is.EqualTo(2));
            Assert.That(meter.Value, Is.EqualTo(20f));
            meter.Hurt();
            meter.Hurt();
            Assert.That(meter.Rank, Is.EqualTo(0));
            Assert.That(meter.Value, Is.EqualTo(0f));
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            var meter = new DreadMeter(Rules);
            meter.Register(StyleVerb.Slam, 0f);
            meter.Register(StyleVerb.Slam, 0f);
            meter.Reset();
            Assert.That(meter.Value, Is.EqualTo(0f));
            Assert.That(meter.PeakRank, Is.EqualTo(0));
            Assert.That(meter.Register(StyleVerb.Slam, 0f), Is.EqualTo(10f), "repetition memory is cleared too");
        }

        [Test]
        public void DefaultRules_JabStringAloneStaysLow()
        {
            var meter = new DreadMeter(DreadRules.Default);
            for (int i = 0; i < 4; i++)
            {
                meter.Register(StyleVerb.Strike, 0f);
                meter.Register(StyleVerb.Strike, 0f);
                meter.Register(StyleVerb.Finisher, 0f);
            }

            Assert.That(meter.Rank, Is.LessThanOrEqualTo(1), "a bare 1-2-3 should never scare anyone");
            Assert.That(DreadRules.Default.VerbGains.Length, Is.EqualTo(System.Enum.GetValues(typeof(StyleVerb)).Length));
        }

        [Test]
        public void DefaultRules_WeavingTheChain_ReachesFeared()
        {
            var meter = new DreadMeter(DreadRules.Default);
            StyleVerb[] flow =
            {
                StyleVerb.Yank, StyleVerb.Strike, StyleVerb.Strike, StyleVerb.Finisher, StyleVerb.Zip, StyleVerb.Launcher,
                StyleVerb.Aerial, StyleVerb.Slam, StyleVerb.Parry, StyleVerb.Strike, StyleVerb.Yank, StyleVerb.Finisher,
            };
            foreach (StyleVerb verb in flow)
            {
                meter.Register(verb, 0f);
            }

            Assert.That(meter.Rank, Is.EqualTo(meter.MaxRank));
        }

        [Test]
        public void AttackDirector_IntervalScale_SpacesAttacksOut()
        {
            var director = new AttackDirector(2, 1f) { IntervalScale = 2f };
            object a = new object();
            object b = new object();
            director.Enlist(a);
            director.Enlist(b);
            Assert.That(director.TryBeginAttack(a, 0f), Is.True);
            Assert.That(director.TryBeginAttack(b, 1.5f), Is.False, "a frightened group waits twice as long");
            Assert.That(director.TryBeginAttack(b, 2f), Is.True);
        }

        [Test]
        public void AttackDirector_IntervalScale_NeverBelowOne()
        {
            var director = new AttackDirector(1, 1f) { IntervalScale = 0.1f };
            Assert.That(director.IntervalScale, Is.EqualTo(1f));
        }
    }
}
