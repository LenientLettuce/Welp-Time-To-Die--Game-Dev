using UnityEngine;
using UnityEngine.UI;
using TMPro;
using WelpTimeToDie.RectanglePrototype;
using UnityEngine.SceneManagement;

namespace WelpTimeToDie.LevelFlow
{
    [DisallowMultipleComponent]
    public sealed partial class SceneNavigator : MonoBehaviour
    {
        private const string MenuScene = "Assets/Scenes/LevelSelect.unity";
        private const string TutorialScene = "Assets/Scenes/Tutorial.unity";
        private const string MainScene = "Assets/Scenes/Main.unity";
        private const string FinalScene = "Assets/Scenes/FinalBoss.unity";
        private static bool partyConfigured;
        private static string returnAfterPlayerSelect;

        private AsyncOperation transition;
        private TMP_Text title;
        private Button tutorial, main, final;
        private bool choosingPlayers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetParty()
        {
            partyConfigured = false;
            returnAfterPlayerSelect = null;
            RectangleArena.TwoPlayers = false;
            RectangleArena.FirstClass = FighterClass.Barbarian;
            RectangleArena.SecondClass = FighterClass.Wizard;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void SchedulePlayModeMenu()
        {
            // Batch Play Mode uses a temporary scene containing the Unity test runner.
            if (!Application.isBatchMode) UnityEditor.EditorApplication.delayCall += SetPlayModeMenu;
        }

        private static void SetPlayModeMenu()
        {
            UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene =
                UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(MenuScene);
        }
#endif

        private void Start()
        {
            GameSound.Enter(gameObject);
            SetupMenus();
            if (gameObject.scene.path != MenuScene)
            {
                var levelButton = transform.Find("LevelSelectButton")?.GetComponent<Button>();
                if (levelButton != null)
                {
                    levelButton.onClick.AddListener(GameSound.Click);
                    var playerButton = Instantiate(levelButton, levelButton.transform.parent);
                    playerButton.name = "PlayerSelectButton";
                    ((RectTransform)playerButton.transform).anchoredPosition += Vector2.left * 130;
                    var arena = FindFirstObjectByType<RectangleArena>();
                    arena?.StyleNavigationButton(levelButton);
                    arena?.StyleNavigationButton(playerButton);
                    Bind(playerButton, "Player Select", () =>
                    {
                        if (transition != null) return;
                        returnAfterPlayerSelect = gameObject.scene.path;
                        Load(MenuScene);
                    });
                }
                return;
            }

            title = GameObject.Find("MenuTitle").GetComponent<TMP_Text>();
            tutorial = GameObject.Find("TutorialButton").GetComponent<Button>();
            main = GameObject.Find("Level1Button").GetComponent<Button>();
            final = GameObject.Find("FinalBossButton").GetComponent<Button>();
            title.enableAutoSizing = true;
            title.fontSizeMin = 14;
            AddTab("Level Select", -96, ShowLevels);
            AddTab("Player Select", 96, () => ShowPlayerCount(null));
            string destination = returnAfterPlayerSelect;
            returnAfterPlayerSelect = null;
            if (destination == null) ShowLevels();
            else ShowPlayerCount(destination);
        }

        private void AddTab(string label, float x, UnityEngine.Events.UnityAction select)
        {
            var tab = Instantiate(tutorial, tutorial.transform.parent);
            tab.name = label.Replace(" ", "") + "Tab";
            var rect = (RectTransform)tab.transform;
            rect.anchoredPosition = new Vector2(x, -192);
            rect.sizeDelta = new Vector2(180, 38);
            var text = tab.GetComponentInChildren<TMP_Text>();
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 20;
            text.color = new Color32(245, 234, 255, 255);
            var colors = tab.colors;
            colors.normalColor = new Color32(77, 57, 124, 255);
            colors.highlightedColor = colors.selectedColor = new Color32(108, 76, 166, 255);
            colors.pressedColor = new Color32(59, 41, 99, 255);
            tab.colors = colors;
            text.rectTransform.sizeDelta = new Vector2(176, 36);
            Bind(tab, label, select);
        }

        private void ShowLevels()
        {
            if (transition != null) return;
            choosingPlayers = false;
            title.text = partyConfigured
                ? (RectangleArena.TwoPlayers ? "Level Select  •  Two Players" : "Level Select  •  Solo")
                : "Level Select";
            Bind(tutorial, "Tutorial", () => Load(TutorialScene));
            Bind(main, "Level 1", () => Load(MainScene));
            Bind(final, "Final Boss", () => Load(FinalScene));
        }

        private void ShowPlayerCount(string destination)
        {
            if (transition != null) return;
            choosingPlayers = true;
            title.text = "How many players?";
            Bind(tutorial, "Solo", () => ShowClasses("Choose your character", first => Finish(first, null, destination)));
            Bind(main, "Two Players", () => ShowClasses("Player 1 • Choose a character", first =>
                ShowClasses("Player 2 • Choose a character", second => Finish(first, second, destination))));
            final.gameObject.SetActive(false);
        }

        private void ShowClasses(string prompt, System.Action<FighterClass> pick)
        {
            title.text = prompt;
            Bind(tutorial, "Barbarian", () => pick(FighterClass.Barbarian));
            Bind(main, "Wizard", () => pick(FighterClass.Wizard));
            Bind(final, "Rogue", () => pick(FighterClass.Rogue));
        }

        private void Finish(FighterClass first, FighterClass? second, string destination)
        {
            RectangleArena.FirstClass = first;
            RectangleArena.TwoPlayers = second.HasValue;
            if (second.HasValue) RectangleArena.SecondClass = second.Value;
            partyConfigured = true;
            choosingPlayers = false;
            if (destination == null) ShowLevels();
            else Load(destination);
        }

        private static void Bind(Button button, string label, UnityEngine.Events.UnityAction select)
        {
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(GameSound.Click);
            button.onClick.AddListener(select);
        }

        public void Load(string scenePath)
        {
            if (transition != null || gameObject.scene.path == scenePath) return;
            if (!Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError($"Cannot load '{scenePath}'. Check the scene path and Build Profiles scene list.", this);
                return;
            }

            if (gameObject.scene.path == MenuScene && !partyConfigured)
            {
                if (!choosingPlayers) ShowPlayerCount(scenePath);
                return;
            }
            CloseOverlay();
            transition = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        }
    }
}

