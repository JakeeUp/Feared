using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Brawler.Battle;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Level;
using Brawler.Player;
using Brawler.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Brawler.Tests
{
    /// <summary>Field to battle and back in the Proving Grounds: the hand-over, a real strike, an ambush, the win.</summary>
    public sealed class BattleTransitionTests : InputTestFixture
    {
        private const string ScenePath = "Assets/_MyFiles/Scenes/ProvingGrounds.unity";

        private Keyboard _keyboard;
        private PlayerController _player;
        private BattleDirector _director;
        private List<EnemyController> _foes;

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
        public IEnumerator Battle_TakesOverTheField_AStrikeLands_AndWinningHandsBack()
        {
            yield return LoadNearShades();
            var rig = Object.FindAnyObjectByType<CameraRig>();
            var dread = Object.FindAnyObjectByType<Dread>();
            var caster = _player.GetComponent<AbilityCaster>();

            Assert.That(_director.StartBattle(_foes, BattleOpener.Neutral), Is.True);
            yield return new WaitForSeconds(1.2f); // the slide onto the stage, then the turn headline
            Assert.That(_director.InBattle, Is.True);
            Assert.That(_player.IsSuspended, Is.True);
            Assert.That(_foes.All(f => f.IsSuspended), Is.True);
            Assert.That(rig.HasFocus, Is.True, "the battle camera is on top");
            Assert.That(dread.HoldDecay, Is.True);
            Assert.That(caster.enabled, Is.False);

            // STRIKE on the first foe; no more presses: the string still lands its base damage (timing only adds).
            BattleSession session = _director.Session;
            int before = session.Enemies[0].Hp;
            yield return Tap(_keyboard.jKey);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (session.Phase == BattlePhase.HeroTurn && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(before - session.Enemies[0].Hp, Is.EqualTo(Mathf.Min(before, 30)));
            Assert.That(session.Phase, Is.EqualTo(BattlePhase.EnemyTurn), "one action, then the turn passes");
            Assert.That(_foes[0].Health.Current, Is.EqualTo(Mathf.Max(1, session.Enemies[0].Hp)), "battle damage shows on the field health");

            // An overlay opening and closing mid-battle (the pause menu, which this level doesn't carry) must not hand
            // the abilities back.
            var overlay = new object();
            GameplayLock.Acquire(overlay, new Behaviour[] { caster });
            GameplayLock.Release(overlay);
            Assert.That(caster.enabled, Is.False, "the battle still holds the lock");

            _director.ForceWin();
            deadline = Time.realtimeSinceStartup + 5f;
            while (_director.InBattle && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_director.InBattle, Is.False);
            Assert.That(_player.IsSuspended, Is.False);
            Assert.That(rig.HasFocus, Is.False);
            Assert.That(dread.HoldDecay, Is.False);
            Assert.That(caster.enabled, Is.True);
            Assert.That(_foes.All(f => !f.isActiveAndEnabled || f.Health.IsDead), Is.True, "the beaten foes die the normal way");
        }

        [UnityTest]
        public IEnumerator Ambushed_TheEnemyActsFirst_AndAnUndefendedBlowHurts()
        {
            yield return LoadNearShades();
            var health = _player.GetComponent<Health>();
            int before = health.Current;

            Assert.That(_director.StartBattle(_foes.Take(1).ToList(), BattleOpener.Ambushed), Is.True);
            Assert.That(_director.Session.Phase, Is.EqualTo(BattlePhase.EnemyTurn));
            float deadline = Time.realtimeSinceStartup + 6f;
            while (_director.Session.Phase == BattlePhase.EnemyTurn && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_director.Session.Phase, Is.EqualTo(BattlePhase.HeroTurn));
            Assert.That(_director.Session.Icons.Remaining, Is.EqualTo(1));
            Assert.That(health.Current, Is.LessThan(before));

            _director.ForceWin();
            deadline = Time.realtimeSinceStartup + 5f;
            while (_director.InBattle && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_director.InBattle, Is.False);
        }

        private IEnumerator LoadNearShades()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            TitleScreen.SkipNext = true;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            _player = Object.FindAnyObjectByType<PlayerController>();
            _director = Object.FindAnyObjectByType<BattleDirector>();
            Assert.That(_director, Is.Not.Null, "the Proving Grounds carry the battle runtime");

            // The yank station's shades.
            _player.Teleport(new Vector3(42f, 0.05f, 0f));
            float deadline = Time.realtimeSinceStartup + 4f;
            _foes = new List<EnemyController>();
            while (_foes.Count == 0 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                _foes = Object.FindObjectsByType<EnemyController>()
                              .Where(e => e.isActiveAndEnabled && Vector3.Distance(e.transform.position, _player.transform.position) < 14f)
                              .OrderBy(e => Vector3.Distance(e.transform.position, _player.transform.position))
                              .Take(2)
                              .ToList();
            }

            Assert.That(_foes, Is.Not.Empty, "the shades spawn");
            _player.Context.IsInvulnerable = true; // nothing on the field lands a hit before the battle starts
        }

        private IEnumerator Tap(KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }
    }
}
