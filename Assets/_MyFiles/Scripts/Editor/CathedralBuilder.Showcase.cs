using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Brawler.Combat;
using Brawler.Core;
using Brawler.Enemy;
using Brawler.Level;
using Brawler.Player;
using Brawler.Presentation;
using Brawler.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Brawler.Editor
{
    /// <summary>
    /// The Showcase: a greybox 2.5D level for recording portfolio clips, one bay per mechanic, west to east. Each bay
    /// has its name and controls painted on the back wall, its own camera framing and endless enemies, and pits between
    /// bays keep enemies where they belong. Like the Proving Grounds it is a stripped copy of the Cathedral, so the
    /// hero, HUD and enemies always match the real game; only the set is swapped for world-grid prototype blocks.
    /// Recording keys live in <see cref="ShowcaseKeys"/> ([ ] warp bays, H hides all UI). Not in Build Settings.
    /// </summary>
    public static partial class CathedralBuilder
    {
        // ============ Constants ============

        private const string ShowcasePath = Root + "/Scenes/Showcase.unity";
        private const string ShowcaseName = "Showcase";
        private const string GreyboxFolder = Root + "/Art/Greybox";
        private const string GreyboxGridPath = GreyboxFolder + "/T_Greybox_Grid.png";

        /// <summary>The grid texture covers this many units: a bold line every 4, a fine one every unit (hero height).</summary>
        private const float GreyboxTile = 4f;

        private const float BayWidth = 24f;
        private const float BayGap = 3f;
        private const float BackWallTop = 14f;
        private const float LabelZ = 2.17f; // just proud of the back wall's face (Wide.Back)

        private static readonly Color GreyFloor = new Color(0.62f, 0.63f, 0.65f);
        private static readonly Color GreyWall = new Color(0.44f, 0.45f, 0.48f);
        private static readonly Color GreyPlatform = new Color(0.95f, 0.56f, 0.2f);
        private static readonly Color GreyClimb = new Color(0.32f, 0.56f, 0.95f);

        private sealed class Greybox
        {
            public Material Floor;
            public Material Wall;
            public Material Platform;
            public Material Climb;
            public Font Font;
            public Transform Bays;
            public Transform Labels;
            public readonly List<Transform> Starts = new List<Transform>();
            public float BattleBay;
        }

        // ============ Entry ============

        [MenuItem("Brawler/Build Showcase (greybox, for clips)")]
        public static void BuildShowcase()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Showcase", "Build the Cathedral first: the showcase is copied from it.", "OK");
                return;
            }

            AssetDatabase.DeleteAsset(ShowcasePath);
            if (!AssetDatabase.CopyAsset(ScenePath, ShowcasePath))
            {
                EditorUtility.DisplayDialog("Showcase", $"Couldn't copy {ScenePath}.", "OK");
                return;
            }

            EditorSceneManager.OpenScene(ShowcasePath, OpenSceneMode.Single);
            var player = Object.FindAnyObjectByType<PlayerController>();
            var log = new StringBuilder("[Brawler] Build Showcase\n");
            StripCathedral();
            Ctx ctx = Prepare(player, log, ShowcaseName);
            Greybox gb = PrepareGreybox(ctx);

            BuildBays(ctx, gb);
            GreyboxLighting(ctx);
            BuildShowcaseKeys(ctx, gb, player);
            PlacePlayer(player, gb.Starts[0].position);

            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            log.AppendLine($"  * saved {ShowcasePath}: {gb.Starts.Count} bays, {ctx.Count} pieces. Press Play; [ and ] warp bays.");
            Debug.Log(log.ToString());
        }

        // ============ Bays ============

        private static void BuildBays(Ctx ctx, Greybox gb)
        {
            float x = 0f;

            // 1. Movement: steps of rising height, then a floating ledge that needs the double jump or air dash.
            float b = Bay(ctx, gb, ref x, "MOVEMENT", "WASD run, into the depth too  -  Space jump, again in the air  -  Shift dash, also in the air");
            Grey(ctx, "Step_1", b + 7f, b + 10f, 0f, 1.2f, -1.2f, 1.2f, gb.Platform);
            Grey(ctx, "Step_2", b + 12f, b + 15f, 0f, 2.6f, -1.2f, 1.2f, gb.Platform);
            Grey(ctx, "Ledge", b + 17f, b + 20.5f, 4f, 4.5f, -1.2f, 1.2f, gb.Platform);

            // 2. Wall jump: walk in under the hanging wall, kick between it and the block up to the top.
            b = Bay(ctx, gb, ref x, "WALL JUMP", "Jump into a wall to grab it  -  Space to kick off  -  climb the shaft",
                    distance: 6f, offset: new Vector3(0f, 3f, 0f));
            Grey(ctx, "Shaft_Wall", b + 9.5f, b + 10.3f, 2.2f, 9.5f, Wide.Front, Wide.Back, gb.Climb);
            Grey(ctx, "Shaft_Block", b + 13f, b + 21f, 0f, 9.5f, Wide.Front, Wide.Back, gb.Climb);

            // Training dummies: real enemies (so juggles, yank and zip all work) that never move or fight back and barely
            // lose health. F5 knocks them out and their spawners stand fresh ones back up.
            b = Bay(ctx, gb, ref x, "TRAINING DUMMIES",
                    "Try anything: combos, up slash, pogo, yank the light one, zip to the heavy one  -  they never fight back  -  F5 resets them");
            DummySpawner(ctx, "Spawn_Dummy_Light", "Ghoul", new Vector3(b + 12f, 0.05f, 0f));
            DummySpawner(ctx, "Spawn_Dummy_Heavy", "EvilWizard", new Vector3(b + 19f, 0.05f, 0f));

            // 3. Combat: one rusher to juggle, pots to smash on the way in. One foe per bay, so you can walk on through.
            b = Bay(ctx, gb, ref x, "COMBAT", "J  1-2-3 combo  -  W+J up slash  -  S+J in the air to pogo  -  smash the pots");
            PackSetup.BuildPotsAt("ShowcasePots", new[]
            {
                new Vector3(b + 5f, 0f, 1.6f), new Vector3(b + 5.8f, 0f, 1.2f), new Vector3(b + 6.6f, 0f, 1.7f),
                new Vector3(b + 8f, 0f, -1.5f), new Vector3(b + 8.8f, 0f, -1.8f),
            });
            Spawner(ctx, "Spawn_Combat", "Ghoul", 1, 4f, new Vector3(b + 18f, 0.05f, 0f));

            // 4. Parry: a melee hit to time against.
            b = Bay(ctx, gb, ref x, "PARRY", "L right as a hit lands to parry  -  Shift / K to dodge through");
            Spawner(ctx, "Spawn_Parry", "Ghoul", 1, 4f, new Vector3(b + 18f, 0.05f, 0f));

            // 5. Swing: a real pit with two rings over it, a relic where a fully climbed chain puts you.
            b = Bay(ctx, gb, ref x, "CHAIN: SWING", "E at a ring to swing  -  hold W / S to climb the chain  -  Space to let go", floor: false,
                    distance: 3f, offset: new Vector3(0f, 1.5f, 0f));
            Grey(ctx, "Swing_Floor_West", b, b + 5f, -4f, 0f, Wide.Front, Wide.Back, gb.Floor);
            Grey(ctx, "Swing_Floor_East", b + 19f, b + BayWidth, -4f, 0f, Wide.Front, Wide.Back, gb.Floor);
            Anchor(ctx, "Ring_Swing_1", b + 8.5f, 5f);
            Anchor(ctx, "Ring_Swing_2", b + 15f, 6f);
            Relic(ctx, "Relic_Swing", b + 15f, 6f);

            // 6. Yank: light foes come to you.
            b = Bay(ctx, gb, ref x, "CHAIN: YANK", "E a light foe to yank it in  -  chain it straight into a combo");
            Spawner(ctx, "Spawn_Yank", "Shade", 1, 4f, new Vector3(b + 18f, 0.05f, 0f));

            // 7. Zip: a heavy never budges, so the chain pulls you in instead.
            b = Bay(ctx, gb, ref x, "CHAIN: ZIP", "E a heavy foe: it won't budge, so you fly to it boots first");
            Spawner(ctx, "Spawn_Zip", "EvilWizard", 1, 4f, new Vector3(b + 19f, 0.05f, 0f));

            // 8. Fliers: get airborne off the ring, hook one, jump off to slam it.
            b = Bay(ctx, gb, ref x, "CHAIN: FLIER SLAM", "Get airborne  -  E a flier to swing from it  -  Space to jump off and slam it down",
                    distance: 2.5f, offset: new Vector3(0f, 1.5f, 0f));
            Anchor(ctx, "Ring_Fliers", b + 8f, 5f);
            Spawner(ctx, "Spawn_Fliers", "Angel", 1, 4f, new Vector3(b + 16f, 3.5f, 0f));

            // 9. Dread: variety scares them; at FEARED the light foes run for the pit edge and cower.
            b = Bay(ctx, gb, ref x, "DREAD", "Mix your moves to build Dread  -  at FEARED light foes flee and cower  (F2 jumps to FEARED)");
            Spawner(ctx, "Spawn_Dread", "Shade", 1, 4f, new Vector3(b + 18f, 0.05f, 0f));

            // 10. Battle: whoever lands the first blow on the field opens the turn-based fight (BattleEncounter, wired once
            // the battle runtime exists in BuildShowcaseKeys).
            b = Bay(ctx, gb, ref x, "TURN-BASED BATTLE",
                    "Hit it first: ADVANTAGE  -  get hit first: AMBUSHED  -  in battle press on the gold ring: J strike, L parry, Shift / K dodge");
            gb.BattleBay = b;
            Spawner(ctx, "Spawn_Battle", "Ghoul", 1, 5f, new Vector3(b + 16f, 0.05f, 0f));

            // 11. Abilities: bought in the shop in the real game; F10 unlocks them here.
            b = Bay(ctx, gb, ref x, "ABILITIES", "F10 unlock  -  1 Blade Ring  -  2 Bubble Shield  -  3 Mend  -  Tab upgrades");
            Spawner(ctx, "Spawn_Abilities", "Ghoul", 1, 4f, new Vector3(b + 18f, 0.05f, 0f));

            // 12. Gauntlet: everything at once, against the east wall.
            b = Bay(ctx, gb, ref x, "GAUNTLET", "Everything at once: yank, zip, swing, slam - and earn FEARED", width: 34f,
                    distance: 3f, offset: new Vector3(0f, 1f, 0f));
            Anchor(ctx, "Ring_Gauntlet", b + 10f, 5.5f);
            Spawner(ctx, "Spawn_Gauntlet_Shade", "Shade", 1, 3f, new Vector3(b + 16f, 0.05f, 0f));
            Spawner(ctx, "Spawn_Gauntlet_Ghoul", "Ghoul", 1, 4f, new Vector3(b + 24f, 0.05f, 0f));
            Spawner(ctx, "Spawn_Gauntlet_Angel", "Angel", 1, 4f, new Vector3(b + 22f, 4f, 0f));
            Spawner(ctx, "Spawn_Gauntlet_Heavy", "EvilWizard", 1, 6f, new Vector3(b + 30f, 0.05f, 0f));

            // Ends, the pits between bays, and the lane.
            float east = x - BayGap;
            Grey(ctx, "Wall_West", -2f, 0f, -4f, BackWallTop, Wide.Front, Wide.Back + 0.8f, gb.Wall);
            Grey(ctx, "Wall_East", east, east + 2f, -4f, BackWallTop, Wide.Front, Wide.Back + 0.8f, gb.Wall);
            KillPit(ctx, "Pits", 0f, east, -6f, Wide);
            LaneWalls(ctx, "Lane", -2f, east + 2f, -6f, BackWallTop, Wide);
        }

        /// <summary>
        /// One bay starting at <paramref name="x"/> (then moved past it and the gap): floor, back wall, the painted name and
        /// controls, a camera zone and the start point. Returns the bay's west edge.
        /// </summary>
        private static float Bay(Ctx ctx, Greybox gb, ref float x, string title, string controls, float width = BayWidth, bool floor = true,
                                 float distance = 2f, Vector3 offset = default)
        {
            float x0 = x;
            float x1 = x0 + width;
            int number = gb.Starts.Count + 1;
            x = x1 + BayGap;

            if (floor)
            {
                Grey(ctx, $"Bay_{number}_Floor", x0, x1, -4f, 0f, Wide.Front, Wide.Back, gb.Floor);
            }

            // The back wall runs over the gaps too, so the pits read as cuts in the floor, not ends of the world.
            Grey(ctx, $"Bay_{number}_BackWall", x0 - BayGap * 0.5f, x1 + BayGap * 0.5f, -4f, BackWallTop, Wide.Back, Wide.Back + 0.8f, gb.Wall);
            Label(gb, $"Bay_{number}_Title", new Vector3(x0 + 1f, 4.3f, LabelZ), $"{number:00}  {title}", 0.04f, Color.white);
            Label(gb, $"Bay_{number}_Controls", new Vector3(x0 + 1.03f, 3.4f, LabelZ), controls, 0.016f, new Color(1f, 1f, 1f, 0.8f));

            float mid = (x0 + x1) * 0.5f;
            PointLight(ctx, $"Bay_{number}_Fill", new Vector3(mid, 7f, -4f), new Color(1f, 0.97f, 0.92f), 30f, 1.4f);
            CameraZone(Child(ctx.Root, "CameraZones"), $"Cam_Bay_{number}", x0 - BayGap * 0.5f, x1 + BayGap * 0.5f, -8f, 18f,
                distance, offset == default ? new Vector3(0f, 0.8f, 0f) : offset, 0f);

            var start = new GameObject($"{number:00} {title}").transform;
            start.SetParent(gb.Bays, false);
            start.position = new Vector3(x0 + 2f, 0.05f, 0f);
            gb.Starts.Add(start);
            return x0;
        }

        // ============ Training dummies ============

        /// <summary>A spawner keeping one training-dummy copy of <paramref name="enemy"/> standing at <paramref name="position"/>.</summary>
        private static void DummySpawner(Ctx ctx, string name, string enemy, Vector3 position)
        {
            EnemyController dummy = DummyPrefab(ctx, enemy);
            if (dummy == null)
            {
                return;
            }

            ctx.Enemies[$"Dummy_{enemy}"] = dummy;
            Spawner(ctx, name, $"Dummy_{enemy}", 1, 1.5f, position);
        }

        /// <summary>
        /// A prefab variant of <paramref name="enemy"/> with settings copied from it, changed so it never notices the hero,
        /// moves, jumps or attacks, has a huge health pool and gives no XP. Weight (light or heavy) and hit reactions stay.
        /// </summary>
        private static EnemyController DummyPrefab(Ctx ctx, string enemy)
        {
            if (!ctx.Enemies.TryGetValue(enemy, out EnemyController source) || source == null)
            {
                Debug.LogWarning($"[Brawler] Showcase: no '{enemy}' prefab; skipped its training dummy.");
                return null;
            }

            var sourceSettings = (EnemySettings)new SerializedObject(source).FindProperty("_settings").objectReferenceValue;
            string settingsPath = $"{Root}/Data/Enemy/EnemySettings_Dummy_{enemy}.asset";
            AssetDatabase.DeleteAsset(settingsPath);
            EnemySettings settings = Object.Instantiate(sourceSettings);
            AssetDatabase.CreateAsset(settings, settingsPath);
            EnemySetup.Set(settings, so =>
            {
                so.FindProperty("_maxHealth").intValue = 99999;
                so.FindProperty("_moveSpeed").floatValue = 0f;
                so.FindProperty("_jumpVelocity").floatValue = 0f;
                so.FindProperty("_jumpUpRange").floatValue = 0f;
                so.FindProperty("_aggroRange").floatValue = 0f;
                so.FindProperty("_attackRange").floatValue = 0f;
                so.FindProperty("_xpReward").intValue = 0;
            });

            var instance = (EnemyController)PrefabUtility.InstantiatePrefab(source);
            instance.name = $"Dummy_{enemy}";
            EnemySetup.Set(instance, so => so.FindProperty("_settings").objectReferenceValue = settings);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance.gameObject, $"{Root}/Prefabs/Enemy_Dummy_{enemy}.prefab");
            Object.DestroyImmediate(instance.gameObject);
            return saved.GetComponent<EnemyController>();
        }

        // ============ Greybox pieces ============

        private static GameObject Grey(Ctx ctx, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material material)
        {
            GameObject go = Box(ctx, name, x0, x1, y0, y1, z0, z1);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Text painted on the back wall, read from the camera (TextMesh faces -Z).</summary>
        private static void Label(Greybox gb, string name, Vector3 position, string text, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(gb.Labels, false);
            go.transform.position = position;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = gb.Font;
            mesh.fontSize = 96;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.UpperLeft;
            mesh.color = color;
            mesh.text = text;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = gb.Font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Greybox PrepareGreybox(Ctx ctx)
        {
            Texture2D grid = EnsureGreyboxGrid();
            var gb = new Greybox
            {
                Floor = GreyboxMaterial("Floor", grid, GreyFloor),
                Wall = GreyboxMaterial("Wall", grid, GreyWall),
                Platform = GreyboxMaterial("Platform", grid, GreyPlatform),
                Climb = GreyboxMaterial("Climb", grid, GreyClimb),
                Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                Bays = Child(ctx.Root, "Bays"),
                Labels = Child(ctx.Root, "Labels"),
            };
            return gb;
        }

        /// <summary>A world-projected grid material (the stone shader, so lighting matches the game). Tops are a shade lighter.</summary>
        private static Material GreyboxMaterial(string name, Texture2D grid, Color color)
        {
            string path = $"{GreyboxFolder}/M_Greybox_{name}.mat";
            Shader shader = Shader.Find("Brawler/WorldStone");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            var scale = new Vector2(1f / GreyboxTile, 1f / GreyboxTile);
            foreach (string map in new[] { "_TopMap", "_SideMap" })
            {
                material.SetTexture(map, grid);
                material.SetTextureScale(map, scale);
                material.SetTextureOffset(map, Vector2.zero);
            }

            material.SetColor("_TopColor", Color.Lerp(color, Color.white, 0.12f));
            material.SetColor("_SideColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>White with a fine line every unit and a bold one every <see cref="GreyboxTile"/>; tinted per material.</summary>
        private static Texture2D EnsureGreyboxGrid()
        {
            if (!File.Exists(GreyboxGridPath))
            {
                Directory.CreateDirectory(GreyboxFolder);
                const int size = 256;
                const int cell = size / (int)GreyboxTile;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool bold = x < 3 || y < 3;
                        bool fine = x % cell < 2 || y % cell < 2;
                        byte v = bold ? (byte)150 : fine ? (byte)205 : (byte)240;
                        pixels[y * size + x] = new Color32(v, v, v, 255);
                    }
                }

                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels);
                File.WriteAllBytes(GreyboxGridPath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(GreyboxGridPath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(GreyboxGridPath);
            if (importer.wrapMode != TextureWrapMode.Repeat || !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear)
            {
                importer.textureType = TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(GreyboxGridPath);
        }

        /// <summary>Daylight instead of the Cathedral's moon and fog: a neutral sun and a flat grey ambient, so blocks read.</summary>
        private static void GreyboxLighting(Ctx ctx)
        {
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(1f, 0.96f, 0.9f);
                    light.intensity = 1.1f;
                    light.shadows = LightShadows.Soft;
                    light.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
                }
            }

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);
            var rig = Object.FindAnyObjectByType<CameraRig>();
            if (rig != null && rig.Camera != null)
            {
                rig.Camera.clearFlags = CameraClearFlags.SolidColor;
                rig.Camera.backgroundColor = new Color(0.3f, 0.32f, 0.36f);
            }
        }

        // ============ Keys ============

        /// <summary>The recording keys and the debug keys (dread, heal, battle), with a readout at the top centre.</summary>
        private static void BuildShowcaseKeys(Ctx ctx, Greybox gb, PlayerController player)
        {
            // Every overlay canvas, collected before the legend's own (it hides with them).
            Canvas[] overlays = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Where(c => c.isRootCanvas).ToArray();

            GameObject levelUi = GameObject.Find(LevelUiName);
            var legendGo = new GameObject("ShowcaseLegend", typeof(RectTransform));
            var rect = (RectTransform)legendGo.transform;
            rect.SetParent(levelUi.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -24f);
            rect.sizeDelta = new Vector2(1000f, 120f);
            var legend = legendGo.AddComponent<Text>();
            legend.font = gb.Font;
            legend.fontSize = 22;
            legend.color = new Color(1f, 1f, 1f, 0.85f);
            legend.alignment = TextAnchor.UpperCenter;
            legend.raycastTarget = false;

            BattleDirector battle = BuildBattle(ctx, player);
            var zone = new GameObject("Battle_Encounter") { layer = 2 };
            zone.transform.SetParent(ctx.Volumes, false);
            zone.transform.position = new Vector3(gb.BattleBay + BayWidth * 0.5f, 3f, 0f);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(BayWidth, 8f, Wide.Depth + 1f);
            EnemySetup.Set(zone.AddComponent<BattleEncounter>(), so =>
            {
                so.FindProperty("_eventBus").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EventBusAsset>(Root + "/Data/Core/EventBus.asset");
                so.FindProperty("_battle").objectReferenceValue = battle;
            });
            var debug = ctx.Root.gameObject.AddComponent<ProvingGroundsKeys>();
            EnemySetup.Set(debug, so =>
            {
                so.FindProperty("_battle").objectReferenceValue = battle;
                so.FindProperty("_dread").objectReferenceValue = Object.FindAnyObjectByType<Dread>(FindObjectsInactive.Include);
                so.FindProperty("_playerHealth").objectReferenceValue = player.GetComponent<Health>();
            });

            var keys = ctx.Root.gameObject.AddComponent<ShowcaseKeys>();
            EnemySetup.Set(keys, so =>
            {
                so.FindProperty("_player").objectReferenceValue = player;
                so.FindProperty("_rig").objectReferenceValue = Object.FindAnyObjectByType<CameraRig>();
                so.FindProperty("_loadout").objectReferenceValue = player.GetComponent<AbilityLoadout>();
                so.FindProperty("_legend").objectReferenceValue = legend;
                EditorUtil.SetArray(so.FindProperty("_bays"), gb.Starts.Cast<Object>().ToArray());
                EditorUtil.SetArray(so.FindProperty("_overlays"), overlays.Cast<Object>().ToArray());
            });

            var director = ctx.Root.gameObject.AddComponent<CameraZoneDirector>();
            EnemySetup.Set(director, so =>
            {
                so.FindProperty("_rig").objectReferenceValue = Object.FindAnyObjectByType<CameraRig>();
                so.FindProperty("_player").objectReferenceValue = player.transform;
            });
        }
    }
}
