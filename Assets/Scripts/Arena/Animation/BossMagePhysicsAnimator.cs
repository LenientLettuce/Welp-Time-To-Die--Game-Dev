using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    [DisallowMultipleComponent]
    public sealed class BossMagePhysicsAnimator : MonoBehaviour
    {
        private const int ArmsPerSide = 3;
        private const int LegsPerSide = 6;
        private const int HookedLeg = 5;

        [SerializeField] private bool simulateAutomatically = true;
        [SerializeField] private float feetOffset = -0.09f;

        private readonly Joint[] arms = new Joint[2 * ArmsPerSide];
        private readonly Joint[] forearms = new Joint[2 * ArmsPerSide];
        private readonly Joint[] legs = new Joint[2 * LegsPerSide];
        private readonly Joint[] shins = new Joint[2 * LegsPerSide];
        private readonly Joint[] feet = new Joint[2];
        private readonly Joint[] necks = new Joint[2];
        private readonly Joint[] heads = new Joint[2];
        private readonly Joint[] hips = new Joint[2];
        private Joint lowerSpine;
        private Joint upperSpine;
        private Vector3 spinePosition;
        private bool bound;
        private float elapsed;
        private float gait;
        private float motionTarget;
        private float motion;
        private float cast;
        private float collapse;
        private float hit;
        private bool casting;
        private bool dead;

        public void PlaceAtFeet(Vector2 feet, int facing)
        {
            Vector3 scale = transform.localScale;
            scale.x = facing > 0 ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
            transform.localScale = scale;
            transform.position = new Vector3(feet.x, feet.y + feetOffset * Mathf.Abs(transform.lossyScale.y), transform.position.z);
        }

        private float strike, slam, clutch;
        internal void Show(RectangleFighter fighter)
        {
            PlaceAtFeet(new Vector2(fighter.X, fighter.Y), fighter.Facing);
            SetMotion(Mathf.Abs(fighter.VelocityX) / 7f);
            var move = fighter.Move;
            var spec = RectangleCombat.Spec(fighter, move);
            SetCasting((move is CombatMove.Summon or CombatMove.Special or CombatMove.MagicHit)
                && fighter.Elapsed <= spec.Startup);
            float extension = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(spec.Startup - 4, spec.Startup, fighter.Elapsed))
                * Mathf.InverseLerp(spec.Duration, spec.Startup + 2, fighter.Elapsed);
            strike = move == CombatMove.Punch ? extension : 0;
            clutch = move == CombatMove.Grab ? extension : 0;
            slam = move == CombatMove.Stomp ? extension : 0;
            if (!fighter.IsAlive) PlayDeath();
            else if (fighter.HurtFlash == 4) PlayHit(fighter.VelocityX);
        }

        public void SetMotion(float amount) => motionTarget = Mathf.Clamp01(amount);
        public void SetCasting(bool active) => casting = active;

        public void PlayHit(float worldDirection)
        {
            if (!dead)
                hit = Mathf.Sign(worldDirection * transform.lossyScale.x);
        }

        public void PlayDeath() => dead = true;

        public void ResetRig()
        {
            elapsed = gait = motion = motionTarget = cast = collapse = hit = 0f;
            casting = dead = false;
            strike = slam = clutch = 0;
            if (!bound) return;

            lowerSpine.Bone.localPosition = spinePosition;
            lowerSpine.Set(0f);
            upperSpine.Set(0f);
            ResetJoints(necks);
            ResetJoints(heads);
            ResetJoints(hips);
            ResetJoints(arms);
            ResetJoints(forearms);
            ResetJoints(legs);
            ResetJoints(shins);
            ResetJoints(feet);
        }

        private static void ResetJoints(Joint[] joints)
        {
            foreach (Joint joint in joints)
                joint.Set(0f);
        }

        private void Awake() => BindRig();

        private void LateUpdate()
        {
            if (simulateAutomatically)
                Simulate(Time.deltaTime);
        }

        public void Simulate(float deltaTime)
        {
            if (!bound || deltaTime <= 0f) return;

            elapsed += deltaTime;
            motion = Mathf.MoveTowards(motion, dead ? 0f : motionTarget, 5f * deltaTime);
            gait += deltaTime * Mathf.Lerp(5f, 11f, motion);
            cast = Mathf.MoveTowards(cast, casting && !dead ? 1f : 0f, 4f * deltaTime);
            collapse = Mathf.MoveTowards(collapse, dead ? 1f : 0f, 2.4f * deltaTime);
            hit = Mathf.MoveTowards(hit, 0f, 4.5f * deltaTime);
            ApplyPose();
        }

        private void ApplyPose()
        {
            float down = Mathf.SmoothStep(0f, 1f, collapse);
            float standing = 1f - down;
            float breath = Mathf.Sin(elapsed * 2.5f) * standing;
            float step = Mathf.Cos(gait * 2f) * motion * standing;
            lowerSpine.Bone.localPosition = spinePosition + Vector3.up * (0.007f * breath + 0.008f * step - 0.05f * down - 0.12f * slam);
            lowerSpine.Set(1.8f * breath + 3.5f * hit - 14f * down);
            upperSpine.Set(-2f * breath + 7f * cast + 12f * strike + 16f * slam + 8f * hit + 10f * down);

            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1f : -1f;
                float nod = Mathf.Sin(elapsed * 2.2f + side * 1.7f) * standing;
                necks[side].Set(3f * nod + 4f * cast + 4f * hit - 12f * down);
                heads[side].Set(-5f * nod + (6f + 5f * sign) * cast + 7f * hit + (8f + 7f * sign) * down);
                hips[side].Set(sign * (1.5f * step + 8f * down));

                for (int i = 0; i < ArmsPerSide; i++)
                {
                    int arm = side * ArmsPerSide + i;
                    float sway = Mathf.Sin(elapsed * 3.1f - i * 0.65f + side * 0.9f) * standing;
                    float thrust = (i == 1 ? 32 : 8) * strike + 22 * clutch - 34 * slam;
                    arms[arm].Set(thrust + 3f * sway + (10f + 9f * i + 3f * sign) * cast + 5f * hit - (18f + 5f * i) * down);
                    forearms[arm].Set(-thrust * 0.65f + 24 * clutch - 5f * sway - (6f + 5f * i) * cast + 7f * hit + 14f * down);
                }

                for (int i = 0; i < LegsPerSide; i++)
                {
                    int leg = side * LegsPerSide + i;
                    float phase = gait + i * 2.1f + side * Mathf.PI;
                    float sweep = Mathf.Sin(phase) * motion * standing;
                    float lift = Mathf.Max(0f, Mathf.Cos(phase)) * motion * standing;
                    float bend = i < LegsPerSide / 2 ? -1f : 1f;
                    legs[leg].Set(bend * (2f * breath + 9f * sweep + 14f * down));
                    shins[leg].Set(bend * (-2f * breath - 15f * lift - 17f * down));
                    if (i == HookedLeg - 1)
                        feet[side].Set(bend * (3f * lift + 5f * down));
                }
            }
        }

        private void BindRig()
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
                bones.TryAdd(bone.name, bone);

            try
            {
                lowerSpine = new Joint(bones["lower spine"]);
                upperSpine = new Joint(bones["upper spine"]);
                spinePosition = lowerSpine.Bone.localPosition;
                for (int side = 0; side < 2; side++)
                {
                    string name = side == 0 ? "left" : "right";
                    necks[side] = new Joint(bones[$"{name} neck"]);
                    heads[side] = new Joint(bones[$"{name} head"]);
                    hips[side] = new Joint(bones[$"{name} hip"]);
                    feet[side] = new Joint(bones[$"{name} foot {HookedLeg}"]);
                    for (int i = 0; i < ArmsPerSide; i++)
                    {
                        int arm = side * ArmsPerSide + i;
                        arms[arm] = new Joint(bones[$"upper {name} arm {i + 1}"]);
                        forearms[arm] = new Joint(bones[$"lower {name} arm {i + 1}"]);
                    }
                    for (int i = 0; i < LegsPerSide; i++)
                    {
                        int leg = side * LegsPerSide + i;
                        legs[leg] = new Joint(bones[$"upper {name} leg {i + 1}"]);
                        shins[leg] = new Joint(bones[$"lower {name} leg {i + 1}"]);
                    }
                }
                bound = true;
            }
            catch (KeyNotFoundException error)
            {
                Debug.LogError($"{nameof(BossMagePhysicsAnimator)} requires the Boss_Mage skeleton. {error.Message}", this);
            }
        }

        private readonly struct Joint
        {
            public readonly Transform Bone;
            private readonly Quaternion bindRotation;

            public Joint(Transform bone)
            {
                Bone = bone;
                bindRotation = bone.localRotation;
            }

            public void Set(float angle) => Bone.localRotation = bindRotation * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
