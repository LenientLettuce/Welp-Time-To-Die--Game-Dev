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
                case CombatMove.FlyUp:
                    float spread = Mathf.Sin(e / (float)spec.Duration * Mathf.PI);
                    return new Pose(-12, -4, -4, 105 + 45 * spread, 70, -65 - 45 * spread, -40,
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
                            -0.05f + 0.04f * Mathf.Cos(2 * phase), 1);
                    }
                case CombatMove.Dash: 
                    return new Pose(-10, 11, 11, -45, -60, -55, -70, -20, -40, 10, -40, -60, 20, -0.06f, 1.2f);
                case CombatMove.Backstep:
                    return new Pose(12, -10, -10, 55, 75, 45, 65, 12, -25, 0, -25, 10, 5, -0.07f, 1.3f);
                case CombatMove.Jump:
                    return f.VelocityY > 0
                    ? new Pose(-10, -2.5f, -2.5f, 140, 120, 130, 110, -15, -30, 10, -30, -60, 20, 0.02f, 1)
                    : new Pose(5, 2.5f, 2.5f, 70, 60, 60, 50, 10, -10, 0, 20, -20, 5, 0, 1);
                case CombatMove.Block: 
                    return new Pose(12, 4, 4, 80, 110, 70, 100, 10, -15, 0, -10, 15, 0, -0.05f, 1.4f);
                case CombatMove.Wait: 
                    return new Pose(4, 1, 1, 4, 6, -2, -4, 2, -2, 0, -2, 2, 0, -0.03f, 1);
                case CombatMove.Punch:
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
                    new Pose(12, -8, -8, -30, -45, 30, 40, 35, -55, 10, -10, -30, 0, -0.16f, 1.2f),
                    new Pose(18, 7, 7, -45, -25, 35, 30, 72, 0, 0, -12, -65, 10, -0.24f, 1.8f),
                    new Pose(5, 4, 4, -10, -15, 10, 15, 20, -25, 0, -10, -15, 0, -0.1f, 1));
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
            // Give the physics springs 4 frames to travel so the limb is fully extended EXACTLY at spec.Startup
            int swingStart = Mathf.Max(0, spec.Startup - 4);

            if (elapsed < swingStart)
            {
                return windUp; // Hold the wind-up pose
            }
            else if (elapsed < spec.Startup + spec.Active)
            {
                return hit;    // Whip the limb forward and hold it through the active frames
            }
            else
            {
                return recover;// Pull back for the remainder of spec.Duration
            }
        }
    }
}
