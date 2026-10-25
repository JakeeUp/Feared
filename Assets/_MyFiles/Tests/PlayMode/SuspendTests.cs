using System.Collections;
using Brawler.Combat;
using Brawler.Level;
using Brawler.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Brawler.Tests
{
    /// <summary>A suspended hero (handed to a battle) ignores input and field hits, and runs again after Resume.</summary>
    public sealed class SuspendTests : InputTestFixture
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
        public IEnumerator SuspendedHero_IgnoresInputAndHits_UntilResumed()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            TitleScreen.SkipNext = true; // the title card holds input until a press
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerController>();
            player.Teleport(new Vector3(4f, 0.05f, 0f));
            yield return new WaitForSeconds(0.2f);

            player.Suspend();
            Assert.That(player.IsSuspended, Is.True);
            Assert.That(player.enabled, Is.True, "suspending keeps the component (and its subscriptions) alive");
            float x = player.transform.position.x;
            Press(keyboard.dKey);
            yield return new WaitForSeconds(0.4f);
            Release(keyboard.dKey);
            Assert.That(player.transform.position.x, Is.EqualTo(x).Within(0.01f));
            Assert.That(player.TryApplyDamage(new DamageInfo(5, Vector3.right, 10, player.transform.position, null)), Is.False);

            player.Resume();
            Press(keyboard.dKey);
            yield return new WaitForSeconds(0.4f);
            Release(keyboard.dKey);
            Assert.That(player.transform.position.x, Is.GreaterThan(x + 0.5f));
        }
    }
}
