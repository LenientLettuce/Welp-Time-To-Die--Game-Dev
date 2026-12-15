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
        enum Page { Closed, Pause, Credits, Licenses, Audio, Quit }
        Page page;
        RectangleArena arena;
        RectTransform canvasRoot, overlay;
        TMP_FontAsset menuFont;
        float previousSpeed;
        GameObject lastFocus;
        readonly System.Collections.Generic.List<CanvasGroup> blocked = new();
        bool IsTitle => gameObject.scene.path == MenuScene;
        static readonly Color Ink = new Color32(15, 26, 41, 255);
        static readonly Color Ice = new Color32(115, 229, 245, 255);
        static readonly Color Gold = new Color32(255, 193, 110, 255);

        void SetupMenus()
        {
            GameSound.StartMusic();
            menuFont = GetComponentInChildren<TMP_Text>(true)?.font;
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
                Option(canvasRoot, "Credits", -162, -262, 148, () => Open(Page.Credits));
                Option(canvasRoot, "Audio", 0, -262, 148, () => Open(Page.Audio));
                Option(canvasRoot, "Quit", 162, -262, 148, () => Open(Page.Quit));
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
            GameSound.Play(GameSound.Cue.Click);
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
            Paint(overlay, new Color32(4, 10, 21, 223));
            var card = Node("Menu card", overlay, 0, 0, 660, 544);
            Paint(card, Ink);
            Paint(Node("Accent", card, 0, 270, 660, 4), Ice);
            Label(card, "WELP TIME TO DIE", 230, 18, Gold);
            string heading = next switch {
                Page.Pause => "Paused", Page.Audio => "Audio", Page.Credits => "Credits",
                Page.Licenses => "Asset licenses", _ => "Quit game?"
            };
            Label(card, heading, 177, 42, Color.white);
            Button first;
            switch (next)
            {
                case Page.Pause:
                    first = Option(card, "Resume", 0, 99, 400, CloseOverlay, true);
                    Option(card, "Restart level", 0, 42, 400, () => {
                        CloseOverlay();
                        if (arena != null) arena.Restart();
                    });
                    Option(card, "Level Select", 0, -15, 400, () => Load(MenuScene));
                    Option(card, "Audio", 0, -72, 400, () => Open(Page.Audio));
                    Option(card, "Credits & licenses", 0, -129, 400, () => Open(Page.Credits));
                    Option(card, "Quit game", 0, -186, 400, () => Open(Page.Quit));
                    break;
                case Page.Credits:
                    Label(card, "PROJECT CONTRIBUTORS", 100, 17, Ice);
                    Label(card, "TBD", 58, 21, Color.white);
                    Label(card, "MUSIC & SOUND", -5, 17, Ice);
                    Label(card, "One More Turn   •   Original synthesized score and effects", -45, 20, Color.white);
                    Label(card, "Built with Unity and TextMesh Pro", -100, 18, Ice);
                    first = Option(card, "Asset licenses", 0, -160, 370, () => Open(Page.Licenses));
                    Option(card, "Back", 0, -219, 370, Back);
                    break;
                case Page.Licenses:
                    Notices(card);
                    first = Option(card, "Back to credits", 0, -219, 370, Back);
                    break;
                case Page.Audio:
                    first = Option(card, GameSound.MusicOn ? "Music   On" : "Music   Off", 0, 56, 380,
                        () => { GameSound.ToggleMusic(); Open(Page.Audio); });
                    Option(card, GameSound.EffectsOn ? "Sound effects   On" : "Sound effects   Off", 0, -7, 380,
                        () => { GameSound.ToggleEffects(); Open(Page.Audio); });
                    Option(card, "Back", 0, -160, 380, Back);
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

        void Notices(RectTransform parent)
        {
            Label(parent, "Scroll or drag to read the full notices", 125, 17, Ice);
            var viewport = Node("Notices", parent, 0, -36, 580, 282);
            Paint(viewport, new Color32(9, 17, 29, 255));
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            var content = Node("License text", viewport, 0, -8, 548, 280);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
            var text = content.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = menuFont;
            text.fontSize = 17;
            text.richText = false;
            text.text = Resources.Load<TextAsset>("AssetNotices").text;
            text.alignment = TextAlignmentOptions.TopLeft;
            content.sizeDelta = new Vector2(548, text.preferredHeight + 28);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 35;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.verticalNormalizedPosition = 1;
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
            var image = Paint(rect, primary ? Ice : new Color32(42, 66, 88, 255));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1.35f, 1.5f, 1.65f);
            colors.pressedColor = new Color(.7f, .8f, .9f);
            button.colors = colors;
            Label(rect, name, 0, 21, primary ? Ink : Color.white);
            button.onClick.AddListener(() => GameSound.Play(GameSound.Cue.Click));
            button.onClick.AddListener(action);
            return button;
        }
    }
}
