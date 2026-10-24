using System.Collections;
using System.Reflection;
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
    /// <summary>The run from the title card to the results card: input gating, the clock, pause, restart and grading.</summary>
    public sealed class RunFlowTests : InputTestFixture
    {
        private const string BestSecondsKey = "Feared.BestSeconds";
        private const string BestGradeKey = "Feared.BestGrade";

        private Keyboard _keyboard;
        private bool _hadBestSeconds;
        private float _bestSeconds;
        private bool _hadBestGrade;
        private int _bestGrade;

        public override void Setup()
        {
            DisableAllActions();
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();

            // Keep whatever best the editor has saved.
            _hadBestSeconds = PlayerPrefs.HasKey(BestSecondsKey);
            _bestSeconds = PlayerPrefs.GetFloat(BestSecondsKey);
            _hadBestGrade = PlayerPrefs.HasKey(BestGradeKey);
            _bestGrade = PlayerPrefs.GetInt(BestGradeKey);
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;

            DisableAllActions();
            Restore(BestSecondsKey, _hadBestSeconds, () => PlayerPrefs.SetFloat(BestSecondsKey, _bestSeconds));
            Restore(BestGradeKey, _hadBestGrade, () => PlayerPrefs.SetInt(BestGradeKey, _bestGrade));
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TitleCard_HoldsInputUntilAPress_ThenStartsTheClock()
        {
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            var title = Object.FindAnyObjectByType<TitleScreen>();
            var reader = Object.FindAnyObjectByType<PlayerInputReader>();
            Assert.That(title, Is.Not.Null);
            Assert.That(title.IsShowing, Is.True);
            Assert.That(reader.enabled, Is.False, "gameplay input is off behind the title card");
            Assert.That(RunTimer.Instance.IsRunning, Is.False);

            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap(_keyboard.enterKey);

            Assert.That(title.IsShowing, Is.False);
            Assert.That(reader.enabled, Is.True);
            Assert.That(RunTimer.Instance.IsRunning, Is.True);
            float before = RunTimer.Instance.Elapsed;
            yield return new WaitForSeconds(0.3f);
            Assert.That(RunTimer.Instance.Elapsed, Is.GreaterThan(before));
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheGameAndTheClock()
        {
            TitleScreen.SkipNext = true;
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            var reader = Object.FindAnyObjectByType<PlayerInputReader>();
            Assert.That(RunTimer.Instance.IsRunning, Is.True, "a restart skips the title and starts the clock");

            yield return Tap(_keyboard.escapeKey);
            Assert.That(pause.IsOpen, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(reader.enabled, Is.False);

            float frozen = RunTimer.Instance.Elapsed;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(RunTimer.Instance.Elapsed, Is.EqualTo(frozen));

            yield return Tap(_keyboard.pKey);
            Assert.That(pause.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(reader.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator Restart_ReloadsStraightIntoPlay()
        {
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            RunTimer.Restart();
            yield return null;
            yield return null;

            Assert.That(Object.FindAnyObjectByType<TitleScreen>().IsShowing, Is.False);
            Assert.That(RunTimer.Instance.IsRunning, Is.True);
            Assert.That(RunTimer.Instance.Deaths, Is.EqualTo(0));
            Assert.That(Object.FindAnyObjectByType<PlayerInputReader>().enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator BossDefeat_GradesTheRunAndOpensResults()
        {
            TitleScreen.SkipNext = true;
            yield return SceneManager.LoadSceneAsync("Cathedral");
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerController>();
            var results = Object.FindAnyObjectByType<ResultsScreen>();

            bool respawned = false;
            player.Respawned += () => respawned = true;
            player.TakeEnvironmentDamage(player.GetComponent<Brawler.Combat.Health>().Max);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (!respawned && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(RunTimer.Instance.Deaths, Is.EqualTo(1));

            // The boss fight itself is covered elsewhere; end it the way BossArena does.
            var arena = Object.FindAnyObjectByType<BossArena>();
            typeof(BossArena).GetMethod("OnBossDefeated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(arena, null);
            Assert.That(RunTimer.Instance.IsRunning, Is.False);

            deadline = Time.realtimeSinceStartup + 8f;
            while (!results.IsOpen && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(results.IsOpen, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(PlayerPrefs.HasKey(BestSecondsKey), Is.True);

            results.Close();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Object.FindAnyObjectByType<PlayerInputReader>().enabled, Is.True);
        }

        /// <summary>
        /// The project's action asset outlives its scene. Left enabled (by another test's scene, or this one), its
        /// controls stay resolved against devices that the input test fixture swaps out, and keys stop reaching it.
        /// </summary>
        private static void DisableAllActions()
        {
            foreach (InputAction action in InputSystem.ListEnabledActions())
            {
                action.Disable();
            }
        }

        /// <summary>Holds a key for a frame so both actions and wasPressedThisFrame polling see it.</summary>
        private IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private static void Restore(string key, bool had, System.Action set)
        {
            if (had)
            {
                set();
            }
            else
            {
                PlayerPrefs.DeleteKey(key);
            }
        }
    }
}
