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
        private readonly FighterCard playerCard, partnerCard;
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
            // Reserve the rightmost slot for the scene-owned Level Select button above modal overlays.
            const float menuSlot = 120 + 10;
            var top = RowAt(Header, "Fighters", new Vector2(10, 7), new Vector2(-10 - menuSlot, -7), 10);
            playerCard = new FighterCard(this, top, "Player 1", Cyan, true);
            partnerCard = new FighterCard(this, top, "Player 2", Purple, true);
            Layout(partnerCard.Root).preferredWidth = 140;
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

        public void ShowFighters(RectangleCombat world, Func<RectangleFighter, string> enemyIntent)
        {
            bool duo = world.PartnerIndex >= 0;
            partnerCard.Root.gameObject.SetActive(duo);
            playerCard.Show(world.Fighters[0], duo ? TurnStatus(0) : "");
            if (duo) partnerCard.Show(world.Fighters[world.PartnerIndex], TurnStatus(world.PartnerIndex));

            string TurnStatus(int index) => !world.Fighters[index].IsAlive ? "Defeated"
                : world.Finished ? "" : index == world.ActiveIndex ? "Your turn" : "Waiting";

            int count = 0;
            foreach (var fighter in world.Fighters)
            {
                if (fighter.IsPlayer) continue;
                if (count == enemyCards.Count)
                {
                    var card = new FighterCard(this, enemyList, "Enemy", Amber, true);
                    Layout(card.Root).preferredWidth = 154;
                    enemyCards.Add(card);
                }
                enemyCards[count].Root.gameObject.SetActive(true);
                enemyCards[count++].Show(fighter, enemyIntent(fighter));
            }
            for (int i = count; i < enemyCards.Count; i++) enemyCards[i].Root.gameObject.SetActive(false);
        }

        private RectTransform guide;
        public bool Guiding => guide != null;

        public void CloseGuide()
        {
            if (guide != null)
            {
                guide.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(guide.gameObject);
            }
            guide = null;
        }

        public void BeginGuide(bool wizard, Action<CombatMove> select, bool classOnly = false)
        {
            CloseGuide();
            guide = Fill("Controls guide", Root);
            Image(guide, new Color(0, 0, 0, 0.32f));
            var focus = Rect("Highlight", guide);
            Image(focus, new Color(0.2f, 0.9f, 1, 0.28f));
            var card = Rect("Tip", guide);
            card.sizeDelta = new Vector2(360, 158);
            Image(card, Panel);
            var message = MakeText(At("Instructions", card, Vector2.zero, Vector2.one,
                new Vector2(14, 46), new Vector2(-14, -8)), "", 17);
            message.textWrappingMode = TextWrappingModes.Normal;
            var next = MakeButton(card, "Next", Cyan);
            var rect = (RectTransform)next.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(128, 30);
            rect.anchoredPosition = new Vector2(0, 23);
            var example = wizard ? CombatMove.FlyUp : CombatMove.Heavy;
            var opening = wizard ? CombatMove.MagicHit : CombatMove.Punch;
            var steps = new List<(Component target, string tip, CombatMove move)>();
            if (!classOnly)
            {
                steps.Add((playerCard.Root, "Defeat the golem together. P1 goes first. The blue and purple cards show health and whose turn it is.", opening));
                steps.Add((enemyCards[0].Root, "Read the golem’s next action under its health bar. A hit in 5f means you have five frames before impact.", opening));
                steps.Add((Moves[CombatMove.Move], "Choose a move to plan your turn. The number followed by f is its duration. CD means it’s still recharging.", CombatMove.Move));
                steps.Add((AimRight, "Face left or right with these buttons. P1 can also use A and D. P2 uses J and L.", CombatMove.Move));
                steps.Add((Moves[CombatMove.Jump], "Some actions open an aim wheel. You can adjust them before you commit. Try the wheel in the next step.", CombatMove.Jump));
                steps.Add((Dial, "Drag around the wheel to change direction. The angle shows where you’re aiming. Right is 0° and up is 90°.", CombatMove.Jump));
                steps.Add((Dial, "Drag toward the rim for more power or toward the center for less. Watch the percentage below the wheel.", example));
                steps.Add((MovementReadout, "Check the readout. Degrees and a percentage mean you control angle and power. A percentage alone means the direction is locked.", example));
            }
            steps.Add((Moves[example], wizard
                ? "Fly Up lifts you straight up. Adjust lift to clear an attack or reach higher ground."
                : "Heavy Strike carries you toward your target before the hit. Adjust your rush to close the gap without overshooting.", example));
            steps.Add((Moves[opening], wizard
                    ? "For targeted spells, click an enemy to assign missiles. Right-click to remove one. More missiles take longer to cast."
                    : "Check your reach before attacking. A quick punch can land before a slower attack, but only if you’re close enough.", opening));
            steps.Add((Moves[CombatMove.Block], wizard
                    ? "Arcane Push creates space around you. Adjust the strength slider to control how far enemies are pushed."
                    : "Face the attack and block through the hit. Adjust the duration slider. Longer blocks take longer to recharge.", CombatMove.Block));
            if (!classOnly)
            {
                steps.Add((Moves[CombatMove.Wait], "Wait lets time pass without attacking. Use it when an enemy is out of reach or a move is recharging.", CombatMove.Wait));
                steps.Add((Preview, "Check Preview before you commit. Melee swings and fireball blasts can hurt your teammate, too.", CombatMove.Move));
                steps.Add((Go, "Execute with this button, S for P1 or K for P2. Turns alternate. If one player falls, the survivor keeps playing.", opening));
            }
            int step = 0;
            void ShowTip()
            {
                select(steps[step].move);
                guide.SetAsLastSibling();
                // Keep the live wheel and sliders usable above the input blocker.
                if (Movement.activeSelf) Movement.transform.SetAsLastSibling();
                if (Block.activeSelf) Block.transform.SetAsLastSibling();
                Canvas.ForceUpdateCanvases();
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(guide, steps[step].target.transform);
                focus.sizeDelta = (Vector2)bounds.size + Vector2.one * 6;
                focus.localPosition = bounds.center;
                float x = Mathf.Clamp(bounds.center.x, guide.rect.xMin + 188, guide.rect.xMax - 188);
                float y = bounds.max.y + 91;
                if (steps[step].target == Dial || steps[step].target == MovementReadout)
                {
                    x = guide.rect.xMin + 356;
                    y = bounds.center.y;
                }
                else if (y + 79 > guide.rect.yMax) y = bounds.min.y - 91;
                card.localPosition = new Vector3(x, Mathf.Clamp(y, guide.rect.yMin + 83, guide.rect.yMax - 83));
                string prefix = classOnly ? (wizard ? "P2 Wizard  " : "P2 Barbarian  ") : "";
                message.text = $"{prefix}{step + 1} / {steps.Count}   {steps[step].tip}";
                Label(next, step == steps.Count - 1 ? "Start" : "Next");
                next.Select();
            }
            next.onClick.AddListener(() =>
            {
                if (++step == steps.Count)
                {
                    CloseGuide();
                    select(opening);
                }
                else ShowTip();
            });
            ShowTip();
        }

        public bool Contains(Vector2 screen) =>
            Guiding || Hit(Header, screen) || Hit(Footer, screen) || Hit(Advanced, screen) ||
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
                bool visible = i < count && world.CanTargetSpell(world.ActiveIndex, i + 1);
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
            if (font == null) return;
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
                name.text = fighter.IsPlayer ? $"{fighter.Name} {fighter.Class}".ToUpperInvariant() : fighter.Name;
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
