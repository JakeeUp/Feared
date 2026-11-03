using System.IO;
using System.Linq;
using System.Text;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Level;
using Brawler.Player;
using Brawler.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Brawler.Editor
{
    /// <summary>
    /// The Proving Grounds: a flat test level with one station per system, each with endless enemies and a sign.
    /// Climbing and relics, then yank and dread (light foes flee to the ledge at FEARED), zip into a heavy, swing off
    /// and slam fliers, and a mixed gauntlet against a wall. It is a fresh copy of the Cathedral scene with the level
    /// stripped out, so the hero, HUD and look always match the real game. Not in Build Settings.
    /// </summary>
    public static partial class CathedralBuilder
    {
        // ============ Constants ============

        private const string ProvingGroundsPath = Root + "/Scenes/ProvingGrounds.unity";
        private const string ProvingGroundsName = "ProvingGrounds";

        /// <summary>Cathedral roots that don't belong in the test level.</summary>
        private static readonly string[] CathedralOnly = { RootName, "RunUI", "Chests", "Pots" };

        /// <summary>Station x ranges (floor), left to right. Pits between them stop walkers following you.</summary>
        private static readonly (float X0, float X1)[] Stations =
        {
            (0f, 26f), (29f, 55f), (58f, 84f), (87f, 113f), (116f, 150f),
        };

        private const float PitWidth = 3f;
        private const float WallHeight = 12f;

        // ============ Entry ============

        [MenuItem("Brawler/Build Proving Grounds (test level)")]
        public static void BuildProvingGrounds()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Proving Grounds", "Build the Cathedral first: the test level is copied from it.", "OK");
                return;
            }

            AssetDatabase.DeleteAsset(ProvingGroundsPath);
            if (!AssetDatabase.CopyAsset(ScenePath, ProvingGroundsPath))
            {
                EditorUtility.DisplayDialog("Proving Grounds", $"Couldn't copy {ScenePath}.", "OK");
                return;
            }

            EditorSceneManager.OpenScene(ProvingGroundsPath, OpenSceneMode.Single);
            var player = Object.FindAnyObjectByType<PlayerController>();
            var log = new StringBuilder("[Brawler] Build Proving Grounds\n");
            StripCathedral();
            Ctx ctx = Prepare(player, log, ProvingGroundsName);

            BuildStations(ctx);
            BuildProvingCamera(ctx);
            BuildProvingKeys(ctx, player);
            PlacePlayer(player, new Vector3(2f, 0.05f, 0f));

            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            log.AppendLine($"  * saved {ProvingGroundsPath}: {Stations.Length} stations, {ctx.Count} pieces. Press Play.");
            Debug.Log(log.ToString());
        }

        // ============ Layout ============

        private static void StripCathedral()
        {
            foreach (string name in CathedralOnly)
            {
                GameObject go = GameObject.Find(name);
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            GameObject enemies = GameObject.Find("Enemies");
            if (enemies != null)
            {
                foreach (Transform child in enemies.transform.Cast<Transform>().ToList())
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static void BuildStations(Ctx ctx)
        {
            float west = Stations[0].X0;
            float east = Stations[Stations.Length - 1].X1;

            // Floors with pits between them, a back wall for depth, and solid ends so fleeing foes get cornered.
            for (int i = 0; i < Stations.Length; i++)
            {
                Floor(ctx, $"Floor_{i + 1}", Stations[i].X0, Stations[i].X1, 0f, Wide);
                Checkpoint(ctx, $"CP_{i + 1}", Stations[i].X0 + 1.5f, 0f);
                float mid = (Stations[i].X0 + Stations[i].X1) * 0.5f;
                PointLight(ctx, $"Light_{i + 1}", new Vector3(mid, 6f, -3f), new Color(1f, 0.85f, 0.65f), 22f, 2.5f);
                PointLight(ctx, $"Fill_{i + 1}", new Vector3(mid, 6f, 0f), new Color(0.55f, 0.62f, 0.9f), 26f, 1.2f);
            }

            KillPit(ctx, "Pits", west, east, -6f, Wide);
            var pits = new (float, float)[Stations.Length - 1];
            for (int i = 0; i < pits.Length; i++)
            {
                pits[i] = (Stations[i].X1, Stations[i + 1].X0);
            }

            Interior(ctx, "Proving_Room", west - 0.5f, east + 0.5f, 0f, 9.5f, Wide, HallPanels, bay: 7f, gaps: pits);
            EndWall(ctx, "Proving_Wall_West", west - 0.5f, -1f, 10.5f, float.NaN, Wide);
            EndWall(ctx, "Proving_Wall_East", east + 0.5f, -1f, 10.5f, float.NaN, Wide);
            Blocker(ctx, "WestStop", west - 2f, west, 0f, WallHeight, Wide.Front - 1f, Wide.Back + 1f);
            Blocker(ctx, "EastStop", east, east + 2f, 0f, WallHeight, Wide.Front - 1f, Wide.Back + 1f);
            LaneWalls(ctx, "Lane", west, east, -6f, WallHeight, Wide);

            // 1. Rings: swing, climb (hold up), and a relic where a fully climbed chain puts you.
            (float a0, float a1) = Stations[0];
            Title(ctx, "Sign_Start", a0 + 3f, 0f, "PROVING GROUNDS", "F2 FEARED - F3 calm - F4 heal - F5 clear enemies - F6 battle");
            Title(ctx, "Sign_Rings", a0 + 8f, 0f, "Rings: {Grapple} to swing, hold up to climb, {Jump} to let go", string.Empty, toast: true);
            Anchor(ctx, "Ring_Low", a0 + 12f, 4.5f);
            Anchor(ctx, "Ring_High", a0 + 19f, 7f);
            Relic(ctx, "Relic_Climb", a0 + 19f, 7f);

            // 2. Yank + dread: light foes only. Reach FEARED and they run for the pit edge and cower.
            (float b0, float b1) = Stations[1];
            Title(ctx, "Sign_Yank", b0 + 3f, 0f, "Yank light foes and mix your moves - at FEARED they flee", string.Empty, toast: true);
            Spawner(ctx, "Spawn_Shades", "Shade", 3, 2f, new Vector3(b1 - 8f, 0.05f, 0.8f), new Vector3(b1 - 5f, 0.05f, -0.8f), new Vector3(b1 - 3f, 0.05f, 0f));

            // 3. Zip: a heavy never budges, so the chain pulls you in and you land boots first.
            (float c0, float c1) = Stations[2];
            Title(ctx, "Sign_Zip", c0 + 3f, 0f, "Heavy foes don't budge: {Grapple} one to zip in - heavies never flee", string.Empty, toast: true);
            Spawner(ctx, "Spawn_Heavy", "EvilWizard", 1, 3f, new Vector3(c1 - 5f, 0.05f, 0f));

            // 4. Fliers: get airborne (the ring helps), hook one, jump off to slam it.
            (float d0, float d1) = Stations[3];
            Title(ctx, "Sign_Slam", d0 + 3f, 0f, "In the air, {Grapple} a flier to swing from it - {Jump} off to slam it down", string.Empty, toast: true);
            Anchor(ctx, "Ring_Fliers", d0 + 9f, 5f);
            Spawner(ctx, "Spawn_Angels", "Angel", 2, 3f, new Vector3(d0 + 15f, 3.5f, 0f), new Vector3(d1 - 4f, 4f, 0f));

            // 5. Gauntlet: everything at once, a wall at the end to corner the runners.
            (float e0, float e1) = Stations[4];
            Title(ctx, "Sign_Gauntlet", e0 + 3f, 0f, "Gauntlet: chain everything together and earn FEARED", string.Empty, toast: true);
            Spawner(ctx, "Spawn_Gauntlet_Shades", "Shade", 2, 3f, new Vector3(e0 + 16f, 0.05f, 0.8f), new Vector3(e0 + 20f, 0.05f, -0.8f));
            Spawner(ctx, "Spawn_Gauntlet_Ghoul", "Ghoul", 1, 4f, new Vector3(e0 + 24f, 0.05f, 0f));
            Spawner(ctx, "Spawn_Gauntlet_Angel", "Angel", 1, 4f, new Vector3(e0 + 22f, 4f, 0f));
            Spawner(ctx, "Spawn_Gauntlet_Heavy", "EvilWizard", 1, 6f, new Vector3(e1 - 4f, 0.05f, 0f));
            Anchor(ctx, "Ring_Gauntlet", e0 + 12f, 5.5f);
        }

        /// <summary>An endless spawner: keeps <paramref name="maxAlive"/> of an enemy alive, replacing each after a delay.</summary>
        private static void Spawner(Ctx ctx, string name, string enemy, int maxAlive, float respawnDelay, params Vector3[] points)
        {
            if (!ctx.Enemies.TryGetValue(enemy, out EnemyController prefab) || prefab == null)
            {
                Debug.LogWarning($"[Brawler] Proving Grounds: no '{enemy}' prefab; skipped {name}.");
                return;
            }

            var go = new GameObject(name);
            go.transform.SetParent(ctx.Coordinator.transform, false);
            var spawnPoints = new Object[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var point = new GameObject($"Point_{i}").transform;
                point.SetParent(go.transform, false);
                point.position = points[i];
                spawnPoints[i] = point;
            }

            var spawner = go.AddComponent<EnemySpawner>();
            EnemySetup.Set(spawner, so =>
            {
                so.FindProperty("_prefab").objectReferenceValue = prefab;
                so.FindProperty("_coordinator").objectReferenceValue = ctx.Coordinator;
                HeroSetup.SetArray(so.FindProperty("_spawnPoints"), spawnPoints);
                so.FindProperty("_maxAlive").intValue = maxAlive;
                so.FindProperty("_respawnDelay").floatValue = respawnDelay;
            });
        }

        private static void BuildProvingCamera(Ctx ctx)
        {
            Transform root = Child(ctx.Root, "CameraZones");
            CameraZone(root, "Cam_Proving", Stations[0].X0 - 2f, Stations[Stations.Length - 1].X1 + 2f, -8f, 16f, 2f, new Vector3(0f, 0.8f, 0f), 0f);

            var rig = Object.FindAnyObjectByType<CameraRig>();
            var director = ctx.Root.gameObject.AddComponent<CameraZoneDirector>();
            EnemySetup.Set(director, so =>
            {
                so.FindProperty("_rig").objectReferenceValue = rig;
                so.FindProperty("_player").objectReferenceValue = ctx.Player.transform;
            });
        }

        /// <summary>The debug keys and their readout (top centre, clear of the health bar, score and ability bar).</summary>
        private static void BuildProvingKeys(Ctx ctx, PlayerController player)
        {
            GameObject levelUi = GameObject.Find(LevelUiName);
            var legendGo = new GameObject("ProvingLegend", typeof(RectTransform));
            var rect = (RectTransform)legendGo.transform;
            rect.SetParent(levelUi.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -24f);
            rect.sizeDelta = new Vector2(900f, 140f);
            var legend = legendGo.AddComponent<Text>();
            legend.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            legend.fontSize = 24;
            legend.color = new Color(1f, 1f, 1f, 0.85f);
            legend.alignment = TextAnchor.UpperCenter;
            legend.raycastTarget = false;

            BattleDirector battle = BuildBattle(ctx, player);
            var keys = ctx.Root.gameObject.AddComponent<ProvingGroundsKeys>();
            EnemySetup.Set(keys, so =>
            {
                so.FindProperty("_battle").objectReferenceValue = battle;
                so.FindProperty("_dread").objectReferenceValue = Object.FindAnyObjectByType<Dread>(FindObjectsInactive.Include);
                so.FindProperty("_playerHealth").objectReferenceValue = player.GetComponent<Health>();
                so.FindProperty("_legend").objectReferenceValue = legend;
            });
        }

        /// <summary>The turn-based battle runtime (debug battles from F6 / F9 for now), wired to the hero and the HUD.</summary>
        private static BattleDirector BuildBattle(Ctx ctx, PlayerController player)
        {
            var go = new GameObject("Battle");
            go.transform.SetParent(ctx.Root, false);
            var rig = Object.FindAnyObjectByType<CameraRig>();
            var hud = go.AddComponent<BattleHud>();
            EnemySetup.Set(hud, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = rig != null ? rig.Camera : null;
                so.FindProperty("_swordIcon").objectReferenceValue = BattleIcon("sword");
                so.FindProperty("_skullIcon").objectReferenceValue = BattleIcon("skull");
            });

            var reader = new SerializedObject(player.GetComponent<PlayerInputReader>());
            var director = go.AddComponent<BattleDirector>();
            EnemySetup.Set(director, so =>
            {
                so.FindProperty("_eventBus").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EventBusAsset>(Root + "/Data/Core/EventBus.asset");
                so.FindProperty("_player").objectReferenceValue = player;
                so.FindProperty("_playerHealth").objectReferenceValue = player.GetComponent<Health>();
                so.FindProperty("_heroSprite").objectReferenceValue = player.GetComponentInChildren<PlayerAnimationDriver>(true);
                so.FindProperty("_rig").objectReferenceValue = rig;
                so.FindProperty("_dread").objectReferenceValue = Object.FindAnyObjectByType<Dread>(FindObjectsInactive.Include);
                so.FindProperty("_hud").objectReferenceValue = hud;
                so.FindProperty("_pause").objectReferenceValue = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
                so.FindProperty("_moveAction").objectReferenceValue = reader.FindProperty("_moveAction").objectReferenceValue;
                so.FindProperty("_confirmAction").objectReferenceValue = reader.FindProperty("_attackAction").objectReferenceValue;
                so.FindProperty("_parryAction").objectReferenceValue = reader.FindProperty("_parryAction").objectReferenceValue;
                so.FindProperty("_dodgeAction").objectReferenceValue = reader.FindProperty("_dashAction").objectReferenceValue;
                so.FindProperty("_beatSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/SFX/battle_tick.wav");
                // Abilities and the upgrade menu would act on the field; the off-screen arrows are clutter on a stage
                // that frames every enemy.
                EditorUtil.SetArray(so.FindProperty("_disableWhileInBattle"),
                    player.GetComponent<AbilityCaster>(), Object.FindAnyObjectByType<UpgradeMenu>(FindObjectsInactive.Include),
                    Object.FindAnyObjectByType<EnemyIndicators>(FindObjectsInactive.Include), AbilityBarCanvas());
            });
            return director;
        }

        /// <summary>
        /// A nested canvas on the field ability bar, so the battle can hide just the bar: it sits where the battle's
        /// command list goes. Null when the HUD has no ability bar.
        /// </summary>
        private static Canvas AbilityBarCanvas()
        {
            var bar = Object.FindAnyObjectByType<AbilityBar>(FindObjectsInactive.Include);
            return bar != null ? EditorUtil.GetOrAdd<Canvas>(bar.gameObject) : null;
        }

        /// <summary>A Kenney board-game icon (CC0, in _ThirdParty), imported as a UI sprite. Null when the pack is missing.</summary>
        private static Sprite BattleIcon(string name)
        {
            string path = $"Assets/_ThirdParty/Kenney_board-game-icons/{name}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[Brawler] Proving Grounds: no battle icon at {path}; the cue shows text only.");
            }

            return sprite;
        }
    }
}
