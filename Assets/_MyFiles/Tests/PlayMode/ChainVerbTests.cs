using System.Collections;
using System.Linq;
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
    /// <summary>The chain verbs in the real level: climbing the rope, and swinging off a flier to slam it.</summary>
    public sealed class ChainVerbTests : InputTestFixture
    {
        private Keyboard _keyboard;
        private PlayerController _player;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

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
        public IEnumerator ClimbingTheNaveChain_ReachesItsRelic()
        {
            yield return LoadLevel();
            Assert.That(RunTimer.Instance.RelicTotal, Is.EqualTo(3));

            var ring = GameObject.Find("Ring_Nave_Pit").GetComponent<GrappleAnchor>();
            _player.Teleport(ring.Position + new Vector3(-2.2f, -3.2f, 0f));
            yield return Hang(ring);

            float latched = _player.Context.States.Grapple.RopeLength;
            Press(_keyboard.wKey);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (RunTimer.Instance.Relics == 0 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Release(_keyboard.wKey);
            Assert.That(_player.Context.States.Grapple.RopeLength, Is.LessThan(latched), "holding up climbs the chain");
            Assert.That(RunTimer.Instance.Relics, Is.EqualTo(1), "the relic hangs where a fully climbed chain puts the body");
        }

        [UnityTest]
        public IEnumerator HookedFlier_HoldsStill_ThenJumpingOffSlamsIt()
        {
            yield return LoadLevel();

            // Walk into the tower fight so its angels spawn, then find one.
            _player.Teleport(new Vector3(80f, GalleryYTowerFight, 0f));
            EnemyController angel = null;
            float deadline = Time.realtimeSinceStartup + 3f;
            while (angel == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                angel = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                    .FirstOrDefault(e => e.CanBeSwungFrom);
            }

            Assert.That(angel, Is.Not.Null, "the tower fight spawns a flier");
            int before = angel.Health.Current;

            // Over the belfry's open void, so the fall is clear of the tower's stairs.
            var body = angel.GetComponent<CharacterController>();
            body.enabled = false;
            angel.transform.position = new Vector3(117f, 28f, 0f);
            body.enabled = true;
            yield return null;

            // Hang under it in the air, as a mid-air hook would.
            PlayerContext context = _player.Context;
            _player.Teleport(angel.ChainPoint + new Vector3(-1.5f, -2.6f, 0f));
            context.PendingSwingTarget = angel;
            context.Machine.ChangeState(context.States.Grapple);
            Assert.That(context.States.Grapple.Flier, Is.SameAs(angel));

            Vector3 held = angel.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.That(_player.CurrentState, Is.SameAs(context.States.Grapple));
            Assert.That(Vector3.Distance(angel.transform.position, held), Is.LessThan(0.3f), "a hooked flier hangs still");

            context.Buffer.Enqueue(BufferedCommand.Jump, Time.time);
            yield return null;
            yield return null;
            Assert.That(_player.CurrentState, Is.Not.SameAs(context.States.Grapple), "jumping lets go");
            Assert.That(angel.Health.Current, Is.LessThan(before), "jumping off slams the flier");
            Assert.That(angel.Context.IsFlying, Is.False, "a slammed flier drops");

            float top = angel.transform.position.y;
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(!angel.isActiveAndEnabled || angel.transform.position.y < top - 1f, Is.True,
                $"a slammed flier falls (was {top:F2}, now {angel.transform.position.y:F2})");
        }

        // Tower floor (4.5) plus two flights (4 each): where the angel fight's trigger sits.
        private const float GalleryYTowerFight = 4.5f + 8f + 0.05f;

        private IEnumerator LoadLevel()
        {
            TitleScreen.SkipNext = true;
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            _player = Object.FindAnyObjectByType<PlayerController>();
            Assert.That(_player, Is.Not.Null);
        }

        private IEnumerator Hang(GrappleAnchor ring)
        {
            PlayerContext context = _player.Context;
            context.PendingAnchor = ring;
            context.Machine.ChangeState(context.States.Grapple);
            yield return null;
            Assert.That(context.States.Grapple.Anchor, Is.SameAs(ring));
        }
    }
}
