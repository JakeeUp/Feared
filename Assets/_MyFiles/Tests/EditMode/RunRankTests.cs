using Brawler.Level;
using NUnit.Framework;

namespace Brawler.Tests
{
    public sealed class RunRankTests
    {
        private static RankRules Rules => new RankRules
        {
            ParSeconds = 100f,
            AMultiplier = 1.5f,
            BMultiplier = 2f,
            DeathPenaltySeconds = 10f,
            ComboBonusSeconds = 1f,
            MaxComboBonusSeconds = 20f,
            RelicBonusSeconds = 5f,
        };

        [TestCase(100f, RunGrade.S)]
        [TestCase(100.01f, RunGrade.A)]
        [TestCase(150f, RunGrade.A)]
        [TestCase(150.01f, RunGrade.B)]
        [TestCase(200f, RunGrade.B)]
        [TestCase(200.01f, RunGrade.C)]
        [TestCase(0f, RunGrade.S)]
        public void Grade_UsesParMultipliersAsInclusiveCutoffs(float adjusted, RunGrade expected)
        {
            Assert.That(RunRank.Grade(adjusted, Rules), Is.EqualTo(expected));
        }

        [Test]
        public void AdjustedSeconds_AddsDeathPenalty()
        {
            Assert.That(RunRank.AdjustedSeconds(90f, 3, 0, 0, Rules), Is.EqualTo(120f).Within(1e-4f));
        }

        [Test]
        public void AdjustedSeconds_TakesOffStreakBonus()
        {
            Assert.That(RunRank.AdjustedSeconds(90f, 0, 5, 0, Rules), Is.EqualTo(85f).Within(1e-4f));
        }

        [Test]
        public void AdjustedSeconds_CapsStreakBonus()
        {
            Assert.That(RunRank.AdjustedSeconds(90f, 0, 500, 0, Rules), Is.EqualTo(70f).Within(1e-4f));
        }

        [Test]
        public void AdjustedSeconds_NeverNegative()
        {
            Assert.That(RunRank.AdjustedSeconds(5f, 0, 50, 0, Rules), Is.EqualTo(0f));
        }

        [Test]
        public void AdjustedSeconds_IgnoresNegativeCounts()
        {
            Assert.That(RunRank.AdjustedSeconds(90f, -2, -4, -1, Rules), Is.EqualTo(90f).Within(1e-4f));
        }

        [Test]
        public void DeathsCanDropAGrade()
        {
            RankRules rules = Rules;
            Assert.That(RunRank.Grade(RunRank.AdjustedSeconds(95f, 0, 0, 0, rules), rules), Is.EqualTo(RunGrade.S));
            Assert.That(RunRank.Grade(RunRank.AdjustedSeconds(95f, 1, 0, 0, rules), rules), Is.EqualTo(RunGrade.A));
        }

        [Test]
        public void AdjustedSeconds_TakesOffRelicBonusUncapped()
        {
            Assert.That(RunRank.AdjustedSeconds(90f, 0, 500, 3, Rules), Is.EqualTo(55f).Within(1e-4f));
        }

        [TestCase(0f, "0:00.0")]
        [TestCase(9.99f, "0:09.9")]
        [TestCase(83.46f, "1:23.4")]
        [TestCase(600f, "10:00.0")]
        [TestCase(3599.95f, "59:59.9")]
        [TestCase(-5f, "0:00.0")]
        public void FormatTime_TruncatesToTenths(float seconds, string expected)
        {
            Assert.That(RunRank.FormatTime(seconds), Is.EqualTo(expected));
        }

        [Test]
        public void DefaultRules_AreOrdered()
        {
            RankRules rules = RankRules.Default;
            Assert.That(rules.ParSeconds, Is.GreaterThan(0f));
            Assert.That(rules.BMultiplier, Is.GreaterThan(rules.AMultiplier));
            Assert.That(rules.AMultiplier, Is.GreaterThan(1f));
        }
    }
}
