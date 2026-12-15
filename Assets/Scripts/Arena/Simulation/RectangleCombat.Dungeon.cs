using System.Collections.Generic;
using UnityEngine;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        internal const float TurretRange = 9f;
        internal const float VisorBlastRadius = 2.1f;
        private const int TurretHealth = 7;
        internal const string GateMessage = "This area currently cannot be accessed";
        internal int BossIndex { get; private set; } = -1;
        internal bool IsFinal => BossIndex >= 0;
        internal float GateX { get; private set; }
        internal int GateNoticeUntil { get; private set; }
        internal int GateRecoveryUntil { get; private set; }
        internal bool BossAwake { get; private set; }
        internal int SummonedAt { get; private set; }
        internal bool GoblinsAlert { get; private set; }
        internal bool GateLocked => IsFinal && !BossAwake && Fighters.Exists(f =>
            (f.IsTurret || f.Goblin != GoblinRole.None) && f.IsAlive);

        internal bool InEncounter(RectangleFighter fighter)
        {
            if (!IsFinal) return true;
            if (!fighter.IsAlive || fighter.Concealed) return false;
            if (fighter.IsBossMage) return BossAwake;
            return fighter.Goblin == GoblinRole.None || GoblinsAlert;
        }

        internal static RectangleCombat CreateDungeon(FighterClass character)
        {
            var world = CreatePlayerWorld(character, null);
            world.HazardsEnabled = false;
            world.TacticalEnemies = true;
            return world;
        }

        internal void PopulateDungeon(int roomWidth, float mageX)
        {
            // Use the same entrance column as the doorway in the backdrop.
            int columns = Mathf.RoundToInt((Terrain.MaxX - Terrain.MinX) / BlockWidth);
            GateX = Terrain.MinX + FinalBossArenaBackdrop.EntranceColumn(columns, roomWidth) * BlockWidth;
            float floor = Terrain.Surface(mageX);
            // Coordinates use the same 64-column design grid as BranchingCaveBuilder.
            float Column(float x) => Mathf.Lerp(Terrain.MinX, GateX, x / 64f);
            void Place(RectangleFighter fighter, float column, float height)
            {
                Vector2 feet = Terrain.GroundedSpawn(Column(column), floor + height, fighter, Fighters, Fighters.Count);
                fighter.X = feet.x;
                fighter.Y = feet.y;
                if (fighter.IsTurret)
                {
                    fighter.HoverFloor = feet.y;
                    fighter.Y += 2.6f;
                    fighter.AimX = -1;
                }
                Fighters.Add(fighter);
            }
            RectangleFighter Turret(int number) => new RectangleFighter
            {
                Name = $"Gundam {number}", IsTurret = true, Health = TurretHealth, MaxHealth = TurretHealth, Facing = -1
            };
            Place(Turret(1), 18, 0);
            Place(Turret(2), 15.5f, -8);
            Place(Turret(3), 61.5f, 0);
            var (shield, spear, axe) = GoblinTrio(-1);
            Place(shield, 55.5f, 4);
            Place(spear, 57, 5);
            Place(axe, 58.5f, 5);
            shieldFollowTarget = shield.X;

            BossIndex = Fighters.Count;
            Fighters.Add(new RectangleFighter
            {
                Name = "Boss Mage", IsBossMage = true, Class = FighterClass.Wizard,
                Health = 28, MaxHealth = 28, Facing = -1, X = mageX, Y = floor, TerrainGrounded = true
            });
        }

        private void RepelAtGate(RectangleFighter player)
        {
            if (player.X + player.HalfWidth < GateX) return;
            EndMove(player);
            Terrain.Move(player, GateX - player.HalfWidth - 0.6f - player.X, 0, false);
            player.VelocityX = -10;
            GateNoticeUntil = Frame + FramesPerSecond;
            LastEvent = GateMessage;
        }

        private int VisibleTarget(int index, float range)
        {
            var attacker = Fighters[index];
            int best = -1;
            float closest = range * range;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var target = Fighters[i];
                if (!target.IsAlive || target.IsHidden || !Opponents(index, i) ||
                    (!attacker.Charmed && !target.IsPlayer) || target.Concealed ||
                    (target.IsBossMage && !BossAwake)) continue;
                Vector2 end = CorePosition(target);
                float distance = (end - CorePosition(attacker)).sqrMagnitude;
                if (distance > closest || Terrain.ClipBeam(CorePosition(attacker), end) != end) continue;
                if (attacker.TauntedUntil > Frame && attacker.TauntedBy == i) return i;
                best = i;
                closest = distance;
            }
            return best;
        }

        private void PlanTurret(int index)
        {
            var turret = Fighters[index];
            int target = VisibleTarget(index, TurretRange);
            if (target < 0) return;
            if (turret.FirstSawPlayerAt < 0) turret.FirstSawPlayerAt = Frame;
            var aim = CorePosition(Fighters[target]) - CorePosition(turret);
            SetAim(turret, aim.x, aim.y);
            Start(index, CombatMove.Pulse, aim.x, aim.y);
        }

        private void Hover(RectangleFighter turret)
        {
            if (turret.Concealed) return;
            float phase = (Frame - turret.FirstSawPlayerAt) * 0.14f;
            float height = turret.HoverFloor + 0.85f + 0.45f * Mathf.Cos(phase);
            float y = Mathf.MoveTowards(turret.Y, height, 5 * MotionStep);
            if (Terrain.Fits(turret.X, y, turret)) turret.Y = y;
            turret.VelocityX = turret.VelocityY = 0;
            turret.TerrainGrounded = false;
        }

        private void FirePulse(int index, MoveSpec spec)
        {
            var turret = Fighters[index];
            int target = VisibleTarget(index, TurretRange);
            if (target < 0) return;
            turret.MoveCue = CombatMove.Pulse;
            var origin = CorePosition(turret);
            var direction = (CorePosition(Fighters[target]) - origin).normalized;
            SetAim(turret, direction.x, direction.y);
            Projectiles.Add(new RectangleProjectile
            {
                Owner = index, IsPulse = true, Spec = spec, X = origin.x, Y = origin.y,
                VelocityX = direction.x * 19, VelocityY = direction.y * 19, WeaponRangeLeft = TurretRange
            });
        }

        internal static Vector2 VisorCenter(RectangleFighter turret) =>
            new Vector2(turret.X + turret.Facing * 0.22f, turret.Y + 1f);

        internal VisorPhysics Visors;

        private void HitTurret(RectangleFighter turret, Hit hit)
        {
            if (turret.Concealed) turret.FirstSawPlayerAt = Frame;
            combatCues.Add(new CombatCue(VisorCenter(turret), Vector2.up, Frame, CueKind.Hit, true));
            if (!Fighters[hit.Attacker].IsPlayer || !hit.Contact.HasValue || hit.GroundWave ||
                Mathf.Abs(hit.Contact.Value.y - VisorCenter(turret).y) > 0.28f ||
                hit.Direction * turret.Facing >= 0) return;
            turret.Health = 0;
            turret.DetachedAt = Frame;
            turret.VisorPosition = VisorCenter(turret);
            // A stronger strike carries the explosive shell farther in the direction of impact.
            turret.VisorVelocity = new Vector2(Mathf.Sign(hit.Direction) * Mathf.Clamp(hit.Spec.Push - 3, 0, 8), 3.5f);
        }

        private void AdvanceDungeon(List<Hit> hits)
        {
            if (!GateLocked && !BossAwake && Fighters.Exists(f => f.IsPlayer && f.IsAlive && f.X >= GateX))
            {
                BossAwake = true;
                Fighters[BossIndex].Cooldowns[(int)CombatMove.Summon] = 2 * FramesPerSecond;
                foreach (var player in Fighters)
                {
                    if (!player.IsPlayer || !player.IsAlive) continue;
                    float recoveryFloor = Mathf.Ceil(player.MaxHealth * 0.75f);
                    if (player.Health >= recoveryFloor) continue;
                    player.Health = recoveryFloor;
                    GateRecoveryUntil = Frame + 2 * FramesPerSecond;
                }
            }
            for (int i = 0; i < Fighters.Count; i++)
            {
                var fighter = Fighters[i];
                if (fighter.HeldBy >= 0) AdvanceGrab(fighter);
                if (!fighter.VisorFalling) continue;
                Vector2 from = fighter.VisorPosition - Vector2.up * 0.3f;
                const float dt = 1f / FramesPerSecond;
                bool struckActor = false;
                if (Visors != null) struckActor = Visors.Step(fighter, Fighters, FallGravity, dt);
                else
                {
                    fighter.VisorVelocity += Vector2.down * (FallGravity * dt);
                    fighter.VisorPosition += fighter.VisorVelocity * dt;
                    fighter.VisorAngle += 504 * fighter.Facing * dt;
                }
                Vector2 to = fighter.VisorPosition - Vector2.up * 0.3f;
                Vector2 contact = Terrain.ClipBeam(from, to);
                if (contact == to && !struckActor && Frame - fighter.DetachedAt < 2 * FramesPerSecond) continue;
                if (struckActor) contact = fighter.VisorPosition;
                fighter.ExplodedAt = Frame;
                ExplodeFireball(new RectangleProjectile
                {
                    Owner = i, Spec = new MoveSpec("Visor blast", 0, 0, damage: 4, stun: 4)
                }, contact, hits);
                LastEvent = "The visor exploded on impact.";
            }
        }

        private static MoveSpec MageSpec(RectangleFighter mage, CombatMove move) => move switch
        {
            CombatMove.Special => new MoveSpec("Inferno", 13, 26, 54, 7, stun: 7, projectile: true),
            CombatMove.MagicHit => new MoveSpec("Arcane volley", 9, 21, 52, projectile: true),
            CombatMove.Punch => new MoveSpec("Crushing fist", 5, 13, 32, 4, 2.2f, 9, 4, active: 2),
            CombatMove.Grab => new MoveSpec("Grasp and hurl", 7, 19, 48, 3, 1.65f),
            CombatMove.Stomp => new MoveSpec("Ground pound", 10, 21, 50, 5, 6, 15, 5, launch: 7),
            CombatMove.Summon => new MoveSpec("Summon golems", 2 * FramesPerSecond, 64, 144),
            _ => BaseSpec(mage, move)
        };

        private void PlanMage(int index)
        {
            if (!BossAwake) return;
            int target = VisibleTarget(index, 18);
            if (target < 0) return;
            var mage = Fighters[index];
            var victim = Fighters[target];
            var aim = CorePosition(victim) - CorePosition(mage);
            float distance = Mathf.Abs(aim.x);
            if (distance < 4.2f && OverlapHeight(mage, victim))
            {
                if (CanStrike(index, CombatMove.Punch, victim) && Start(index, CombatMove.Punch, aim.x, 0)) return;
                if (CanStrike(index, CombatMove.Grab, victim) && Start(index, CombatMove.Grab, aim.x, 0)) return;
                if (Start(index, CombatMove.Stomp, aim.x, 0)) return;
            }
            if (Start(index, CombatMove.Summon, aim.x, 0)) return;
            if (distance < 4.2f) return;
            // Compensate for fireball gravity at full power, then commit to the telegraphed aim.
            float travel = distance / 29f;
            if (Start(index, CombatMove.Special, aim.x, aim.y + 14 * travel * travel)) return;
            if (distance <= 12 && Start(index, CombatMove.MagicHit, aim.x, aim.y,
                spellTargets: new Dictionary<int, int> { [target] = 2 })) return;
            if (distance > 8) Start(index, CombatMove.Move, aim.x, 0);
        }

        private void AdvanceGrab(RectangleFighter victim)
        {
            var mage = Fighters[victim.HeldBy];
            if (mage.IsAlive && mage.Move == CombatMove.Grab && Frame < victim.ThrowAt)
            {
                Terrain.Move(victim, 0, 0.16f, false);
                return;
            }
            victim.HeldBy = -1;
            victim.Stun = 0;
            if (mage.Move != CombatMove.Grab || !mage.IsAlive) return;
            victim.VelocityX = mage.Facing * 21;
            victim.VelocityY = 9;
            combatCues.Add(new CombatCue(CorePosition(victim), Vector2.right * mage.Facing, Frame, CueKind.Hit, true));
        }

        private void ResolveSummon()
        {
            var mage = Fighters[BossIndex];
            if (!mage.IsAlive || mage.Move != CombatMove.Summon ||
                mage.Elapsed != Spec(mage, CombatMove.Summon).Startup || SummonedAt > 0) return;
            SummonedAt = Frame;
            for (int side = -1; side <= 1; side += 2)
            {
                var golem = new RectangleFighter
                {
                    Name = side < 0 ? "Golem 1" : "Golem 2", IsGolem = true, Health = 10, MaxHealth = 10,
                    TerrainGrounded = true, Stun = 12
                };
                float x = Mathf.Clamp(mage.X + side * 5, GateX + 4, Terrain.MaxX - 3);
                var feet = Terrain.GroundedSpawn(x, Terrain.Surface(x), golem, Fighters, Fighters.Count);
                golem.X = feet.x;
                golem.Y = feet.y;
                golem.Facing = Player.X < feet.x ? -1 : 1;
                Fighters.Add(golem);
            }
            LastEvent = "The Boss Mage summoned two golems.";
        }
    }
}
