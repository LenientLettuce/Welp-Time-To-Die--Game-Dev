using System;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public enum PlayerBone 
    { 
        Head, UpperSpine, LowerSpine, 
        UpperFrontArm, LowerFrontArm, UpperBackArm, LowerBackArm,
        UpperFrontLeg, LowerFrontLeg, FrontFoot, UpperBackLeg, LowerBackLeg, BackFoot
    }

    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed partial class PlayerPhysicsAnimator : MonoBehaviour
    {
        [Serializable]
        public struct Joint
        {
            public string boneName;
            public float length;
            public float frequency;
            [Range(0, 2)] public float dampingRatio;
            public float gravityScale;
        }

        private sealed class Body
        {
            public Transform Bone;
            public Quaternion BindRotation;
            public Joint Joint;
            public float Angle, Velocity, Target, Acceleration;
        }

        private struct Pose
        {
            public float Head, USpine, LSpine, UFArm, LFArm, UBArm, LBArm, UFLeg, LFLeg, FFoot, UBLeg, LBLeg, BFoot, Hip, Stiffness;
            public float EquipmentAngle;
            public float HipShift, FrontStep, BackStep, FrontLift, BackLift;
            public Pose(
                float head, float uSpine, float lSpine, 
                float uFArm, float lFArm, float uBArm, float lBArm,
                float uFLeg, float lFLeg, float fFoot, float uBLeg, float lBLeg, float bFoot, 
                float hip, float stiffness)
            {
                Head = head; USpine = uSpine; LSpine = lSpine; 
                UFArm = uFArm; LFArm = lFArm; UBArm = uBArm; LBArm = lBArm;
                UFLeg = uFLeg; LFLeg = lFLeg; FFoot = fFoot; UBLeg = uBLeg; LBLeg = lBLeg; BFoot = bFoot;
                Hip = hip; Stiffness = stiffness;
                EquipmentAngle = 0;
                HipShift = FrontStep = BackStep = FrontLift = BackLift = 0;
            }
        }

        private const int MaxSubsteps = 12;
        private const float MaxAngularVelocity = 40f, MaxRootAcceleration = 60f;
        // Increased smoothing to make rapid directional changes less jerky
        private const float VelocitySmoothing = 0.12f; 
        private static readonly Color HurtTint = new Color(1f, 0.55f, 0.55f);
        private static readonly Color DeadTint = new Color(0.5f, 0.5f, 0.55f);
        private static readonly Color BarbarianTint = new Color(1f, 0.80f, 0.22f);
        internal static readonly Color RogueTint = new Color(1f, 0.31f, 0.33f);
        internal static readonly Color HiddenTint = new Color(0.62f, 0.66f, 0.66f);
        internal static readonly Color WizardTint = new Color(0.30f, 0.71f, 1f);
        private Material classMaterial;
        private const int BoneCount = 13;
        
        [Header("Torso & Head")]
        [SerializeField] private Joint head = new Joint { boneName = "head", length = 0.2f, frequency = 3.5f, dampingRatio = 0.4f, gravityScale = 1 };
        [SerializeField] private Joint upperSpine = new Joint { boneName = "upper spine", length = 0.2f, frequency = 2.8f, dampingRatio = 0.6f, gravityScale = 1 };
        [SerializeField] private Joint lowerSpine = new Joint { boneName = "lower spine", length = 0.2f, frequency = 2.5f, dampingRatio = 0.6f, gravityScale = 1 };
        
        [Header("Arms")]
        [SerializeField] private Joint upperLeftArm = new Joint { boneName = "upper left arm", length = 0.2f, frequency = 3.0f, dampingRatio = 0.35f, gravityScale = 1 };
        [SerializeField] private Joint lowerLeftArm = new Joint { boneName = "lower left arm", length = 0.2f, frequency = 3.2f, dampingRatio = 0.3f, gravityScale = 1 };
        [SerializeField] private Joint upperRightArm = new Joint { boneName = "upper right arm", length = 0.2f, frequency = 3.0f, dampingRatio = 0.35f, gravityScale = 1 };
        [SerializeField] private Joint lowerRightArm = new Joint { boneName = "lower right arm", length = 0.2f, frequency = 3.2f, dampingRatio = 0.3f, gravityScale = 1 };

        [Header("Legs")]
        [SerializeField] private Joint upperLeftLeg = new Joint { boneName = "upper left leg", length = 0.25f, frequency = 3.5f, dampingRatio = 0.5f, gravityScale = 1 };
        [SerializeField] private Joint lowerLeftLeg = new Joint { boneName = "lower left leg", length = 0.25f, frequency = 3.8f, dampingRatio = 0.45f, gravityScale = 1 };
        [SerializeField] private Joint leftFoot = new Joint { boneName = "left foot", length = 0.1f, frequency = 4.0f, dampingRatio = 0.6f, gravityScale = 1 };
        [SerializeField] private Joint upperRightLeg = new Joint { boneName = "upper right leg", length = 0.25f, frequency = 3.5f, dampingRatio = 0.5f, gravityScale = 1 };
        [SerializeField] private Joint lowerRightLeg = new Joint { boneName = "lower right leg", length = 0.25f, frequency = 3.8f, dampingRatio = 0.45f, gravityScale = 1 };
        [SerializeField] private Joint rightFoot = new Joint { boneName = "right foot", length = 0.1f, frequency = 4.0f, dampingRatio = 0.6f, gravityScale = 1 };

        [SerializeField] private float hipFrequency = 3.5f;
        [SerializeField, Range(0, 2)] private float hipDampingRatio = 0.5f;
        [SerializeField] private float gravity = 9.81f;
        [SerializeField, Range(30, 480)] private int simulationRate = 120;
        [SerializeField] private float armReaction = 0.15f;
        [SerializeField] private float hitImpulse = 6f;
        [SerializeField, Range(30, 90)] private float groundAngle = 82f;

        private Body[] bodies;
        private Transform rootBone;
        private Vector3 rootBindPosition;
        private SpriteRenderer[] parts;
        private float feetOffset;
        private bool rigMissing;
        private float hip, hipVelocity, hipTarget, stiffness = 1, accumulator;
        private Vector3 lastRootPosition;
        private Vector2 rootVelocity, rootAcceleration;
        private bool hasRootSample, wasAlive = true;
        private int lastFrame = -1, lastHitFrame = -1, deathSide = 1;

        public float BoneOffset(PlayerBone bone)
        {
            if (!EnsureRig()) return 0;
            float degrees = bodies[(int)bone].Angle * Mathf.Rad2Deg;
            return bone == PlayerBone.UpperSpine || bone == PlayerBone.LowerSpine || bone == PlayerBone.Head ? -degrees : degrees;
        }

        private bool awaitingPose;

        // The imported stick figure has a visible default pose at the prefab origin.
        // A newly enabled runtime rig should only appear once combat has placed and tinted it.
        private void OnEnable()
        {
            if (lastFrame >= 0 || goblinRole != GoblinRole.None) return;
            awaitingPose = true;
            foreach (var part in GetComponentsInChildren<SpriteRenderer>(true))
                part.forceRenderingOff = true;
        }

        public void PlaceAtFeet(Vector2 feet, int facing)
        {
            transform.position = new Vector3(feet.x, feet.y + feetOffset, transform.position.z);
            
            Vector3 currentScale = transform.localScale;
            float absScaleX = Mathf.Abs(currentScale.x);
            transform.localScale = new Vector3(facing < 0 ? -absScaleX : absScaleX, currentScale.y, currentScale.z);
        }

        public void Show(RectangleFighter fighter, int frame, bool preview, bool darkBackground = false, float breath = 0)
        {
            if (!EnsureRig()) return;
            PlaceAtFeet(new Vector2(fighter.X, fighter.Y), fighter.Facing);

            if (fighter.IsPlayer)
            {
                float phase = fighter.Move == CombatMove.Dodge ? fighter.Elapsed / 8f : 0;
                var rotation = Quaternion.Euler(0, 0, -fighter.Facing * 360 * phase);
                Vector3 pivot = Vector3.up * 0.55f;
                transform.rotation = rotation;
                transform.position += pivot - rotation * pivot;
            }

            bool discontinuity = lastFrame < 0 || frame < lastFrame;
            if (discontinuity)
            {
                lastHitFrame = -1;
                wasAlive = fighter.IsAlive;
            }
            else if (frame > lastFrame) DetectEvents(fighter, frame);
            
            SetTargets(fighter, frame, breath);
            
            if (discontinuity) SnapToTargets();
            else if (goblinRole != GoblinRole.None) Apply();
            wasAlive = fighter.IsAlive;
            lastFrame = frame;

            Color tint;
            if (fighter.IsPlayer)
            {
                ApplyClassMaterial();
                tint = ClassTint(fighter.Class, darkBackground);
                if (!fighter.IsAlive) tint = Color.Lerp(tint, DeadTint, 0.65f);
                else if (fighter.HurtFlash > 0) tint = Color.Lerp(tint, Color.white, 0.55f);
                else if (fighter.IsHidden) tint = Color.Lerp(tint, HiddenTint, 0.6f);
            }
            else tint = !fighter.IsAlive ? DeadTint : fighter.HurtFlash > 0 ? HurtTint : Color.white;
            if (preview) tint.a = 0.65f;
            foreach (var part in parts)
            {
                if (part == null) continue;
                part.color = tint;
                if (awaitingPose) part.forceRenderingOff = false;
            }
            awaitingPose = false;
            if (goblinWeapon != null) goblinWeapon.gameObject.SetActive(fighter.HasWeapon(frame));
        }

        internal static Color ClassTint(FighterClass fighterClass, bool darkBackground) => fighterClass switch
        {
            FighterClass.Wizard => darkBackground ? new Color32(218, 165, 255, 255) : new Color32(66, 10, 121, 255),
            FighterClass.Rogue => darkBackground ? new Color32(255, 125, 128, 255) : new Color32(155, 6, 31, 255),
            _ => darkBackground ? BarbarianTint : new Color32(137, 71, 0, 255)
        };

        private void ApplyClassMaterial()
        {
            if (classMaterial != null) return;
            var shader = Resources.Load<Shader>("CombatGhost");
            if (shader == null) return;
            classMaterial = new Material(shader) { name = "Player Class Colors", hideFlags = HideFlags.DontSave };
            classMaterial.SetFloat("_DetailFloor", 0.45f);
            foreach (var part in parts)
                if (part != null) part.sharedMaterial = classMaterial;
        }

        private void OnDestroy()
        {
            if (classMaterial != null) Destroy(classMaterial);
        }

        public void Simulate(float deltaTime)
        {
            if (deltaTime <= 0 || !EnsureRig()) return;
            SampleRoot(deltaTime);
            float step = 1f / simulationRate;
            accumulator = Mathf.Min(accumulator + deltaTime, step * MaxSubsteps);
            while (accumulator >= step)
            {
                Step(step);
                Apply();
                accumulator -= step;
            }
        }

        public void ResetRig() { lastFrame = -1; lastHitFrame = -1; hasRootSample = false; }
        
        [NonSerialized] private float[] savedState;
        private Vector3 savedRootPosition, savedLastRoot, savedScale;
        private Quaternion savedRootRotation;
        private Vector2 savedVelocity, savedAcceleration;
        private bool savedHasSample, savedAlive, savedWeaponVisible;
        private int savedFrame, savedHit, savedDeathSide;
        private Color[] savedColors;

        public void BeginPreview()
        {
            if (!EnsureRig() || savedState != null) return;
            savedState = new float[BoneCount * 4 + 7];
            for (int i = 0; i < BoneCount; i++) 
            { 
                savedState[i*4] = bodies[i].Angle; 
                savedState[i*4+1] = bodies[i].Velocity; 
                savedState[i*4+2] = bodies[i].Target; 
                savedState[i*4+3] = bodies[i].Acceleration; 
            }
            int offset = BoneCount * 4;
            savedState[offset] = hip; savedState[offset+1] = hipVelocity; savedState[offset+2] = hipTarget; 
            savedState[offset+3] = stiffness; savedState[offset+4] = accumulator;
            savedState[offset+5] = equipmentAngle; savedState[offset+6] = equipmentTarget;
            savedFootwork = footwork;
            
            savedRootPosition = transform.position; savedScale = transform.localScale; savedLastRoot = lastRootPosition;
            savedRootRotation = transform.rotation;
            savedVelocity = rootVelocity; savedAcceleration = rootAcceleration; savedHasSample = hasRootSample; savedAlive = wasAlive;
            savedFrame = lastFrame; savedHit = lastHitFrame; savedDeathSide = deathSide;
            savedWeaponVisible = goblinWeapon != null && goblinWeapon.gameObject.activeSelf;
            savedColors = new Color[parts.Length]; 
            for (int i = 0; i < parts.Length; i++) savedColors[i] = parts[i].color;
        }

        public void EndPreview()
        {
            if (savedState == null) return;
            for (int i = 0; i < BoneCount; i++) 
            { 
                bodies[i].Angle = savedState[i*4]; 
                bodies[i].Velocity = savedState[i*4+1]; 
                bodies[i].Target = savedState[i*4+2]; 
                bodies[i].Acceleration = savedState[i*4+3]; 
            }
            int offset = BoneCount * 4;
            hip = savedState[offset]; hipVelocity = savedState[offset+1]; hipTarget = savedState[offset+2]; 
            stiffness = savedState[offset+3]; accumulator = savedState[offset+4];
            equipmentAngle = savedState[offset+5]; equipmentTarget = savedState[offset+6];
            footwork = savedFootwork;
            
            transform.position = savedRootPosition; transform.localScale = savedScale; lastRootPosition = savedLastRoot;
            transform.rotation = savedRootRotation;
            rootVelocity = savedVelocity; rootAcceleration = savedAcceleration; hasRootSample = savedHasSample; wasAlive = savedAlive;
            lastFrame = savedFrame; lastHitFrame = savedHit; deathSide = savedDeathSide;
            for (int i = 0; i < parts.Length; i++) parts[i].color = savedColors[i];
            if (goblinWeapon != null) goblinWeapon.gameObject.SetActive(savedWeaponVisible);
            savedState = null; 
            Apply();
        }

        private void DetectEvents(RectangleFighter fighter, int frame)
        {
            if (fighter.HurtFlash == 4 && frame != lastHitFrame)
            {
                lastHitFrame = frame;
                float direction = Mathf.Abs(fighter.VelocityX) > 0.1f ? Mathf.Sign(fighter.VelocityX) : -fighter.Facing;
                float strength = fighter.Stun > 0 || !fighter.IsAlive ? 1f : 0.45f;
                ApplyHit(direction, Mathf.Max(strength, Mathf.InverseLerp(2f, 22f, Mathf.Abs(fighter.VelocityX))));
            }
            if (wasAlive && !fighter.IsAlive)
            {
                var torso = bodies[(int)PlayerBone.LowerSpine];
                deathSide = torso.Angle + torso.Velocity * 0.2f >= 0 ? 1 : -1;
            }
        }

        private void ApplyHit(float direction, float strength)
        {
            float mirror = Mirror();
            float kick = -direction * mirror * hitImpulse * strength;
            
            bodies[(int)PlayerBone.LowerSpine].Velocity += kick;
            bodies[(int)PlayerBone.UpperSpine].Velocity += kick * 1.2f;
            bodies[(int)PlayerBone.Head].Velocity += kick * 1.6f;
            
            bodies[(int)PlayerBone.UpperFrontArm].Velocity += kick * 1.2f;
            bodies[(int)PlayerBone.LowerFrontArm].Velocity += kick * 1.5f;
            bodies[(int)PlayerBone.UpperBackArm].Velocity += kick * 0.8f;
            bodies[(int)PlayerBone.LowerBackArm].Velocity += kick * 1.0f;
            
            hipVelocity -= 0.8f * strength;
        }

        private void SetTargets(RectangleFighter fighter, int frame, float breath)
        {
            if (!fighter.IsAlive)
            {
                footwork.Grounded = false;
                footwork.HipTarget = 0;
                stiffness = 0.2f;
                hipTarget = -0.3f;
                equipmentTarget = -deathSide * 70;
                SetTarget(PlayerBone.LowerSpine, deathSide * groundAngle * Mathf.Deg2Rad);
                SetTarget(PlayerBone.UpperSpine, deathSide * (groundAngle + 10) * Mathf.Deg2Rad);
                SetTarget(PlayerBone.Head, deathSide * 25 * Mathf.Deg2Rad);
                SetTarget(PlayerBone.UpperFrontArm, 0); SetTarget(PlayerBone.LowerFrontArm, 0);
                SetTarget(PlayerBone.UpperBackArm, 0); SetTarget(PlayerBone.LowerBackArm, 0);
                SetTarget(PlayerBone.UpperFrontLeg, 0); SetTarget(PlayerBone.LowerFrontLeg, 0); SetTarget(PlayerBone.FrontFoot, 0);
                SetTarget(PlayerBone.UpperBackLeg, 0); SetTarget(PlayerBone.LowerBackLeg, 0); SetTarget(PlayerBone.BackFoot, 0);
                return;
            }
            var pose = goblinRole == GoblinRole.None ? PoseFor(fighter) : GoblinPose(fighter, frame);
            pose.USpine += 3 * breath;
            pose.Head -= 2 * breath;
            pose.UFArm += 5 * breath;
            pose.UBArm -= 4 * breath;
            stiffness = pose.Stiffness;
            hipTarget = pose.Hip;
            equipmentTarget = pose.EquipmentAngle;
            if (goblinRole != GoblinRole.None)
            {
                footwork.Grounded = fighter.IsGrounded && fighter.Stun == 0;
                footwork.HipTarget = pose.HipShift;
                footwork.Front = new Vector2(pose.FrontStep, pose.FrontLift);
                footwork.Back = new Vector2(pose.BackStep, pose.BackLift);
            }
            SetTarget(PlayerBone.Head, -pose.Head * Mathf.Deg2Rad);
            SetTarget(PlayerBone.UpperSpine, -pose.USpine * Mathf.Deg2Rad);
            SetTarget(PlayerBone.LowerSpine, -pose.LSpine * Mathf.Deg2Rad);
            
            SetTarget(PlayerBone.UpperFrontArm, pose.UFArm * Mathf.Deg2Rad);
            SetTarget(PlayerBone.LowerFrontArm, pose.LFArm * Mathf.Deg2Rad);
            SetTarget(PlayerBone.UpperBackArm, pose.UBArm * Mathf.Deg2Rad);
            SetTarget(PlayerBone.LowerBackArm, pose.LBArm * Mathf.Deg2Rad);
            
            SetTarget(PlayerBone.UpperFrontLeg, pose.UFLeg * Mathf.Deg2Rad);
            SetTarget(PlayerBone.LowerFrontLeg, pose.LFLeg * Mathf.Deg2Rad);
            SetTarget(PlayerBone.FrontFoot, pose.FFoot * Mathf.Deg2Rad);
            SetTarget(PlayerBone.UpperBackLeg, pose.UBLeg * Mathf.Deg2Rad);
            SetTarget(PlayerBone.LowerBackLeg, pose.LBLeg * Mathf.Deg2Rad);
            SetTarget(PlayerBone.BackFoot, pose.BFoot * Mathf.Deg2Rad);
        }

        private void SetTarget(PlayerBone bone, float radians) => bodies[(int)bone].Target = radians;

        private void SampleRoot(float deltaTime)
        {
            Vector3 position = transform.position;
            if (!hasRootSample)
            {
                lastRootPosition = position;
                rootVelocity = rootAcceleration = Vector2.zero;
                hasRootSample = true;
                return;
            }
            Vector2 raw = (position - lastRootPosition) / deltaTime;
            lastRootPosition = position;
            Vector2 smoothed = Vector2.Lerp(rootVelocity, raw, 1 - Mathf.Exp(-deltaTime / VelocitySmoothing));
            rootAcceleration = Vector2.ClampMagnitude((smoothed - rootVelocity) / deltaTime, MaxRootAcceleration);
            rootVelocity = smoothed;
        }

        private void Step(float dt)
        {
            float mirror = Mirror();
            float worldScale = Mathf.Abs(transform.lossyScale.y);
            Vector2 load = new Vector2(0, -gravity) - rootAcceleration;
            
            foreach (var body in bodies)
            {
                float w = 2 * Mathf.PI * body.Joint.frequency * stiffness;
                float spring = w * w * (body.Target - body.Angle) - 2 * body.Joint.dampingRatio * w * body.Velocity;
                Vector2 direction = ((Vector2)body.Bone.TransformVector(Vector3.right)).normalized;
                float length = Mathf.Max(0.05f, body.Joint.length * worldScale);
                float torque = 1.5f / length * (direction.x * load.y - direction.y * load.x);
                body.Acceleration = spring + torque * body.Joint.gravityScale * mirror;
            }
            
            var lSpine = bodies[(int)PlayerBone.LowerSpine];
            var uSpine = bodies[(int)PlayerBone.UpperSpine];
            float armTorque = armReaction * (
                bodies[(int)PlayerBone.UpperFrontArm].Acceleration + 
                bodies[(int)PlayerBone.LowerFrontArm].Acceleration + 
                bodies[(int)PlayerBone.UpperBackArm].Acceleration + 
                bodies[(int)PlayerBone.LowerBackArm].Acceleration);
            
            lSpine.Acceleration -= armTorque * 0.5f;
            uSpine.Acceleration -= armTorque * 0.5f;
            
            foreach (var body in bodies)
            {
                body.Velocity = Mathf.Clamp(body.Velocity + body.Acceleration * dt, -MaxAngularVelocity, MaxAngularVelocity);
                body.Angle += body.Velocity * dt;
            }
            
            float limit = groundAngle * Mathf.Deg2Rad;
            if (Mathf.Abs(lSpine.Angle) > limit)
            {
                float side = Mathf.Sign(lSpine.Angle);
                lSpine.Angle = side * limit;
                if (lSpine.Velocity * side > 0) lSpine.Velocity *= -0.25f;
            }
            
            float hw = 2 * Mathf.PI * hipFrequency * Mathf.Max(0.5f, stiffness);
            hipVelocity += (hw * hw * (hipTarget - hip) - 2 * hipDampingRatio * hw * hipVelocity) * dt;
            hip += hipVelocity * dt;
            equipmentAngle = Mathf.Lerp(equipmentAngle, equipmentTarget, 1 - Mathf.Exp(-30 * dt));
            if (goblinRole != GoblinRole.None)
            {
                footwork.HipVelocity += (hw * hw * (footwork.HipTarget - footwork.HipShift) -
                    2 * hipDampingRatio * hw * footwork.HipVelocity) * dt;
                footwork.HipShift += footwork.HipVelocity * dt;
            }
        }

        private void Apply()
        {
            foreach (var body in bodies)
                body.Bone.localRotation = body.BindRotation * Quaternion.Euler(0, 0, body.Angle * Mathf.Rad2Deg);
            
            if (rootBone != null)
            {
                rootBone.localPosition = rootBindPosition + new Vector3(footwork.HipShift, hip, 0);

                // Floor constraint: Ensure the lowest part of the legs never penetrates the floor
                float floorY = transform.position.y - feetOffset;
                if (footwork.Grounded) ApplyGoblinFootwork(floorY);
                float minFootY = Mathf.Min(
                    bodies[(int)PlayerBone.FrontFoot].Bone.position.y,
                    bodies[(int)PlayerBone.BackFoot].Bone.position.y,
                    bodies[(int)PlayerBone.LowerFrontLeg].Bone.position.y,
                    bodies[(int)PlayerBone.LowerBackLeg].Bone.position.y
                );
                if (goblinRole != GoblinRole.None)
                    minFootY = Mathf.Min(minFootY, GoblinToeY(PlayerBone.FrontFoot), GoblinToeY(PlayerBone.BackFoot));
                
                // If any foot/leg bone dips below the terrain's mathematical surface, push the root up
                if (minFootY < floorY)
                {
                    rootBone.position += Vector3.up * (floorY - minFootY);
                }
            }
            ApplyGoblinEquipment();
        }

        private void SnapToTargets()
        {
            foreach (var body in bodies) { body.Angle = body.Target; body.Velocity = 0; }
            hip = hipTarget;
            equipmentAngle = equipmentTarget;
            footwork.HipShift = footwork.HipTarget;
            footwork.HipVelocity = 0;
            hipVelocity = 0;
            accumulator = 0;
            hasRootSample = false;
            Apply();
        }

        private float Mirror() => Mathf.Sign(transform.lossyScale.x) * Mathf.Sign(transform.lossyScale.y);

        private bool EnsureRig()
        {
            if (bodies != null) return true;
            if (rigMissing) return false;
            
            Transform headT = FindBone(transform, head.boneName);
            Transform uSpineT = FindBone(transform, upperSpine.boneName);
            Transform lSpineT = FindBone(transform, lowerSpine.boneName);
            
            Transform uLeftArmT = FindBone(transform, upperLeftArm.boneName);
            Transform lLeftArmT = FindBone(transform, lowerLeftArm.boneName);
            Transform uRightArmT = FindBone(transform, upperRightArm.boneName);
            Transform lRightArmT = FindBone(transform, lowerRightArm.boneName);

            Transform uLeftLegT = FindBone(transform, upperLeftLeg.boneName);
            Transform lLeftLegT = FindBone(transform, lowerLeftLeg.boneName);
            Transform lFootT = FindBone(transform, leftFoot.boneName);
            Transform uRightLegT = FindBone(transform, upperRightLeg.boneName);
            Transform lRightLegT = FindBone(transform, lowerRightLeg.boneName);
            Transform rFootT = FindBone(transform, rightFoot.boneName);

            if (headT == null || uSpineT == null || lSpineT == null || 
                uLeftArmT == null || lLeftArmT == null || uRightArmT == null || lRightArmT == null ||
                uLeftLegT == null || lLeftLegT == null || lFootT == null || 
                uRightLegT == null || lRightLegT == null || rFootT == null)
            {
                rigMissing = true;
                Debug.LogError($"{name}: PlayerPhysicsAnimator could not find all 13 required bones.", this);
                return false;
            }

            bool rightLeads = goblinRole == GoblinRole.None &&
                transform.InverseTransformPoint(uRightArmT.position).x >= transform.InverseTransformPoint(uLeftArmT.position).x;
            
            bodies = new Body[BoneCount];
            bodies[(int)PlayerBone.Head] = CreateBody(headT, head);
            bodies[(int)PlayerBone.UpperSpine] = CreateBody(uSpineT, upperSpine);
            bodies[(int)PlayerBone.LowerSpine] = CreateBody(lSpineT, lowerSpine);
            
            bodies[(int)PlayerBone.UpperFrontArm] = rightLeads ? CreateBody(uRightArmT, upperRightArm) : CreateBody(uLeftArmT, upperLeftArm);
            bodies[(int)PlayerBone.LowerFrontArm] = rightLeads ? CreateBody(lRightArmT, lowerRightArm) : CreateBody(lLeftArmT, lowerLeftArm);
            bodies[(int)PlayerBone.UpperBackArm] = rightLeads ? CreateBody(uLeftArmT, upperLeftArm) : CreateBody(uRightArmT, upperRightArm);
            bodies[(int)PlayerBone.LowerBackArm] = rightLeads ? CreateBody(lLeftArmT, lowerLeftArm) : CreateBody(lRightArmT, lowerRightArm);

            bodies[(int)PlayerBone.UpperFrontLeg] = rightLeads ? CreateBody(uRightLegT, upperRightLeg) : CreateBody(uLeftLegT, upperLeftLeg);
            bodies[(int)PlayerBone.LowerFrontLeg] = rightLeads ? CreateBody(lRightLegT, lowerRightLeg) : CreateBody(lLeftLegT, lowerLeftLeg);
            bodies[(int)PlayerBone.FrontFoot] = rightLeads ? CreateBody(rFootT, rightFoot) : CreateBody(lFootT, leftFoot);
            
            bodies[(int)PlayerBone.UpperBackLeg] = rightLeads ? CreateBody(uLeftLegT, upperLeftLeg) : CreateBody(uRightLegT, upperRightLeg);
            bodies[(int)PlayerBone.LowerBackLeg] = rightLeads ? CreateBody(lLeftLegT, lowerLeftLeg) : CreateBody(lRightLegT, lowerRightLeg);
            bodies[(int)PlayerBone.BackFoot] = rightLeads ? CreateBody(lFootT, leftFoot) : CreateBody(rFootT, rightFoot);

            rootBone = lSpineT; 
            rootBindPosition = lSpineT.localPosition;
            if (goblinRole != GoblinRole.None) CacheGoblinLegs();
            
            parts = GetComponentsInChildren<SpriteRenderer>(true);
            
            if (TryGetComponent(out Animator animator) && animator.enabled && animator.runtimeAnimatorController != null)
            {
                animator.enabled = false;
            }
            return true;
        }

        private static Body CreateBody(Transform bone, Joint joint)
            => new Body { Bone = bone, BindRotation = bone.localRotation, Joint = joint };

        private static Transform FindBone(Transform parent, string boneName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == boneName) return child;
                var found = FindBone(child, boneName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
