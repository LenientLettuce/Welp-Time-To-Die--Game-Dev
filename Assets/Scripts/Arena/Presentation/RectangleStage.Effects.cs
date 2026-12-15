using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleStage
    {
        private static readonly Color Fire = new Color(1f, 0.39f, 0.15f);
        private static readonly Color SpellCore = new Color(1f, 0.93f, 0.75f);
        private static readonly Color EnemyMagic = new Color(0.84f, 0.33f, 1f);
        private static readonly Color Dust = new Color(0.80f, 0.68f, 0.52f);
        private Sprite particleSprite;
        private Texture2D particleTexture;
        private Material glowMaterial;

        private Material GlowMaterial
        {
            get
            {
                if (glowMaterial == null) glowMaterial = Resources.Load<Material>("CombatGlow");
                return glowMaterial != null ? glowMaterial : playerBody.sharedMaterial;
            }
        }

        private void DrawAttackEffects(RectangleCombat world, float blend = 0)
        {
            used = attackOverlayStart;
            if (world.IsFinal) DrawDungeonEffects(world, blend);
            var amber = new Color(1f, 0.63f, 0.28f);
            Color magic = PlayerPhysicsAnimator.WizardTint;
            foreach (var shot in world.Projectiles)
            {
                var direction = new Vector2(shot.VelocityX, shot.VelocityY).normalized;
                if (shot.IsPulse)
                {
                    var point = new Vector2(shot.X, shot.Y);
                    Streak(point - direction * 0.9f, point, 0.08f, Blue, 0.72f, glow: true);
                    Particle(point, 0.30f, Blue, 0.85f, 2, Angle(direction), glow: true);
                    Particle(point, 0.13f, Color.white, 1, glow: true);
                }
                else if (shot.IsFireball || shot.IsFireBolt)
                {
                    float scale = shot.IsFireBolt ? 0.64f : 1f;
                    var point = new Vector2(shot.X, shot.Y);
                    var normal = new Vector2(-direction.y, direction.x);
                    for (int i = 6; i >= 1; i--)
                    {
                        float spread = Mathf.Sin((world.Frame + blend) * 0.68f + i * 2.4f) * i * 0.030f;
                        Particle(point - direction * (i * 0.17f * scale) + normal * spread,
                            scale * (0.32f - i * 0.032f), Fire, 0.92f - i * 0.10f, 1.55f, Angle(direction));
                    }
                    Particle(point, 0.56f * scale, Fire, 0.9f, glow: true);
                    Particle(point + direction * 0.08f, 0.26f * scale, SpellCore, 1, glow: true);
                }
                else if (shot.MissileTarget >= 0)
                {
                    var point = new Vector2(shot.X, shot.Y);
                    Color tint = world.Fighters[shot.Owner].IsBossMage ? EnemyMagic : magic;
                    float angle = Angle(direction);
                    Particle(point - direction * 0.24f, 0.20f, tint, 0.50f, 3.1f, angle);
                    Particle(point, 0.24f, tint, 0.90f, 1.8f, angle, glow: true);
                    Particle(point + direction * 0.05f, 0.11f, Color.Lerp(tint, Color.white, 0.65f),
                        1, 1.65f, angle, glow: true);
                }
            }
            foreach (var burst in world.SpellBursts)
            {
                float phase = (world.Frame - burst.Frame + 1f) / RectangleCombat.SpellBurstFrames;
                float fullRadius = !burst.IsFireball ? RectangleCombat.ArcanePushRadius
                    : world.Fighters[burst.Owner].IsTurret ? RectangleCombat.VisorBlastRadius : RectangleCombat.FireballRadius;
                float radius = fullRadius * Mathf.Lerp(0.18f, 1, Mathf.Sqrt(phase));
                var tint = burst.IsFireball ? new Color(1f, 0.48f, 0.15f) : magic;
                DrawSpellRing(burst.Center, radius, burst.IsFireball ? 0.90f : 0.48f,
                    Mathf.Lerp(0.25f, 0.04f, phase), new Color(tint.r, tint.g, tint.b, 0.75f * (1 - phase)), glow: true);
                if (burst.IsFireball)
                {
                    Particle(burst.Center, 1.4f, SpellCore, Mathf.Max(0, 1 - 2 * phase), glow: true);
                    for (int i = 0; i < 12; i++)
                    {
                        Vector2 ray = Unit(i * 2.39996f);
                        Particle(burst.Center + ray * (radius * (0.65f + (i % 4) * 0.10f)),
                            0.23f * (1 - phase * 0.65f), Color.Lerp(Fire, SpellCore, i % 3 * 0.30f),
                            1 - phase, 2.6f, Angle(ray));
                    }
                }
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
                DrawBlinkEffects(fighter, world.Frame + blend, magic);
                DrawShield(world, fighter);
                DrawClassEffects(world, fighter, amber, magic, blend);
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
                    Particle(start, glowSize, amber, firing ? 1 : 0.7f, glow: firing);
                    var beam = firing ? amber : new Color(amber.r, amber.g, amber.b, 0.48f);
                    Box(midpoint.x, midpoint.y, delta.magnitude, firing ? 0.20f : 0.035f, beam, angle, glow: firing);
                    if (firing) Box(midpoint.x, midpoint.y, delta.magnitude, 0.06f, SpellCore, angle, glow: true);
                }
            }
            foreach (var shot in world.Projectiles)
            {
                int appearanceOwner = shot.AppearanceOwner >= 0 ? shot.AppearanceOwner : shot.Owner;
                var weapon = GoblinRig(appearanceOwner)?.WeaponSprite;
                if (weapon == null) continue;
                bool axe = world.Fighters[appearanceOwner].Goblin == GoblinRole.Axe;
                float angle = axe ? world.Frame * 36f : Mathf.Atan2(shot.VelocityY, shot.VelocityX) * Mathf.Rad2Deg - 90;
                float scale = (axe ? 0.65f : 1.2f) / Mathf.Max(weapon.bounds.size.x, weapon.bounds.size.y);
                var tint = shot.AppearanceOwner >= 0 ? new Color(0.88f, 0.64f, 1f) : Color.white;
                Box(shot.X, shot.Y, scale, scale, tint, angle).sprite = weapon;
            }
            foreach (var cue in world.CombatCues)
                DrawCombatCue(cue, Mathf.Clamp01((world.Frame - cue.Frame + blend) / RectangleCombat.CombatCueFrames));
            for (int i = used; i < overlays.Count; i++) overlays[i].enabled = false;
        }

        private void DrawBlinkEffects(RectangleFighter fighter, float frame, Color magic)
        {
            if (RectangleCombat.IsBlink(fighter))
            {
                float charge = Mathf.InverseLerp(0, RectangleCombat.Spec(fighter, fighter.Move).Startup, fighter.Elapsed);
                if (charge < 1)
                {
                    Vector2 center = RectangleCombat.CorePosition(fighter);
                    float radius = Mathf.Lerp(0.85f, 0.28f, charge);
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 ray = Unit(i * 2.39996f + frame * 0.55f);
                        Vector2 mote = center + radius * new Vector2(ray.x, ray.y * 1.4f);
                        Particle(mote, 0.13f, magic, Mathf.Lerp(0.45f, 0.9f, charge), 1.5f, Angle(ray), glow: true);
                    }
                }
            }

            const float duration = 8;
            float age = frame - fighter.BlinkFrame;
            if (fighter.BlinkFrame <= 0 || age >= duration) return;
            float phase = Mathf.Clamp01(age / duration);
            float fade = 1 - phase;
            Vector2 offset = Vector2.up * fighter.BodyHeight * 0.5f;
            Vector2 origin = fighter.BlinkOrigin + offset;
            Vector2 destination = fighter.BlinkDestination + offset;
            float angle = Angle(destination - origin);
            Color core = Color.Lerp(magic, Color.white, 0.75f);
            for (int i = 1; i <= 9; i++)
            {
                Vector2 point = Vector2.Lerp(origin, destination, i / 10f);
                Particle(point, 0.13f, magic, fade * 0.68f, 2.4f, angle, glow: true);
            }
            for (int endpoint = 0; endpoint < 2; endpoint++)
            {
                Vector2 center = endpoint == 0 ? origin : destination;
                Particle(center, Mathf.Lerp(0.32f, 0.85f, phase), core, fade * fade, glow: true);
                for (int i = 0; i < 13; i++)
                {
                    Vector2 ray = Unit(i * 2.39996f);
                    Vector2 mote = center + ray * (0.15f + phase * (0.5f + i % 4 * 0.19f));
                    Particle(mote, 0.14f, i % 3 == 0 ? core : magic, fade, 1.6f, Angle(ray), glow: true);
                }
            }
        }

        private void DrawClassEffects(RectangleCombat world, RectangleFighter fighter, Color amber, Color magic, float blend)
        {
            if (!fighter.IsAlive) return;
            var center = RectangleCombat.CorePosition(fighter);
            var aim = new Vector2(fighter.AimX, fighter.AimY);
            var spec = RectangleCombat.Spec(fighter, fighter.Move);
            if (fighter.IsPlayer)
            {
                DrawCasting(fighter, center, aim, spec, magic, blend);
                bool bareHanded = fighter.Move == CombatMove.Uppercut || (fighter.Move == CombatMove.Punch && !fighter.IsRoguePlayer);
                if (!bareHanded && !spec.Projectile && spec.Damage > 0 && fighter.Stun == 0)
                    DrawMeleeTrail(world, fighter, spec, blend);
            }
            if (fighter.Move == CombatMove.FlyUp)
            {
                float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                var side = new Vector2(-aim.y, aim.x);
                for (int i = -1; i <= 1; i++)
                {
                    var spark = center - aim * (0.65f + Mathf.Abs(i) * 0.12f) + side * i * 0.3f;
                    Box(spark.x, spark.y, 0.6f, 0.065f, new Color(magic.r, magic.g, magic.b, 0.65f), angle);
                }
            }
            if (fighter.IsRoguePlayer && fighter.Move == CombatMove.Punch &&
                fighter.Elapsed >= spec.Startup && fighter.Elapsed < spec.Startup + spec.Active)
            {
                float x = fighter.X + fighter.Facing * 1.18f;
                var blade = fighter.SneakAttack ? new Color(0.55f, 1f, 0.81f) : new Color(0.83f, 0.9f, 1f);
                Box(x, center.y + 0.2f, 0.78f, 0.075f, blade);
                Box(x - fighter.Facing * 0.35f, center.y + 0.2f, 0.075f, 0.22f, blade);
            }
            if (fighter.Move == CombatMove.Taunt && fighter.Elapsed >= spec.Startup)
            {
                float phase = (fighter.Elapsed - spec.Startup + 1f) / (spec.Duration - spec.Startup);
                float radius = RectangleCombat.TauntRadiusBlocks * (world.Terrain?.BlockWidth ?? 1);
                DrawSpellRing(center, radius * phase, 1f, 0.1f, new Color(1f, 0.46f, 0.24f, 1f - phase * 0.75f));
            }
            if (fighter.TauntedUntil > world.Frame && fighter.TauntedBy >= 0 && world.Fighters[fighter.TauntedBy].IsAlive)
            {
                float y = fighter.Y + fighter.BodyHeight + 0.44f;
                Box(fighter.X, y + 0.12f, 0.09f, 0.24f, amber);
                Box(fighter.X, y - 0.07f, 0.09f, 0.09f, amber);
            }
            if (fighter.Move == CombatMove.Stomp && fighter.Elapsed >= spec.Startup)
                DrawStompDebris(world, fighter, spec);
        }

        private void DrawCasting(RectangleFighter fighter, Vector2 center, Vector2 aim, MoveSpec spec, Color magic, float blend)
        {
            if (fighter.Stun > 0) return;
            float elapsed = fighter.Elapsed + blend;
            bool fire = fighter.Move == CombatMove.Special && spec.Projectile;
            bool missile = fighter.Move == CombatMove.MagicHit;
            bool charm = fighter.Move == CombatMove.Charm;
            bool push = fighter.Move == CombatMove.Block && fighter.IsWizardPlayer;
            if (!fire && !missile && !charm && !push) return;
            int release = spec.Startup;
            if (elapsed >= release + 2) return;

            float charge = Mathf.Clamp01(elapsed / Mathf.Max(1, spec.Startup));
            float fade = 1 - Mathf.Clamp01((elapsed - release) * 0.5f);
            Color tint = fire ? Fire : fighter.IsBossMage ? EnemyMagic : magic;
            Vector2 direction = fire ? aim : Vector2.right * fighter.Facing;
            Vector2 focus = center + direction * Mathf.Lerp(0.28f, 0.69f, charge) + Vector2.up * 0.27f;
            if (fire && fighter.IsRoguePlayer) focus -= Vector2.up * 0.23f;
            float radius = Mathf.Lerp(0.62f, 0.18f, charge);
            for (int i = 0; i < (missile ? 9 : 7); i++)
            {
                var ray = Unit(i * 2.39996f + elapsed * 0.58f * fighter.Facing);
                Vector2 mote = focus + ray * radius * (0.7f + i % 3 * 0.22f);
                Particle(mote, 0.08f + i % 3 * 0.035f, Color.Lerp(tint, SpellCore, i % 3 * 0.28f),
                    fade * Mathf.Lerp(0.74f, 1, charge), 1.65f, Angle(ray));
            }
            Particle(focus, Mathf.Lerp(0.23f, 0.62f, charge), tint, fade * 0.85f);
            Particle(focus, Mathf.Lerp(0.10f, 0.23f, charge), Color.Lerp(tint, Color.white, 0.65f),
                fade, glow: true);
        }

        private void DrawMeleeTrail(RectangleCombat world, RectangleFighter fighter, MoveSpec spec, float blend)
        {
            float elapsed = fighter.Elapsed + blend;
            if (elapsed < spec.Startup || elapsed >= spec.Startup + spec.Active + 2) return;
            Rect bounds = RectangleCombat.MeleeBounds(fighter, spec);
            float age = elapsed - spec.Startup;
            float phase = Mathf.Clamp01((age + 0.65f) / Mathf.Max(1, spec.Active));
            float fade = 1 - Mathf.Clamp01(age / (spec.Active + 2f));
            bool falling = fighter.Move == CombatMove.Heavy;
            float height = falling ? Mathf.Lerp(bounds.yMax - 0.12f, bounds.yMin + 0.12f, phase)
                : bounds.center.y;
            var start = new Vector2(fighter.X + fighter.Facing * fighter.HalfWidth * 0.7f, height);
            var tip = new Vector2(fighter.Facing > 0 ? bounds.xMax : bounds.xMin, height);
            tip = world.Terrain?.ClipBeam(start, tip) ?? tip;
            var tint = fighter.IsRoguePlayer ? new Color(0.68f, 1f, 0.85f) : new Color(1f, 0.87f, 0.66f);
            if (fighter.Move == CombatMove.Sweep) tint = Dust;
            Vector2 previous = Vector2.Lerp(start, tip, 0.19f);
            for (int i = 1; i <= 7; i++)
            {
                float t = i / 7f;
                Vector2 point = Vector2.Lerp(start, tip, Mathf.Lerp(0.19f, 1, t));
                point.y += Mathf.Sin(t * Mathf.PI) * (falling ? 0.29f : 0.10f);
                Streak(previous, point, Mathf.Lerp(0.047f, 0.14f, t) * fade, tint, fade * 0.68f);
                previous = point;
            }
        }

        private void DrawCombatCue(RectangleCombat.CombatCue cue, float age)
        {
            float fade = 1 - age;
            var point = cue.Point;
            var direction = cue.Direction;
            switch (cue.Kind)
            {
                case RectangleCombat.CueKind.Dust:
                case RectangleCombat.CueKind.LaunchDust:
                case RectangleCombat.CueKind.AirTrail:
                    bool dust = cue.Kind != RectangleCombat.CueKind.AirTrail;
                    bool launch = cue.Kind != RectangleCombat.CueKind.Dust;
                    Color cloud = dust ? Dust : cue.Magic ? PlayerPhysicsAnimator.WizardTint : Blue;
                    int count = launch ? 3 : 6;
                    float size = launch ? 0.66f : 1f;
                    for (int i = 0; i < count; i++)
                    {
                        float travel = (0.14f + age) * (0.15f + i * 0.10f);
                        var offset = direction * travel + Vector2.up * (0.08f + age * (0.12f + i % 3 * 0.25f)) * size;
                        offset.x += (i - (count - 1) * 0.5f) * 0.081f;
                        Particle(point + offset, (0.11f + i % 3 * 0.07f) * (1 + age) * size, cloud,
                            fade * fade * (launch ? 0.52f : 0.66f), dust ? 1.38f : 2.30f, Angle(direction));
                    }
                    break;
                case RectangleCombat.CueKind.Miss:
                    Particle(point + direction * age * 0.25f, 0.19f, Color.white, fade * fade * 0.38f, 1.25f);
                    break;
                case RectangleCombat.CueKind.Evade:
                    for (int i = -1; i <= 1; i++)
                    {
                        var tail = point + new Vector2(direction.x * age * 0.6f, i * 0.18f + age * 0.18f);
                        Streak(tail - direction * 0.30f, tail + direction * 0.17f, 0.047f,
                            Blue, fade * 0.64f);
                    }
                    break;
                default:
                    bool block = cue.Kind == RectangleCombat.CueKind.Block;
                    Color tint = block ? Blue : cue.Magic ? new Color(1f, 0.44f, 0.61f) : Amber;
                    Particle(point, (block ? 0.60f : 0.89f) * (1 + age * 0.65f), tint, fade * fade);
                    Particle(point, 0.38f * fade, SpellCore, fade);
                    if (block) DrawSpellRing(point, 0.18f + age * 0.62f, 1.25f, 0.08f * fade, new Color(tint.r, tint.g, tint.b, fade));
                    for (int i = 0; i < (block ? 6 : 10); i++)
                    {
                        float arc = (i / 9f - 0.5f) * 4.1f;
                        var ray = new Vector2(Mathf.Cos(arc) * direction.x * (block ? -1 : 1), Mathf.Sin(arc));
                        Vector2 spark = point + ray * ((0.16f + age * 1.12f) * (0.66f + i % 4 * 0.19f));
                        Streak(spark - ray * 0.1f, spark + ray * (0.18f + i % 3 * 0.095f) * fade,
                            0.08f * fade, i % 3 == 0 ? SpellCore : tint, fade);
                    }
                    break;
            }
        }

        private void Streak(Vector2 from, Vector2 to, float width, Color tint, float alpha, bool glow = false)
        {
            var delta = to - from;
            var center = (from + to) / 2;
            tint.a *= alpha;
            Box(center.x, center.y, delta.magnitude + 0.02f, width, tint, Angle(delta), glow);
        }

        private void Particle(Vector2 point, float size, Color tint, float alpha, float stretch = 1, float angle = 0,
            bool glow = false)
        {
            if (alpha <= 0 || size <= 0) return;
            if (particleSprite == null)
            {
                const int sizePx = 32;
                particleTexture = new Texture2D(sizePx, sizePx, TextureFormat.RGBA32, false)
                    { name = "Combat particle", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var pixels = new Color32[sizePx * sizePx];
                for (int y = 0; y < sizePx; y++)
                    for (int x = 0; x < sizePx; x++)
                    {
                        var offset = new Vector2(x + 0.5f, y + 0.5f) * (2f / sizePx) - Vector2.one;
                        float opacity = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.23f, 0.98f, offset.magnitude));
                        pixels[y * sizePx + x] = new Color32(255, 255, 255, (byte)(opacity * 255));
                    }
                particleTexture.SetPixels32(pixels);
                particleTexture.Apply(false, true);
                particleSprite = Sprite.Create(particleTexture, new Rect(0, 0, sizePx, sizePx), Vector2.one * 0.5f,
                    sizePx, 0, SpriteMeshType.FullRect);
                particleSprite.hideFlags = HideFlags.DontSave;
            }
            tint.a *= alpha;
            Box(point.x, point.y, size * stretch, size, tint, angle, glow).sprite = particleSprite;
        }

        private static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        private static Vector2 Unit(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        private void DrawShield(RectangleCombat world, RectangleFighter fighter)
        {
            Vector2 center = fighter.MiniShieldBounds.center;
            var ward = new Color(0.33f, 0.95f, 0.82f, 0.85f);
            if (world.ShieldActive(fighter))
            {
                DrawSpellRing(center, 0.24f, 2f, 0.05f, ward);
                Box(center.x, center.y, 0.13f, 0.13f, Color.white, 45);
                for (int i = 0; i < 5; i++)
                {
                    float hp = Mathf.Clamp01(fighter.MiniShieldHealth - i);
                    var color = Color.Lerp(new Color(0.11f, 0.25f, 0.24f), ward, hp);
                    Box(center.x + (i - 2) * 0.09f, center.y - 0.55f, 0.065f, 0.045f, color);
                }
            }
            else if (fighter.MiniShieldBrokenAt >= 0 && world.Frame - fighter.MiniShieldBrokenAt < 5)
            {
                float phase = (world.Frame - fighter.MiniShieldBrokenAt + 1) / 5f;
                ward.a *= 1 - phase;
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * 2 * Mathf.PI / 7;
                    var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.16f + phase * 0.44f);
                    Box(center.x + offset.x, center.y + offset.y, 0.075f, 0.125f, ward, angle * Mathf.Rad2Deg + 30);
                }
            }
        }

        private void DrawStompDebris(RectangleCombat world, RectangleFighter fighter, MoveSpec spec)
        {
            int elapsed = fighter.Elapsed - spec.Startup;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int age = Mathf.Max(0, elapsed - 6); age <= Mathf.Min(elapsed, 5); age++)
                {
                    // Each frame emits from the tile at the moving front.
                    var point = world.StompTip(fighter, side, spec.Startup + age);
                    var sprite = blockArt?.GroundSpriteAt(point + Vector2.down * 0.06f);
                    float t = (elapsed - age) / 24f;
                    if (age > 0 && point == world.StompTip(fighter, side, spec.Startup + age - 1)) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        float x = point.x + side * (0.06f * i + t * (0.6f + 1.4f * i));
                        float y = point.y + 0.08f + t * (3.4f - 0.65f * i) - 7f * t * t;
                        float opacity = 1f - Mathf.Clamp01(t * 3.8f);
                        var tint = sprite != null ? new Color(1, 1, 1, opacity) : new Color(0.56f, 0.38f, 0.23f, opacity);
                        float size = 0.17f - i * 0.032f;
                        if (sprite != null) size /= Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
                        var chip = Box(x, y, size, size, tint, side * (23 + i * 38 + t * 330));
                        if (sprite != null) chip.sprite = sprite;
                    }
                }
            }
        }

        private void DrawSpellRing(Vector2 center, float radius, float heightRatio, float thickness, Color color,
            bool glow = false)
        {
            const int segments = 24;
            Vector2 previous = center + Vector2.right * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                Vector2 point = center + radius * new Vector2(Mathf.Cos(angle), heightRatio * Mathf.Sin(angle));
                Vector2 delta = point - previous;
                Vector2 middle = (point + previous) * 0.5f;
                Box(middle.x, middle.y, delta.magnitude + thickness, thickness, color,
                    Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, glow);
                previous = point;
            }
        }

        private void DrawFinishPoint(RectangleCombat world)
        {
            if (!world.HasFinishPoint) return;
            float x = world.FinishX;
            float y = world.FinishGroundY + 1;
            if (world.ExitLocked)
            {
                Box(x, y, 0.55f, 1.95f, new Color32(92, 26, 47, 255));
                for (int i = -1; i <= 1; i++)
                    Box(x, y + i * 0.62f, 0.72f, 0.15f, new Color32(255, 116, 99, 255));
                return;
            }
            for (int i = 5; i >= 1; i--)
                Box(x, y, 0.55f + i * 0.17f, 1.95f + i * 0.17f, new Color(0.10f, 0.52f, 1f, 0.075f));
            Box(x, y, 0.55f, 1.95f, new Color(0.25f, 0.72f, 1f, 0.85f));
            Box(x, y, 0.38f, 1.78f, new Color(0.67f, 0.91f, 1f, 0.80f));
        }
    }
}
