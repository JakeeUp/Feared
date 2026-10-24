using System.Text;
using Brawler.Level;
using Brawler.Player;
using Brawler.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Brawler.Editor
{
    /// <summary>
    /// The run's own canvas ("RunUI"): the title card over the grounds, the run clock, the pause menu and the results
    /// card. Built after the level so it can wire the boss arena, and kept apart from the HUD and LevelUI canvases.
    /// </summary>
    public static partial class CathedralBuilder
    {
        // ============ Look ============

        private const string RunUiName = "RunUI";
        private const string Credit = "a game by Jacob Fernandez";

        private static readonly Color DimColor = new Color(0.02f, 0.01f, 0.04f, 0.72f);
        private static readonly Color WindowColor = new Color(0.05f, 0.04f, 0.08f, 0.96f);
        private static readonly Color AccentText = new Color(1f, 0.72f, 0.35f, 1f);

        // ============ Build ============

        private static void BuildRunUi(Ctx ctx, StringBuilder log)
        {
            GameObject old = GameObject.Find(RunUiName);
            if (old != null)
            {
                Undo.DestroyObjectImmediate(old);
            }

            var canvasGo = new GameObject(RunUiName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Run UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite white = HudSetup.EnsureWhiteSprite();
            var root = (RectTransform)canvasGo.transform;

            // Gameplay pieces the overlays switch off while they are up.
            var reader = ctx.Player.GetComponent<PlayerInputReader>();
            var caster = ctx.Player.GetComponent<AbilityCaster>();
            var upgrades = Object.FindAnyObjectByType<UpgradeMenu>(FindObjectsInactive.Include);
            GameObject hud = GameObject.Find("HUD");
            Canvas hudCanvas = hud != null ? hud.GetComponent<Canvas>() : null;

            RunTimer timer = BuildClock(root, ctx, font);
            PauseMenu pause = BuildPause(root, font, white, reader, caster, upgrades);
            ResultsScreen results = BuildResults(root, font, white, reader, caster, upgrades, pause);
            EditorUtil.Set(timer, so => so.FindProperty("_results").objectReferenceValue = results);
            BuildTitle(root, font, white, new Behaviour[] { reader, caster, upgrades, pause }, hudCanvas);

            log.AppendLine("  * run: title card, run clock with splits, pause menu (Esc / P / Start), results card with S-C grade");
        }

        private static RunTimer BuildClock(RectTransform root, Ctx ctx, Font font)
        {
            RectTransform clock = Rect(root, "Clock", new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(400f, 50f));
            Text clockText = Label(clock, font, 40, Color.white);
            clockText.text = "0:00.0";

            RectTransform splitRect = Rect(root, "Split", new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(900f, 36f));
            var splitGroup = splitRect.gameObject.AddComponent<CanvasGroup>();
            splitGroup.interactable = false;
            splitGroup.blocksRaycasts = false;
            Text splitText = Label(Rect(splitRect, "Text", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 36f)), font, 26, TitleColor);

            var timer = clock.gameObject.AddComponent<RunTimer>();
            EditorUtil.Set(timer, so =>
            {
                so.FindProperty("_player").objectReferenceValue = ctx.Player;
                so.FindProperty("_arena").objectReferenceValue = ctx.Arena;
                so.FindProperty("_combo").objectReferenceValue = Object.FindAnyObjectByType<ComboCounter>(FindObjectsInactive.Include);
                so.FindProperty("_clockText").objectReferenceValue = clockText;
                so.FindProperty("_splitText").objectReferenceValue = splitText;
                so.FindProperty("_splitGroup").objectReferenceValue = splitGroup;
            });
            return timer;
        }

        private static void BuildTitle(RectTransform root, Font font, Sprite white, Behaviour[] disable, Canvas hud)
        {
            // The component sits on a parent that stays active; only the card itself is switched off once it fades.
            RectTransform holder = Stretched(root, "Title");
            RectTransform card = Stretched(holder, "Card");
            var group = card.gameObject.AddComponent<CanvasGroup>();

            // Dark bands top and bottom keep the text readable while the diorama shows through the middle.
            Band(card, "TopShade", white, 1f, 360f);
            Band(card, "BottomShade", white, 0f, 300f);

            Text title = Label(Rect(card, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1600f, 170f)), font, 150, TitleColor);
            title.text = "FEARED";
            title.fontStyle = FontStyle.Bold;

            Text tagline = Label(Rect(card, "Tagline", new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(1600f, 50f)), font, 34, SubtitleColor);
            tagline.text = "A gothic climb where your chain is your sword";
            tagline.fontStyle = FontStyle.Italic;

            Text demo = Label(Rect(card, "Demo", new Vector2(0.5f, 1f), new Vector2(0f, -318f), new Vector2(1600f, 36f)), font, 24, AccentText);
            demo.text = "DEMO  -  IN DEVELOPMENT";

            Text prompt = Label(Rect(card, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1600f, 60f)), font, 40, Color.white);
            prompt.text = "PRESS ANY KEY";

            Text credit = Label(Rect(card, "Credit", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1600f, 36f)), font, 24, SubtitleColor);
            credit.text = Credit;

            var screen = holder.gameObject.AddComponent<TitleScreen>();
            EditorUtil.Set(screen, so =>
            {
                so.FindProperty("_group").objectReferenceValue = group;
                so.FindProperty("_prompt").objectReferenceValue = prompt;
                EditorUtil.SetArray(so.FindProperty("_disableWhileShowing"), disable);
                EditorUtil.SetArray(so.FindProperty("_hideWhileShowing"), hud);
            });
        }

        private static PauseMenu BuildPause(RectTransform root, Font font, Sprite white, Behaviour reader, Behaviour caster, Behaviour upgrades)
        {
            RectTransform menuRoot = Stretched(root, "PauseMenu");
            RectTransform panel = Stretched(menuRoot, "Panel");
            Fill(panel, white, DimColor);

            RectTransform window = Rect(panel, "Window", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 640f));
            Fill(window, white, WindowColor);

            Label(Rect(window, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 70f)), font, 56, TitleColor).text = "PAUSED";
            Button resume = TextButton(window, "RESUME", new Vector2(0f, 150f), white, font);
            Button restart = TextButton(window, "RESTART RUN", new Vector2(0f, 60f), white, font);

            Label(Rect(window, "VolumeLabel", new Vector2(0.5f, 0.5f), new Vector2(-260f, -40f), new Vector2(200f, 40f)), font, 28, Color.white).text = "VOLUME";
            Slider volume = VolumeSlider(window, new Vector2(80f, -40f), white);

            Text controls = Label(Rect(window, "Controls", new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(940f, 100f)), font, 24, SubtitleColor);
            Text demo = Label(Rect(window, "Demo", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(940f, 30f)), font, 20, AccentText);
            demo.text = "FEARED  -  DEMO, IN DEVELOPMENT";

            var menu = menuRoot.gameObject.AddComponent<PauseMenu>();
            EditorUtil.Set(menu, so =>
            {
                so.FindProperty("_toggleAction").objectReferenceValue = HeroSetup.FindAction("Pause");
                EditorUtil.SetArray(so.FindProperty("_disableWhileOpen"), reader, caster, upgrades);
                so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
                so.FindProperty("_resumeButton").objectReferenceValue = resume;
                so.FindProperty("_restartButton").objectReferenceValue = restart;
                so.FindProperty("_volumeSlider").objectReferenceValue = volume;
                so.FindProperty("_controlsText").objectReferenceValue = controls;
            });
            return menu;
        }

        private static ResultsScreen BuildResults(RectTransform root, Font font, Sprite white, Behaviour reader, Behaviour caster, Behaviour upgrades, Behaviour pause)
        {
            RectTransform cardRoot = Stretched(root, "Results");
            RectTransform panel = Stretched(cardRoot, "Panel");
            Fill(panel, white, DimColor);

            RectTransform window = Rect(panel, "Window", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 760f));
            Fill(window, white, WindowColor);

            Label(Rect(window, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1200f, 70f)), font, 54, TitleColor).text = "CATHEDRAL CLEANSED";

            // Left: the grade and the headline numbers. Right: the splits.
            Text grade = Label(Rect(window, "Grade", new Vector2(0.5f, 0.5f), new Vector2(-420f, 90f), new Vector2(300f, 260f)), font, 230, Color.white);
            grade.fontStyle = FontStyle.Bold;
            Text time = Label(Rect(window, "Time", new Vector2(0.5f, 0.5f), new Vector2(-140f, 150f), new Vector2(360f, 80f)), font, 64, Color.white);
            Text stats = Label(Rect(window, "Stats", new Vector2(0.5f, 0.5f), new Vector2(-140f, 30f), new Vector2(360f, 130f)), font, 26, SubtitleColor);
            Text best = Label(Rect(window, "Best", new Vector2(0.5f, 0.5f), new Vector2(-140f, -70f), new Vector2(360f, 40f)), font, 28, AccentText);

            Label(Rect(window, "SplitsTitle", new Vector2(0.5f, 0.5f), new Vector2(370f, 200f), new Vector2(480f, 40f)), font, 28, TitleColor).text = "SPLITS";
            Text splits = Label(Rect(window, "Splits", new Vector2(0.5f, 0.5f), new Vector2(370f, 30f), new Vector2(480f, 300f)), font, 22, Color.white);
            splits.alignment = TextAnchor.UpperCenter;
            splits.lineSpacing = 1.15f;

            Text next = Label(Rect(window, "Next", new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1200f, 40f)), font, 26, AccentText);
            next.text = "NEXT: THE BELL TOWER  -  in development";

            Button again = TextButton(window, "RUN IT AGAIN", new Vector2(-220f, -300f), white, font);
            Button keep = TextButton(window, "KEEP EXPLORING", new Vector2(220f, -300f), white, font);

            var screen = cardRoot.gameObject.AddComponent<ResultsScreen>();
            EditorUtil.Set(screen, so =>
            {
                so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
                so.FindProperty("_gradeText").objectReferenceValue = grade;
                so.FindProperty("_timeText").objectReferenceValue = time;
                so.FindProperty("_statsText").objectReferenceValue = stats;
                so.FindProperty("_splitsText").objectReferenceValue = splits;
                so.FindProperty("_bestText").objectReferenceValue = best;
                so.FindProperty("_againButton").objectReferenceValue = again;
                so.FindProperty("_continueButton").objectReferenceValue = keep;
                EditorUtil.SetArray(so.FindProperty("_disableWhileOpen"), reader, caster, upgrades, pause);
            });
            return screen;
        }

        // ============ Helpers ============

        private static RectTransform Stretched(RectTransform parent, string name)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private static Image Fill(RectTransform rect, Sprite white, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = white;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A full-width dark band along the top (<paramref name="edge"/> 1) or bottom (0) of the screen.</summary>
        private static void Band(RectTransform parent, string name, Sprite white, float edge, float height)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0.5f, edge), Vector2.zero, new Vector2(0f, height));
            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            Fill(rect, white, new Color(0f, 0f, 0f, 0.55f));
        }

        private static Button TextButton(RectTransform parent, string text, Vector2 position, Sprite white, Font font)
        {
            RectTransform rect = Rect(parent, text, new Vector2(0.5f, 0.5f), position, new Vector2(400f, 70f));
            Image image = Fill(rect, white, Color.white);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.14f, 0.12f, 0.2f, 1f);
            colors.highlightedColor = new Color(0.26f, 0.22f, 0.36f, 1f);
            colors.selectedColor = new Color(0.42f, 0.3f, 0.2f, 1f);
            colors.pressedColor = new Color(0.6f, 0.42f, 0.2f, 1f);
            button.colors = colors;
            Label(Rect(rect, "Label", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 70f)), font, 30, Color.white).text = text;
            return button;
        }

        private static Slider VolumeSlider(RectTransform parent, Vector2 position, Sprite white)
        {
            GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources { standard = white, background = white, knob = white });
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(440f, 28f);
            go.name = "Volume";

            var slider = go.GetComponent<Slider>();
            slider.transform.Find("Background").GetComponent<Image>().color = new Color(0.12f, 0.1f, 0.16f, 1f);
            slider.fillRect.GetComponent<Image>().color = AccentText;
            slider.handleRect.sizeDelta = new Vector2(28f, 0f);
            slider.value = 1f;
            return slider;
        }
    }
}
