using System;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    [DisallowMultipleComponent]
    public sealed class GundamPhysicsAnimator : MonoBehaviour
    {
        private enum Life { Alive, Falling, Spent }

        private const int SparkCount = 18;
        private const float BlastDuration = 0.56f;
        private static readonly Color HotSpark = new Color(1f, 0.95f, 0.78f);
        private static readonly Color ColdSpark = new Color(0.44f, 0.92f, 1f);
        private static readonly Color Ember = new Color(1f, 0.30f, 0.09f, 0f);

        [SerializeField] private bool simulateAutomatically = true;
        [SerializeField] private LayerMask groundLayers = Physics2D.DefaultRaycastLayers;
        [SerializeField] private Transform turretBase;
        [SerializeField] private Transform head;
        [SerializeField] private Transform debrisBone;
        [SerializeField] private SpriteRenderer activeBody;
        [SerializeField] private SpriteRenderer shatteredBody;
        [SerializeField] private SpriteRenderer debris;

        private Rigidbody2D fallBody;
        private Collider2D fallCollider;
        private Quaternion baseBind;
        private Quaternion headBind;
        private Quaternion debrisBind;
        private Vector3 debrisPosition;
        private Color debrisColor;
        private Life life;
        private bool headBroken;
        private bool bound;
        private float aim;
        private float targetAim;
        private float aimVelocity;
        private float recoil;
        private float damageJolt;
        private float deathTime;
        private float tumbleDirection;
        private Vector3 debrisOrigin;
        private SpriteRenderer[] sparks;
        private Sprite sparkSprite;
        private Vector3 burstOrigin;
        private float burstAge;
        private float burstDuration;
        private int liveSparks;
        private bool isBlast;

        public bool CanFire => life == Life.Alive && !headBroken;
        public bool HeadBroken => headBroken;
        public bool HasExploded => life == Life.Spent;
        public event Action<Vector2> Exploded;

        private void Awake()
        {
            if (!turretBase || !head || !debrisBone || !activeBody || !shatteredBody || !debris)
            {
                Debug.LogError($"{nameof(GundamPhysicsAnimator)} needs the bones and layers wired on the Gundam prefab.", this);
                return;
            }

            bound = true;
            TryGetComponent(out fallBody);
            TryGetComponent(out fallCollider);
            baseBind = turretBase.localRotation;
            headBind = head.localRotation;
            debrisBind = debrisBone.localRotation;
            debrisPosition = debrisBone.localPosition;
            debrisColor = debris.color;
            ResetRig();
        }

        private void LateUpdate()
        {
            if (simulateAutomatically)
                Simulate(Time.deltaTime);
        }

        // The turn simulation owns collision, recoil and the detached head's trajectory.
        internal void Show(RectangleFighter fighter)
        {
            simulateAutomatically = false;
            if (fallBody) fallBody.simulated = false;
            if (fallCollider) fallCollider.enabled = false;
            float scale = fighter.BodyHeight / activeBody.sprite.bounds.size.y;
            transform.localScale = new Vector3(-fighter.Facing * scale, scale, 1);
            // The painted body begins 15 pixels above the 64px document's bottom pivot.
            transform.position = new Vector3(fighter.X + fighter.Facing * 0.105f * scale,
                fighter.Y - 0.15f * scale, 0);
            life = fighter.IsAlive ? Life.Alive : Life.Falling;
            headBroken = fighter.VisorFalling;
            UpdateRenderers();
            var direction = new Vector2(fighter.AimX, fighter.AimY);
            float incline = Vector2.SignedAngle(Vector2.left, transform.InverseTransformVector(direction));
            float kick = fighter.Move == CombatMove.Pulse
                ? Mathf.Clamp01(1 - Mathf.Abs(fighter.Elapsed - RectangleCombat.Spec(fighter, fighter.Move).Startup) / 3f) : 0;
            head.localRotation = headBind * Quaternion.Euler(0, 0, Mathf.Clamp(incline, -40, 40) - 10 * kick);
            float tilt = fighter.IsTurretWreck ? Mathf.Lerp(8, 28, 1 - fighter.HurtFlash / 4f)
                : headBroken ? 22 : 5 * kick;
            turretBase.localRotation = baseBind * Quaternion.Euler(0, 0, tilt);
            activeBody.color = fighter.HurtFlash > 0 ? new Color(1, 0.45f, 0.3f)
                : fighter.IsTurretWreck ? new Color(0.63f, 0.63f, 0.67f) : Color.white;
        }

        internal Sprite HeadSprite => debris.sprite;

        public void SetAim(Vector2 worldDirection)
        {
            if (!CanFire || worldDirection.sqrMagnitude < 0.0001f) return;
            targetAim = Vector2.SignedAngle(Vector2.left, transform.InverseTransformVector(worldDirection));
        }

        public bool TryPlayRecoil()
        {
            if (!CanFire) return false;
            recoil = 1f;
            return true;
        }

        public void NotifyPlayerHit()
        {
            if (!bound || !CanFire) return;
            headBroken = true;
            targetAim = aim;
            damageJolt = 1f;
            UpdateRenderers();
            StartBurst(head.position, false);
        }

        public void PlayDeath(Vector2 velocity = default)
        {
            if (!bound || life != Life.Alive) return;
            life = Life.Falling;
            targetAim = aim;
            deathTime = 0f;
            tumbleDirection = velocity.x < 0f ? 1f : -1f;
            if (fallBody)
            {
                fallBody.bodyType = RigidbodyType2D.Dynamic;
                fallBody.linearVelocity = velocity;
            }
        }

        // The arena can report ground contact directly when it owns enemy movement.
        public void NotifyGroundContact(Vector2 point)
        {
            if (!bound || life != Life.Falling) return;
            life = Life.Spent;
            FreezeBody();
            if (fallCollider) fallCollider.enabled = false;
            debrisOrigin = head.position;
            debrisBone.position = debrisOrigin;
            debris.color = debrisColor;
            UpdateRenderers();
            StartBurst(new Vector3(point.x, point.y, transform.position.z), true);
            Exploded?.Invoke(point);
        }

        private void OnCollisionEnter2D(Collision2D collision) => CheckGroundContact(collision);
        private void OnCollisionStay2D(Collision2D collision) => CheckGroundContact(collision);

        private void CheckGroundContact(Collision2D collision)
        {
            if (life != Life.Falling || (groundLayers.value & (1 << collision.gameObject.layer)) == 0) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint2D contact = collision.GetContact(i);
                if (contact.normal.y <= 0.5f) continue;
                NotifyGroundContact(contact.point);
                return;
            }
        }

        public void Simulate(float deltaTime)
        {
            if (!bound || deltaTime <= 0f) return;

            if (life != Life.Spent)
            {
                aim = Mathf.SmoothDampAngle(aim, targetAim, ref aimVelocity, 0.12f, 650f, deltaTime);
                recoil = Mathf.MoveTowards(recoil, 0f, 5f * deltaTime);
                damageJolt = Mathf.MoveTowards(damageJolt, 0f, 3.5f * deltaTime);
                if (life == Life.Falling) deathTime += deltaTime;
                float wobble = Mathf.Sin(damageJolt * 13f) * damageJolt * 14f;
                head.localRotation = headBind * Quaternion.Euler(0f, 0f, aim - 8f * recoil + wobble);
                float tumble = tumbleDirection * Mathf.Min(deathTime * 140f, 65f);
                turretBase.localRotation = baseBind * Quaternion.Euler(0f, 0f, 3f * recoil + tumble);
            }

            UpdateBurst(deltaTime);
            if (life == Life.Spent && debris.enabled)
            {
                float t = Mathf.Clamp01(burstAge / BlastDuration);
                debrisBone.position = debrisOrigin + new Vector3(tumbleDirection * 0.21f * t, 0.75f * t * (1f - t));
                debrisBone.localRotation = debrisBind * Quaternion.Euler(0f, 0f, tumbleDirection * t * 225f);
                var fade = debrisColor;
                fade.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t));
                debris.color = fade;
                debris.enabled = t < 1f;
            }
        }

        public void ResetRig()
        {
            if (!bound) return;
            FreezeBody();
            if (fallCollider) fallCollider.enabled = true;
            life = Life.Alive;
            headBroken = false;
            aim = targetAim = aimVelocity = recoil = damageJolt = deathTime = 0f;
            turretBase.localRotation = baseBind;
            head.localRotation = headBind;
            debrisBone.localPosition = debrisPosition;
            debrisBone.localRotation = debrisBind;
            debris.color = debrisColor;
            UpdateRenderers();
            HideSparks();
        }

        private void FreezeBody()
        {
            if (!fallBody) return;
            fallBody.linearVelocity = Vector2.zero;
            fallBody.angularVelocity = 0f;
            fallBody.bodyType = RigidbodyType2D.Kinematic;
        }

        private void UpdateRenderers()
        {
            activeBody.enabled = life != Life.Spent && !headBroken;
            shatteredBody.enabled = life != Life.Spent && headBroken;
            debris.enabled = life == Life.Spent;
        }

        private void StartBurst(Vector3 origin, bool blast)
        {
            if (sparks == null)
            {
                sparkSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                    new Vector2(0.5f, 0.5f), activeBody.sprite.pixelsPerUnit);
                sparks = new SpriteRenderer[SparkCount];
                for (int i = 0; i < sparks.Length; i++)
                {
                    var piece = new GameObject("spark");
                    piece.transform.SetParent(transform, false);
                    var renderer = piece.AddComponent<SpriteRenderer>();
                    renderer.sprite = sparkSprite;
                    renderer.sharedMaterial = activeBody.sharedMaterial;
                    renderer.sortingLayerID = activeBody.sortingLayerID;
                    renderer.sortingOrder = activeBody.sortingOrder + 3;
                    renderer.enabled = false;
                    sparks[i] = renderer;
                }
            }
            HideSparks();
            burstOrigin = origin;
            burstAge = 0f;
            burstDuration = blast ? BlastDuration : 0.28f;
            liveSparks = blast ? SparkCount : 7;
            isBlast = blast;
            UpdateBurst(0f);
        }

        private void UpdateBurst(float deltaTime)
        {
            if (liveSparks == 0) return;
            burstAge += deltaTime;
            float t = burstAge / burstDuration;
            if (t >= 1f)
            {
                HideSparks();
                return;
            }

            for (int i = 0; i < liveSparks; i++)
            {
                float angle = i * 2.39996f;
                float reach = (isBlast ? 0.48f : 0.22f) * (0.65f + 0.14f * (i % 5));
                float lift = isBlast ? Mathf.Abs(Mathf.Sin(angle)) + 0.25f : Mathf.Sin(angle);
                var spark = sparks[i];
                spark.enabled = true;
                spark.transform.position = burstOrigin + new Vector3(Mathf.Cos(angle) * t, lift * t - 0.55f * t * t) * reach;
                spark.transform.localScale = Vector3.one * ((i % 3 + 1f) * Mathf.Lerp(2f, 0.6f, t));
                spark.color = Color.Lerp(isBlast ? HotSpark : ColdSpark, Ember, t);
            }
        }

        private void HideSparks()
        {
            if (sparks != null)
            {
                for (int i = 0; i < liveSparks; i++)
                    sparks[i].enabled = false;
            }
            liveSparks = 0;
        }

        private void OnDestroy()
        {
            if (sparkSprite) Destroy(sparkSprite);
        }
    }
}
