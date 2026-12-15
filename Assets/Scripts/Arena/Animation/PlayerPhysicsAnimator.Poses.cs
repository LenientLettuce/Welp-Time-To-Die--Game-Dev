using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class PlayerPhysicsAnimator
    {
        private static Pose PoseFor(RectangleFighter f)
        {
            var idle = new Pose(0, 4, 4, 8, 12, -4, -8, 5, -5, 0, -5, 5, 0, 0, 1);
            if (f.Stun > 0)
            {
                float wobble = f.Stun % 2 == 0 ? 6 : -6;
                return new Pose(-25, -5 + wobble, -5 + wobble, -15, -25, -20, -30, 10, -10, -5, 0, 0, 5, -0.06f, 0.35f);
            }
            if (f.IsHidden)
                idle = new Pose(8, 16, 15, 35, 78, -25, -58, 30, -55, 14, -26, -43, 10, -0.17f, 1.4f);
            var spec = RectangleCombat.Spec(f, f.Move);
            int e = f.Elapsed;
            switch (f.Move)
            {
                case CombatMove.MagicHit:
                    return Strike(e, spec,
                        new Pose(-5, -8, -8, 40, 125, 35, 120, 10, -15, 0, -10, 15, 0, -0.04f, 1),
                        new Pose(8, 10, 10, 95, 30, 85, 25, 14, -12, 0, -14, 12, 0, 0.02f, 1.8f),
                        idle);
                case CombatMove.Charm:
                    return Strike(e, spec,
                        new Pose(-14, -5, -5, 135, 155, 125, 145, 5, -5, 0, -5, 5, 0, 0, 1),
                        new Pose(-8, -3, -3, 120, 25, 75, 135, 5, -5, 0, -5, 5, 0, 0.04f, 1.5f),
                        idle);
                case CombatMove.Hide:
                    return idle;
                case CombatMove.Dodge:
                    return new Pose(18, 25, 24, 70, 105, 42, 94, 64, -100, 24, 62, -100, 25, -0.22f, 2.2f);
                case CombatMove.MiniShield:
                    return new Pose(-7, 8, 7, 92, 103, 14, 54, 18, -22, 0, -18, 24, 0, -0.08f, 2);
                case CombatMove.Stomp:
                    return Strike(e, spec,
                        new Pose(-9, -12, -8, 34, 58, -28, -47, 65, -81, 12, -12, 18, -3, -0.02f, 1.85f),
                        new Pose(22, 24, 17, -37, -30, 35, 36, 15, -12, -3, -20, 24, -4, -0.19f, 2.75f),
                        new Pose(7, 9, 6, 5, 21, -18, -10, 13, -20, 5, -15, 22, -7, -0.08f, 1.3f));
                case CombatMove.Taunt:
                    return Strike(e, spec,
                        new Pose(-10, -9, -8, 50, 62, -52, -60, 15, -18, 0, -15, 18, 0, 0, 1.6f),
                        new Pose(-19, -12, -10, 114, 115, -110, -112, 15, -18, 0, -15, 18, 0, 0.06f, 2.2f),
                        idle);
                case CombatMove.FlyUp:
                    float spread = Mathf.Sin(e / (float)spec.Duration * Mathf.PI);
                    return new Pose(-12, 20 * f.AimX * f.Facing, 15 * f.AimX * f.Facing, 105 + 45 * spread, 70, -65 - 45 * spread, -40,
                        -15, -25, 15, -35, -45, 20, 0.04f, 1.3f);
                case CombatMove.Move:
                    {
                        float phase = e / (float)Mathf.Max(1, spec.Duration) * 2 * Mathf.PI;
                        float swing = Mathf.Sin(phase);
                        float legSwing = Mathf.Cos(phase);
                        return new Pose(
                            2, 3 + 1.5f * Mathf.Sin(2 * phase), 3 + 1.5f * Mathf.Sin(2 * phase), 
                            8 + 28 * swing, 15 + 30 * swing, -4 - 28 * swing, -10 - 30 * swing,
                            20 * legSwing, -10 * legSwing, 5, -20 * legSwing, 10 * legSwing, -5, 
                            (f.IsHidden ? -0.16f : -0.05f) + 0.04f * Mathf.Cos(2 * phase), 1);
                    }
                case CombatMove.Dash: 
                    if (e == 0)
                        return new Pose(-1, 16, 14, 35, 58, -32, -61, 29, -48, 12, -25, 42, -7, -0.15f, 1.8f);
                    if (e >= spec.Duration - 2)
                        return new Pose(8, 14, 10, 21, 30, -21, -35, 36, -35, -3, -24, 27, 0, -0.09f, 1.4f);
                    return new Pose(-9, 23, 15, -31, -50, -48, -66, 22, -39, 7, -43, -29, 20, -0.09f, 1.7f);
                case CombatMove.Backstep:
                    if (f.IsWizardPlayer)
                        return Strike(e, spec, new Pose(2, 4, 6, 68, 114, 55, 108, 15, -23, 6, -17, 25, -3, -0.07f, 1.5f),
                            new Pose(-11, -12, -7, 110, 64, -65, -44, 14, -18, 0, -16, 20, 0, 0.04f, 2f), idle);
                    return new Pose(12, -10, -10, 55, 75, 45, 65, 12, -25, 0, -25, 10, 5, -0.07f, 1.3f);
                case CombatMove.Jump:
                    return f.VelocityY > 0
                    ? new Pose(-10, -2.5f, -2.5f, 140, 120, 130, 110, -15, -30, 10, -30, -60, 20, 0.02f, 1)
                    : new Pose(5, 2.5f, 2.5f, 70, 60, 60, 50, 10, -10, 0, 20, -20, 5, 0, 1);
                case CombatMove.Block:
                    if (f.IsWizardPlayer)
                        return Strike(e, spec, new Pose(-8, -7, -6, 52, 125, 44, 122, 15, -23, 5, -18, 22, 0, -0.06f, 1.65f),
                            new Pose(9, 13, 12, 95, 18, 87, 13, 23, -21, 0, -23, 21, 0, -0.08f, 2.4f), idle);
                    return new Pose(12, 4, 4, 80, 110, 70, 100, 10, -15, 0, -10, 15, 0, -0.05f, 1.4f);
                case CombatMove.Wait: 
                    return new Pose(4, 1, 1, 4, 6, -2, -4, 2, -2, 0, -2, 2, 0, -0.03f, 1);
                case CombatMove.Punch:
                    if (f.IsRoguePlayer)
                        return Strike(e, spec,
                            new Pose(5, 2, 4, -45, -100, -35, -25, 20, -30, 3, -17, 25, 0, -0.11f, 1.8f),
                            new Pose(15, 21, 14, 91, 10, -75, -43, 36, -26, 0, -34, 18, 0, -0.13f, 2.6f),
                            idle);
                    return Strike(e, spec,
                    new Pose(0, -5, -5, -55, -70, 15, 20, 5, -5, 0, -5, 5, 0, -0.03f, 1),
                    new Pose(5, 9, 9, 95, 15, -25, -35, 10, -10, 0, -10, 10, 0, -0.05f, 1.8f),
                    new Pose(2, 3, 3, 35, 15, -8, -10, 5, -5, 0, -5, 5, 0, -0.02f, 1));
                case CombatMove.Heavy:
                    return Strike(e, spec,
                    new Pose(-12, -9, -9, 165, 170, 160, 165, 15, -15, 0, -15, 15, 0, 0.03f, 1),
                    new Pose(15, 17.5f, 17.5f, 60, 20, 55, 15, 25, -25, 0, -25, 25, 0, -0.14f, 2f),
                    new Pose(6, 7.5f, 7.5f, 25, 15, 20, 10, 10, -10, 0, -10, 10, 0, -0.06f, 0.8f));
                case CombatMove.Special:
                    if (spec.Projectile)
                    {
                        float aimPitch = Mathf.Atan2(f.AimY, Mathf.Abs(f.AimX)) * Mathf.Rad2Deg;
                        if (f.IsWizardPlayer)
                            return Strike(e, spec,
                                new Pose(-9, -12, -9, 42, 128, 33, 119, 17, -27, 2, -19, 28, 0, -0.08f, 1.9f),
                                new Pose(6 - aimPitch * 0.32f, 13, 9, 93 + aimPitch, 13, 81 + aimPitch, 25,
                                    25, -27, 2, -25, 21, 0, -0.04f, 2.5f),
                                new Pose(3, 6, 4, 47, 34, 30, 36, 13, -19, 0, -12, 17, 0, -0.04f, 1.3f));
                        return Strike(e, spec,
                            new Pose(-5, -5, -2, 15, 118, -35, -55, 10, -20, 0, -18, 20, 0, -0.08f, 1.5f),
                            new Pose(7, 7, 7, 90 + aimPitch, 12, -65, -28, 15, -17, 0, -17, 18, 0, -0.02f, 2.2f),
                            idle);
                    }
                    return Strike(e, spec,
                    new Pose(6, 6, 6, -35, -45, -10, -20, 0, -10, 0, 0, 10, 0, -0.1f, 1),
                    new Pose(-10, -7.5f, -7.5f, 150, 130, 20, 10, -20, -40, 10, 20, 40, -10, 0.04f, 1.8f),
                    new Pose(-2, -2, -2, 40, 30, 0, -10, 5, -5, 0, -5, 5, 0, 0, 1));
                case CombatMove.Kick:
                    return Strike(e, spec,
                    new Pose(-5, -5, -5, -20, -30, 20, 30, 30, -45, 0, -10, 10, 0, -0.05f, 1),
                    new Pose(10, 5, 5, 40, 20, -40, -20, 110, 10, 15, -20, 20, 0, 0.05f, 1.8f),
                    new Pose(5, 5, 5, 10, 10, -10, -10, 20, -20, 0, -10, 10, 0, 0, 1));
                case CombatMove.DashKick:
                    return Strike(e, spec,
                    new Pose(-10, -10, -10, -30, -40, 30, 40, 45, -60, 0, -20, 20, 0, -0.08f, 1.2f),
                    new Pose(15, 10, 10, 60, 30, -60, -30, 130, 0, 20, -40, 40, 0, 0.1f, 2f),
                    new Pose(5, 5, 5, 15, 15, -15, -15, 30, -30, 0, -15, 15, 0, 0, 1));
                case CombatMove.Sweep:
                    return Strike(e, spec,
                    new Pose(9, -16, -12, -32, -49, 36, 62, 27, -57, 12, -25, 52, -8, -0.17f, 1.7f),
                    new Pose(17, 19, 15, -53, -30, 51, 54, 67, -13, 12, -34, 64, -17, -0.29f, 2.55f),
                    new Pose(8, 9, 6, -12, -23, 20, 31, 30, -38, 5, -20, 38, -6, -0.15f, 1.3f));
                case CombatMove.Uppercut:
                    return Strike(e, spec,
                    new Pose(-10, -15, -15, -60, -80, 20, 10, 20, -20, 0, -20, 20, 0, -0.1f, 1f),
                    new Pose(20, 10, 10, 160, 150, -20, -10, -10, 10, 0, 10, -10, 0, 0.1f, 1.8f),
                    new Pose(5, 5, 5, 60, 30, -10, -10, 5, -5, 0, -5, 5, 0, 0, 1f));
                default: return idle;
            }
        }

        private static Pose Strike(int elapsed, MoveSpec spec, Pose windUp, Pose hit, Pose recover)
        {
            // Let the springs begin the release one frame before the strike can connect.
            // Even one-frame attacks get their anticipation pose at frame zero.
            int release = Mathf.Max(1, spec.Startup - 1);
            if (elapsed < release) return windUp;
            if (elapsed < spec.Startup + spec.Active) return hit;
            return recover;
        }
    }
}
