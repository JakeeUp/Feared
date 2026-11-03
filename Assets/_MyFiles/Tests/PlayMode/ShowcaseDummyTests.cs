using System.Collections;
using System.Linq;
using Brawler.Combat;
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
    /// <summary>The Showcase's training dummies stand still, never hurt the hero, and take the hero's hits.</summary>
    public sealed class ShowcaseDummyTests : InputTestFixture
    {
        private const string ScenePath = "Assets/_MyFiles/Scenes/Showcase.unity";

        public override void TearDown()
        {
            foreach (InputAction action in InputSystem.ListEnabledActions())
            {
                action.Disable();
            }

            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Dummy_StandsStill_NeverFightsBack_AndTakesHits()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            TitleScreen.SkipNext = true;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerController>();
            var keys = Object.FindAnyObjectByType<ShowcaseKeys>();
            keys.Warp(2); // bay 3: the dummies
            EnemyController dummy = null;
            float deadline = Time.realtimeSinceStartup + 4f;
            while (dummy == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                dummy = Object.FindObjectsByType<EnemyController>().FirstOrDefault(e => e.name.Contains("Dummy_Ghoul"));
            }

            Assert.That(dummy, Is.Not.Null, "the light dummy spawns");
            Vector3 home = dummy.transform.position;
            var health = player.GetComponent<Health>();
            int heroHp = health.Current;

            // Stand right next to it for a while: it must neither move nor attack.
            player.Teleport(home + Vector3.left * 0.9f);
            player.Context.FacingSign = 1;
            yield return new WaitForSeconds(3f);
            Assert.That(health.Current, Is.EqualTo(heroHp), "a dummy never hits back");
            Assert.That(Vector3.Distance(dummy.transform.position, home), Is.LessThan(0.3f), "a dummy doesn't walk");

            int before = dummy.Health.Current;
            for (int i = 0; i < 3; i++)
            {
                Press(keyboard.jKey);
                yield return null;
                Release(keyboard.jKey);
                yield return new WaitForSeconds(0.25f);
            }

            Assert.That(dummy.Health.Current, Is.LessThan(before), "the combo lands");
            Assert.That(dummy.Health.IsDead, Is.False);
        }
    }
}
