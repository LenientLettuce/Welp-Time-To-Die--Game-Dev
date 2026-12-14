using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;

namespace WelpTimeToDie.RectanglePrototype
{
    internal sealed class ArenaHud
    {
        private static readonly Color Panel = new Color32(17, 24, 34, 245);
        private static readonly Color ButtonColor = new Color32(39, 52, 68, 255);
        private static readonly Color Text = new Color32(236, 245, 250, 255);
        private static readonly Color Cyan = new Color32(116, 228, 246, 255);
        private static readonly Color Amber = new Color32(255, 192, 117, 255);
        private static readonly Color Purple = new Color32(219, 173, 255, 255);

        public readonly RectTransform Root, Header, Footer, Advanced;
        public readonly GameObject Movement, Block, Result;
        public readonly TMP_Text MovementTitle, MovementReadout, BlockTitle, BlockReadout, ResultTitle, ResultDetails, MapInfo, FrameCount, Feedback;
        public readonly TMP_InputField Seed;
        public readonly Slider BlockDuration, PushStrength;
        public readonly MovementAimDial Dial;
        public readonly Button AimLeft, AimRight, Go, Reset, Rematch, Recommendation, Preview, Generate, Randomize, Recenter, Pause, StepFrame;
        public readonly Button Barbarian, Wizard;
        public readonly Dictionary<CombatMove, Button> Moves = new Dictionary<CombatMove, Button>();

        private readonly TMP_FontAsset font;
        private readonly RectTransform enemyList;
        private readonly List<FighterCard> enemyCards = new List<FighterCard>();
        private readonly FighterCard playerCard;
        private readonly RectTransform targetLayer;
        private readonly List<SpellTargetMarker> targetMarkers = new List<SpellTargetMarker>();

        public ArenaHud(Transform parent, Font source, bool persist)
        {
            font = TMP_FontAsset.CreateFontAsset(source, 32, 2, GlyphRenderMode.SDFAA, 512, 512);
            font.hideFlags = HideFlags.DontSave;
            Root = Rect("Combat HUD", null);
            if (persist) UnityEngine.Object.DontDestroyOnLoad(Root.gameObject);
            else UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(Root.gameObject, parent.gameObject.scene);
            var canvas = Root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = Root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            Root.gameObject.AddComponent<GraphicRaycaster>();
            targetLayer = Fill("Spell targets", Root);

            Header = PanelAt("Top HUD", Root, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, -83), new Vector2(-16, -12));
            var top = RowAt(Header, "Fighters", new Vector2(10, 7), new Vector2(-10, -7), 10);
            playerCard = new FighterCard(this, top, "Player", Cyan, false);
            Layout(playerCard.Root).preferredWidth = 140;
            enemyList = Rect("Enemies", top);
            Layout(enemyList).flexibleWidth = 1;
            ConfigureRow(enemyList, 7);
            Reset = MakeButton(top, "Reset", width: 68);

            Footer = PanelAt("Bottom HUD", Root, new Vector2(0.045f, 0), new Vector2(0.955f, 0),
                new Vector2(16, 12), new Vector2(-16, 144));
            BuildMoves(Strip(Footer, "Attacks", 93, 31), CombatMove.Punch, CombatMove.Uppercut, CombatMove.Kick,
                CombatMove.DashKick, CombatMove.Sweep, CombatMove.Heavy,
                CombatMove.Special, CombatMove.MagicHit, CombatMove.Charm, CombatMove.FlyUp);
            BuildMoves(Strip(Footer, "Movement and defense", 59, 31), CombatMove.Move, CombatMove.Dash, CombatMove.Jump,
                CombatMove.Backstep, CombatMove.Block, CombatMove.Wait);
            var actions = Strip(Footer, "Actions", 25, 29);
            AimLeft = MakeButton(actions, "< Left", width: 70);
            AimRight = MakeButton(actions, "Right >", width: 70);
            Preview = MakeButton(actions, "[x] Preview", width: 126);
            Feedback = MakeText(Rect("Action status", actions), "", 14, TextAlignmentOptions.Center);
            Layout(Feedback.rectTransform).flexibleWidth = 1;
            Go = MakeButton(actions, "Execute move >", Cyan, 155);
            var options = Strip(Footer, "Options", 2, 20);
            var mapButton = MakeButton(options, "Map & advanced controls", width: 235);
            Barbarian = MakeButton(options, "Play Barbarian", width: 145);
            Wizard = MakeButton(options, "Play Wizard", width: 130);
            Advanced = PanelAt("Advanced controls", Root, new Vector2(0.045f, 0), new Vector2(0.955f, 0),
                new Vector2(16, 151), new Vector2(-16, 277));
            MapInfo = MakeText(At("Map information", Advanced, Vector2.zero, Vector2.right,
                new Vector2(12, 89), new Vector2(-12, 117)), "", 15, TextAlignmentOptions.MidlineLeft);
            MakeText(At("Camera controls", Advanced, Vector2.zero, Vector2.right,
                new Vector2(12, 68), new Vector2(-12, 87)), "Right mouse: browse  /  Scroll: zoom  /  Click world: aim", 14,
                TextAlignmentOptions.MidlineLeft);
            var map = Strip(Advanced, "Map controls", 37, 28);
            Seed = MakeSeedInput(map);
            Generate = MakeButton(map, "Generate from seed", width: 156);
            Randomize = MakeButton(map, "Randomize", width: 95);
            Recenter = MakeButton(map, "Recenter on player", width: 161);
            var frames = Strip(Advanced, "Playback controls", 5, 28);
            Pause = MakeButton(frames, "Pause", width: 145);
            StepFrame = MakeButton(frames, "Next frame", width: 113);
            FrameCount = MakeText(Rect("Combat frame", frames), "", 14, TextAlignmentOptions.MidlineLeft);
            Layout(FrameCount.rectTransform).flexibleWidth = 1;
            Advanced.gameObject.SetActive(false);
            mapButton.onClick.AddListener(() => Advanced.gameObject.SetActive(!Advanced.gameObject.activeSelf));

