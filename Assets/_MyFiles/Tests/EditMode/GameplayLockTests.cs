using System.Collections.Generic;
using Brawler.Core;
using NUnit.Framework;
using UnityEngine;

namespace Brawler.Tests
{
    public sealed class GameplayLockTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();
        private readonly object _pause = new object();
        private readonly object _battle = new object();

        [TearDown]
        public void TearDown()
        {
            GameplayLock.Release(_pause);
            GameplayLock.Release(_battle);
            foreach (GameObject gameObject in _created)
            {
                Object.DestroyImmediate(gameObject);
            }

            _created.Clear();
        }

        [Test]
        public void Acquire_Disables_AndRelease_Restores()
        {
            Behaviour input = CreateBehaviour();
            GameplayLock.Acquire(_pause, new[] { input });
            Assert.That(input.enabled, Is.False);
            Assert.That(GameplayLock.IsHeld(input), Is.True);

            GameplayLock.Release(_pause);
            Assert.That(input.enabled, Is.True);
            Assert.That(GameplayLock.IsHeld(input), Is.False);
        }

        [Test]
        public void ClosingPauseMidBattle_LeavesInputOff()
        {
            Behaviour input = CreateBehaviour();
            GameplayLock.Acquire(_battle, new[] { input });
            GameplayLock.Acquire(_pause, new[] { input });
            GameplayLock.Release(_pause);
            Assert.That(input.enabled, Is.False, "the battle still holds it");

            GameplayLock.Release(_battle);
            Assert.That(input.enabled, Is.True);
        }

        [Test]
        public void ReleaseOrder_DoesNotMatter()
        {
            Behaviour input = CreateBehaviour();
            GameplayLock.Acquire(_pause, new[] { input });
            GameplayLock.Acquire(_battle, new[] { input });
            GameplayLock.Release(_pause);
            GameplayLock.Release(_battle);
            Assert.That(input.enabled, Is.True);
        }

        [Test]
        public void ABehaviourThatWasOff_StaysOffAfterRelease()
        {
            Behaviour input = CreateBehaviour();
            input.enabled = false;
            GameplayLock.Acquire(_pause, new[] { input });
            GameplayLock.Release(_pause);
            Assert.That(input.enabled, Is.False);
        }

        [Test]
        public void AcquiringTwice_WithOneOwner_NeedsOneRelease()
        {
            Behaviour input = CreateBehaviour();
            GameplayLock.Acquire(_pause, new[] { input });
            GameplayLock.Acquire(_pause, new[] { input });
            GameplayLock.Release(_pause);
            Assert.That(input.enabled, Is.True);
            Assert.That(GameplayLock.Holds(_pause), Is.False);
        }

        [Test]
        public void NullsAndDestroyedBehaviours_AreSkipped()
        {
            Behaviour input = CreateBehaviour();
            Behaviour gone = CreateBehaviour();
            GameplayLock.Acquire(_pause, new[] { input, null, gone });
            Object.DestroyImmediate(gone.gameObject);
            Assert.DoesNotThrow(() => GameplayLock.Release(_pause));
            Assert.That(input.enabled, Is.True);
        }

        private Behaviour CreateBehaviour()
        {
            var gameObject = new GameObject("Locked");
            _created.Add(gameObject);
            return gameObject.AddComponent<Light>();
        }
    }
}
