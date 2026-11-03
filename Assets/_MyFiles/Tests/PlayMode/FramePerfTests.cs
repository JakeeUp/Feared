using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Brawler.Level;
using Brawler.Player;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Brawler.Tests
{
    /// <summary>
    /// Frame timing in the Showcase while the hero runs east through the bays: average and worst frame, main-thread time
    /// and garbage per frame, logged for diagnosing choppiness. Fails only on a gross regression.
    /// </summary>
    public sealed class FramePerfTests : InputTestFixture
    {
        private const string ScenePath = "Assets/_MyFiles/Scenes/Showcase.unity";
        private const float RunSeconds = 26f;

        public override void TearDown()
        {
            foreach (InputAction action in InputSystem.ListEnabledActions())
            {
                action.Disable();
            }

            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Showcase_RunningThroughTheBays_FrameTimes()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            TitleScreen.SkipNext = true;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerController>();
            player.Context.IsInvulnerable = true;
            yield return new WaitForSeconds(1f); // settle: first-frame loads and spawns

            using var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            var frames = new List<float>();
            var main = new List<double>();
            var garbage = new List<long>();
            var worst = new List<(float Ms, int Bay, long Gc)>();
            // Warp through every bay (camera zones, spawns) while running and attacking (hits, deaths, respawns).
            var keys = Object.FindAnyObjectByType<ShowcaseKeys>();
            Press(keyboard.dKey);
            float start = Time.realtimeSinceStartup;
            float end = start + RunSeconds;
            int bay = 0;
            int frame = 0;
            while (Time.realtimeSinceStartup < end)
            {
                int due = (int)((Time.realtimeSinceStartup - start) / 2f);
                if (due != bay && keys != null)
                {
                    bay = due;
                    keys.Warp(bay);
                }

                if (++frame % 20 == 0)
                {
                    Press(keyboard.jKey);
                }
                else if (frame % 20 == 2)
                {
                    Release(keyboard.jKey);
                }

                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                main.Add(mainThread.LastValue / 1e6);
                garbage.Add(gc.LastValue);
                if (frames[frames.Count - 1] > 5f)
                {
                    worst.Add((frames[frames.Count - 1], bay + 1, gc.LastValue));
                }
            }

            Release(keyboard.dKey);
            frames.Sort();
            float p99 = frames[(int)(frames.Count * 0.99f)];
            int spikes = frames.Count(f => f > 5f);
            string report = $"[FramePerf] {spikes} frames over 5 ms; {frames.Count} frames in {RunSeconds}s, hero x={player.transform.position.x:0.0}: " +
                            $"avg {frames.Average():0.00} ms, p99 {p99:0.00} ms, worst {frames.Last():0.00} ms, " +
                            $"main thread avg {main.Average():0.00} ms, GC avg {garbage.Average():0} B/frame, max {garbage.Max()} B";
            Debug.Log(report + "\n  worst: " + string.Join(", ", worst.OrderByDescending(w => w.Ms).Take(12)
                                                                   .Select(w => $"{w.Ms:0.0}ms bay {w.Bay} gc {w.Gc / 1024}KB")));
            Assert.That(frames.Average(), Is.LessThan(50f), report);
        }
    }
}
