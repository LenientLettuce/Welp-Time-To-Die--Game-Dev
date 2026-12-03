using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class PlayerPhysicsAnimator
    {
        private const float GoblinGripLength = 0.1918f;
        private SpriteRenderer goblinWeapon;
        private GoblinRole goblinRole;
        private Vector3 equipmentGripOffset;
        private float equipmentAngle, equipmentTarget;
        private GoblinLeg frontLeg, backLeg;
        private GoblinFootwork footwork, savedFootwork;

        private struct GoblinLeg
        {
            public Transform Thigh, Shin, Foot;
            public float ThighLength, ShinLength, ToeLength, RestToeX, KneeSide;
        }

        private struct GoblinFootwork
        {
            public bool Grounded;
            public Vector2 Front, Back;
            public float HipShift, HipTarget, HipVelocity;
        }

        internal void ConfigureGoblin(GoblinRole role)
        {
            goblinRole = role;
            upperSpine.boneName = "upper torso";
            lowerSpine.boneName = "lower torso";
            leftFoot.length = 0.131f;
            rightFoot.length = 0.119f;
            armReaction = 0.045f;
            hipFrequency = 5;
            hipDampingRatio = 0.85f;
            TuneGoblinJoint(ref head, 5.5f, 0.25f);
            TuneGoblinJoint(ref upperSpine, 5.5f, 0.25f);
            TuneGoblinJoint(ref lowerSpine, 5.5f, 0.25f);
            TuneGoblinJoint(ref upperLeftArm, 8, 0.14f);
            TuneGoblinJoint(ref lowerLeftArm, 8, 0.14f);
            TuneGoblinJoint(ref upperRightArm, 6, 0.25f);
            TuneGoblinJoint(ref lowerRightArm, 6, 0.25f);
            TuneGoblinJoint(ref upperLeftLeg, 7, 0.28f);
            TuneGoblinJoint(ref lowerLeftLeg, 7, 0.28f);
            TuneGoblinJoint(ref upperRightLeg, 7, 0.28f);
            TuneGoblinJoint(ref lowerRightLeg, 7, 0.28f);
            TuneGoblinJoint(ref leftFoot, 7, 0.28f);
            TuneGoblinJoint(ref rightFoot, 7, 0.28f);

            string weaponName = role == GoblinRole.Axe ? "Axe" : role == GoblinRole.Spear ? "Spear" : "Sheild";
            SpriteRenderer importedWeapon = null;
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            int frontOrder = 0;
            foreach (var part in GetComponentsInChildren<SpriteRenderer>())
            {
                if (part.sprite == null) continue;
                frontOrder = Mathf.Max(frontOrder, part.sortingOrder);
                if (part.sprite.name == weaponName)
                {
                    importedWeapon = part;
                    continue;
                }
                bottom = Mathf.Min(bottom, part.bounds.min.y);
                top = Mathf.Max(top, part.bounds.max.y);
            }
            if (top > bottom)
            {
                float scale = RectangleFighter.BaseHeight / (top - bottom);
                var size = transform.localScale;
                transform.localScale = new Vector3(size.x * scale, size.y * scale, size.z);
                feetOffset = (transform.position.y - bottom) * scale;
            }
            if (importedWeapon == null) return;

            // The imported shield and axe sit behind the grip. Reuse their art on a rigid hand mount.
            var held = new GameObject(role == GoblinRole.Shield ? "Held Shield" : $"Held {role}");
            held.layer = importedWeapon.gameObject.layer;
            held.transform.SetParent(transform, false);
            goblinWeapon = held.AddComponent<SpriteRenderer>();
            goblinWeapon.sprite = importedWeapon.sprite;
            goblinWeapon.sharedMaterial = importedWeapon.sharedMaterial;
            goblinWeapon.sortingLayerID = importedWeapon.sortingLayerID;
            goblinWeapon.sortingOrder = frontOrder + 1;
            importedWeapon.gameObject.SetActive(false);
            equipmentGripOffset = role switch
            {
                GoblinRole.Shield => new Vector3(0.065f, 0.045f),
                GoblinRole.Spear => new Vector3(0, 0.28f),
                _ => new Vector3(0, 0.105f)
            };
        }

        internal Sprite WeaponSprite => goblinWeapon != null ? goblinWeapon.sprite : null;

        private static void TuneGoblinJoint(ref Joint joint, float frequency, float gravityScale)
        {
            joint.frequency = frequency;
            joint.dampingRatio = 0.82f;
            joint.gravityScale = gravityScale;
        }

        private void ApplyGoblinEquipment()
        {
            if (goblinWeapon == null) return;
            var forearm = bodies[(int)PlayerBone.LowerFrontArm];
            var upperArm = bodies[(int)PlayerBone.UpperFrontArm];
            Vector3 hand = transform.InverseTransformPoint(forearm.Bone.TransformPoint(Vector3.right * GoblinGripLength));
            float armLag = (forearm.Angle - forearm.Target + upperArm.Angle - upperArm.Target) * Mathf.Rad2Deg;
            float follow = goblinRole == GoblinRole.Shield ? 0.13f : 0.65f;
            var rotation = Quaternion.Euler(0, 0, equipmentAngle + Mathf.Clamp(armLag, -65, 65) * follow);
            goblinWeapon.transform.SetLocalPositionAndRotation(hand + rotation * equipmentGripOffset, rotation);
        }

        private void CacheGoblinLegs()
        {
            frontLeg = ReadGoblinLeg(PlayerBone.UpperFrontLeg, PlayerBone.LowerFrontLeg, PlayerBone.FrontFoot);
            backLeg = ReadGoblinLeg(PlayerBone.UpperBackLeg, PlayerBone.LowerBackLeg, PlayerBone.BackFoot);
        }

        private GoblinLeg ReadGoblinLeg(PlayerBone upper, PlayerBone lower, PlayerBone foot)
        {
            var thigh = bodies[(int)upper].Bone;
            var shin = bodies[(int)lower].Bone;
            var ankle = bodies[(int)foot];
            Vector3 hipPoint = transform.InverseTransformPoint(thigh.position);
            Vector3 kneePoint = transform.InverseTransformPoint(shin.position);
            Vector3 anklePoint = transform.InverseTransformPoint(ankle.Bone.position);
            Vector3 toe = transform.InverseTransformPoint(ankle.Bone.TransformPoint(Vector3.right * ankle.Joint.length));
            return new GoblinLeg
            {
                Thigh = thigh, Shin = shin, Foot = ankle.Bone,
                ThighLength = Vector2.Distance(hipPoint, kneePoint), ShinLength = Vector2.Distance(kneePoint, anklePoint),
                ToeLength = Vector2.Distance(anklePoint, toe), RestToeX = toe.x,
                KneeSide = Mathf.Sign(Vector3.Cross(anklePoint - hipPoint, kneePoint - hipPoint).z)
            };
        }

        private void ApplyGoblinFootwork(float floorY)
        {
            float ground = transform.InverseTransformPoint(new Vector3(transform.position.x, floorY, transform.position.z)).y;
            PlaceGoblinFoot(frontLeg, footwork.Front, ground);
            PlaceGoblinFoot(backLeg, footwork.Back, ground);
        }

        private void PlaceGoblinFoot(GoblinLeg leg, Vector2 step, float ground)
        {
            Vector2 hipPoint = transform.InverseTransformPoint(leg.Thigh.position);
            Vector2 toeTarget = new Vector2(leg.RestToeX + step.x, ground + step.y);
            var toeDirection = (Vector2)(Quaternion.Euler(0, 0, Mathf.Clamp(-step.y * 100, -22, 0)) * Vector3.right);
            Vector2 ankleTarget = toeTarget - toeDirection * leg.ToeLength;
            Vector2 delta = ankleTarget - hipPoint;
            Vector2 along = delta.sqrMagnitude > 0.000001f ? delta.normalized : Vector2.down;
            float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(leg.ThighLength - leg.ShinLength) + 0.001f,
                leg.ThighLength + leg.ShinLength - 0.001f);
            float kneeDistance = (leg.ThighLength * leg.ThighLength - leg.ShinLength * leg.ShinLength + length * length)
                / (2 * length);
            float bend = Mathf.Sqrt(Mathf.Max(0, leg.ThighLength * leg.ThighLength - kneeDistance * kneeDistance));
            Vector2 knee = along * kneeDistance + new Vector2(-along.y, along.x) * (bend * leg.KneeSide);

            TurnGoblinBone(leg.Thigh, leg.Shin.position - leg.Thigh.position, knee);
            TurnGoblinBone(leg.Shin, leg.Foot.position - leg.Shin.position, along * length - knee);
            TurnGoblinBone(leg.Foot, leg.Foot.TransformVector(Vector3.right), toeDirection);
        }

        private void TurnGoblinBone(Transform bone, Vector3 worldDirection, Vector2 direction)
        {
            var current = (Vector2)transform.InverseTransformVector(worldDirection);
            bone.localRotation *= Quaternion.Euler(0, 0, Vector2.SignedAngle(current, direction));
        }

        private float GoblinToeY(PlayerBone foot)
        {
            var body = bodies[(int)foot];
            return body.Bone.TransformPoint(Vector3.right * body.Joint.length).y;
        }

        private static Pose GoblinPose(RectangleFighter fighter, int frame)
        {
            bool shield = fighter.Goblin == GoblinRole.Shield;
            bool spear = fighter.Goblin == GoblinRole.Spear;
            bool armed = fighter.HasWeapon(frame) || fighter.Move == CombatMove.ThrowWeapon;
            var stance = shield
                ? new Pose(0, 2, 3, 32, 26, -4, 10, 3, -8, 4, -5, -6, 4, -0.018f, 1) { EquipmentAngle = -6 }
                : spear && armed
                    ? new Pose(2, 4, 3, 22, 24, 6, 9, 6, -7, 4, -7, -7, 4, -0.022f, 1) { EquipmentAngle = -54 }
                    : new Pose(3, 6, 4, 19, 28, 3, 16, 7, -9, 6, -7, -7, 4, -0.034f, 1) { EquipmentAngle = -22 };

            if (fighter.Stun > 0)
            {
                float recoil = Mathf.Clamp01(fighter.Stun / 7f);
                stance.Head -= 22 * recoil;
                stance.USpine -= 13 * recoil;
                stance.UFArm -= 19 * recoil;
                stance.EquipmentAngle += 17 * recoil;
                stance.Hip -= 0.035f * recoil;
                return stance;
            }

            Pose windup = stance, contact = stance;
            windup.HipShift = -0.12f;
            windup.Hip -= 0.065f;
            windup.LSpine = -12;
            windup.USpine = -12;
            windup.UBArm = 33;
            windup.LBArm = 37;
            contact.HipShift = 0.13f;
            contact.Hip -= 0.03f;
            contact.FrontStep = 0.09f;
            contact.BackLift = 0.045f;
            contact.LSpine = 10;
            contact.UBArm = -28;
            contact.LBArm = -15;
            switch (fighter.Move)
            {
                case CombatMove.ShieldBash:
                    windup.UFArm = -43; windup.LFArm = 76;
                    windup.EquipmentAngle = 10;
                    contact.USpine = 17; contact.UFArm = 58; contact.LFArm = 9;
                    contact.EquipmentAngle = -13;
                    break;
                case CombatMove.SpearThrust:
                    windup.UFArm = -68; windup.LFArm = 64; windup.EquipmentAngle = -79;
                    contact.USpine = 16; contact.UFArm = 70; contact.LFArm = 6;
                    contact.EquipmentAngle = -90;
                    break;
                case CombatMove.AxeSwing:
                    windup.Head = -8; windup.UFArm = 171; windup.LFArm = 30;
                    windup.EquipmentAngle = 52;
                    contact.USpine = 22; contact.UFArm = 67; contact.LFArm = 6;
                    contact.EquipmentAngle = -115; contact.Hip -= 0.04f;
                    break;
                case CombatMove.ThrowWeapon:
                    windup.UFArm = spear ? 143 : 167; windup.LFArm = 36;
                    windup.EquipmentAngle = spear ? -98 : 60;
                    contact.USpine = 12; contact.UFArm = 69; contact.LFArm = 4;
                    contact.EquipmentAngle = -90 + Mathf.Atan2(fighter.AimY, Mathf.Abs(fighter.AimX)) * Mathf.Rad2Deg;
                    break;
                case CombatMove.UnarmedPunch:
                    windup.UFArm = -40; windup.LFArm = 56;
                    contact.USpine = 9; contact.UFArm = 51; contact.LFArm = 11;
                    break;
                default:
                    if (!fighter.IsGrounded)
                    {
                        float rise = Mathf.Clamp01(fighter.VelocityY / 10);
                        stance.UFLeg += 23 + 14 * rise;
                        stance.LFLeg -= 35 * rise;
                        stance.UBLeg -= 17;
                        stance.LBLeg -= 26 * rise;
                        stance.UFArm += 23 * rise;
                        stance.UBArm += 27 * rise;
                        stance.EquipmentAngle += 17 * rise;
                        return stance;
                    }
                    return GoblinGait(fighter, stance, shield, spear && armed);
            }

            var spec = RectangleCombat.Spec(fighter, fighter.Move);
            float windupEnd = Mathf.Max(1, spec.Startup - 3);
            int elapsed = fighter.Elapsed;
            if (elapsed <= windupEnd)
                return Blend(stance, windup, Mathf.InverseLerp(0, Mathf.Max(1, windupEnd - 1), elapsed));
            if (elapsed <= spec.Startup)
                return Blend(windup, contact, Mathf.InverseLerp(windupEnd, spec.Startup - 1, elapsed));
            return Blend(contact, stance, Mathf.InverseLerp(spec.Startup + spec.Active, spec.Duration, elapsed));
        }

        private static Pose GoblinGait(RectangleFighter fighter, Pose pose, bool shield, bool spear)
        {
            float speed = fighter.GoblinTravelSpeed;
            float amount = Mathf.Clamp01(Mathf.Abs(speed) / (shield ? 6 : 9));
            float phase = fighter.GoblinStridePhase;
            float lead = Mathf.Cos(phase) * amount;
            float lift = Mathf.Sin(phase) * amount;
            float lean = Mathf.Clamp(speed * fighter.Facing / 2, -8, shield ? 8 : 15);
            float direction = Mathf.Sign(speed * fighter.Facing);
            var front = GoblinStep(phase, direction, shield);
            var back = GoblinStep(phase + Mathf.PI, direction, shield);
            pose.USpine += lean;
            pose.LSpine += lean * 0.45f;
            pose.FrontStep = front.x * amount;
            pose.BackStep = back.x * amount;
            pose.FrontLift = front.y * amount;
            pose.BackLift = back.y * amount;
            pose.UFArm -= (shield ? 5 : spear ? 12 : 24) * lead;
            pose.UBArm += 28 * lead;
            pose.LBArm += 17 * lift;
            pose.EquipmentAngle += (shield ? 3 : 8) * lift;
            pose.Hip -= 0.055f * amount + (amount - Mathf.Abs(lead)) * 0.025f;
            pose.HipShift = direction * (shield ? 0.035f : 0.07f) * amount;
            return pose;
        }

        private static Vector2 GoblinStep(float phase, float direction, bool shield)
        {
            const float plantFraction = 0.55f;
            float cycle = Mathf.Repeat(phase / (2 * Mathf.PI), 1);
            float stride = (shield ? 0.215f : 0.29f) * direction;
            if (cycle <= plantFraction)
                return new Vector2(Mathf.Lerp(stride, -stride, cycle / plantFraction), 0);
            float swing = Mathf.InverseLerp(plantFraction, 1, cycle);
            return new Vector2(Mathf.SmoothStep(-stride, stride, swing),
                Mathf.Sin(swing * Mathf.PI) * (shield ? 0.115f : 0.18f));
        }

        private static Pose Blend(Pose from, Pose to, float fraction)
        {
            float t = Mathf.SmoothStep(0, 1, fraction);
            return new Pose(
                Mathf.Lerp(from.Head, to.Head, t), Mathf.Lerp(from.USpine, to.USpine, t), Mathf.Lerp(from.LSpine, to.LSpine, t),
                Mathf.Lerp(from.UFArm, to.UFArm, t), Mathf.Lerp(from.LFArm, to.LFArm, t),
                Mathf.Lerp(from.UBArm, to.UBArm, t), Mathf.Lerp(from.LBArm, to.LBArm, t),
                Mathf.Lerp(from.UFLeg, to.UFLeg, t), Mathf.Lerp(from.LFLeg, to.LFLeg, t), Mathf.Lerp(from.FFoot, to.FFoot, t),
                Mathf.Lerp(from.UBLeg, to.UBLeg, t), Mathf.Lerp(from.LBLeg, to.LBLeg, t), Mathf.Lerp(from.BFoot, to.BFoot, t),
                Mathf.Lerp(from.Hip, to.Hip, t), Mathf.Lerp(from.Stiffness, to.Stiffness, t))
                {
                    EquipmentAngle = Mathf.Lerp(from.EquipmentAngle, to.EquipmentAngle, t),
                    HipShift = Mathf.Lerp(from.HipShift, to.HipShift, t),
                    FrontStep = Mathf.Lerp(from.FrontStep, to.FrontStep, t),
                    BackStep = Mathf.Lerp(from.BackStep, to.BackStep, t),
                    FrontLift = Mathf.Lerp(from.FrontLift, to.FrontLift, t),
                    BackLift = Mathf.Lerp(from.BackLift, to.BackLift, t)
                };
        }
    }
}
