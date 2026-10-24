using System.Collections;
using System.Linq;
using System.Reflection;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Level;
using Brawler.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Brawler.Tests
{
    /// <summary>Dread in the real level: the player's verbs raise it, and at FEARED the light enemies break and run.</summary>
    public sealed class DreadTests : InputTestFixture
    {
        public override void TearDown()
        {
            // The project's action asset outlives the scene; see RunFlowTests.
            foreach (InputAction action in InputSystem.ListEnabledActions())
            {
                action.Disable();
            }

            base.TearDown();
        }

        [UnityTest]
        public IEnumerator WeavingVerbs_BreaksTheNaveFight_AndItsEnemiesFlee()
        {
            TitleScreen.SkipNext = true;
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;

            var player = Object.FindAnyObjectByType<PlayerController>();
            var dread = Object.FindAnyObjectByType<Dread>();
            var coordinator = Object.FindAnyObjectByType<EnemyCoordinator>();
            Assert.That(player, Is.Not.Null);
            Assert.That(dread, Is.Not.Null, "the HUD carries the dread meter");
            Assert.That(coordinator, Is.Not.Null);

            // Step into the nave fight and wait for its wave.
            player.Teleport(new Vector3(21.5f, 0.05f, 0f));
            EnemyController[] enemies = null;
            float deadline = Time.realtimeSinceStartup + 3f;
            while ((enemies == null || enemies.Length == 0) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                enemies = Object.FindObjectsByType<EnemyController>().Where(e => e.isActiveAndEnabled).ToArray();
            }

            Assert.That(enemies, Is.Not.Empty, "the nave fight spawns its wave");

            // Step up to the wave so a light foe notices the player and comes to fight.
            EnemyController runner = enemies.First(e => e.Context.Settings.ChainWeight == ChainWeight.Light);
            player.Teleport(new Vector3(runner.transform.position.x - 3f, 0.05f, 0f));
            deadline = Time.realtimeSinceStartup + 3f;
            while (ReferenceEquals(runner.CurrentState, runner.Context.States.Idle) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(runner.CurrentState, Is.Not.SameAs(runner.Context.States.Idle), "the foe engages");

            // Untouchable, so a swing already under way can't knock dread back down mid-test.
            player.Context.IsInvulnerable = true;

            // The player lands a varied string of verbs.
            var bus = (EventBusAsset)typeof(Dread).GetField("_eventBus", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(dread);
            StyleVerb[] flow =
            {
                StyleVerb.Yank, StyleVerb.Strike, StyleVerb.Strike, StyleVerb.Finisher, StyleVerb.Zip, StyleVerb.Launcher,
                StyleVerb.Aerial, StyleVerb.Slam, StyleVerb.Parry, StyleVerb.Strike, StyleVerb.Yank, StyleVerb.Finisher,
            };
            Transform target = enemies[0].transform;
            foreach (StyleVerb verb in flow)
            {
                var info = new DamageInfo(0, Vector3.zero, 0, target.position, player.transform);
                bus.Publish(new HitEvent(info, target, 0, 0f, verb));
            }

            Assert.That(dread.Meter.Rank, Is.EqualTo(dread.Meter.MaxRank), "a varied string reaches FEARED");
            Assert.That(coordinator.IsBroken, Is.True, "the enemies hear about it");
            Assert.That(coordinator.Director.IntervalScale, Is.GreaterThan(1f), "and hesitate");

            float before = Mathf.Abs(runner.transform.position.x - player.transform.position.x);
            yield return new WaitForSeconds(1.5f);
            Assert.That(runner.CurrentState, Is.SameAs(runner.Context.States.Flee), "a light foe breaks and runs");
            float after = Mathf.Abs(runner.transform.position.x - player.transform.position.x);
            Assert.That(after, Is.GreaterThanOrEqualTo(before - 0.05f), $"it runs away, not toward the player ({before:F2} -> {after:F2})");

            // A hit on the player knocks dread down a rank, and the group takes heart.
            var hurt = new DamageInfo(5, Vector3.zero, 0, player.transform.position, target);
            bus.Publish(new HitEvent(hurt, player.transform, 0, 0f));
            Assert.That(dread.Meter.Rank, Is.EqualTo(dread.Meter.MaxRank - 1));
            Assert.That(coordinator.IsBroken, Is.False);
            yield return null;
            yield return null;
            Assert.That(runner.CurrentState, Is.Not.SameAs(runner.Context.States.Flee), "it comes back to fight");
        }
    }
}
