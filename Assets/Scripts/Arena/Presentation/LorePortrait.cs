using UnityEngine;
using UnityEngine.UI;

namespace WelpTimeToDie.RectanglePrototype
{
    // The title overlay pauses scaled time. Only the displayed rig advances.
    public sealed class LorePortrait : MonoBehaviour
    {
        GameObject model;
        Camera lens;
        RenderTexture target;
        PlayerPhysicsAnimator hero;
        GolemPhysicsAnimator golem;
        BossMagePhysicsAnimator boss;
        GundamPhysicsAnimator trap;
        readonly RectangleFighter fighter = new RectangleFighter { Health = 1, MaxHealth = 1, X = 1000 };
        float clock;

        public void Show(GameObject prefab, FighterClass? character, bool goblin, bool stone)
        {
            model = Instantiate(prefab, new Vector3(fighter.X, 0, 0), Quaternion.identity);
            model.SetActive(true);
            fighter.IsPlayer = character.HasValue;
            fighter.Class = character.GetValueOrDefault();
            if (character.HasValue || goblin)
            {
                hero = model.AddComponent<PlayerPhysicsAnimator>();
                if (goblin)
                {
                    fighter.Goblin = GoblinRole.Shield;
                    hero.ConfigureGoblin(fighter.Goblin);
                }
            }
            else if (stone)
            {
                fighter.IsGolem = true;
                golem = model.AddComponent<GolemPhysicsAnimator>();
            }
            else if (model.TryGetComponent(out boss)) boss.PlaceAtFeet(new Vector2(fighter.X, 0), 1);
            else trap = model.GetComponent<GundamPhysicsAnimator>();
            Animate(0);

            target = new RenderTexture(512, 320, 24) { filterMode = FilterMode.Point };
            GetComponent<RawImage>().texture = target;
            lens = new GameObject("Lore portrait camera").AddComponent<Camera>();
            // Batch tests can create rigs without a graphics device to draw the texture.
            lens.enabled = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            lens.orthographic = true;
            lens.targetTexture = target;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color32(44, 31, 71, 255);
            lens.allowHDR = false;
            FrameModel();
        }

        void FrameModel()
        {
            Bounds? bounds = null;
            foreach (var part in model.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!part.enabled || part.sprite == null || part.forceRenderingOff) continue;
                var box = bounds ?? part.bounds;
                box.Encapsulate(part.bounds);
                bounds = box;
            }
            if (!bounds.HasValue) return;
            var b = bounds.Value;
            lens.transform.position = b.center + Vector3.back * 20;
            lens.orthographicSize = Mathf.Max(0.01f, b.extents.y, b.extents.x / 1.6f) * 1.22f;
        }

        void Start() => FrameModel();

        void Update() => Animate(Time.unscaledDeltaTime);

        void Animate(float dt)
        {
            clock += dt;
            float breath = Mathf.Sin(clock * 2.6f);
            int frame = (int)(clock * 30);
            if (hero != null)
            {
                hero.Show(fighter, frame, false, true, breath);
                hero.Simulate(dt);
            }
            if (golem != null)
            {
                golem.Show(fighter, frame, false, breath);
                golem.Simulate(dt);
            }
            if (boss != null) boss.Simulate(dt);
            if (trap != null)
            {
                trap.SetAim(new Vector2(-1, breath * 0.25f));
                trap.Simulate(dt);
            }
        }

        void OnDisable()
        {
            if (lens != null)
            {
                lens.enabled = false;
                lens.targetTexture = null;
                Destroy(lens.gameObject);
            }
            if (model != null) Destroy(model);
            if (target != null) Destroy(target);
        }
    }
}