            var movement = PanelAt("Movement aim", Root, Vector2.up, Vector2.up,
                new Vector2(16, -263), new Vector2(164, -91));
            Movement = movement.gameObject;
            MovementTitle = MakeText(At("Move", movement, Vector2.up, Vector2.one,
                new Vector2(4, -24), new Vector2(-4, -4)), "", 16);
            var dialRect = At("Direction and power", movement, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(-60, 25), new Vector2(60, 145));
            Dial = dialRect.gameObject.AddComponent<MovementAimDial>();
            MovementReadout = MakeText(At("Power", movement, Vector2.zero, Vector2.right,
                new Vector2(4, 4), new Vector2(-4, 24)), "", 14);
            Movement.SetActive(false);

            var block = PanelAt("Block settings", Root, Vector2.one, Vector2.one,
                new Vector2(-255, -211), new Vector2(-16, -91));
            Block = block.gameObject;
            BlockTitle = MakeText(At("Block settings title", block, Vector2.up, Vector2.one,
                new Vector2(8, -26), new Vector2(-8, -5)), "", 15);
            BlockTitle.color = Cyan;
            BlockDuration = MakeSlider(block);
            PushStrength = MakeSlider(block);
            PushStrength.minValue = 10;
            PushStrength.maxValue = 100;
            BlockReadout = MakeText(At("Block frames", block, Vector2.zero, Vector2.right,
                new Vector2(8, 35), new Vector2(-8, 58)), "", 14);
            Recommendation = MakeButton(Strip(block, "Recommended duration", 6, 27), "");
            Block.SetActive(false);

            var overlay = At("Encounter result", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Result = overlay.gameObject;
            Image(overlay, new Color32(8, 13, 20, 199));
            Vector2 middle = Vector2.one * 0.5f;
            var result = PanelAt("Result card", overlay, middle, middle, new Vector2(-214, -94), new Vector2(214, 94));
            ResultTitle = MakeText(At("Outcome", result, Vector2.up, Vector2.one,
                new Vector2(10, -70), new Vector2(-10, -15)), "", 44);
            ResultDetails = MakeText(At("Outcome details", result, Vector2.up, Vector2.one,
                new Vector2(14, -116), new Vector2(-14, -70)), "", 16);
            Rematch = MakeButton(Strip(result, "Rematch", 18, 34), "Fight again >", Cyan);
            Result.SetActive(false);
        }

        public void ShowFighters(IReadOnlyList<RectangleFighter> fighters, Func<RectangleFighter, string> enemyIntent)
        {
            playerCard.Show(fighters[0], "");
            int count = fighters.Count - 1;
            while (enemyCards.Count < count)
            {
                Color color = enemyCards.Count == 1 ? Purple : Amber;
                var card = new FighterCard(this, enemyList, "Enemy", color, true);
                Layout(card.Root).flexibleWidth = 1;
                enemyCards.Add(card);
            }
            for (int i = 0; i < enemyCards.Count; i++)
            {
                var card = enemyCards[i];
                card.Root.gameObject.SetActive(i < count);
                if (i < count) card.Show(fighters[i + 1], enemyIntent(fighters[i + 1]));
            }
        }

        public bool Contains(Vector2 screen) =>
            Hit(Header, screen) || Hit(Footer, screen) || Hit(Advanced, screen) ||
            Hit((RectTransform)Movement.transform, screen) || Hit((RectTransform)Block.transform, screen) || Result.activeSelf;

