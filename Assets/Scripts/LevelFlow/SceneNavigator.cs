using UnityEngine;
using UnityEngine.SceneManagement;

namespace WelpTimeToDie.LevelFlow
{
    [DisallowMultipleComponent]
    public sealed class SceneNavigator : MonoBehaviour
    {
        private AsyncOperation transition;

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

            transition = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        }
    }
}

