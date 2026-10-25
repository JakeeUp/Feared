using System.Collections.Generic;
using System.Text;
using Brawler.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Brawler.Level
{
    /// <summary>
    /// The battle's screen layer, built in code on first use: the turn-order bar with portraits, whose turn it is, the
    /// command list, the action icons, health readouts, the closing timing ring, the telegraph cue over an attacker
    /// (a sword or a skull), grade pop-ups (PERFECT, PARRY) and a centre banner.
    /// Driven by <see cref="BattleDirector"/>; owns no rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHud : MonoBehaviour
    {
        // ============ Serialized Fields ============

        [Tooltip("Camera used to put the ring, cue and pop-ups over characters. Defaults to Camera.main.")]
        [SerializeField] private Camera _camera;

        [Tooltip("How much bigger the timing ring starts than its target ring.")]
        [SerializeField, Min(1f)] private float _ringStartScale = 3.2f;

        [Header("Icons")]
        [Tooltip("Cue over an attacker whose blow can be parried or dodged.")]
        [SerializeField] private Sprite _swordIcon;

        [Tooltip("Cue over an attacker whose blow can only be dodged.")]
        [SerializeField] private Sprite _skullIcon;

        [Header("Turn order")]
        [Tooltip("Portraits shown in the turn-order bar, current turn first.")]
        [SerializeField, Range(2, 8)] private int _turnSlots = 6;

        [Tooltip("How far a character's sprite is zoomed in its portrait (sprites carry empty space around the figure).")]
        [SerializeField, Min(1f)] private float _portraitZoom = 1.8f;

        [Tooltip("Shifts the zoomed sprite down in its portrait, as a fraction of the slot, to centre the figure.")]
        [SerializeField] private float _portraitDrop = 0.25f;

        // ============ Constants ============

        private const int RingTexture = 128;
        private const float SlotSize = 76f;
        private const float SlotGap = 12f;
        private const float PopSeconds = 0.7f;
        private static readonly Color Gold = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);

        // ============ State ============

        private Canvas _canvas;
        private Font _font;
        private Sprite _ring;
        private Text _commands;
        private Text _status;
        private Text _hint;
        private Text _banner;
        private Text _cue;
        private Image _cueIcon;
        private Text _turnLabel;
        private RectTransform _turnBar;
        private readonly List<(Image Back, Image Portrait, Text Name)> _slots = new List<(Image, Image, Text)>();
        private RectTransform _iconRow;
        private readonly List<Image> _icons = new List<Image>();
        private RectTransform _ringTarget;
        private RectTransform _ringClosing;
        private Image _ringClosingImage;
        private readonly List<(Text Text, float Born, Vector3 World)> _pops = new List<(Text, float, Vector3)>();
        private float _bannerUntil;
        private readonly StringBuilder _text = new StringBuilder(256);

        // ============ Lifecycle ============

        private void LateUpdate()
        {
            if (_canvas == null)
            {
                return;
            }

            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                (Text text, float born, Vector3 world) = _pops[i];
                float age = Time.unscaledTime - born;
                if (age >= PopSeconds)
                {
                    Destroy(text.gameObject);
                    _pops.RemoveAt(i);
                    continue;
                }

                Place(text.rectTransform, world + Vector3.up * (0.6f * age));
                Color c = text.color;
                c.a = 1f - age / PopSeconds;
                text.color = c;
            }

            if (_banner.enabled && Time.unscaledTime > _bannerUntil)
            {
                _banner.enabled = false;
            }
        }

        // ============ API ============

        /// <summary>Shows or hides the whole layer.</summary>
        public void Show(bool visible)
        {
            Build();
            _canvas.gameObject.SetActive(visible);
            if (!visible)
            {
                HideRing();
                HideCue();
                SetCommands(null, 0);
            }
        }

        /// <summary>The command list with <paramref name="selected"/> marked; null hides it.</summary>
        public void SetCommands(string[] items, int selected)
        {
            Build();
            if (items == null)
            {
                _commands.text = string.Empty;
                return;
            }

            _text.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                _text.Append(i == selected ? "> " : "   ").Append(items[i]).Append('\n');
            }

            _commands.text = _text.ToString();
        }

        /// <summary>The turn icons: full ones solid, blinking ones pulsing.</summary>
        public void SetIcons(int full, int blinking)
        {
            Build();
            int count = full + blinking;
            while (_icons.Count < count)
            {
                var icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                icon.rectTransform.SetParent(_iconRow, false);
                icon.rectTransform.sizeDelta = new Vector2(26f, 26f);
                icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                icon.raycastTarget = false;
                _icons.Add(icon);
            }

            float pulse = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f));
            for (int i = 0; i < _icons.Count; i++)
            {
                Image icon = _icons[i];
                icon.enabled = i < count;
                icon.rectTransform.anchoredPosition = new Vector2(i * 38f, 0f);
                icon.color = i < full ? Gold : new Color(Gold.r, Gold.g, Gold.b, pulse);
            }
        }

        /// <summary>Health readouts: the hero and each enemy, with the current target marked.</summary>
        public void SetStatus(BattleSession session, IReadOnlyList<string> names, int target)
        {
            Build();
            _text.Clear();
            Combatant hero = session.Hero;
            _text.Append("HERO  ").Append(hero.Hp).Append('/').Append(hero.MaxHp).Append("\n\n");
            for (int i = 0; i < session.Enemies.Count; i++)
            {
                Combatant enemy = session.Enemies[i];
                _text.Append(i == target && !enemy.IsDead ? "> " : "   ")
                     .Append(i < names.Count ? names[i] : "FOE").Append("  ");
                if (enemy.IsDead)
                {
                    _text.Append("DOWN");
                }
                else
                {
                    _text.Append(enemy.Hp).Append('/').Append(enemy.MaxHp);
                }

                _text.Append('\n');
            }

            _status.text = _text.ToString();
        }

        /// <summary>The bottom help line.</summary>
        public void SetHint(string hint)
        {
            Build();
            _hint.text = hint ?? string.Empty;
        }

        /// <summary>
        /// The timing ring over <paramref name="world"/>: a fixed target ring, and a ring closing on it as
        /// <paramref name="closing"/> goes from 1 (just shown) to 0 (the beat). Past the beat it keeps shrinking inside.
        /// </summary>
        public void ShowRing(Vector3 world, float closing, Color color)
        {
            Build();
            _ringTarget.gameObject.SetActive(true);
            _ringClosing.gameObject.SetActive(true);
            Place(_ringTarget, world);
            Place(_ringClosing, world);
            float scale = Mathf.Max(0.2f, 1f + (_ringStartScale - 1f) * closing);
            _ringClosing.localScale = Vector3.one * scale;
            _ringClosingImage.color = color;
        }

        /// <summary>Hides the timing ring.</summary>
        public void HideRing()
        {
            Build();
            _ringTarget.gameObject.SetActive(false);
            _ringClosing.gameObject.SetActive(false);
        }

        /// <summary>The telegraph over an attacker: a sword (parry or dodge) or a skull (dodge only), and a word.</summary>
        public void ShowCue(Vector3 world, bool skull, string text, Color color)
        {
            Build();
            _cue.enabled = true;
            _cue.text = text;
            _cue.color = color;
            Place(_cue.rectTransform, world);
            Sprite icon = skull ? _skullIcon : _swordIcon;
            _cueIcon.enabled = icon != null;
            if (icon != null)
            {
                _cueIcon.sprite = icon;
                _cueIcon.color = color;
                float bob = 6f * Mathf.Sin(Time.unscaledTime * 9f);
                _cueIcon.rectTransform.anchoredPosition = _cue.rectTransform.anchoredPosition + new Vector2(0f, 62f + bob);
            }
        }

        /// <summary>Hides the telegraph.</summary>
        public void HideCue()
        {
            Build();
            _cue.enabled = false;
            _cueIcon.enabled = false;
        }

        /// <summary>
        /// The turn-order bar: portraits in the order they act, the one acting now first and highlighted, and the
        /// headline for whose turn it is.
        /// </summary>
        public void SetTurnOrder(IReadOnlyList<Sprite> portraits, IReadOnlyList<string> names, IReadOnlyList<bool> heroes, string headline)
        {
            Build();
            _turnLabel.text = headline ?? string.Empty;
            int count = Mathf.Min(_turnSlots, portraits.Count);
            while (_slots.Count < count)
            {
                _slots.Add(CreateSlot());
            }

            float x = 0f;
            for (int i = 0; i < _slots.Count; i++)
            {
                (Image back, Image portrait, Text label) = _slots[i];
                bool shown = i < count;
                back.gameObject.SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                bool current = i == 0;
                float size = current ? SlotSize * 1.25f : SlotSize;
                back.rectTransform.sizeDelta = new Vector2(size, size);
                back.rectTransform.anchoredPosition = new Vector2(x + size * 0.5f, 0f);
                x += size + SlotGap;
                back.color = heroes[i] ? new Color(0.16f, 0.2f, 0.32f, 0.92f) : new Color(0.32f, 0.1f, 0.1f, 0.92f);
                back.GetComponent<Outline>().effectColor = current ? Gold : new Color(0f, 0f, 0f, 0.6f);
                back.GetComponent<Outline>().effectDistance = current ? new Vector2(4f, -4f) : new Vector2(2f, -2f);

                portrait.sprite = portraits[i];
                portrait.enabled = portraits[i] != null;
                portrait.rectTransform.sizeDelta = new Vector2(size, size) * _portraitZoom;
                portrait.rectTransform.anchoredPosition = new Vector2(0f, -size * _portraitDrop);
                label.text = names[i];
                label.color = current ? Gold : Color.white;
            }

            _turnBar.anchoredPosition = new Vector2(-x * 0.5f, _turnBar.anchoredPosition.y);
        }

        /// <summary>A short-lived word that floats up from <paramref name="world"/>.</summary>
        public void Pop(Vector3 world, string text, Color color)
        {
            Build();
            Text pop = CreateText("Pop", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 60f));
            pop.text = text;
            pop.color = color;
            _pops.Add((pop, Time.unscaledTime, world));
            Place(pop.rectTransform, world);
        }

        /// <summary>A big centre word for <paramref name="seconds"/> (real time).</summary>
        public void Banner(string text, float seconds)
        {
            Build();
            _banner.enabled = true;
            _banner.text = text;
            _bannerUntil = Time.unscaledTime + seconds;
        }

        // ============ Helpers ============

        private void Build()
        {
            if (_canvas != null)
            {
                return;
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _ring = CreateRingSprite();

            var canvasGo = new GameObject("BattleHUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _commands = CreateText("Commands", 34, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(80f, 150f), new Vector2(500f, 220f));
            _status = CreateText("Status", 28, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-60f, -150f), new Vector2(600f, 300f));
            _hint = CreateText("Hint", 24, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1600f, 40f));
            _hint.color = Dim;
            _banner = CreateText("Banner", 84, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1600f, 140f));
            _banner.color = Gold;
            _banner.enabled = false;
            _cue = CreateText("Cue", 38, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 60f));
            _cue.enabled = false;
            _cueIcon = new GameObject("CueIcon", typeof(RectTransform)).AddComponent<Image>();
            _cueIcon.rectTransform.SetParent(_canvas.transform, false);
            _cueIcon.rectTransform.sizeDelta = new Vector2(72f, 72f);
            _cueIcon.preserveAspect = true;
            _cueIcon.raycastTarget = false;
            _cueIcon.enabled = false;

            _turnLabel = CreateText("TurnLabel", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(900f, 56f));
            _turnLabel.color = Gold;
            _turnBar = new GameObject("TurnOrder", typeof(RectTransform)).GetComponent<RectTransform>();
            _turnBar.SetParent(_canvas.transform, false);
            _turnBar.anchorMin = _turnBar.anchorMax = new Vector2(0.5f, 1f);
            _turnBar.pivot = new Vector2(0f, 0.5f);
            _turnBar.anchoredPosition = new Vector2(0f, -275f);

            _iconRow = new GameObject("Icons", typeof(RectTransform)).GetComponent<RectTransform>();
            _iconRow.SetParent(_canvas.transform, false);
            _iconRow.anchorMin = _iconRow.anchorMax = _iconRow.pivot = new Vector2(0f, 0f);
            _iconRow.anchoredPosition = new Vector2(100f, 390f);

            _ringTarget = CreateRing("RingTarget", Dim).rectTransform;
            _ringClosingImage = CreateRing("RingClosing", Color.white);
            _ringClosing = _ringClosingImage.rectTransform;
            HideRing();
        }

        /// <summary>One portrait slot: a tinted backing that clips a zoomed character sprite, and a name under it.</summary>
        private (Image, Image, Text) CreateSlot()
        {
            var back = new GameObject("Slot", typeof(RectTransform)).AddComponent<Image>();
            back.rectTransform.SetParent(_turnBar, false);
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            back.raycastTarget = false;
            back.gameObject.AddComponent<Outline>();

            // The portrait is clipped by a window inside the backing, so the name below the slot isn't.
            var window = new GameObject("Window", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            window.SetParent(back.rectTransform, false);
            window.anchorMin = Vector2.zero;
            window.anchorMax = Vector2.one;
            window.offsetMin = window.offsetMax = Vector2.zero;
            var portrait = new GameObject("Portrait", typeof(RectTransform)).AddComponent<Image>();
            portrait.rectTransform.SetParent(window, false);
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;

            var labelGo = new GameObject("Name", typeof(RectTransform));
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(back.rectTransform, false);
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = new Vector2(0f, -4f);
            labelRect.sizeDelta = new Vector2(160f, 30f);
            var label = labelGo.AddComponent<Text>();
            label.font = _font;
            label.fontSize = 20;
            label.alignment = TextAnchor.UpperCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            labelGo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return (back, portrait, label);
        }

        private Text CreateText(string name, int size, TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(_canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private Image CreateRing(string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(_canvas.transform, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.sizeDelta = new Vector2(110f, 110f);
            image.sprite = _ring;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Puts a screen element over a world point (anchored at the canvas centre).</summary>
        private void Place(RectTransform rect, Vector3 world)
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(world);
            var canvasRect = (RectTransform)_canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
            rect.anchoredPosition = local;
            rect.gameObject.SetActive(screen.z > 0f && rect.gameObject.activeSelf);
        }

        /// <summary>A soft-edged white ring, drawn once.</summary>
        private static Sprite CreateRingSprite()
        {
            var texture = new Texture2D(RingTexture, RingTexture, TextureFormat.RGBA32, false) { name = "BattleRing" };
            float half = RingTexture * 0.5f;
            float outer = half - 2f;
            float inner = outer - 7f;
            var pixels = new Color32[RingTexture * RingTexture];
            for (int y = 0; y < RingTexture; y++)
            {
                for (int x = 0; x < RingTexture; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    pixels[y * RingTexture + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, RingTexture, RingTexture), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