        public void ShowSpellTargets(RectangleCombat world, RectangleStage stage, bool choosingTargets, bool showCount,
            IReadOnlyDictionary<int, int> selected)
        {
            targetLayer.gameObject.SetActive(choosingTargets);
            if (!choosingTargets) return;
            Camera camera = stage.ArenaCamera;
            int count = world.Fighters.Count - 1;
            while (targetMarkers.Count < count) targetMarkers.Add(new SpellTargetMarker(this));
            for (int i = 0; i < targetMarkers.Count; i++)
            {
                var marker = targetMarkers[i];
                bool visible = i < count && world.CanTargetSpell(0, i + 1);
                marker.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                var fighter = world.Fighters[i + 1];
                float halfWidth = fighter.HalfWidth + (fighter.IsGolem ? 0.25f : 0.14f);
                Vector3 bottom = camera.WorldToScreenPoint(new Vector3(fighter.X - halfWidth, fighter.Y - 0.1f));
                Vector3 top = camera.WorldToScreenPoint(new Vector3(fighter.X + halfWidth, stage.SpellTargetTop(i + 1, fighter) + 0.14f));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(targetLayer, bottom, null, out var min);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(targetLayer, top, null, out var max);
                marker.Root.anchoredPosition = (min + max) / 2;
                marker.Root.sizeDelta = max - min;
                selected.TryGetValue(i + 1, out int assigned);
                marker.Show(assigned, showCount);
            }
        }

        public int SpellTargetAt(Vector2 screen)
        {
            if (!targetLayer.gameObject.activeInHierarchy) return -1;
            for (int i = targetMarkers.Count - 1; i >= 0; i--)
                if (Hit(targetMarkers[i].Root, screen)) return i + 1;
            return -1;
        }

        private static bool Hit(RectTransform rect, Vector2 screen) =>
            rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, screen);

