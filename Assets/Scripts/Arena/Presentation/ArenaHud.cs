using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace WelpTimeToDie.RectanglePrototype
{
    internal sealed class ArenaHud
    {
        private static readonly Color Panel = new Color32(22, 27, 38, 248);
        private static readonly Color ButtonColor = new Color32(43, 51, 67, 255);
        private static readonly Color Surface = new Color32(32, 39, 53, 255);
        private static readonly Color Track = new Color32(58, 65, 81, 255);
        private static readonly Color Text = new Color32(246, 241, 229, 255);
        private static readonly Color MutedText = new Color32(194, 195, 201, 255);
        private static readonly Color Cyan = new Color32(139, 218, 209, 255);
        private static readonly Color Amber = new Color32(233, 183, 122, 255);
        private static readonly Color Purple = new Color32(197, 175, 231, 255);

        public readonly RectTransform Root, Header, Footer, Advanced;
        public readonly GameObject Movement, Block, Result;
        public readonly TMP_Text MovementTitle, MovementReadout, BlockTitle, BlockReadout, ResultTitle, ResultDetails, MapInfo, FrameCount, Feedback, ShortcutHint;
        public readonly TMP_InputField Seed;
        public readonly Slider BlockDuration, ShieldDuration, PushStrength;
        public readonly Slider WaitDuration;
        public readonly MovementAimDial Dial;
        public readonly Button AimLeft, AimRight, Go, Reset, GamePause, Rematch, ContinueLevel, Recommendation, Preview, Generate, Randomize, Recenter, Pause, StepFrame;
        private readonly Dictionary<CombatMove, Button> moveButtons = new Dictionary<CombatMove, Button>();
        public IReadOnlyDictionary<CombatMove, Button> Moves => moveButtons;

        private readonly TMP_FontAsset font;
        private readonly RectTransform playersPanel, enemiesPanel, enemyList;
        private readonly List<FighterCard> enemyCards = new List<FighterCard>();
        private readonly FighterCard playerCard, partnerCard;
        private readonly RectTransform targetLayer;
        private readonly List<SpellTargetMarker> targetMarkers = new List<SpellTargetMarker>();
        private int visibleEnemyCount;

        public ArenaHud(Transform parent, TMP_FontAsset source, bool persist)
        {
            font = source;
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

            const float statusBottom = -144;
            const float utilityTop = statusBottom - 8;
            Header = At("Combat status", Root, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, statusBottom), new Vector2(-16, -12));
            playersPanel = PanelAt("Players", Header, Vector2.up, Vector2.up,
                new Vector2(0, -70), new Vector2(356, 0));
            var playerRow = RowAt(playersPanel, "Player cards", new Vector2(6, 6), new Vector2(-6, -6), 6);
            playerCard = new FighterCard(this, playerRow, "Player 1", Cyan, true);
            partnerCard = new FighterCard(this, playerRow, "Player 2", Purple, true);
            Layout(playerCard.Root).flexibleWidth = 1;
            Layout(partnerCard.Root).flexibleWidth = 1;
            Reset = MakeButton(playerRow, "Reset", width: 68);

            enemiesPanel = PanelAt("Enemies", Header, Vector2.zero, Vector2.zero,
                Vector2.zero, new Vector2(376, 56));
            MakeText(At("Enemies label", enemiesPanel, Vector2.zero, Vector2.up,
                new Vector2(10, 0), new Vector2(80, 0)), "ENEMIES", 12, TextAlignmentOptions.MidlineLeft).color = Amber;
            enemyList = RowAt(enemiesPanel, "Enemy cards", new Vector2(78, 5), new Vector2(-5, -5), 5);

            const float waitRowHeight = 34;
            Footer = PanelAt("Bottom HUD", Root, new Vector2(0.045f, 0), new Vector2(0.955f, 0),
                new Vector2(16, 12), new Vector2(-16, 144 + waitRowHeight));
            BuildMoves(Strip(Footer, "Attacks", 93 + waitRowHeight, 31), CombatMove.Punch, CombatMove.Uppercut, CombatMove.Kick,
                CombatMove.DashKick, CombatMove.Sweep, CombatMove.Heavy,
                CombatMove.Special, CombatMove.MagicHit, CombatMove.Charm, CombatMove.Stomp, CombatMove.Taunt);
            BuildMoves(Strip(Footer, "Movement and defense", 59 + waitRowHeight, 31), CombatMove.Move, CombatMove.Dash,
                CombatMove.Jump, CombatMove.Backstep, CombatMove.Block, CombatMove.FlyUp, CombatMove.Hide,
                CombatMove.Dodge, CombatMove.MiniShield);
            var waitRow = Strip(Footer, "Wait controls", 59, 31);
            moveButtons.Add(CombatMove.Wait, MakeButton(waitRow, "Wait", width: 145));
            var waitSlider = Rect("Wait duration slider", waitRow);
            Layout(waitSlider).preferredWidth = 210;
            Image(waitSlider, Color.clear);
            WaitDuration = MakeSlider(waitSlider, RectangleCombat.MinWaitFrames, RectangleCombat.MaxWaitFrames);
            WaitDuration.gameObject.SetActive(false);
            var actions = Strip(Footer, "Actions", 25, 29);
            AimLeft = MakeButton(actions, "< Left", width: 70);
            AimRight = MakeButton(actions, "Right >", width: 70);
            Preview = MakeButton(actions, "[x] Preview", width: 126);
            Feedback = MakeText(Rect("Action status", actions), "", 14, TextAlignmentOptions.Center);
            Feedback.textWrappingMode = TextWrappingModes.Normal;
            Layout(Feedback.rectTransform).flexibleWidth = 1;
            Go = MakeButton(actions, "Execute move >", Cyan, 155);
            var options = Strip(Footer, "Options", 2, 20);
            var mapButton = MakeButton(options, "Map & advanced controls", width: 235);
            GamePause = MakeButton(options, "Pause  [Esc]", width: 122);
            ShortcutHint = MakeText(Rect("Keyboard shortcuts", options), "", 13, TextAlignmentOptions.MidlineRight);
            ShortcutHint.color = MutedText;
            Layout(ShortcutHint.rectTransform).flexibleWidth = 1;
            Advanced = PanelAt("Advanced controls", Root, new Vector2(0.045f, 0), new Vector2(0.955f, 0),
                new Vector2(16, 151 + waitRowHeight), new Vector2(-16, 277 + waitRowHeight));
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
                new Vector2(16, utilityTop - 172), new Vector2(164, utilityTop));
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
                new Vector2(-255, utilityTop - 120), new Vector2(-16, utilityTop));
            Block = block.gameObject;
            BlockTitle = MakeText(At("Block settings title", block, Vector2.up, Vector2.one,
                new Vector2(8, -26), new Vector2(-8, -5)), "", 15);
            BlockTitle.color = Cyan;
            BlockDuration = MakeDefenseSlider(block, "Duration slider", 1, RectangleCombat.MaxBlockFrames);
            ShieldDuration = MakeDefenseSlider(block, "Shield lifetime slider", 1, RectangleCombat.MaxMiniShieldFrames);
            ShieldDuration.SetValueWithoutNotify(RectangleCombat.MaxMiniShieldFrames);
            PushStrength = MakeDefenseSlider(block, "Push strength slider", 10, 100);
            BlockReadout = MakeText(At("Block frames", block, Vector2.zero, Vector2.right,
                new Vector2(8, 35), new Vector2(-8, 58)), "", 14);
            Recommendation = MakeButton(Strip(block, "Recommended duration", 6, 27), "");
            Block.SetActive(false);

            var overlay = At("Encounter result", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Result = overlay.gameObject;
            Image(overlay, new Color32(8, 13, 20, 199));
            Vector2 middle = Vector2.one * 0.5f;
            var result = PanelAt("Result card", overlay, middle, middle, new Vector2(-254, -105), new Vector2(254, 105));
            ResultTitle = MakeText(At("Outcome", result, Vector2.up, Vector2.one,
                new Vector2(10, -70), new Vector2(-10, -15)), "", 44);
            ResultDetails = MakeText(At("Outcome details", result, Vector2.up, Vector2.one,
                new Vector2(18, -141), new Vector2(-18, -70)), "", 16);
            ResultDetails.textWrappingMode = TextWrappingModes.Normal;
            ResultDetails.fontSizeMin = 14;
            var endActions = Strip(result, "End actions", 18, 34);
            Rematch = MakeButton(endActions, "Fight again", Cyan);
            ContinueLevel = MakeButton(endActions, "Level Select");
            Result.SetActive(false);
        }

        public void ShowFighters(RectangleCombat world, Func<RectangleFighter, string> enemyIntent, int lockedIndex, bool resolving)
        {
            bool duo = world.PartnerIndex >= 0;
            partnerCard.Root.gameObject.SetActive(duo);
            playerCard.Show(world.Fighters[0], duo ? TurnStatus(0) : "", world.ActiveIndex == 0 && !world.Finished);
            if (duo) partnerCard.Show(world.Fighters[world.PartnerIndex], TurnStatus(world.PartnerIndex),
                world.ActiveIndex == world.PartnerIndex && !world.Finished);

            string TurnStatus(int index) => !world.Fighters[index].IsAlive ? "Defeated"
                : world.Finished ? "" : resolving ? "Resolving" : index == lockedIndex ? "Locked in"
                : index == world.ActiveIndex ? "Choose move" : "Waiting";

            int count = 0;
            foreach (var fighter in world.Fighters)
            {
                if (fighter.IsPlayer || !world.InEncounter(fighter)) continue;
                if (count == enemyCards.Count)
                {
                    var card = new FighterCard(this, enemyList, "Enemy", Amber, false);
                    Layout(card.Root).preferredWidth = 144;
                    enemyCards.Add(card);
                }
                enemyCards[count].Root.gameObject.SetActive(true);
                enemyCards[count++].Show(fighter, enemyIntent(fighter));
            }
            for (int i = count; i < enemyCards.Count; i++) enemyCards[i].Root.gameObject.SetActive(false);
            visibleEnemyCount = count;
            enemiesPanel.gameObject.SetActive(count > 0);
            UpdateStatusLayout();
        }

        public void UpdateStatusLayout()
        {
            float width = Header.rect.width;
            float playerWidth = partnerCard.Root.gameObject.activeSelf ? 600 : 356;
            float enemyWidth = 78 + 149 * visibleEnemyCount;
            if (width > 270)
            {
                playerWidth = Mathf.Min(playerWidth, width - 270);
                enemyWidth = Mathf.Min(enemyWidth, width);
            }
            var playerEdge = new Vector2(playerWidth, 0);
            var enemyEdge = new Vector2(enemyWidth, 56);
            if (playersPanel.offsetMax != playerEdge) playersPanel.offsetMax = playerEdge;
            if (enemiesPanel.offsetMax != enemyEdge) enemiesPanel.offsetMax = enemyEdge;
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

        public void BeginGuide(FighterClass character, Action<CombatMove> select, bool coOp, bool classOnly = false)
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
            message.fontSizeMin = 13;
            var next = MakeButton(card, "Next", Cyan);
            var rect = (RectTransform)next.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(128, 30);
            rect.anchoredPosition = new Vector2(0, 23);
            bool wizard = character == FighterClass.Wizard;
            bool rogue = character == FighterClass.Rogue;
            var example = wizard ? CombatMove.FlyUp : rogue ? CombatMove.Special : CombatMove.Heavy;
            var opening = wizard ? CombatMove.MagicHit : CombatMove.Punch;
            var steps = new List<(Component target, string tip, CombatMove move)>();
            if (!classOnly)
            {
                steps.Add((playerCard.Root, coOp
                    ? "Defeat the golem together. The blue and purple cards show who is choosing or has locked in a move."
                    : "Defeat the golem. The blue card shows your fighter's health.", opening));
                steps.Add((enemyCards[0].Root, "Read the golem’s next action under its health bar. A hit in 5f means you have five frames before impact.", opening));
                steps.Add((Moves[CombatMove.Move], "Choose a move to plan your turn. The number followed by f is its duration. CD means it’s still recharging.", CombatMove.Move));
                steps.Add((AimRight, coOp ? "Face left or right. P1 can also use A and D. P2 uses J and L."
                    : "Face left or right with these buttons or A and D.", CombatMove.Move));
                steps.Add((Moves[CombatMove.Jump], "Some actions open an aim wheel. You can adjust them before you commit. Try the wheel in the next step.", CombatMove.Jump));
                steps.Add((Dial, "Drag around the wheel to change direction. The angle shows where you’re aiming. Right is 0° and up is 90°.", CombatMove.Jump));
                steps.Add((Dial, "Drag toward the rim for more power or toward the center for less. Watch the percentage below the wheel.", example));
                steps.Add((MovementReadout, "The readout shows your aim angle and power.", example));
            }
            steps.Add((Moves[example], wizard
                ? "Aim Fly in any direction to evade attacks or reposition."
                : rogue ? "Fire Bolt sends a mote of fire along your aim. You can attack with it from Hide."
                : "Heavy Strike carries you toward your target before the hit. Adjust your rush to close the gap without overshooting.", example));
            steps.Add((Moves[opening], wizard
                    ? "For targeted spells, click an enemy to assign missiles. Right-click to remove one. More missiles take longer to cast."
                    : "Check your reach before attacking. A quick punch can land before a slower attack, but only if you’re close enough.", opening));
            if (rogue)
            {
                steps.Add((Moves[CombatMove.Hide], "Hide outside enemy sight cones. Hidden attacks deal 50% extra damage and break stealth.", CombatMove.Hide));
                steps.Add((Moves[CombatMove.Dodge], "Dodge Roll evades physical attacks during its first six frames.", CombatMove.Dodge));
                steps.Add((Moves[CombatMove.MiniShield], "Aim to place a 5 HP barrier. Set how long it stays with the slider.", CombatMove.MiniShield));
            }
            else
            {
                steps.Add((Moves[CombatMove.Block], wizard
                    ? "Arcane Push creates space around you. Adjust the strength slider to control how far enemies are pushed."
                    : "Face the attack and block through the hit. Adjust the duration slider. Longer blocks take longer to recharge.", CombatMove.Block));
            }
            if (!classOnly)
            {
                steps.Add((Moves[CombatMove.Wait], "Use the Wait slider to pass 1–12 frames while an enemy is out of reach or a move is recharging.", CombatMove.Wait));
                steps.Add((Preview, "Check Preview before you commit. Melee swings and fireball blasts can hurt your teammate, too.", CombatMove.Move));
                steps.Add((Go, coOp
                    ? "P1 locks a move with S. P2 confirms with K. Both moves resolve together. A survivor keeps playing solo."
                    : "Execute with this button or S.", opening));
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
                string prefix = classOnly ? $"P2 {character}  " : "";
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
            Guiding || Hit(playersPanel, screen) || Hit(enemiesPanel, screen) || Hit(Footer, screen) || Hit(Advanced, screen) ||
            Hit((RectTransform)Movement.transform, screen) || Hit((RectTransform)Block.transform, screen) || Result.activeSelf;

        public void ShowSpellTargets(RectangleCombat world, RectangleStage stage, bool choosingTargets, CombatMove spell,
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
                bool visible = i < count && world.CanTargetSpell(world.ActiveIndex, i + 1, spell);
                marker.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                var fighter = world.Fighters[i + 1];
                Vector2 center = new Vector2(fighter.X, Mathf.Lerp(fighter.Y, stage.SpellTargetTop(i + 1, fighter), 0.62f));
                Vector3 screen = camera.WorldToScreenPoint(center);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(targetLayer, screen, null, out var position);
                Vector3 shoulder = camera.WorldToScreenPoint(center + Vector2.right * fighter.HalfWidth);
                float size = Mathf.Clamp(Mathf.Abs(shoulder.x - screen.x) * 1.8f / Root.GetComponent<Canvas>().scaleFactor, 32, 54);
                marker.Root.anchoredPosition = position;
                marker.Root.sizeDelta = Vector2.one * size;
                selected.TryGetValue(i + 1, out int assigned);
                marker.Show(assigned, spell == CombatMove.MagicHit, Mouse.current != null && Hit(marker.Root, Mouse.current.position.ReadValue()));
            }
        }

        public int SpellTargetAt(Vector2 screen)
        {
            if (!targetLayer.gameObject.activeInHierarchy) return -1;
            int target = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < targetMarkers.Count; i++)
            {
                var reticle = targetMarkers[i].Root;
                if (!Hit(reticle, screen)) continue;
                float distance = ((Vector2)reticle.position - screen).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                target = i + 1;
            }
            return target;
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
        }

        private static void Release(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        public static void Label(Button button, string value) => button.GetComponentInChildren<TMP_Text>().text = value;
        public static void Selected(Button button, bool active) =>
            button.image.color = active ? new Color32(47, 83, 87, 255) : ButtonColor;

        private void BuildMoves(RectTransform row, params CombatMove[] moves)
        {
            foreach (var move in moves) moveButtons.Add(move, MakeButton(row, move.ToString()));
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
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Min(size, 10);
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
            button.onClick.AddListener(GameSound.Click);
            button.targetGraphic = Image(rect, ButtonColor);
            var label = MakeText(Fill("Label", rect, 2), title, 15);
            StyleButton(button, label, accent);
            return button;
        }

        internal void StyleNavigationButton(Button button)
        {
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(120, 44);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(5, 2);
            labelRect.offsetMax = new Vector2(-5, -2);
            label.alignment = TextAlignmentOptions.Center;
            StyleButton(button, label, null);
        }

        private void StyleButton(Button button, TMP_Text label, Color? accent)
        {
            button.targetGraphic.color = accent ?? ButtonColor;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.disabledColor = new Color32(162, 168, 183, 220);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color32(219, 239, 234, 255);
            colors.pressedColor = new Color32(163, 193, 194, 255);
            colors.colorMultiplier = 1;
            button.colors = colors;
            label.font = font;
            label.fontStyle = FontStyles.Normal;
            label.color = accent.HasValue ? Panel : Text;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 14;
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
            // The input field scrolls its editable value inside the viewport.
            input.textComponent.enableAutoSizing = false;
            input.placeholder = MakeText(Fill("Seed placeholder", viewport), "Seed", 14, TextAlignmentOptions.MidlineLeft);
            return input;
        }

        private static Slider MakeDefenseSlider(RectTransform parent, string name, int minValue, int maxValue)
        {
            var rect = At(name, parent, Vector2.zero, Vector2.right, new Vector2(14, 63), new Vector2(-14, 89));
            return MakeSlider(rect, minValue, maxValue);
        }

        private static Slider MakeSlider(RectTransform rect, int minValue, int maxValue)
        {
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = minValue;
            slider.maxValue = maxValue;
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
            private readonly Image backing, stripe;
            private readonly Color accent;

            public FighterCard(ArenaHud hud, Transform parent, string title, Color color, bool player)
            {
                Root = Rect(title, parent);
                accent = color;
                backing = Image(Root, Surface, false);
                if (player)
                    stripe = Image(At("Active player", Root, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(3, 0)), color, false);
                var topLeft = Vector2.up;
                var topRight = Vector2.one;
                name = hud.MakeText(At("Name", Root, topLeft, player ? new Vector2(0.61f, 1) : topRight,
                    new Vector2(player ? 11 : 4, player ? -25 : -16), new Vector2(-4, -3)), title, player ? 16 : 13,
                    player ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                name.color = color;
                name.enableAutoSizing = true;
                name.fontSizeMin = 10;
                name.fontSizeMax = player ? 16 : 13;
                health = hud.MakeText(player
                    ? At("HP", Root, new Vector2(0.55f, 0), topRight, new Vector2(0, 21), new Vector2(-10, -3))
                    : At("HP", Root, Vector2.zero, Vector2.right, new Vector2(3, 16), new Vector2(-3, 31)),
                    "", player ? 20 : 12, player ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Center);
                health.enableAutoSizing = true;
                health.fontSizeMin = 10;
                health.fontSizeMax = player ? 20 : 12;
                if (player) health.fontStyle = FontStyles.Bold;
                var track = At("Health track", Root, Vector2.zero, Vector2.right,
                    new Vector2(player ? 11 : 6, player ? 8 : 13), new Vector2(player ? -10 : -6, player ? 15 : 16));
                Image(track, Track, false);
                fill = Fill("Health fill", track);
                Image(fill, color, false);
                var intentRow = player
                    ? At("Turn status", Root, Vector2.zero, new Vector2(0.55f, 0), new Vector2(11, 17), new Vector2(-4, 33))
                    : At("Intent strip", Root, Vector2.zero, Vector2.right, new Vector2(2, 0), new Vector2(-2, 13));
                intent = hud.MakeText(Fill("Intent", intentRow), "", 12,
                    player ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                intent.color = MutedText;
                intent.enableAutoSizing = true;
                intent.fontSizeMin = 9;
                intent.fontSizeMax = 12;
            }

            public void Show(RectangleFighter fighter, string status, bool active = false)
            {
                name.text = fighter.IsPlayer ? $"{fighter.Name} {fighter.Class}".ToUpperInvariant() : fighter.Name;
                health.text = $"{fighter.Health:0.##} / {fighter.MaxHealth} HP";
                fill.anchorMax = new Vector2(Mathf.Clamp01(fighter.Health / Mathf.Max(1, fighter.MaxHealth)), 1);
                intent.text = status;
                if (stripe == null) return;
                stripe.enabled = active;
                backing.color = active ? Color.Lerp(Surface, accent, 0.08f) : Surface;
            }
        }

        private sealed class SpellTargetMarker
        {
            public readonly RectTransform Root;
            private readonly UnityEngine.UI.Image[] corners = new UnityEngine.UI.Image[8];
            private readonly UnityEngine.UI.Image background;
            private readonly TMP_Text count;

            public SpellTargetMarker(ArenaHud hud)
            {
                Root = Rect("Target", hud.targetLayer);
                Root.anchorMin = Root.anchorMax = Vector2.one * 0.5f;
                background = Image(Fill("Reticle backing", Root), Panel, false);
                for (int i = 0; i < 4; i++)
                {
                    var anchor = new Vector2(i % 2, i / 2);
                    var inward = Vector2.one - anchor * 2;
                    var alongX = new Vector2(inward.x * 10, inward.y * 2);
                    var alongY = new Vector2(inward.x * 2, inward.y * 10);
                    corners[i * 2] = Image(At("Horizontal bracket", Root, anchor, anchor,
                        Vector2.Min(Vector2.zero, alongX), Vector2.Max(Vector2.zero, alongX)), Color.white, false);
                    corners[i * 2 + 1] = Image(At("Vertical bracket", Root, anchor, anchor,
                        Vector2.Min(Vector2.zero, alongY), Vector2.Max(Vector2.zero, alongY)), Color.white, false);
                }
                count = hud.MakeText(Fill("Target status", Root), "+", 18);
                count.raycastTarget = false;
            }

            public void Show(int assigned, bool showCount, bool hovered)
            {
                Color color = assigned > 0 ? Amber : hovered ? Color.white : Cyan;
                foreach (var corner in corners) corner.color = color;
                background.color = new Color(Panel.r, Panel.g, Panel.b, hovered || assigned > 0 ? 0.78f : 0.42f);
                count.color = color;
                count.text = assigned > 0 ? (showCount ? assigned.ToString() : "✓") : "+";
            }
        }
    }
}
