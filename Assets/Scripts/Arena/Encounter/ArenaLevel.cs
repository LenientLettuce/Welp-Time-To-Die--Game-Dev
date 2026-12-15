using UnityEngine;
using WelpTimeToDie.Cameras;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ProceduralTerrainMap))]
    public sealed class ArenaLevel : MonoBehaviour
    {
        [SerializeField] private MapCameraController mapCamera;
        [SerializeField] private Transform playerSpawn;
        [SerializeField] private bool practice;
        [SerializeField] private SpriteRenderer enemyBody;
        [SerializeField] private GolemPhysicsAnimator enemyGolem;
        [SerializeField] private GameObject shieldGoblin;
        [SerializeField] private GameObject spearGoblin;
        [SerializeField] private GameObject axeGoblin;
        [SerializeField] private BossMagePhysicsAnimator bossMage;
        [SerializeField] private GundamPhysicsAnimator turretPrefab;
        [SerializeField] private GameObject summonedGolemPrefab;

        private static RectangleArena sharedPlayer;
        private static ArenaLevel activeLevel;
        private RectangleArena editorPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            sharedPlayer = null;
            activeLevel = null;
        }

        private void OnEnable()
        {
            if (mapCamera == null || !gameObject.scene.IsValid()) return;
            var prefab = Resources.Load<GameObject>("Shared Arena Player");
            if (prefab == null)
            {
                Debug.LogError("The Shared Arena Player prefab is missing from Resources.", this);
                return;
            }

            RectangleArena player;
            if (Application.IsPlaying(gameObject))
            {
                if (sharedPlayer == null)
                {
                    sharedPlayer = Instantiate(prefab).GetComponent<RectangleArena>();
                    DontDestroyOnLoad(sharedPlayer.gameObject);
                }
                if (activeLevel != null)
                {
                    sharedPlayer.gameObject.SetActive(false);
                    sharedPlayer.UnbindLevel();
                }
                activeLevel = this;
                player = sharedPlayer;
            }
            else
            {
                if (Application.isPlaying) return;
#if UNITY_EDITOR
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
#endif
                editorPlayer = Instantiate(prefab, transform).GetComponent<RectangleArena>();
                editorPlayer.gameObject.hideFlags = HideFlags.DontSave;
                player = editorPlayer;
            }

            player.BindLevel(GetComponent<ProceduralTerrainMap>(), mapCamera, practice,
                playerSpawn, enemyBody, enemyGolem, shieldGoblin, spearGoblin, axeGoblin,
                bossMage, turretPrefab, summonedGolemPrefab);
            player.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (editorPlayer != null)
            {
                DestroyImmediate(editorPlayer.gameObject);
                editorPlayer = null;
            }
            if (activeLevel != this) return;

            activeLevel = null;
            if (sharedPlayer == null) return;
            sharedPlayer.gameObject.SetActive(false);
            sharedPlayer.UnbindLevel();
        }
    }
}
