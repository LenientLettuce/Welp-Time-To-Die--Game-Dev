using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.LevelFlow
{
    public sealed partial class SceneNavigator
    {
        enum Page { Closed, Lore, Pause, Audio, Credits, Licenses, Controls, Quit }
        Page page;
        RectangleArena arena;
        RectTransform canvasRoot, overlay;
        [SerializeField] TMP_FontAsset menuFont;
        float previousSpeed;
        GameObject lastFocus;
        readonly System.Collections.Generic.List<CanvasGroup> blocked = new();
        bool IsTitle => gameObject.scene.path == MenuScene;
        static readonly Color Ink = new Color32(33, 26, 57, 255);
        static readonly Color Plum = new Color32(43, 34, 75, 255);
        static readonly Color Lavender = new Color32(222, 204, 255, 255);
        static readonly Color Coral = new Color32(255, 128, 127, 255);
        static readonly Color Mint = new Color32(98, 228, 210, 255);
        static readonly Color Gold = new Color32(255, 202, 88, 255);

        void SetupMenus()
        {
            if (menuFont == null) menuFont = GetComponentInChildren<TMP_Text>(true)?.font;
            if (menuFont == null) menuFont = TMP_Settings.defaultFontAsset;
            canvasRoot = Node("Game menus", transform, 0, 0, 0, 0);
            canvasRoot.SetParent(null, false);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 220;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
            if (IsTitle)
            {
                Option(canvasRoot, "Lore", -324, -262, 148, () => Open(Page.Lore));
                Option(canvasRoot, "Credits", -162, -262, 148, () => Open(Page.Credits));
                Option(canvasRoot, "Controls", 0, -262, 148, () => Open(Page.Controls));
                Option(canvasRoot, "Audio", 162, -262, 148, () => Open(Page.Audio));
                Option(canvasRoot, "Quit", 324, -262, 148, () => Open(Page.Quit));
            }
            else
            {
                arena = FindFirstObjectByType<RectangleArena>();
                if (arena != null)
                {
                    arena.PauseRequested += PauseGame;
                    arena.ContinueRequested += ContinueRun;
                }
            }
        }

        void ContinueRun(bool advance) =>
            Load(!advance ? MenuScene : gameObject.scene.path == TutorialScene ? MainScene : FinalScene);

        void PauseGame() => Open(Page.Pause);

        void Update()
        {
            if (transition != null || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            if (page == Page.Closed)
            {
                if (!IsTitle) PauseGame();
                else if (choosingPlayers) ShowLevels();
                else Open(Page.Quit);
            }
            else Back();
        }

        void Back()
        {
            if (page == Page.Licenses) Open(Page.Credits);
            else if (IsTitle || page == Page.Pause) CloseOverlay();
            else PauseGame();
        }

        void ClearPage()
        {
            if (overlay == null) return;
            if (page == Page.Audio) PlayerPrefs.Save();
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
            overlay = null;
        }

        void CloseOverlay()
        {
            if (page == Page.Closed) return;
            ClearPage();
            foreach (var group in blocked)
                if (group != null) group.interactable = true;
            blocked.Clear();
            Time.timeScale = previousSpeed;
            page = Page.Closed;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(lastFocus != null && lastFocus.activeInHierarchy ? lastFocus : null);
        }

        void OnDestroy()
        {
            if (arena != null)
            {
                arena.PauseRequested -= PauseGame;
                arena.ContinueRequested -= ContinueRun;
            }
            CloseOverlay();
            if (canvasRoot != null) Destroy(canvasRoot.gameObject);
        }

        void Open(Page next)
        {
            if (transition != null) return;
            if (page == Page.Closed)
            {
                previousSpeed = Time.timeScale;
                lastFocus = EventSystem.current?.currentSelectedGameObject;
                // Keep keyboard navigation inside the modal, even over the results or tutorial.
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (!canvas.isRootCanvas || canvas.transform == canvasRoot) continue;
                    if (!canvas.TryGetComponent<CanvasGroup>(out var group))
                        group = canvas.gameObject.AddComponent<CanvasGroup>();
                    if (!group.interactable) continue;
                    group.interactable = false;
                    blocked.Add(group);
                }
                Time.timeScale = 0;
            }
            ClearPage();
            page = next;
            overlay = Node("Menu overlay", canvasRoot, 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            Paint(overlay, new Color32(19, 15, 40, 232));
            if (next == Page.Lore)
            {
                OpenBook();
                return;
            }
            var card = Node("Menu card", overlay, 0, 0, 660, 544);
            Paint(card, Plum);
            Paint(Node("Accent", card, 0, 270, 660, 4), new Color32(189, 148, 255, 255));
            Label(card, "<color=#FFCD55>WELP</color> <size=78%>TIME TO</size> <color=#FF797D>DIE</color>", 230, 23, Color.white);
            string heading = next switch {
                Page.Audio => "Audio", Page.Pause => "Paused", Page.Controls => "Controls", Page.Credits => "Credits",
                Page.Licenses => "Asset licenses", _ => "Quit game?"
            };
            Label(card, heading, 177, 46, Gold);
            Selectable first;
            switch (next)
            {
                case Page.Pause:
                    first = Option(card, "Resume", 0, 99, 400, CloseOverlay, true);
                    Option(card, "Restart level", 0, 42, 400, () => {
                        CloseOverlay();
                        if (arena != null) arena.Restart();
                    });
                    Option(card, "Level Select", 0, -15, 400, () => Load(MenuScene));
                    Option(card, "Controls", -103, -72, 194, () => Open(Page.Controls));
                    Option(card, "Audio", 103, -72, 194, () => Open(Page.Audio));
                    Option(card, "Credits & licenses", 0, -129, 400, () => Open(Page.Credits));
                    Option(card, "Quit game", 0, -186, 400, () => Open(Page.Quit));
                    break;
                case Page.Audio:
                    first = VolumeRow(card, "Background music", 66, GameSound.Channel.Music, Mint);
                    VolumeRow(card, "Sound effects", -62, GameSound.Channel.Effects, Gold);
                    Option(card, "Back", 0, -192, 370, Back);
                    break;
                case Page.Credits:
                    Label(card, "PROJECT CONTRIBUTORS", 100, 17, Mint);
                    Label(card, "Mustafa Hussain", 58, 23, Lavender);
                    Label(card, "Syed Muhammad Abbas", 20, 23, Lavender);
                    Label(card, "Erum Naushad", -18, 23, Lavender);
                    Label(card, "Built with Unity", -87, 19, Lavender);
                    first = Option(card, "Asset licenses", 0, -160, 370, () => Open(Page.Licenses));
                    Option(card, "Back", 0, -219, 370, Back);
                    break;
                case Page.Licenses:
                    Notices(card);
                    first = Option(card, "Back to credits", 0, -219, 370, Back);
                    break;
                case Page.Controls:
                    Label(card, "PLAN YOUR TURN", 102, 17, Mint);
                    Label(card, "Choose a move and adjust its aim. Check the preview.", 64, 20, Color.white);
                    Label(card, "P1    A / D aim     S confirm       •       P2    J / L aim     K confirm", 14, 19, Color.white);
                    Label(card, "In co-op, both moves resolve together. Watch for friendly fire.", -36, 19, Coral);
                    Label(card, "Right-drag to pan. Scroll to zoom. Esc opens the pause menu.", -91, 18, Lavender);
                    first = Option(card, "Back", 0, -192, 370, Back);
                    break;
                default:
                    Label(card, IsTitle ? "Leave the game?" : "Your current run will be lost.", 40, 23, Color.white);
                    first = Option(card, "Cancel", -114, -75, 210, Back, true);
                    Option(card, "Quit", 114, -75, 210, Quit);
                    break;
            }
            first.Select();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        Slider VolumeRow(RectTransform card, string title, float y, GameSound.Channel channel, Color accent)
        {
            var row = Node(title, card, 0, y, 500, 106);
            var heading = Node("Heading", row, -68, 27, 364, 44);
            Label(heading, title, 0, 23, accent);
            var caption = heading.GetComponentInChildren<TMP_Text>();
            caption.alignment = TextAlignmentOptions.Left;

            var track = Node("Volume", row, -68, -20, 344, 44);
            Paint(track, Color.clear);
            Paint(Node("Track", track, 0, 0, 344, 12), Ink);
            var fill = Node("Fill", track, 0, 0, 0, -32);
            var bar = Paint(fill, accent);
            var handle = Paint(Node("Handle", track, 0, 0, 18, -12), Color.white);
            var slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.wholeNumbers = true;
            slider.maxValue = 100;
            slider.SetValueWithoutNotify(Mathf.RoundToInt(GameSound.Volume(channel) * 100));

            bool muted = GameSound.Muted(channel);
            var toggle = Option(row, "Mute", 188, -20, 124, null);
            var toggleText = toggle.GetComponentInChildren<TMP_Text>();
            void Refresh()
            {
                caption.text = $"{title}   {slider.value:0}%";
                toggleText.text = muted ? "Unmute" : "Mute";
                bar.color = muted ? Lavender : accent;
            }
            void Apply(bool mute)
            {
                muted = mute;
                GameSound.SetVolume(channel, slider.value / 100f, muted);
                Refresh();
            }
            toggle.onClick.AddListener(() => Apply(!muted));
            slider.onValueChanged.AddListener(_ => Apply(false));
            Refresh();
            return slider;
        }

        void Notices(RectTransform parent)
        {
            Label(parent, "ASSET SOURCES & LICENSES", 125, 17, Mint);
            var viewport = Node("Notices", parent, 0, -36, 580, 282);
            Paint(viewport, new Color32(19, 15, 40, 255));
            var content = Node("License text", viewport, 0, 0, 548, 270);
            var text = content.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = menuFont;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 18;
            text.color = Lavender;
            text.richText = false;
            text.text = Resources.Load<TextAsset>("AssetNotices").text;
            text.alignment = TextAlignmentOptions.Center;
        }

        static RectTransform Node(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static Image Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        void Label(RectTransform parent, string value, float y, float size, Color color)
        {
            var text = Node("Label", parent, 0, y, parent.sizeDelta.x - 16, 52).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = menuFont;
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = 13;
            text.fontSizeMax = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
        }

        Button Option(RectTransform parent, string name, float x, float y, float width, UnityEngine.Events.UnityAction action, bool primary = false)
        {
            var rect = Node(name, parent, x, y, width, 46);
            bool footer = IsTitle && parent == canvasRoot;
            Color surface = name switch
            {
                _ when footer => new Color32(48, 37, 80, 255),
                _ when primary => Mint,
                "Restart level" => Gold,
                "Quit game" or "Quit" => Coral,
                _ => new Color32(77, 57, 124, 255)
            };
            var image = Paint(rect, Color.white);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            // Rebuilt book controls must start in their final tint instead of fading from white.
            if (page == Page.Lore) colors.fadeDuration = 0f;
            colors.normalColor = surface;
            colors.highlightedColor = colors.selectedColor = footer
                ? new Color32(71, 55, 112, 255)
                : Color.Lerp(surface, Color.white, surface.grayscale > .5f ? .36f : .16f);
            colors.pressedColor = Color.Lerp(surface, Ink, .18f);
            button.colors = colors;
            Color labelColor = footer ? new Color32(220, 203, 255, 255)
                : surface.grayscale > .5f ? Ink : new Color32(245, 234, 255, 255);
            Label(rect, name, 0, 21, labelColor);
            button.onClick.AddListener(GameSound.Click);
            if (action != null) button.onClick.AddListener(action);
            return button;
        }
    }
}
