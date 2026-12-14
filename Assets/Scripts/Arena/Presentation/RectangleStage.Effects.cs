using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleStage
    {
        private void DrawAttackEffects(RectangleCombat world)
        {
            used = attackOverlayStart;
            var amber = new Color(1f, 0.63f, 0.28f);
            Color magic = PlayerPhysicsAnimator.WizardTint;
            foreach (var shot in world.Projectiles)
            {
                var direction = new Vector2(shot.VelocityX, shot.VelocityY).normalized;
                if (shot.IsFireball)
                {
                    for (int i = 3; i >= 1; i--)
                        Box(shot.X - direction.x * i * 0.18f, shot.Y - direction.y * i * 0.18f,
                            0.42f - i * 0.075f, 0.42f - i * 0.075f, new Color(1f, 0.34f, 0.09f, 0.8f - i * 0.16f), 45);
                    Box(shot.X, shot.Y, 0.44f, 0.44f, new Color(1f, 0.43f, 0.18f), 45);
                    Box(shot.X, shot.Y, 0.21f, 0.21f, new Color(1f, 0.9f, 0.48f), 45);
                }
                else if (shot.MissileTarget >= 0)
                {
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    Box(shot.X - direction.x * 0.23f, shot.Y - direction.y * 0.23f,
                        0.58f, 0.14f, new Color(1f, 0.13f, 0.22f, 0.60f), angle);
                    Box(shot.X, shot.Y, 0.38f, 0.16f, new Color(1f, 0.16f, 0.27f), angle);
                    Box(shot.X, shot.Y, 0.19f, 0.075f, new Color(1f, 0.77f, 0.72f), angle);
                }
            }
            foreach (var burst in world.SpellBursts)
            {
                float phase = (world.Frame - burst.Frame + 1f) / RectangleCombat.SpellBurstFrames;
                float radius = (burst.IsFireball ? RectangleCombat.FireballRadius : RectangleCombat.ArcanePushRadius) *
                    Mathf.Lerp(0.18f, 1, Mathf.Sqrt(phase));
                var tint = burst.IsFireball ? new Color(1f, 0.48f, 0.15f) : magic;
                DrawSpellRing(burst.Center, radius, burst.IsFireball ? 0.90f : 0.48f,
                    Mathf.Lerp(0.25f, 0.04f, phase), new Color(tint.r, tint.g, tint.b, 1 - phase));
                if (burst.IsFireball && phase < 0.5f)
                    Box(burst.Center.x, burst.Center.y, 1.1f, 1.1f, new Color(1f, 0.82f, 0.36f, 1 - 2 * phase), 45);
            }
            foreach (var fighter in world.Fighters)
            {
                if (fighter.IsAlive && fighter.Charmed)
                {
                    float y = fighter.Y + fighter.BodyHeight + 0.35f;
                    Box(fighter.X, y, 0.22f, 0.22f, magic, 45);
                    Box(fighter.X - 0.26f, y - 0.12f, 0.10f, 0.10f, magic, 45);
                    Box(fighter.X + 0.26f, y - 0.12f, 0.10f, 0.10f, magic, 45);
                }
                if (fighter.Move == CombatMove.MagicHit)
                {
                    var spell = RectangleCombat.Spec(fighter, fighter.Move);
                    float pulse = 1f - Mathf.Clamp01(Mathf.Abs(fighter.Elapsed - spell.Startup) / 2f);
                    for (int i = 0; i < fighter.SpellTargets.Length; i++)
                        Box(fighter.X, fighter.Y + fighter.BodyHeight + 0.16f + i * 0.22f, 0.18f, 0.18f,
                            new Color(1f, 0.15f, 0.24f, pulse), 45);
                }
                if (RectangleCombat.IsBlink(fighter))
                {
                    float charge = fighter.Elapsed / (float)(RectangleCombat.Spec(fighter, fighter.Move).Duration - 1);
                    var tint = new Color(magic.r, magic.g, magic.b, Mathf.Lerp(0.3f, 0.9f, charge));
                    DrawSpellRing(RectangleCombat.CorePosition(fighter), Mathf.Lerp(0.95f, 0.45f, charge), 1.7f, 0.06f, tint);
                }
                if (fighter.BlinkFrame > 0 && world.Frame - fighter.BlinkFrame < 3)
                {
                    float alpha = 1 - (world.Frame - fighter.BlinkFrame) / 3f;
                    var tint = new Color(magic.r, magic.g, magic.b, alpha);
                    float halfHeight = fighter.BodyHeight / 2;
                    Box(fighter.BlinkOrigin.x, fighter.BlinkOrigin.y + halfHeight, 0.19f, fighter.BodyHeight, tint);
                    Box(fighter.X, fighter.Y + halfHeight, 0.32f, fighter.BodyHeight, tint);
                }
                if (fighter.Move == CombatMove.FlyUp)
                {
                    var trail = new Color(magic.r, magic.g, magic.b, 0.6f);
                    Box(fighter.X - 0.30f, fighter.Y - 0.18f, 0.06f, 0.45f, trail);
                    Box(fighter.X + 0.30f, fighter.Y - 0.18f, 0.06f, 0.45f, trail);
                }
                if (fighter.RockSpikeUntil > world.Frame)
                {
                    Rect spike = fighter.RockSpike;
                    Box(spike.center.x, spike.yMin + spike.height * 0.30f, spike.width * 0.30f, spike.height * 0.62f,
                        new Color(0.54f, 0.33f, 0.23f), -25);
                    Box(spike.center.x, spike.yMin + spike.height * 0.42f, spike.width * 0.42f, spike.height * 0.67f,
                        new Color(0.76f, 0.49f, 0.30f), 18);
                    Box(spike.center.x - spike.width * 0.12f, spike.yMin + spike.height * 0.72f,
                        spike.width * 0.30f, spike.height * 0.30f, amber, 45);
                }

                if (fighter.Move == CombatMove.RaiseRock)
                {
                    Rect spike = fighter.RockSpike;
                    Box(spike.center.x, spike.yMin + 0.04f, spike.width, 0.08f, amber);
                }
                else if (fighter.Move == CombatMove.CoreLaser)
                {
                    var start = RectangleCombat.CorePosition(fighter);
                    var delta = world.LaserEnd(fighter) - start;
                    bool firing = fighter.Elapsed >= RectangleCombat.Spec(fighter, fighter.Move).Startup;
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    var midpoint = start + delta / 2;
                    float glowSize = firing ? 0.32f : 0.24f;
                    Box(start.x, start.y, glowSize, glowSize, amber, 45);
                    var beam = firing ? amber : new Color(amber.r, amber.g, amber.b, 0.48f);
                    Box(midpoint.x, midpoint.y, delta.magnitude, firing ? 0.22f : 0.035f, beam, angle);
                    if (firing) Box(midpoint.x, midpoint.y, delta.magnitude, 0.08f, Color.white, angle);
                }
            }
            foreach (var shot in world.Projectiles)
            {
                var weapon = GoblinRig(shot.Owner)?.WeaponSprite;
                if (weapon == null) continue;
                bool axe = world.Fighters[shot.Owner].Goblin == GoblinRole.Axe;
                float angle = axe ? world.Frame * 36f : Mathf.Atan2(shot.VelocityY, shot.VelocityX) * Mathf.Rad2Deg - 90;
                float scale = (axe ? 0.65f : 1.2f) / Mathf.Max(weapon.bounds.size.x, weapon.bounds.size.y);
                Box(shot.X, shot.Y, scale, scale, Color.white, angle).sprite = weapon;
            }
            for (int i = used; i < overlays.Count; i++) overlays[i].enabled = false;
        }

        private void DrawSpellRing(Vector2 center, float radius, float heightRatio, float thickness, Color color)
        {
            const int segments = 24;
            Vector2 previous = center + Vector2.right * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                Vector2 point = center + radius * new Vector2(Mathf.Cos(angle), heightRatio * Mathf.Sin(angle));
                Vector2 delta = point - previous;
                Vector2 middle = (point + previous) * 0.5f;
                Box(middle.x, middle.y, delta.magnitude + thickness, thickness, color, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                previous = point;
            }
        }

        private void DrawFinishPoint(RectangleCombat world)
        {
            if (!world.HasFinishPoint) return;
            float x = world.FinishX;
            float y = world.FinishGroundY + 1;
            for (int i = 5; i >= 1; i--)
                Box(x, y, 0.55f + i * 0.17f, 1.95f + i * 0.17f, new Color(0.10f, 0.52f, 1f, 0.075f));
            Box(x, y, 0.55f, 1.95f, new Color(0.25f, 0.72f, 1f, 0.85f));
            Box(x, y, 0.38f, 1.78f, new Color(0.67f, 0.91f, 1f, 0.80f));
        }
    }
}
