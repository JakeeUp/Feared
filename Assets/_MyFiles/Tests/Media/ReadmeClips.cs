using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Brawler.Battle;
using Brawler.Combat;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Brawler.Tests.Media
{
    /// <summary>
    /// Records the README's gameplay clips: each test plays one scripted input sequence in the Showcase bay for a
    /// mechanic (or the Cathedral, for the overview) and writes every frame to <c>Logs/Clips/&lt;name&gt;</c>.
    /// <c>Tools/make_gifs.py</c> turns the folders into <c>Docs/media/*.gif</c>.
    /// <para>
    /// Time is locked to <see cref="Fps"/> with <see cref="Time.captureFramerate"/>, so a take is identical however slow
    /// the machine is, and every script reacts to game state (positions, states, the battle ring) rather than wall time.
    /// Explicit: never part of a normal test run. Run headless, with graphics:
    /// <c>Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testCategory Media</c>
    /// </para>
    /// </summary>
    [Explicit("Records README media; run on demand.")]
    [Category("Media")]
    public sealed class ReadmeClips : InputTestFixture
    {
        private const int Fps = 25;
        private const int Width = 1280;
        private const int Height = 720;
        private const float BayWidth = 24f; // CathedralBuilder.Showcase
        private const string Showcase = "Assets/_MyFiles/Scenes/Showcase.unity";
        private const string Cathedral = "Assets/_MyFiles/Scenes/Cathedral.unity";

        private Keyboard _kb;
        private PlayerController _player;
        private ShowcaseKeys _keys;
        private Camera _camera;
        private RenderTexture _target;
        private Texture2D _readback;
        private string _folder;
        private int _frame;
        private int _parryCooldown;

        // ============ Fixture ============

        public override void Setup()
        {
            base.Setup();
            _kb = InputSystem.AddDevice<Keyboard>();
        }

        public override void TearDown()
        {
            StopRecording();
            Time.captureFramerate = 0;
            foreach (InputAction action in InputSystem.ListEnabledActions())
            {
                action.Disable();
            }

            base.TearDown();
        }

        // ============ Clips ============

        [UnityTest, Order(99)] // last: the Cathedral run leaves state behind that stalls the next take
        public IEnumerator Overview()
        {
            yield return Load(Cathedral);
            _player.Context.IsInvulnerable = true;
            Begin("overview");
            // The grounds: up the path, into the depth and back, then on toward the doors.
            Press(_kb.dKey);
            yield return Seconds(1.6f);
            Press(_kb.wKey);
            yield return Seconds(0.7f);
            Release(_kb.wKey);
            yield return Jump();
            yield return Seconds(0.5f);
            yield return Tap(_kb.leftShiftKey);
            yield return Seconds(1.2f);
            Press(_kb.sKey);
            yield return Seconds(0.6f);
            Release(_kb.sKey);
            yield return Seconds(1.2f);
            Release(_kb.dKey);
            yield return Tap(_kb.eKey);                         // yank the nearest of the dead
            yield return Seconds(0.3f);
            yield return Combo(3);
            yield return UpSlash();
            yield return Seconds(0.3f);
            yield return Tap(_kb.eKey);
            yield return Seconds(0.3f);
            yield return Combo(3);
            Press(_kb.dKey);
            yield return Seconds(1f);
            Release(_kb.dKey);
            yield return Seconds(0.4f);
        }

        [UnityTest]
        public IEnumerator Movement()
        {
            yield return ShowcaseBay(0);
            float b = _bayX;
            Begin("movement");
            Press(_kb.dKey);
            yield return Until(() => X > b + 5.4f, 3f);
            yield return Jump();                    // onto the first step
            yield return Until(() => X > b + 10.4f || Y > 1.3f && X > b + 10f, 3f);
            yield return Jump();                    // the second
            yield return Seconds(0.2f);
            yield return Jump();
            yield return Until(() => X > b + 14.4f, 3f);
            yield return Jump();
            yield return Seconds(0.3f);
            yield return Jump();                    // double jump
            yield return Seconds(0.12f);
            yield return Tap(_kb.leftShiftKey);                // air dash onto the ledge
            yield return Seconds(0.6f);
            Release(_kb.dKey);
            yield return Seconds(0.3f);
            // Down off the ledge, then a ground dash back into the depth of the lane.
            Press(_kb.aKey);
            yield return Seconds(0.45f);
            yield return Tap(_kb.leftShiftKey);
            yield return Seconds(0.5f);
            Press(_kb.wKey);
            yield return Seconds(0.5f);
            Release(_kb.aKey);
            Release(_kb.wKey);
            yield return Seconds(0.6f);
        }

        [UnityTest]
        [Ignore("The scripted kicks don't clear the hanging wall yet; record this one by hand for now.")]
        public IEnumerator WallJump()
        {
            yield return ShowcaseBay(1);
            float b = _bayX;
            Begin("wall-jump");
            Press(_kb.dKey);
            yield return Until(() => X > b + 10.5f, 3f);
            // Kick between the block and the hanging wall until clear of the top: a jump while touching a wall is a
            // wall kick (rising or not), so kick the moment the hero reaches each wall and steer for the other one.
            bool right = true;
            float deadline = Time.time + 6f;
            while (Y < 9.4f && Time.time < deadline)
            {
                PlayerContext context = _player.Context;
                int side = right ? 1 : -1;
                if (context.IsGrounded && Y < 1f)
                {
                    yield return Jump();
                    continue;
                }

                if (context.IsTouchingWall(side) && context.CanUseWall(side) && Y > 1.2f)
                {
                    Press(_kb.spaceKey);
                    yield return Frame();
                    Release(right ? _kb.dKey : _kb.aKey);
                    right = !right;
                    Press(right ? _kb.dKey : _kb.aKey);
                    yield return Seconds(0.4f); // held through the rise: an early release cuts the kick short
                    Release(_kb.spaceKey);
                    continue;
                }

                yield return Frame();
            }

            Release(_kb.aKey);
            Press(_kb.dKey);
            yield return Seconds(1.2f);
            Release(_kb.dKey);
            yield return Seconds(0.5f);
        }

        [UnityTest]
        public IEnumerator Combat()
        {
            yield return ShowcaseBay(3);
            float b = _bayX;
            Begin("combat");
            // Through the pots: one cluster up in the depth, one down.
            Press(_kb.dKey);
            Press(_kb.wKey);
            yield return Seconds(0.45f);
            Release(_kb.wKey);
            yield return Until(() => X > b + 3.8f, 0.6f);
            Release(_kb.dKey);
            yield return Combo(3);
            Press(_kb.dKey);
            Press(_kb.sKey);
            yield return Seconds(0.55f);
            Release(_kb.sKey);
            yield return Until(() => X > b + 7.2f, 0.6f);
            Release(_kb.dKey);
            yield return Combo(2);
            Press(_kb.wKey);
            yield return Seconds(0.3f);
            Release(_kb.wKey);
            // Over to the ghoul: 1-2-3, then launch it with the up slash, follow it up and pogo off it.
            Press(_kb.dKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 1.6f, 3f);
            Release(_kb.dKey);
            yield return Combo(3);
            yield return Seconds(0.15f);
            yield return UpSlash();
            yield return Jump();
            yield return Seconds(0.15f);
            yield return Tap(_kb.jKey);
            yield return Seconds(0.25f);
            yield return Pogo();
            yield return Seconds(0.2f);
            yield return Pogo();
            yield return Seconds(1f);
        }

        [UnityTest]
        public IEnumerator Parry()
        {
            yield return ShowcaseBay(4);
            float b = _bayX;
            Begin("parry");
            // Close in, wait for the swing, parry it on the beat, then punish. Twice.
            for (int i = 0; i < 2; i++)
            {
                Press(_kb.dKey);
                yield return Until(() => Mathf.Abs((Nearest()?.transform.position.x ?? 999f) - X) < 1.5f, 4f);
                Release(_kb.dKey);
                ParryState parry = _player.Context.States.Parry;
                int before = parry.SuccessCount;
                yield return Until(() => AutoParry(), 5f);
                yield return Until(() => parry.SuccessCount > before, 0.6f);
                yield return Seconds(0.1f);
                Debug.Log($"[ReadmeClips] parry {i + 1}: {(parry.SuccessCount > before ? "deflected" : "missed")}");
                yield return Combo(3);
                yield return Seconds(0.6f);
            }

            yield return Seconds(0.6f);
        }

        [UnityTest]
        public IEnumerator Swing()
        {
            yield return ShowcaseBay(5);
            float b = _bayX;
            _player.Context.IsInvulnerable = true;
            Begin("chain-swing");
            Press(_kb.dKey);
            yield return Until(() => X > b + 3.6f, 2f);
            yield return Jump(0.12f);
            yield return Seconds(0.2f);
            yield return Tap(_kb.eKey);                         // hook the first ring
            yield return Until(() => _player.Context.States.Grapple.Anchor != null, 1f);
            yield return Until(() => X > b + 10.2f && _player.Context.VerticalVelocity > 0f, 3f);
            yield return Jump(0.12f);                    // let go at the top of the arc
            yield return Seconds(0.15f);
            yield return Tap(_kb.eKey);                         // and catch the second
            yield return Until(() => _player.Context.States.Grapple.Anchor != null, 1f);
            Release(_kb.dKey);
            Press(_kb.wKey);                                    // climb the chain to the relic
            yield return Seconds(1.1f);
            Release(_kb.wKey);
            Press(_kb.dKey);
            yield return Until(() => X > b + 16.2f && _player.Context.VerticalVelocity > 0f, 3f);
            yield return Jump(0.12f);
            yield return Seconds(1.2f);
            Release(_kb.dKey);
            yield return Seconds(0.4f);
        }

        [UnityTest]
        public IEnumerator Yank()
        {
            yield return ShowcaseBay(6);
            float b = _bayX;
            Begin("chain-yank");
            Press(_kb.dKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 6.5f, 3f);
            Release(_kb.dKey);
            yield return Seconds(0.15f);
            yield return Tap(_kb.eKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 1.6f, 1.5f);
            yield return Combo(3);
            yield return Seconds(0.3f);
            yield return Tap(_kb.eKey);
            yield return Seconds(0.4f);
            yield return Combo(3);
            yield return Seconds(1f);
        }

        [UnityTest]
        public IEnumerator Zip()
        {
            yield return ShowcaseBay(7);
            float b = _bayX;
            Begin("chain-zip");
            Press(_kb.dKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 7f, 3f);
            Release(_kb.dKey);
            yield return Seconds(0.2f);
            yield return Tap(_kb.eKey);
            yield return Until(() => _player.CurrentState != _player.Context.States.Zip && Nearest()?.transform.position.x - X < 2f, 2f);
            yield return Combo(3);
            yield return Seconds(1.2f);
        }

        [UnityTest]
        [Ignore("Hooks the angel from the ground instead of swinging from it, so the slam never reads; needs a better script.")]
        public IEnumerator FlierSlam()
        {
            yield return ShowcaseBay(8);
            float b = _bayX;
            _player.Context.IsInvulnerable = true;
            Begin("chain-flier-slam");
            Press(_kb.dKey);
            yield return Until(() => Flier() != null && Mathf.Abs(Flier().transform.position.x - X) < 4f, 4f);
            Release(_kb.dKey);
            yield return Jump();                                // get airborne...
            yield return Tap(_kb.eKey);                         // ...hook the angel at the top of the jump and hang from it
            yield return Until(() => _player.Context.States.Grapple.Flier != null, 1f);
            yield return Seconds(0.7f);
            yield return Jump(0.12f);                           // jump off: it gets slammed into the floor
            yield return Seconds(0.5f);
            yield return Combo(3);
            yield return Seconds(0.8f);
        }

        [UnityTest]
        public IEnumerator Dread()
        {
            yield return ShowcaseBay(9);
            float b = _bayX;
            _player.Context.IsInvulnerable = true;
            Begin("dread");
            // Mixing verbs builds the meter: yank, combo, up slash, dash, pogo...
            Press(_kb.dKey);
            yield return Until(() => X > b + 9f, 3f);
            Release(_kb.dKey);
            yield return Tap(_kb.eKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 1.6f, 1.5f);
            yield return Combo(2);
            yield return UpSlash();
            yield return Jump();
            yield return Seconds(0.2f);
            yield return Pogo();
            yield return Seconds(0.3f);
            yield return Tap(_kb.leftShiftKey);
            yield return Seconds(0.2f);
            // ...and at FEARED the light foe breaks and runs (F2 tops it up for the clip).
            yield return Tap(_kb.f2Key);
            yield return Seconds(2.2f);
            Press(_kb.dKey);
            yield return Seconds(0.6f);
            Release(_kb.dKey);
            yield return Tap(_kb.eKey);
            yield return Seconds(0.5f);
            yield return Combo(3);
            yield return Seconds(1f);
        }

        [UnityTest]
        public IEnumerator Battle()
        {
            yield return ShowcaseBay(10);
            float b = _bayX;
            _player.Context.IsInvulnerable = true;
            var battle = Object.FindAnyObjectByType<BattleDirector>();
            Begin("turn-based-battle");
            // Land the first blow on the field for ADVANTAGE, then play the fight on the timing ring.
            Press(_kb.dKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 1.7f, 4f);
            Release(_kb.dKey);
            yield return Tap(_kb.jKey);
            yield return Until(() => battle.InBattle, 1f);
            if (!battle.InBattle)
            {
                // The blow whiffed (the foe stepped back): open it with the debug key so the take still shows a battle.
                Debug.LogWarning("[ReadmeClips] the first blow didn't open a battle; using F6.");
                yield return Tap(_kb.f6Key);
                yield return Until(() => battle.InBattle, 1f);
            }
            float deadline = Time.time + 26f;
            int idle = 0;
            while (battle.InBattle && Time.time < deadline)
            {
                if (RingIsGold(battle))
                {
                    bool heroTurn = battle.Session != null && battle.Session.Phase == BattlePhase.HeroTurn;
                    yield return Tap(heroTurn ? _kb.jKey : SkullCue(battle) ? _kb.leftShiftKey : _kb.lKey);
                    idle = 0;
                    continue;
                }

                // Planning a turn: confirm Strike after a beat, so the menu reads on screen.
                if (battle.Session != null && battle.Session.Phase == BattlePhase.HeroTurn && !battle.Session.IsStriking && ++idle > Fps * 0.8f)
                {
                    yield return Tap(_kb.jKey);
                    idle = 0;
                    continue;
                }

                yield return Frame();
            }

            yield return Seconds(1.5f);
        }

        [UnityTest]
        public IEnumerator Abilities()
        {
            yield return ShowcaseBay(11);
            float b = _bayX;
            _player.Context.IsInvulnerable = true;
            yield return Tap(_kb.f10Key);
            Begin("abilities");
            Press(_kb.dKey);
            yield return Until(() => Nearest()?.transform.position.x - X < 4f, 4f);
            Release(_kb.dKey);
            yield return Tap(_kb.digit1Key);                   // Blade Ring
            yield return Seconds(1.8f);
            yield return Tap(_kb.digit2Key);                   // Bubble Shield
            yield return Seconds(1.6f);
            yield return Tap(_kb.digit3Key);                   // Mend
            yield return Seconds(1.6f);
        }

        // ============ Script helpers ============

        private float X => _player.transform.position.x;
        private float Y => _player.transform.position.y;

        /// <summary>One game frame, captured.</summary>
        private IEnumerator Frame()
        {
            yield return null;
            Grab();
        }

        private IEnumerator Seconds(float seconds)
        {
            int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
            for (int i = 0; i < frames; i++)
            {
                yield return Frame();
            }
        }

        /// <summary>Frames until <paramref name="done"/> holds, or <paramref name="timeout"/> game seconds pass.</summary>
        private IEnumerator Until(Func<bool?> done, float timeout)
        {
            float end = Time.time + timeout;
            while (done() != true && Time.time < end)
            {
                yield return Frame();
            }

            if (Time.time >= end)
            {
                var reader = _player.GetComponent<PlayerInputReader>();
                Debug.LogWarning($"[ReadmeClips] {_folder}: a wait timed out at frame {_frame} (hero at {_player.transform.position}, " +
                                 $"state {_player.CurrentState?.GetType().Name}, enabled {_player.enabled}, suspended {_player.IsSuspended}, " +
                                 $"move {(reader != null ? reader.Move.ToString() : "no reader")}, readerOn {reader != null && reader.enabled}, " +
                                 $"d {_kb.dKey.isPressed}, current kb {Keyboard.current == _kb}, timeScale {Time.timeScale}).");
            }
        }

        private IEnumerator Until(Func<bool> done, float timeout)
        {
            return Until(() => (bool?)done(), timeout);
        }

        private IEnumerator Tap(KeyControl key)
        {
            Press(key);
            yield return Frame();
            yield return Frame();
            Release(key);
            yield return Frame();
        }

        /// <summary>A full-height jump: the jump is cut short when the button comes up early.</summary>
        private IEnumerator Jump(float hold = 0.28f)
        {
            Press(_kb.spaceKey);
            yield return Seconds(hold);
            Release(_kb.spaceKey);
            yield return Frame();
        }

        private IEnumerator Combo(int hits)
        {
            for (int i = 0; i < hits; i++)
            {
                yield return Tap(_kb.jKey);
                yield return Seconds(0.16f);
            }

            yield return Seconds(0.2f);
        }

        private IEnumerator UpSlash()
        {
            Press(_kb.wKey);
            yield return Tap(_kb.jKey);
            Release(_kb.wKey);
            yield return Seconds(0.2f);
        }

        private IEnumerator Pogo()
        {
            Press(_kb.sKey);
            yield return Tap(_kb.jKey);
            Release(_kb.sKey);
        }

        /// <summary>Presses parry just before the nearest enemy's swing goes active. True on the frame it presses.</summary>
        private bool AutoParry()
        {
            if (_parryCooldown > 0)
            {
                _parryCooldown--;
                return false;
            }

            EnemyController enemy = Nearest();
            if (enemy == null || enemy.CurrentState != enemy.Context.States.Attack)
            {
                return false;
            }

            var attack = enemy.Context.States.Attack;
            if (attack.CurrentAttack == null || attack.CurrentFrame < attack.CurrentAttack.Frames.Startup - 3)
            {
                return false;
            }

            Press(_kb.lKey);
            _parryCooldown = Fps;
            Grab();
            Release(_kb.lKey);
            return true;
        }

        private EnemyController Nearest()
        {
            Vector3 hero = _player.transform.position;
            // In the Showcase, only this bay's foe: a neighbour's can wander over and stand behind the hero.
            bool showcase = _keys != null;
            return Object.FindObjectsByType<EnemyController>()
                .Where(e => e.isActiveAndEnabled && !e.Health.IsDead)
                .Where(e => !showcase || e.transform.position.x > _bayX - 1f && e.transform.position.x < _bayX + BayWidth + 1f)
                .OrderBy(e => (e.transform.position - hero).sqrMagnitude)
                .FirstOrDefault();
        }

        private EnemyController Flier()
        {
            return Object.FindObjectsByType<EnemyController>()
                .FirstOrDefault(e => e.CanBeSwungFrom && e.transform.position.x > _bayX && e.transform.position.x < _bayX + BayWidth);
        }

        private static bool RingIsGold(BattleDirector battle)
        {
            var hud = battle.GetComponentInChildren<BattleHud>(true) ?? Object.FindAnyObjectByType<BattleHud>();
            var image = Field<Image>(hud, "_ringClosingImage");
            if (image == null || !image.isActiveAndEnabled)
            {
                return false;
            }

            Color c = image.color;
            return c.r > 0.95f && c.g > 0.8f && c.g < 0.9f && c.b < 0.45f;
        }

        private static bool SkullCue(BattleDirector battle)
        {
            var hud = Object.FindAnyObjectByType<BattleHud>();
            var cue = Field<Text>(hud, "_cue");
            return cue != null && cue.enabled && cue.text.StartsWith("DODGE", StringComparison.Ordinal);
        }

        private static T Field<T>(object owner, string name) where T : class
        {
            return owner?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(owner) as T;
        }

        // ============ Scene and capture ============

        /// <summary>The west edge of the bay <see cref="ShowcaseBay"/> warped to.</summary>
        private float _bayX;

        private IEnumerator Load(string scene)
        {
            TitleScreen.SkipNext = true;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            _player = Object.FindAnyObjectByType<PlayerController>();
            _keys = Object.FindAnyObjectByType<ShowcaseKeys>();
            _camera = Object.FindAnyObjectByType<CameraRig>().Camera;
            Assert.That(_player, Is.Not.Null);
            // A take that ends inside a hitstop leaves the time scale at 0 when its scene unloads.
            Time.timeScale = 1f;
            Time.captureFramerate = Fps;
            for (int i = 0; i < Fps; i++)
            {
                yield return null; // settle: first-frame loads, spawns, the camera
            }
        }

        private IEnumerator ShowcaseBay(int bay)
        {
            yield return Load(Showcase);
            _keys.Warp(bay);
            _bayX = X - 2f; // a bay's start point is 2 in from its west edge
            for (int i = 0; i < Fps; i++)
            {
                yield return null;
            }
        }

        private void Begin(string name)
        {
            _folder = Path.Combine(Application.dataPath, "..", "Logs", "Clips", name);
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }

            Directory.CreateDirectory(_folder);
            _frame = 0;
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            _camera.targetTexture = _target;
            _camera.aspect = Width / (float)Height;
            GameObject legend = GameObject.Find("ShowcaseLegend");
            if (legend != null)
            {
                legend.SetActive(false);
            }
        }

        /// <summary>Saves the frame just rendered. Overlay canvases are moved onto the camera so the HUD is in the take.</summary>
        private void Grab()
        {
            if (_target == null)
            {
                return;
            }

            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>())
            {
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = _camera;
                    canvas.planeDistance = _camera.nearClipPlane + 0.05f;
                }
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _target;
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            _readback.Apply(false);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(_folder, $"{_frame++:0000}.png"), _readback.EncodeToPNG());
        }

        private void StopRecording()
        {
            if (_camera != null)
            {
                _camera.targetTexture = null;
            }

            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                Object.Destroy(_readback);
                _target = null;
            }

            if (_folder != null)
            {
                Debug.Log($"[ReadmeClips] {_frame} frames -> {_folder}");
            }
        }
    }
}
