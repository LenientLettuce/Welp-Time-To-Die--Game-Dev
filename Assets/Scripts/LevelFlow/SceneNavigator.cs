using UnityEngine;
using UnityEngine.UI;
using TMPro;
using WelpTimeToDie.RectanglePrototype;
using UnityEngine.SceneManagement;

namespace WelpTimeToDie.LevelFlow
{
    [DisallowMultipleComponent]
    public sealed class SceneNavigator : MonoBehaviour
    {
        private AsyncOperation transition;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void SchedulePlayModeMenu()
        {
            // Wait until Unity has finished importing scene assets after a domain reload.
            UnityEditor.EditorApplication.delayCall += SetPlayModeMenu;
        }

        private static void SetPlayModeMenu()
        {
            UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene =
                UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>("Assets/Scenes/LevelSelect.unity");
        }
#endif

        // The destination is assigned on the button in the scene or prefab.
        public void Load(string scenePath)
        {
            if (transition != null || SceneManager.GetActiveScene().path == scenePath)
                return;

            if (!Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError($"Cannot load '{scenePath}'. Check the scene path and Build Profiles scene list.", this);
                return;
            }

            if (SceneManager.GetActiveScene().name == "LevelSelect")
            {
                var title = GameObject.Find("MenuTitle").GetComponent<TMP_Text>();
                title.text = "Player 1 • Choose a character";
                title.enableAutoSizing = true;
                title.fontSizeMin = 14;
                bool second = false;
                void Pick(FighterClass choice)
                {
                    if (transition != null) return;
                    if (!second)
                    {
                        RectangleArena.FirstClass = choice;
                        second = true;
                        title.text = "Player 2 • Choose a character";
                        return;
                    }
                    RectangleArena.SecondClass = choice;
                    transition = SceneManager.LoadSceneAsync(scenePath);
                }
                void Option(string name, string label, FighterClass choice)
                {
                    var button = GameObject.Find(name).GetComponent<Button>();
                    button.GetComponentInChildren<TMP_Text>().text = label;
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(() => Pick(choice));
                }
                Option("TutorialButton", "Barbarian", FighterClass.Barbarian);
                Option("Level1Button", "Wizard", FighterClass.Wizard);
                Option("FinalBossButton", "Third character (Barbarian)", FighterClass.Barbarian);
                return;
            }
            transition = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        }
    }
}