        public void Dispose()
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
                Release(Root.gameObject);
            }
            foreach (var texture in font.atlasTextures) Release(texture);
            Release(font.material);
            Release(font);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        public static void Label(Button button, string value) => button.GetComponentInChildren<TMP_Text>().text = value;
        public static void Selected(Button button, bool active) =>
            button.image.color = active ? new Color32(25, 95, 111, 255) : ButtonColor;

        private void BuildMoves(RectTransform row, params CombatMove[] moves)
        {
            foreach (var move in moves) Moves.Add(move, MakeButton(row, move.ToString()));
        }

        private RectTransform Strip(RectTransform parent, string name, float bottom, float height)
        {
            var row = At(name, parent, Vector2.zero, Vector2.right,
                new Vector2(10, bottom), new Vector2(-10, bottom + height));
            ConfigureRow(row, 6);
            return row;
        }

        private static RectTransform RowAt(RectTransform parent, string name, Vector2 min, Vector2 max, float spacing)
        {
            var row = At(name, parent, Vector2.zero, Vector2.one, min, max);
            ConfigureRow(row, spacing);
            return row;
        }

        private static void ConfigureRow(RectTransform row, float spacing)
        {
            var group = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
        }

        private static LayoutElement Layout(RectTransform rect) => rect.gameObject.AddComponent<LayoutElement>();

        private static RectTransform Rect(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform At(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 min, Vector2 max)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = min;
            rect.offsetMax = max;
            return rect;
        }

        private static RectTransform Fill(string name, RectTransform parent, float inset = 0) =>
            At(name, parent, Vector2.zero, Vector2.one, Vector2.one * inset, Vector2.one * -inset);

        private static RectTransform PanelAt(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 min, Vector2 max)
        {
            var rect = At(name, parent, anchorMin, anchorMax, min, max);
            Image(rect, Panel);
            return rect;
        }

        private static Image Image(RectTransform rect, Color color, bool raycast = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private TMP_Text MakeText(RectTransform rect, string value, float size, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = Text;
            label.text = value;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private Button MakeButton(RectTransform parent, string title, Color? accent = null, float width = 0)
        {
            var rect = Rect(title, parent);
            var layout = Layout(rect);
            layout.minWidth = 0;
            if (width > 0) layout.preferredWidth = width;
            else layout.flexibleWidth = 1;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Image(rect, accent ?? ButtonColor);
            var colors = button.colors;
            colors.disabledColor = new Color32(124, 140, 157, 220);
            colors.highlightedColor = new Color32(218, 243, 255, 255);
            colors.pressedColor = new Color32(150, 195, 217, 255);
            button.colors = colors;
            var label = MakeText(Fill("Label", rect, 2), title, 15);
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 15;
            if (accent.HasValue) label.color = Panel;
            return button;
        }

        private TMP_InputField MakeSeedInput(RectTransform parent)
        {
            var rect = Rect("Seed", parent);
            Layout(rect).flexibleWidth = 1;
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = Image(rect, ButtonColor);
            var viewport = Fill("Seed viewport", rect, 3);
            viewport.gameObject.AddComponent<RectMask2D>();
            input.textViewport = viewport;
            input.textComponent = MakeText(Fill("Seed text", viewport), "", 14, TextAlignmentOptions.MidlineLeft);
            input.placeholder = MakeText(Fill("Seed placeholder", viewport), "Seed", 14, TextAlignmentOptions.MidlineLeft);
            return input;
        }

        private static Slider MakeSlider(RectTransform parent)
        {
            var rect = At("Duration slider", parent, Vector2.zero, Vector2.right, new Vector2(14, 63), new Vector2(-14, 89));
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = 1;
            slider.maxValue = RectangleCombat.MaxBlockFrames;
            slider.wholeNumbers = true;
            var track = At("Track", rect, new Vector2(0, 0.5f), new Vector2(1, 0.5f),
                new Vector2(0, -3), new Vector2(0, 3));
            Image(track, ButtonColor);
            var area = Fill("Handle area", rect, 6);
            var handle = At("Handle", area, Vector2.one * 0.5f, Vector2.one * 0.5f,
                new Vector2(-6, -8), new Vector2(6, 8));
            slider.targetGraphic = Image(handle, Cyan);
            slider.handleRect = handle;
            return slider;
        }

        private sealed class FighterCard
        {
            public readonly RectTransform Root;
            private readonly TMP_Text name, health, intent;
            private readonly RectTransform fill;

            public FighterCard(ArenaHud hud, Transform parent, string title, Color color, bool showIntent)
            {
                Root = Rect(title, parent);
                Image(Root, new Color32(29, 42, 56, 255), false);
                name = hud.MakeText(At("Name", Root, new Vector2(0, 1), Vector2.one,
                    new Vector2(4, -22), new Vector2(-4, -2)), title, 15);
                name.color = color;
                name.enableAutoSizing = true;
                name.fontSizeMin = 10;
                name.fontSizeMax = 15;
                health = hud.MakeText(At("HP", Root, Vector2.zero, Vector2.right,
                    new Vector2(3, showIntent ? 23 : 11), new Vector2(-3, showIntent ? 42 : 32)), "", 13);
                health.enableAutoSizing = true;
                health.fontSizeMin = 10;
                health.fontSizeMax = 13;
                var track = At("Health track", Root, Vector2.zero, Vector2.right,
                    new Vector2(6, showIntent ? 18 : 6), new Vector2(-6, showIntent ? 22 : 11));
                Image(track, new Color32(54, 68, 83, 255), false);
                fill = Fill("Health fill", track);
                Image(fill, color, false);
                if (showIntent)
                {
                    var intentRow = At("Intent strip", Root, Vector2.zero, Vector2.right,
                        new Vector2(2, 1), new Vector2(-2, 17));
                    Image(intentRow, Panel, false);
                    intent = hud.MakeText(Fill("Intent", intentRow), "", 12);
                    intent.enableAutoSizing = true;
                    intent.fontSizeMin = 9;
                    intent.fontSizeMax = 12;
                }
            }

            public void Show(RectangleFighter fighter, string status)
            {
                name.text = fighter.IsPlayer ? fighter.Class.ToString().ToUpperInvariant() : fighter.Name;
                health.text = $"{fighter.Health:0.##}/{fighter.MaxHealth} HP";
                fill.anchorMax = new Vector2(Mathf.Clamp01(fighter.Health / Mathf.Max(1, fighter.MaxHealth)), 1);
                if (intent != null) intent.text = status;
            }
        }

        private sealed class SpellTargetMarker
        {
            public readonly RectTransform Root;
            private readonly UnityEngine.UI.Image[] edges;
            private readonly TMP_Text count;

            public SpellTargetMarker(ArenaHud hud)
            {
                Root = Rect("Target", hud.targetLayer);
                Root.anchorMin = Root.anchorMax = Vector2.one * 0.5f;
                edges = new[]
                {
                    Image(At("Top", Root, Vector2.up, Vector2.one, new Vector2(0, -2), Vector2.zero), Color.white, false),
                    Image(At("Bottom", Root, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 2)), Color.white, false),
                    Image(At("Left", Root, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(2, 0)), Color.white, false),
                    Image(At("Right", Root, Vector2.right, Vector2.one, new Vector2(-2, 0), Vector2.zero), Color.white, false)
                };
                var panel = At("Missiles assigned", Root, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(-10, 2), new Vector2(10, 23));
                Image(panel, Panel, false);
                count = hud.MakeText(Fill("Count", panel), "", 15);
            }

            public void Show(int assigned, bool showCount)
            {
                Color color = assigned > 0 ? new Color32(255, 70, 86, 255) : Color.white;
                foreach (var edge in edges) edge.color = color;
                count.transform.parent.gameObject.SetActive(assigned > 0 && showCount);
                count.text = assigned.ToString();
            }
        }
    }
}
