using System;
using System.Collections.Generic;
using UnityEngine;


namespace WelpTimeToDie.RectanglePrototype
{
    public struct MoveSpec
    {
        public string Name;
        public int Startup, Duration, Recharge, Damage, Stun, Active;
        public float Reach, Push, Launch;
        public bool Projectile, Unstoppable;

        public MoveSpec(string name, int startup, int duration, int recharge = 0,
            int damage = 0, float reach = 0, float push = 0, int stun = 0,
            bool projectile = false, bool unstoppable = false, int active = 1, float launch = 0)
        {
            Name = name; Startup = startup; Duration = duration; Recharge = recharge;
            Damage = damage; Reach = reach; Push = push; Stun = stun;
            Projectile = projectile; Unstoppable = unstoppable; Active = active; Launch = launch;
        }
    }

    public sealed class RectangleProjectile
    {
        public float X, Y, VelocityX, VelocityY;
        internal float WeaponRangeLeft;
        internal bool IsFireball;
        internal int MissileTarget = -1;
        public int Owner;
        public MoveSpec Spec;
        public RectangleProjectile Copy() => (RectangleProjectile)MemberwiseClone();
    }

    public sealed partial class RectangleCombat
    {
        public const int FramesPerSecond = 24, PreviewFrames = 24;
        public const int DefaultBlockFrames = 8, MaxBlockFrames = PreviewFrames;
        public const float Width = 30, Height = 12, Ground = 1.4f;
        public const float SpikeLeft = 17, SpikeRight = 20;
        public const float BodySpacing = 1.1f;
        private const float GolemSpeedMultiplier = 1.5f * 1.25f;
        internal const float CloseGolemOffset = 3f, FarGolemOffset = -5f;
        private const int RockSpikeFrames = 4;
        private const int MotionSubsteps = 2;
        private const float MotionStep = 1f / (FramesPerSecond * MotionSubsteps);
        private const float StepSpeed = 7.2f, DashSpeed = 20f, DashKickSpeed = 10.5f;
        private const float GroundAcceleration = 120f, AirAcceleration = 30f;
        private const float GroundBrake = 32f, GroundDrag = 2.5f, AirBrake = 2f, HitstunBrake = 22f;
        private const float JumpSpeed = 14.5f, JumpDrift = 3f;
        private const float RiseGravity = 38f, FallGravity = 54f, MaxFallSpeed = 26f;
        public const float LegacyMovementPower = 0.3f, MinMovementPower = 0.1f;
        public readonly List<RectangleFighter> Fighters = new List<RectangleFighter>();
        public readonly List<RectangleProjectile> Projectiles = new List<RectangleProjectile>();
        private readonly List<(Vector2 Center, int Frame, bool IsFireball)> spellBursts =
            new List<(Vector2 Center, int Frame, bool IsFireball)>();
        internal IReadOnlyList<(Vector2 Center, int Frame, bool IsFireball)> SpellBursts => spellBursts;
        internal const int CharmFrames = 5 * FramesPerSecond, CharmRecharge = CharmFrames + 30;
        internal const int MaxMissiles = 3, SpellBurstFrames = 7;
        internal const float FireballRadius = 3.2f, ArcanePushRadius = 4.3f;
        private uint stunRandomState;
        public bool HazardsEnabled { get; set; } = true;
        public bool TacticalEnemies { get; set; }
        public RectangleTerrain Terrain { get; set; }
        private float LeftLimit(RectangleFighter fighter) =>
            Terrain == null ? 0.6f * fighter.SizeMultiplier : Terrain.MinX + fighter.HalfWidth;
        private float RightLimit(RectangleFighter fighter) =>
            Terrain == null ? Width - 0.6f * fighter.SizeMultiplier : Terrain.MaxX - fighter.HalfWidth;
        public int Frame { get; private set; }
        internal int LastPlayerBlockFrame { get; private set; }
        private List<(string Move, float Damage)> playerHitsThisFrame;
        internal IReadOnlyList<(string Move, float Damage)> PlayerHitsThisFrame => playerHitsThisFrame;
        internal bool RockSpikeRaisedThisFrame { get; private set; }
        public string LastEvent { get; private set; } = "Read enemy intent, choose a move, then preview before committing.";
        public RectangleFighter Player => Fighters[0];
        public bool Lost => !Player.IsAlive;
        public bool Won
        {
            get
            {
                if (HasFinishPoint && (Lost || Player.X < FinishX - 0.05f ||
                    Player.Y > FinishGroundY + 2 || Player.Y + Player.BodyHeight < FinishGroundY)) return false;
                for (int i = 1; i < Fighters.Count; i++)
                    if (Fighters[i].IsAlive && (!HasFinishPoint || Fighters[i].IsGolem)) return false;
                return true;
            }
        }
        public bool Finished => Lost || Won;
        public bool SpikesActive => HazardsEnabled && Frame % 48 >= 8 && Frame % 48 < 24;
        public bool SpikesWarning => HazardsEnabled && Frame % 48 < 8;

        private RectangleCombat(uint stunSeed) => stunRandomState = stunSeed == 0 ? 1 : stunSeed;

        public static RectangleCombat Create(FighterClass character, uint? stunSeed = null)
        {
            var world = new RectangleCombat(stunSeed ?? unchecked((uint)Guid.NewGuid().GetHashCode()));
            int hp = character == FighterClass.Barbarian ? 14 : character == FighterClass.Rogue ? 10 : 9;
            world.Fighters.Add(new RectangleFighter { Name = "YOU", Class = character, IsPlayer = true, X = 8, Y = Ground, MaxHealth = hp, Health = hp });
            world.Fighters.Add(new RectangleFighter { Name = "GUARD", Class = FighterClass.Barbarian, X = 11, Y = Ground, Facing = -1, MaxHealth = 7, Health = 7 });
            world.Fighters.Add(new RectangleFighter { Name = "GOLEM", Class = FighterClass.Barbarian, IsGolem = true, Armored = true, X = 24, Y = Ground, Facing = -1, MaxHealth = 15, Health = 15 });
            world.PlanEnemies();
            return world;
        }

        public static RectangleCombat CreateBasic(FighterClass character, bool golemEncounter = false, uint? stunSeed = null)
        {
            var world = Create(character, stunSeed);
            world.Fighters.RemoveAt(2);
            var enemy = world.Fighters[1];
            enemy.IsGolem = golemEncounter;
            enemy.Name = golemEncounter ? "GOLEM" : "ENEMY";
            if (golemEncounter) enemy.Health = enemy.MaxHealth = enemy.MaxHealth * 3 / 2;
            world.HazardsEnabled = false;
            return world;
        }

        public static RectangleCombat CreateGolemPair(FighterClass character, uint? stunSeed = null)
        {
            var world = CreateBasic(character, golemEncounter: true, stunSeed: stunSeed);
            world.TacticalEnemies = true;
            var first = world.Fighters[1];
            first.Name = "Golem 1";
            var second = first.Copy();
            second.Name = "Golem 2";
            world.Fighters.Add(second);
            world.PositionGolemPair();
            return world;
        }

        internal void PositionGolemPair()
        {
            for (int i = 1; i < Fighters.Count; i++)
            {
                var golem = Fighters[i];
                float offset = i == 1 ? CloseGolemOffset : FarGolemOffset;
                golem.X = Clamp(Player.X + offset, LeftLimit(golem), RightLimit(golem));
                golem.Y = Terrain?.Surface(golem.X, golem.HalfWidth) ?? Ground;
                golem.TerrainGrounded = Terrain == null ? null : true;
                golem.Facing = golem.X < Player.X ? 1 : -1;
                EndMove(golem);
                Array.Clear(golem.Cooldowns, 0, golem.Cooldowns.Length);
            }
            PlanEnemies();
        }

        public RectangleCombat Copy()
        {
            var copy = new RectangleCombat(stunRandomState)
            {
                Frame = Frame, LastEvent = LastEvent, HazardsEnabled = HazardsEnabled,
                TacticalEnemies = TacticalEnemies, Terrain = Terrain?.Copy(), LastPlayerBlockFrame = LastPlayerBlockFrame,
                playerHitsThisFrame = playerHitsThisFrame, RockSpikeRaisedThisFrame = RockSpikeRaisedThisFrame,
                HasFinishPoint = HasFinishPoint, goblinTunnel = goblinTunnel, shieldFollowTarget = shieldFollowTarget,
                shieldFollowTargets = shieldFollowTargets?.Count > 0
                    ? new Queue<(int DueFrame, float X)>(shieldFollowTargets) : null
            };
            foreach (var fighter in Fighters) copy.Fighters.Add(fighter.Copy());
            foreach (var projectile in Projectiles) copy.Projectiles.Add(projectile.Copy());
            copy.spellBursts.AddRange(spellBursts);
            return copy;
        }

        public static MoveSpec Spec(RectangleFighter fighter, CombatMove move)
        {
            if (fighter.Goblin != GoblinRole.None) return GoblinSpec(fighter, move);
            var spec = UnadjustedSpec(fighter, move);
            if (!fighter.IsGolem && spec.Damage > 0)
            {
                int reduction = spec.Duration < 15 ? 3 : 4;
                spec.Startup -= reduction;
                spec.Duration -= reduction;
                spec.Recharge -= reduction;
            }
            return spec;
        }

        private static MoveSpec UnadjustedSpec(RectangleFighter fighter, CombatMove move)
        {
            if (move == CombatMove.RaiseRock)
            {
                var punch = UnadjustedSpec(fighter, CombatMove.Punch);
                return new MoveSpec("Raise rock", 8, 8, 26, punch.Damage, push: punch.Push, stun: punch.Stun);
            }
            if (move == CombatMove.CoreLaser)
            {
                var heavy = UnadjustedSpec(fighter, CombatMove.Heavy);
                return new MoveSpec("Core laser", 15, 21, 34, heavy.Damage, 6, heavy.Push, heavy.Stun, active: 6);
            }
            var spec = BaseSpec(fighter, move);
            if (!fighter.IsGolem) return spec;

            int startup = spec.Startup * 6 / 5;
            spec.Duration += startup - spec.Startup;
            spec.Startup = startup;
            spec.Damage = spec.Damage * 3 / 2;
            return spec;
        }

        private static MoveSpec BaseSpec(RectangleFighter fighter, CombatMove move)
        {
            switch (move)
            {
                case CombatMove.MagicHit:
                    int frames = MissileCastFrames(fighter.SpellTargets.Length);
                    return new MoveSpec("Magic Missiles", 3, frames, frames, projectile: true);
                case CombatMove.Charm: return new MoveSpec("Charm", 1, 4, CharmRecharge);
                case CombatMove.FlyUp: return new MoveSpec("Fly Up", 0, 8, 16);
                case CombatMove.Move: return new MoveSpec("Step", 0, 8);
                case CombatMove.Dash: return new MoveSpec(fighter.IsWizardPlayer ? "Blink" : "Dash", fighter.IsWizardPlayer ? 6 : 0, 6, 12);
                case CombatMove.Jump: return new MoveSpec("Jump", 0, 12, 16);
                case CombatMove.Punch: return new MoveSpec("Punch", 4, 9, 12, 2, 2.3f, 3, 4);
                case CombatMove.Uppercut: return new MoveSpec("Uppercut", 6, 15, 15, 3, 2.1f, 2, 12, active: 2, launch: 11);
                case CombatMove.Kick: return new MoveSpec(fighter.IsPlayer ? "Kick" : "Shove", 7, 16, fighter.IsPlayer ? 18 : 16, 3, 3.3f, 9, 9, active: 3);
                case CombatMove.DashKick: return new MoveSpec(fighter.IsPlayer ? "Dash kick" : "Rush", 8, 21, 24, 3, 2.5f, 11, 10, active: 4);
                case CombatMove.Sweep: return new MoveSpec("Sweep", 5, 12, 18, 1, 1.9f, 1, 11, active: 2);
                case CombatMove.Backstep: return fighter.IsWizardPlayer
                    ? new MoveSpec("Blink Back", 5, 5, 10) : new MoveSpec("Backstep", 0, 5, 9);
                case CombatMove.Heavy: return fighter.Armored
                    ? new MoveSpec("UNSTOPPABLE SLAM", 12, 22, 28, 4, 3.2f, 9, 8, unstoppable: true)
                    : new MoveSpec("Heavy strike", 9, 18, 24, 4, 3, 8, 7);
                case CombatMove.Block: return fighter.IsWizardPlayer ? new MoveSpec("Arcane Push", 3, 8, 3)
                    : fighter.IsPlayer ? new MoveSpec("Block", 0, fighter.BlockFrames, GuardRecharge(fighter, fighter.BlockFrames))
                    : new MoveSpec("Block", 0, DefaultBlockFrames, 4);
                case CombatMove.Special:
                    if (fighter.Class == FighterClass.Wizard) return new MoveSpec("Fireball", 6, 17, 24, 6, 0, 10, 7, true);
                    if (fighter.Class == FighterClass.Rogue) return new MoveSpec("Throw dagger", 5, 11, 18, 2, 0, 3, 4, true);
                    return new MoveSpec("Uppercut", 7, 14, 22, 3, 2.6f, 6, 8, launch: 8);
                case CombatMove.Wait: return new MoveSpec("Hold", 0, fighter.IsPlayer ? 0 : 4);
                default: return new MoveSpec("Ready", 0, 0);
            }
        }

        public static bool UsesMovementAim(CombatMove move) =>
            move == CombatMove.Dash || move == CombatMove.Jump || move == CombatMove.DashKick || move == CombatMove.Heavy;

        internal static int BlockRecharge(int frames) => (frames + 1) / 2;
        internal static int GuardRecharge(RectangleFighter fighter, int frames) =>
            fighter.IsWizardPlayer ? 3 : BlockRecharge(frames);

        internal static bool IsGolemRangedMove(CombatMove move) =>
            move == CombatMove.RaiseRock || move == CombatMove.CoreLaser;

        public bool CanStart(int index, CombatMove move)
        {
            if (Finished || index < 0 || index >= Fighters.Count || move <= CombatMove.None || (int)move >= Enum.GetValues(typeof(CombatMove)).Length) return false;
            var fighter = Fighters[index];
            if (fighter.Goblin != GoblinRole.None)
            {
                if (!IsGoblinMoveAvailable(fighter, move)) return false;
            }
            else if (move >= CombatMove.ShieldBash && move <= CombatMove.UnarmedPunch) return false;
            if ((move == CombatMove.MagicHit || move == CombatMove.Charm || move == CombatMove.FlyUp) &&
                (!fighter.IsPlayer || fighter.Class != FighterClass.Wizard)) return false;
            if (IsGolemRangedMove(move) && (!fighter.IsGolem || fighter.IsPlayer ||
                (move == CombatMove.RaiseRock && !Player.IsGrounded))) return false;
            bool needsGround = (move == CombatMove.Jump && !fighter.IsPlayer) ||
                move == CombatMove.Sweep || (move == CombatMove.Backstep && !fighter.IsWizardPlayer);
            return fighter.IsReady && fighter.Cooldowns[(int)move] == 0 && (!needsGround || fighter.IsGrounded);
        }

        public bool Start(int index, CombatMove move, float aimX, float aimY, float power = 1,
            int blockFrames = DefaultBlockFrames, IReadOnlyDictionary<int, int> spellTargets = null)
        {
            if (!CanStart(index, move)) return false;
            var fighter = Fighters[index];
            if (move == CombatMove.Charm || move == CombatMove.MagicHit)
            {
                var targets = new List<int>(MaxMissiles);
                int limit = move == CombatMove.Charm ? 1 : MaxMissiles;
                if (spellTargets == null) return false;
                foreach (var pair in spellTargets)
                {
                    if (pair.Value < 1 || pair.Value > limit - targets.Count || !CanTargetSpell(index, pair.Key))
                        return false;
                    for (int missile = 0; missile < pair.Value; missile++) targets.Add(pair.Key);
                }
                if (targets.Count == 0) return false;
                fighter.SpellTargets = targets.ToArray();
            }
            if (move == CombatMove.RaiseRock)
                fighter.RockSpike = Terrain?.SpikeAtFeet(Player) ?? new Rect(Mathf.Floor(Player.X), Ground, 1, 1);
            if (move == CombatMove.CoreLaser)
                AimLaserAtPlayer(fighter);
            else if (!fighter.IsWizardPlayer || move != CombatMove.Block)
                SetAim(fighter, aimX, aimY);
            fighter.Move = move; fighter.Elapsed = 0; fighter.HitTargets = 0;
            fighter.GoblinMoveTarget = null;
            fighter.Power = Clamp(power, MinMovementPower, 1);
            if (fighter.IsPlayer && move == CombatMove.Block)
                fighter.BlockFrames = Math.Clamp(blockFrames, 1, MaxBlockFrames);
            else
                fighter.Cooldowns[(int)move] = Spec(fighter, move).Recharge;
            return true;
        }

        private static void SetAim(RectangleFighter fighter, float aimX, float aimY)
        {
            double length = Math.Sqrt(aimX * aimX + aimY * aimY);
            if (length < 0.001) { aimX = fighter.Facing; aimY = 0; length = 1; }
            fighter.AimX = (float)(aimX / length); fighter.AimY = (float)(aimY / length);
            if (Math.Abs(aimX) > 0.01f) fighter.Facing = aimX < 0 ? -1 : 1;
        }

        private void AimLaserAtPlayer(RectangleFighter fighter)
        {
            Vector2 offset = CorePosition(Player) - CorePosition(fighter);
            SetAim(fighter, offset.x, offset.y);
        }

        public void PlanEnemies()
        {
            if (Finished) return;
            bool golemPair = Fighters.Count >= 3 && Fighters[1].IsGolem && Fighters[2].IsGolem &&
                Fighters[1].IsAlive && Fighters[2].IsAlive && !Fighters[1].Charmed && !Fighters[2].Charmed;
            if (golemPair) PlanGolemPair();
            for (int i = 1; i < Fighters.Count; i++)
            {
                var enemy = Fighters[i];
                if (!enemy.IsReady) continue;
                if (enemy.Charmed) { PlanCharmedFighter(i); continue; }
                if (enemy.Goblin != GoblinRole.None || (golemPair && i <= 2)) continue;
                float dx = Player.X - enemy.X;
                if (TacticalEnemies)
                {
                    Start(i, ChooseEnemyMove(i, dx), dx, 0);
                    continue;
                }
                CombatMove ranged = ChooseGolemRangedMove(i);
                if (ranged != CombatMove.None)
                {
                    Start(i, ranged, dx, 0);
                    continue;
                }
                CombatMove move = Math.Abs(dx) > 3.1f ? CombatMove.Move
                    : enemy.Cooldowns[(int)CombatMove.Heavy] == 0 ? CombatMove.Heavy
                    : enemy.Cooldowns[(int)CombatMove.Punch] == 0 ? CombatMove.Punch : CombatMove.Wait;
                if (Terrain != null && enemy.IsGrounded && enemy.Cooldowns[(int)CombatMove.Jump] == 0 &&
                    (Player.Y > enemy.Y + 1.2f || !Terrain.Fits(enemy.X + Math.Sign(dx) * 0.65f, enemy.Y + 1.01f, enemy)))
                    move = CombatMove.Jump;
                Start(i, move, dx, 0);
            }
            PlanGoblins();
        }

        private void PlanGolemPair()
        {
            // Let the farther golem cover the approach while the closer one keeps the player busy.
            int near = Math.Abs(Player.X - Fighters[1].X) <= Math.Abs(Player.X - Fighters[2].X) ? 1 : 2;
            int far = 3 - near;
            var partner = Fighters[near];
            if (!IsGolemRangedMove(partner.Move) && !IsGolemRangedMove(Fighters[far].Move) &&
                partner.Stun == 0 && Math.Abs(Player.X - partner.X) <= 6f)
            {
                var ranged = ChooseGolemRangedMove(far);
                if (ranged != CombatMove.None)
                    Start(far, ranged, Player.X - Fighters[far].X, 0);
            }

            PlanGolemPressure(near, far);
            PlanGolemPressure(far, near);
        }

        private void PlanGolemPressure(int index, int partnerIndex)
        {
            var golem = Fighters[index];
            if (!golem.IsReady) return;
            var partner = Fighters[partnerIndex];
            float dx = Player.X - golem.X;
            int facing = dx < 0 ? -1 : 1;
            float distance = Math.Abs(dx);
            float partnerDistance = (Player.X - partner.X) * facing;
            bool clear = Terrain == null || Terrain.ClearStrike(golem, Player);

            // If the player gets past both golems, the trailing golem tries to leap across and restore the flank.
            if (partnerDistance > 0 && partnerDistance < distance && distance <= 5f &&
                !IsGolemRangedMove(partner.Move) && CanStart(index, CombatMove.Jump) &&
                (facing > 0 ? RightLimit(golem) - Player.X : Player.X - LeftLimit(golem)) > BodySpacing &&
                (Terrain == null || Terrain.Fits(golem.X + facing * 0.65f, golem.Y + golem.BodyHeight, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            if (clear && OverlapHeight(golem, Player, 0.2f))
            {
                if (distance < Spec(golem, CombatMove.Punch).Reach + golem.HalfWidth + Player.HalfWidth &&
                    (partner.Move != CombatMove.Punch || golem.Cooldowns[(int)CombatMove.Kick] > 0) &&
                    Start(index, CombatMove.Punch, dx, 0)) return;
                if (distance < Spec(golem, CombatMove.Kick).Reach + golem.HalfWidth + Player.HalfWidth &&
                    Start(index, CombatMove.Kick, dx, 0)) return;
                if (distance < 6f && distance >= 4f && golem.IsGrounded && !IsGolemRangedMove(partner.Move) &&
                    Start(index, CombatMove.DashKick, dx, 0)) return;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(golem.X, golem.Y + 0.5f, golem) &&
                ((Player.IsGrounded && Player.Y > golem.Y + 1.2f) ||
                    !Terrain.Fits(golem.X + facing * 0.65f, golem.Y + 1.01f, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            Start(index, distance > 2.4f || !clear ? CombatMove.Move : CombatMove.Wait, dx, 0);
        }

        private CombatMove ChooseGolemRangedMove(int index)
        {
            var enemy = Fighters[index];
            if (!enemy.IsGolem) return CombatMove.None;
            Vector2 core = CorePosition(enemy), target = CorePosition(Player);
            float distance = Vector2.Distance(core, target);
            if (Math.Abs(core.x - target.x) <= 3.1f && OverlapHeight(enemy, Player, 0.2f))
                return CombatMove.None;
            if (distance <= LaserRange(enemy) && CanStart(index, CombatMove.CoreLaser) &&
                (Terrain == null || Terrain.ClipBeam(core, target) == target))
                return CombatMove.CoreLaser;
            return distance <= 2 * LaserRange(enemy) && CanStart(index, CombatMove.RaiseRock)
                ? CombatMove.RaiseRock : CombatMove.None;
        }

        private CombatMove ChooseEnemyMove(int index, float dx)
        {
            var enemy = Fighters[index];
            float distance = Math.Abs(dx);
            int facing = dx < 0 ? -1 : 1;
            bool clearStrike = Terrain == null || Terrain.ClearStrike(enemy, Player);
            bool inHeight = OverlapHeight(Player, enemy, 0.2f);
            float reachPadding = Player.HalfWidth + enemy.HalfWidth;
            var playerMove = Spec(Player, Player.Move);
            int untilHit = playerMove.Startup - Player.Elapsed;
            bool underThreat = inHeight && clearStrike && playerMove.Damage > 0 && !playerMove.Projectile
                && Player.Facing == -facing && untilHit > -playerMove.Active && untilHit <= 5
                && (Player.HitTargets & (1 << index)) == 0
                && distance < playerMove.Reach + reachPadding + (Player.Move == CombatMove.DashKick ? 1.5f : 0);
            if (underThreat && CanStart(index, CombatMove.Block))
                return CombatMove.Block;

            CombatMove ranged = ChooseGolemRangedMove(index);
            if (ranged != CombatMove.None) return ranged;

            if (clearStrike && inHeight)
            {
                var heavy = Spec(enemy, CombatMove.Heavy);
                bool recovering = playerMove.Damage > 0 && Player.Elapsed >= playerMove.Startup + playerMove.Active;
                if (distance < heavy.Reach + reachPadding && CanStart(index, CombatMove.Heavy)
                    && (Player.Move == CombatMove.Block || (recovering && Player.Remaining >= heavy.Startup - 1)))
                    return CombatMove.Heavy;

                if (distance < 2.6f && CanStart(index, CombatMove.Punch)) return CombatMove.Punch;
                if (distance < 4f && CanStart(index, CombatMove.Kick)) return CombatMove.Kick;
                if (distance >= 4f && distance < 6f && enemy.IsGrounded && CanStart(index, CombatMove.DashKick)
                    && (Terrain == null || Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                    return CombatMove.DashKick;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(enemy.X, enemy.Y + 0.5f, enemy)
                && ((Player.IsGrounded && Player.Y > enemy.Y + 1.2f)
                    || !Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                return CombatMove.Jump;

            // Keep striking distance while attacks recharge or the player lands.
            return distance > 2.4f || !clearStrike ? CombatMove.Move : CombatMove.Wait;
        }

        private struct Hit
        {
            public int Attacker, Target;
            public MoveSpec Spec;
            public float Direction;
            public bool FireballBlast, MagicMissile;
        }

       public bool Step()
        {
            playerHitsThisFrame = null;
            RockSpikeRaisedThisFrame = false;
            if (Finished) return true;
            PlanEnemies();
            Frame++;
            spellBursts.RemoveAll(burst => Frame - burst.Frame >= SpellBurstFrames);
            bool boundary = false;
            bool playerCompletedMove = false;
            var hits = new List<Hit>();
            var stunnedThisFrame = new HashSet<RectangleFighter>();
            foreach (var fighter in Fighters)
            {
                if (!fighter.IsAlive) continue;
                fighter.GoblinTravelSpeed = 0;
                for (int c = 0; c < fighter.Cooldowns.Length; c++) if (fighter.Cooldowns[c] > 0) fighter.Cooldowns[c]--;
                if (fighter.HurtFlash > 0) fighter.HurtFlash--;
                if (fighter.HazardCooldown > 0) fighter.HazardCooldown--;
                if (fighter.Stun > 0)
                {
                    stunnedThisFrame.Add(fighter);
                    if (--fighter.Stun == 0) boundary = true;
                    continue;
                }
                if (fighter.Move == CombatMove.None) continue;
                fighter.Elapsed++;
                if (fighter.Elapsed == 1) BeginMotion(fighter);
            }
            var previousX = new float[Fighters.Count];
            for (int substep = 0; substep < MotionSubsteps; substep++)
            {
                for (int i = 0; i < Fighters.Count; i++) previousX[i] = Fighters[i].X;
                foreach (var fighter in Fighters)
                {
                    if (fighter.IsAlive) AdvanceMotion(fighter, stunnedThisFrame.Contains(fighter));
                }
                SeparateBodies(previousX);
                for (int i = 1; i < Fighters.Count; i++)
                {
                    var fighter = Fighters[i];
                    if (fighter.Goblin == GoblinRole.None || !fighter.IsAlive || !fighter.IsGrounded ||
                        stunnedThisFrame.Contains(fighter)) continue;
                    float travel = fighter.X - previousX[i];
                    fighter.GoblinTravelSpeed += travel * FramesPerSecond;
                    fighter.GoblinStridePhase = Mathf.Repeat(fighter.GoblinStridePhase +
                        Mathf.Min(Mathf.Abs(travel) * 4, 0.46f), 2 * Mathf.PI);
                }
                StepProjectiles(MotionStep, hits);
            }
           for (int i = 0; i < Fighters.Count; i++)
            {
                var attacker = Fighters[i];
                if (!attacker.IsAlive || stunnedThisFrame.Contains(attacker) || attacker.Move == CombatMove.None) continue;
                MoveSpec spec = Spec(attacker, attacker.Move);
                if (attacker.Move == CombatMove.CoreLaser && attacker.Elapsed <= spec.Startup)
                    AimLaserAtPlayer(attacker);
                if (attacker.Elapsed == spec.Startup)
                {
                    if (attacker.Move == CombatMove.Charm) CastCharm(i);
                    if (attacker.Move == CombatMove.MagicHit) CastMissiles(i);
                    if (attacker.IsWizardPlayer && attacker.Move == CombatMove.Block) CastArcanePush(i);
                    if (IsBlink(attacker)) Teleport(attacker);
                }
                if (spec.Damage == 0 || (attacker.Elapsed < spec.Startup || attacker.Elapsed >= spec.Startup + spec.Active)) continue;
                if (IsGolemRangedMove(attacker.Move))
                    StepGolemRangedAttack(i, spec, hits);
                else if (spec.Projectile)
                {
                    if (attacker.IsWizardPlayer && attacker.Move == CombatMove.Special)
                    {
                        CastFireball(i, spec);
                        continue;
                    }
                    float speed = attacker.Class == FighterClass.Rogue ? 26 : 18;
                    Vector2 origin = CorePosition(attacker);
                    bool throwingWeapon = attacker.Move == CombatMove.ThrowWeapon;
                    if (throwingWeapon)
                    {
                        attacker.WeaponReturnsAt = Frame + WeaponReturnFrames;
                        speed = 22;
                    }
                    else origin = new Vector2(attacker.X + attacker.AimX * 0.7f,
                        attacker.Y + 0.9f + attacker.AimY * 0.7f);
                    Projectiles.Add(new RectangleProjectile { Owner = i, X = origin.x, Y = origin.y,
                        VelocityX = attacker.AimX * speed, VelocityY = attacker.AimY * speed, Spec = spec,
                        WeaponRangeLeft = throwingWeapon ? spec.Reach : 0 });
                    LastEvent = $"{attacker.Name} released {spec.Name}. Travel time still matters.";
                }
                else for (int t = 0; t < Fighters.Count; t++)
                    if (Opponents(i, t) && Fighters[t].IsAlive && (attacker.HitTargets & (1 << t)) == 0 &&
                        (attacker.Move != CombatMove.Sweep || Fighters[t].IsGrounded) &&
                        MeleeOverlaps(attacker, Fighters[t], spec.Reach) &&
                        !HasShieldCover(attacker, Fighters[t]) &&
                        (Terrain == null || Terrain.ClearStrike(attacker, Fighters[t])))
                    {
                        attacker.HitTargets |= 1 << t;
                        hits.Add(new Hit { Attacker = i, Target = t, Spec = spec, Direction = attacker.Facing });
                    }
            }
            foreach (var hit in hits) ApplyHit(hit);
            foreach (var fighter in Fighters)
            {
                if (fighter.Charmed && Frame >= fighter.CharmedUntil)
                {
                    fighter.CharmedUntil = 0;
                    EndMove(fighter);
                    fighter.VelocityX = 0;
                }
                if (!fighter.IsAlive) { fighter.Move = CombatMove.None; continue; }
                if (SpikesActive && fighter.X + fighter.HalfWidth > SpikeLeft && fighter.X - fighter.HalfWidth < SpikeRight && fighter.Y < Ground + 0.5f && fighter.HazardCooldown == 0)
                {
                    fighter.Health = Math.Max(0, fighter.Health - 2); fighter.HurtFlash = 4; fighter.HazardCooldown = 12;
                    LastEvent = $"{fighter.Name} took 2 spike damage. Jump traps or knock enemies into them.";
                }
                if (!fighter.IsAlive) { fighter.Move = CombatMove.None; boundary = true; continue; }
                if (fighter.Move != CombatMove.None && fighter.Elapsed >= Spec(fighter, fighter.Move).Duration)
                {
                    if (fighter.IsPlayer) playerCompletedMove = true;
                    EndMove(fighter);
                    boundary = true;
                }
            }
            bool spawned = TrySpawnGoblins();
            if (playerCompletedMove) RecordShieldFollow();
            return spawned || boundary || Finished;
        }

        internal static int MissileCastFrames(int count) => 7 + 3 * (Math.Max(1, count) - 1);

        public bool CanTargetSpell(int caster, int target)
        {
            if (caster < 0 || caster >= Fighters.Count || target < 0 || target >= Fighters.Count ||
                !Opponents(caster, target) || !Fighters[caster].IsAlive || !Fighters[target].IsAlive) return false;
            var start = CorePosition(Fighters[caster]);
            var end = CorePosition(Fighters[target]);
            return Terrain == null || Terrain.ClipBeam(start, end) == end;
        }

        private void CastCharm(int index)
        {
            var caster = Fighters[index];
            caster.Cooldowns[(int)CombatMove.Charm] = CharmRecharge;
            int selected = caster.SpellTargets[0];
            if (!CanTargetSpell(index, selected)) return;
            var target = Fighters[selected];
            EndMove(target);
            target.CharmedUntil = Frame + CharmFrames;
            target.VelocityX = 0;
            LastEvent = $"{target.Name} joins your side for {CharmFrames} frames.";
        }

        private void PlanCharmedFighter(int index)
        {
            var fighter = Fighters[index];
            int closest = -1;
            float distance = float.PositiveInfinity;
            for (int i = 1; i < Fighters.Count; i++)
            {
                if (!Opponents(index, i) || !Fighters[i].IsAlive) continue;
                var candidate = Fighters[i];
                float separation = (CorePosition(candidate) - CorePosition(fighter)).sqrMagnitude;
                if (Terrain != null && !Terrain.ClearStrike(fighter, candidate)) separation += 16;
                if (separation >= distance) continue;
                closest = i;
                distance = separation;
            }
            if (closest < 0) return;

            var target = Fighters[closest];
            float dx = target.X - fighter.X;
            var attack = fighter.Goblin switch
            {
                GoblinRole.Shield => CombatMove.ShieldBash,
                GoblinRole.Spear => fighter.HasWeapon(Frame) ? CombatMove.SpearThrust : CombatMove.UnarmedPunch,
                GoblinRole.Axe => fighter.HasWeapon(Frame) ? CombatMove.AxeSwing : CombatMove.UnarmedPunch,
                _ => CombatMove.Punch
            };
            var spec = Spec(fighter, attack);
            bool inReach = Mathf.Abs(dx) < spec.Reach + target.HalfWidth + fighter.HalfWidth &&
                OverlapHeight(fighter, target, 0.2f) && (Terrain == null || Terrain.ClearStrike(fighter, target));
            if (inReach)
            {
                if (!Start(index, attack, dx, 0)) Start(index, CombatMove.Wait, dx, 0);
            }
            else if (Terrain != null && fighter.IsGrounded &&
                (target.Y > fighter.Y + 1.2f || !Terrain.Fits(fighter.X + Math.Sign(dx) * 0.65f, fighter.Y + 1.01f, fighter)) &&
                Start(index, CombatMove.Jump, dx, 0)) return;
            else Start(index, CombatMove.Move, dx, 0);
        }

        private void CastMissiles(int index)
        {
            var caster = Fighters[index];
            var origin = CorePosition(caster);
            for (int i = 0; i < caster.SpellTargets.Length; i++)
            {
                int target = caster.SpellTargets[i];
                if (!CanTargetSpell(index, target)) continue;
                var start = origin + Vector2.up * ((i - (caster.SpellTargets.Length - 1) * 0.5f) * 0.22f);
                var direction = (CorePosition(Fighters[target]) - start).normalized;
                float angle = (i - (caster.SpellTargets.Length - 1) * 0.5f) * 25f;
                direction = Quaternion.Euler(0, 0, angle) * direction;
                int damage = 2 + (int)(NextCombatRoll() % 3);
                Projectiles.Add(new RectangleProjectile
                {
                    Owner = index, MissileTarget = target, X = start.x, Y = start.y,
                    VelocityX = direction.x * 22, VelocityY = direction.y * 22,
                    Spec = new MoveSpec("Magic Missiles", 0, 0, damage: damage, projectile: true)
                });
            }
        }

        private void CastArcanePush(int index)
        {
            var caster = Fighters[index];
            var center = CorePosition(caster);
            spellBursts.Add((center, Frame, false));
            for (int i = 1; i < Fighters.Count; i++)
            {
                if (!CanTargetSpell(index, i)) continue;
                var target = Fighters[i];
                var offset = CorePosition(target) - center;
                if (offset.sqrMagnitude > ArcanePushRadius * ArcanePushRadius) continue;
                SetForwardSpeed(target, offset.x < 0 ? -1 : 1, Mathf.Lerp(6, 23, caster.Power));
                target.VelocityY = Mathf.Max(target.VelocityY, Mathf.Lerp(2, 7, caster.Power));
            }
            LastEvent = "Arcane Push sent a shockwave outward.";
        }

        internal static bool IsBlink(RectangleFighter fighter) => fighter.IsWizardPlayer &&
            (fighter.Move == CombatMove.Dash || fighter.Move == CombatMove.Backstep);

        private void Teleport(RectangleFighter fighter)
        {
            var start = new Vector2(fighter.X, fighter.Y);
            float distance = (fighter.Move == CombatMove.Dash ? 8f : 6f) * fighter.Power;
            var delta = new Vector2(fighter.AimX, fighter.AimY) * distance;
            Vector2 end = start + delta;
            end = Terrain != null ? Terrain.ClipBlink(start, end, fighter)
                : ClipToBounds(start, end, LeftLimit(fighter), Ground, RightLimit(fighter), Height - fighter.BodyHeight);
            var approach = (end - start).normalized;
            float travel = Vector2.Distance(start, end);
            while (travel > 0 && Fighters.Exists(other => other != fighter && other.IsAlive &&
                Mathf.Abs(end.x - other.X) < BodySpacing + fighter.HalfWidth + other.HalfWidth - 2 * RectangleFighter.BaseHalfWidth &&
                end.y < other.Y + other.BodyHeight && end.y + fighter.BodyHeight > other.Y))
            {
                travel = Mathf.Max(0, travel - 0.05f);
                end = start + approach * travel;
            }
            if (travel <= 0.001f) return;
            fighter.X = end.x;
            fighter.Y = end.y;
            fighter.VelocityX = fighter.VelocityY = 0;
            fighter.TerrainGrounded = Terrain == null ? null : !Terrain.Fits(end.x, end.y - 0.035f, fighter);
            fighter.BlinkFrame = Frame;
            fighter.BlinkOrigin = start;
        }

        private void CastFireball(int index, MoveSpec spec)
        {
            var caster = Fighters[index];
            Vector2 start = CorePosition(caster);
            Vector2 direction = new Vector2(caster.AimX, caster.AimY);
            float speed = Mathf.Lerp(12, 29, caster.Power);
            Projectiles.Add(new RectangleProjectile { Owner = index, X = start.x, Y = start.y, IsFireball = true,
                VelocityX = direction.x * speed, VelocityY = direction.y * speed, Spec = spec });
            LastEvent = "Fireball thrown.";
        }

        private bool StepSpellProjectile(RectangleProjectile shot, float dt, List<Hit> hits)
        {
            var start = new Vector2(shot.X, shot.Y);
            var velocity = new Vector2(shot.VelocityX, shot.VelocityY);
            if (shot.IsFireball)
                velocity.y -= 28f * dt;
            else
            {
                var target = Fighters[shot.MissileTarget];
                if (!target.IsAlive || !Opponents(shot.Owner, shot.MissileTarget)) return true;
                var desired = (CorePosition(target) - start).normalized * 22;
                velocity = Vector2.Lerp(velocity, desired, Mathf.Min(1, 18 * dt)).normalized * 22;
            }

            var delta = velocity * dt;
            if (delta.sqrMagnitude < 0.00000001f)
            {
                shot.VelocityY = velocity.y;
                return false;
            }
            var end = start + delta;
            var terrainEnd = Terrain?.ClipBeam(start, end) ?? end;
            var wall = ClipToBounds(start, end, Terrain?.MinX ?? 0, Terrain?.MinY ?? Ground,
                Terrain?.MaxX ?? Width, shot.IsFireball ? float.PositiveInfinity : Terrain?.MaxY ?? Height);
            bool collided = wall != end || terrainEnd != end;
            float limit = collided ? Mathf.Clamp01(Mathf.Min(Vector2.Dot(terrainEnd - start, delta),
                Vector2.Dot(wall - start, delta)) / delta.sqrMagnitude) : 1;
            if (!shot.IsFireball)
            {
                var target = Fighters[shot.MissileTarget];
                if (SpellIntersects(start, delta, target, limit, out _))
                {
                    hits.Add(new Hit { Attacker = shot.Owner, Target = shot.MissileTarget, Spec = shot.Spec,
                        Direction = velocity.x < 0 ? -1 : 1, MagicMissile = true });
                    return true;
                }
            }
            else
            {
                for (int i = 0; i < Fighters.Count; i++)
                {
                    if (i == shot.Owner || !Fighters[i].IsAlive ||
                        !SpellIntersects(start, delta, Fighters[i], limit, out float entry)) continue;
                    limit = entry;
                    collided = true;
                }
                if (collided)
                {
                    ExplodeFireball(shot, start + delta * limit, hits);
                    return true;
                }
            }
            shot.X = end.x; shot.Y = end.y;
            shot.VelocityX = velocity.x; shot.VelocityY = velocity.y;
            return collided;
        }

        private static bool SpellIntersects(Vector2 start, Vector2 delta, RectangleFighter target, float limit, out float entry)
        {
            const float padding = 0.12f;
            float width = target.HalfWidth + padding;
            entry = 0;
            return Clip(start.x, delta.x, target.X - width, target.X + width, ref entry, ref limit) &&
                Clip(start.y, delta.y, target.Y - padding, target.Y + target.BodyHeight + padding, ref entry, ref limit);
        }

        internal static Vector2 ClipToBounds(Vector2 start, Vector2 end, float left, float bottom, float right, float top)
        {
            var delta = end - start;
            float limit = 1;
            if (end.x < left && delta.x < 0) limit = Mathf.Min(limit, (left - start.x) / delta.x);
            if (end.x > right && delta.x > 0) limit = Mathf.Min(limit, (right - start.x) / delta.x);
            if (end.y < bottom && delta.y < 0) limit = Mathf.Min(limit, (bottom - start.y) / delta.y);
            if (end.y > top && delta.y > 0) limit = Mathf.Min(limit, (top - start.y) / delta.y);
            return limit < 1 ? start + delta * Mathf.Max(0, limit) : end;
        }

        private void ExplodeFireball(RectangleProjectile shot, Vector2 center, List<Hit> hits)
        {
            spellBursts.Add((center, Frame, true));
            for (int i = 0; i < Fighters.Count; i++)
            {
                var target = Fighters[i];
                if (!target.IsAlive) continue;
                var closest = new Vector2(Clamp(center.x, target.X - target.HalfWidth, target.X + target.HalfWidth),
                    Clamp(center.y, target.Y, target.Y + target.BodyHeight));
                if ((closest - center).sqrMagnitude > FireballRadius * FireballRadius) continue;
                var spec = shot.Spec;
                spec.Push = 16;
                spec.Launch = 6;
                hits.Add(new Hit { Attacker = shot.Owner, Target = i, Spec = spec,
                    Direction = target.X < center.x ? -1 : 1, FireballBlast = true });
            }
            LastEvent = "Fireball exploded.";
        }

        internal static Vector2 CorePosition(RectangleFighter fighter) =>
            new Vector2(fighter.X, fighter.Y + fighter.BodyHeight / 2);

        private float LaserRange(RectangleFighter fighter) =>
            Spec(fighter, CombatMove.CoreLaser).Reach * (Terrain?.BlockWidth ?? 1);

        internal Vector2 LaserEnd(RectangleFighter fighter)
        {
            Vector2 start = CorePosition(fighter);
            Vector2 end = start + new Vector2(fighter.AimX, fighter.AimY) * LaserRange(fighter);
            return Terrain?.ClipBeam(start, end) ?? end;
        }

        private void StepGolemRangedAttack(int index, MoveSpec spec, List<Hit> hits)
        {
            var attacker = Fighters[index];
            bool raisingRock = attacker.Move == CombatMove.RaiseRock;
            if (raisingRock)
            {
                attacker.RockSpikeUntil = Frame + RockSpikeFrames;
                RockSpikeRaisedThisFrame = true;
            }
            if (attacker.HitTargets != 0) return;

            Rect spike = attacker.RockSpike;
            Vector2 start = CorePosition(attacker);
            Vector2 end = raisingRock ? start : LaserEnd(attacker);
            var player = Player;
            float left = player.X - player.HalfWidth, right = player.X + player.HalfWidth;
            float top = player.Y + player.BodyHeight;
            bool hit = raisingRock
                ? left < spike.xMax && right > spike.xMin && player.Y < spike.yMax && top > spike.yMin
                : end != start && SegmentHitsBox(start.x, start.y, end.x, end.y, left, player.Y, right, top);
            if (!hit) return;

            attacker.HitTargets |= 1;
            float direction = raisingRock ? (player.X < spike.center.x ? -1 : 1) : attacker.Facing;
            hits.Add(new Hit { Attacker = index, Target = 0, Spec = spec, Direction = direction });
        }

        private static void BeginMotion(RectangleFighter fighter)
        {
            if (IsBlink(fighter))
            {
                fighter.VelocityX = 0;
                return;
            }
            if (fighter.IsPlayer && UsesMovementAim(fighter.Move))
            {
                float baseSpeed = fighter.Move switch
                {
                    CombatMove.Dash => DashSpeed,
                    CombatMove.DashKick or CombatMove.Heavy => DashKickSpeed,
                    _ => (float)Math.Sqrt(JumpSpeed * JumpSpeed + JumpDrift * JumpDrift)
                };
                float speed = baseSpeed * fighter.Power / LegacyMovementPower;
                fighter.VelocityX = fighter.AimX * speed;
                fighter.VelocityY = fighter.AimY * speed;
                return;
            }

            if (fighter.IsPlayer)
            {
                float lunge = fighter.Move switch
                {
                    CombatMove.Punch or CombatMove.Sweep => 4.5f,
                    CombatMove.Uppercut => 5f,
                    CombatMove.Kick => 6f,
                    _ => 0
                };
                if (lunge > 0) SetForwardSpeed(fighter, fighter.Facing, lunge);
            }

            float speedMultiplier = MovementMultiplier(fighter);
            switch (fighter.Move)
            {
                case CombatMove.Move:
                    if (fighter.Goblin == GoblinRole.None && fighter.VelocityX * fighter.Facing < 0) fighter.VelocityX = 0;
                    break;
                case CombatMove.FlyUp:
                    fighter.VelocityY = JumpSpeed * fighter.Power / LegacyMovementPower;
                    fighter.VelocityX = 0;
                    break;
                case CombatMove.Jump:
                    if (fighter.Goblin == GoblinRole.Axe)
                    {
                        fighter.VelocityY = 17;
                        fighter.VelocityX = 0;
                    }
                    else
                    {
                        fighter.VelocityY = JumpSpeed * speedMultiplier;
                        SetForwardSpeed(fighter, fighter.Facing, JumpDrift * speedMultiplier);
                    }
                    break;
                case CombatMove.Dash:
                    SetForwardSpeed(fighter, fighter.Facing, DashSpeed * fighter.Power * speedMultiplier);
                    break;
                case CombatMove.Backstep:
                    if (fighter.Goblin == GoblinRole.None) fighter.VelocityX = -fighter.Facing * 16f * speedMultiplier;
                    break;
                case CombatMove.DashKick:
                    SetForwardSpeed(fighter, fighter.Facing, DashKickSpeed * speedMultiplier);
                    break;
            }
        }

        private void AdvanceMotion(RectangleFighter fighter, bool stunned)
        {
            bool grounded = fighter.IsGrounded;
            var spec = Spec(fighter, fighter.Move);
            bool advancingAttack = fighter.IsGolem && fighter.Move != CombatMove.DashKick &&
                !IsGolemRangedMove(fighter.Move) && spec.Damage > 0 && !spec.Projectile && fighter.Elapsed <= spec.Startup;
            // Give the axe goblin time to clear its ally's body before moving forward.
            bool vaulting = fighter.Goblin == GoblinRole.Axe && fighter.Move == CombatMove.Jump && fighter.Elapsed >= 4;
            bool goblinBackstep = fighter.Goblin != GoblinRole.None && fighter.Move == CombatMove.Backstep;
            bool stepping = !stunned && (fighter.Move == CombatMove.Move || advancingAttack || vaulting || goblinBackstep);
            bool rushingStrike = fighter.Move == CombatMove.DashKick || (fighter.IsPlayer && fighter.Move == CombatMove.Heavy);
            bool dashing = !stunned && (fighter.Move == CombatMove.Dash || (fighter.Move == CombatMove.Backstep && !goblinBackstep) ||
                (rushingStrike && fighter.Elapsed <= spec.Startup));
            if (stepping)
            {
                float speedMultiplier = MovementMultiplier(fighter);
                float target = fighter.Facing * StepSpeed * speedMultiplier;
                float change = (grounded ? GroundAcceleration : AirAcceleration) * MotionStep * speedMultiplier;
                if (fighter.GoblinMoveTarget.HasValue)
                {
                    float distance = fighter.GoblinMoveTarget.Value - fighter.X;
                    float topSpeed = StepSpeed * speedMultiplier * (goblinBackstep ? 0.55f : 1f);
                    target = Clamp(distance * 9f, -topSpeed, topSpeed);
                    change *= 0.55f;
                }
                fighter.VelocityX += Clamp(target - fighter.VelocityX, -change, change);
            }
            else if (!dashing)
            {
                // Passive moves coast. Hitstun slides longer on the ground, and air has very little drag.
                float speed = Math.Abs(fighter.VelocityX);
                float brake = !grounded ? AirBrake : stunned ? HitstunBrake : GroundBrake + GroundDrag * speed;
                fighter.VelocityX = Math.Sign(fighter.VelocityX) * Math.Max(0, speed - brake * MotionStep);
            }

            float gravity = fighter.VelocityY > 0 ? RiseGravity : FallGravity;
            float fallLimit = !stunned && fighter.IsPlayer && UsesMovementAim(fighter.Move)
                ? Math.Max(MaxFallSpeed, -fighter.VelocityY)
                : MaxFallSpeed;
            fighter.VelocityY = Math.Max(-fallLimit, fighter.VelocityY - gravity * MotionStep);
            float x = fighter.X + fighter.VelocityX * MotionStep;
            float y = fighter.Y + fighter.VelocityY * MotionStep;
            if (Terrain != null)
            {
                MoveOnTerrain(fighter, x - fighter.X, y - fighter.Y, stepping || dashing);
                return;
            }

            fighter.X = Clamp(x, LeftLimit(fighter), RightLimit(fighter));
            if (fighter.X != x) fighter.VelocityX = 0;
            fighter.Y = Math.Max(y, Ground);
            if (y <= Ground) fighter.VelocityY = 0;
        }

        private static void SetForwardSpeed(RectangleFighter fighter, float direction, float speed)
        {
            fighter.VelocityX = direction * Math.Max(speed, fighter.VelocityX * direction);
        }

        private void MoveOnTerrain(RectangleFighter fighter, float dx, float dy, bool allowStep)
        {
            if (fighter.IsAlive && Terrain.Move(fighter, dx, dy, allowStep))
                LastEvent = $"{fighter.Name} fell onto pit spikes.";
        }
        private void SeparateBodies(float[] previousX)
        {
            for (int pass = 0; pass < Fighters.Count; pass++)
                for (int a = 0; a < Fighters.Count; a++)
                    for (int b = a + 1; b < Fighters.Count; b++)
                    {
                        var first = Fighters[a]; var second = Fighters[b];
                        if (!first.IsAlive || !second.IsAlive || !OverlapHeight(first, second)) continue;
                        bool firstOnLeft = previousX[a] <= previousX[b];
                        var left = firstOnLeft ? first : second;
                        var right = firstOnLeft ? second : first;
                        float spacing = BodySpacing + left.HalfWidth + right.HalfWidth - 2 * RectangleFighter.BaseHalfWidth;
                        float overlap = spacing - (right.X - left.X);
                        if (overlap <= 0) continue;
                        float leftTravel = Math.Max(0, left.X - previousX[firstOnLeft ? a : b]);
                        float rightTravel = Math.Max(0, previousX[firstOnLeft ? b : a] - right.X);
                        float inwardTravel = leftTravel + rightTravel;
                        float leftShare = inwardTravel > 0 ? leftTravel / inwardTravel : 0.5f;
                        float leftShift = Math.Min(overlap * leftShare, left.X - LeftLimit(left));
                        float rightShift = Math.Min(overlap - leftShift, RightLimit(right) - right.X);
                        leftShift = Math.Min(overlap - rightShift, left.X - LeftLimit(left));
                        if (Terrain == null) { left.X -= leftShift; right.X += rightShift; }
                        else
                        {
                            MoveOnTerrain(left, -leftShift, 0, false); MoveOnTerrain(right, rightShift, 0, false);
                            float remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(right, remaining, 0, false);
                            remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(left, -remaining, 0, false);
                        }
                        if (left.VelocityX > right.VelocityX)
                        {
                            // Remove closing speed while preserving shared motion along the ground.
                            float contactSpeed = Clamp(0, right.VelocityX, left.VelocityX);
                            left.VelocityX = right.VelocityX = contactSpeed;
                        }
                    }
        }

        private bool Opponents(int a, int b) => a != b &&
            (Fighters[a].IsPlayer || Fighters[a].Charmed) != (Fighters[b].IsPlayer || Fighters[b].Charmed);
        private static bool OverlapHeight(RectangleFighter a, RectangleFighter b, float clearance = 0) =>
            b.Y - a.Y < a.BodyHeight - clearance && a.Y - b.Y < b.BodyHeight - clearance;

        private static bool MeleeOverlaps(RectangleFighter a, RectangleFighter b, float reach)
        {
            float forward = (b.X - a.X) * a.Facing;
            return forward > 0 && forward < reach + a.HalfWidth + b.HalfWidth && OverlapHeight(a, b, 0.2f);
        }

        private void StepProjectiles(float dt, List<Hit> hits)
        {
            for (int p = Projectiles.Count - 1; p >= 0; p--)
            {
                var shot = Projectiles[p];
                if (shot.IsFireball || shot.MissileTarget >= 0)
                {
                    if (StepSpellProjectile(shot, dt, hits)) Projectiles.RemoveAt(p);
                    continue;
                }
                var start = new Vector2(shot.X, shot.Y);
                var delta = new Vector2(shot.VelocityX, shot.VelocityY) * dt;
                bool weapon = shot.WeaponRangeLeft > 0;
                if (weapon)
                {
                    float distance = Mathf.Min(shot.WeaponRangeLeft, delta.magnitude);
                    delta = delta.normalized * distance;
                    shot.WeaponRangeLeft -= distance;
                }
                var end = start + delta;
                var clipped = weapon && Terrain != null ? Terrain.ClipBeam(start, end) : end;
                shot.X = end.x; shot.Y = end.y;
                var terrain = weapon ? Terrain : null;
                bool remove = shot.X < (terrain?.MinX ?? 0) || shot.X > (terrain?.MaxX ?? Width) ||
                    shot.Y < (terrain?.MinY ?? Ground) || shot.Y > (terrain?.MaxY ?? Height);
                for (int t = 0; t < Fighters.Count && !remove; t++)
                {
                    var target = Fighters[t];
                    if (!target.IsAlive || !Opponents(shot.Owner, t)) continue;
                    float halfWidth = target.HalfWidth + 0.2f;
                    if (clipped != start && SegmentHitsBox(start.x, start.y, clipped.x, clipped.y, target.X - halfWidth, target.Y - 0.2f,
                        target.X + halfWidth, target.Y + target.BodyHeight + 0.2f))
                    {
                        hits.Add(new Hit { Attacker = shot.Owner, Target = t, Spec = shot.Spec, Direction = shot.VelocityX < 0 ? -1 : 1 });
                        remove = true;
                    }
                }
                if (remove || clipped != end || (weapon && shot.WeaponRangeLeft <= 0)) Projectiles.RemoveAt(p);
            }
        }

        private static bool SegmentHitsBox(float x0, float y0, float x1, float y1, float left, float bottom, float right, float top)
        {
            float min = 0, max = 1;
            return Clip(x0, x1 - x0, left, right, ref min, ref max) && Clip(y0, y1 - y0, bottom, top, ref min, ref max);
        }

        internal static bool Clip(float start, float delta, float low, float high, ref float min, ref float max)
        {
            if (Math.Abs(delta) < 0.000001f) return start >= low && start <= high;
            float a = (low - start) / delta, b = (high - start) / delta;
            if (a > b) { float swap = a; a = b; b = swap; }
            min = Math.Max(min, a); max = Math.Min(max, b);
            return min <= max;
        }

        private void ApplyHit(Hit hit)
        {
            var attacker = Fighters[hit.Attacker]; var target = Fighters[hit.Target];
            if (!target.IsAlive) return;
            bool shield = target.Goblin == GoblinRole.Shield;
            bool front = hit.Direction * target.Facing < 0;
            if (!hit.FireballBlast && target.IsWizardPlayer && target.Move == CombatMove.FlyUp && hit.Attacker != hit.Target)
            {
                LastEvent = $"{Spec(target, target.Move).Name} evaded {hit.Spec.Name}.";
                return;
            }
            bool blocking = !hit.FireballBlast && !hit.MagicMissile && (shield ? front : !target.IsWizardPlayer && target.Move == CombatMove.Block && target.Stun == 0 &&
                (hit.Spec.Projectile ? front : (attacker.X - target.X) * target.Facing >= 0));
            float damage = hit.Spec.Damage * (blocking ? 0.25f : shield && !hit.FireballBlast && !hit.MagicMissile ? 1.5f : 1f);
            if (attacker.Goblin != GoblinRole.None || target.Goblin != GoblinRole.None) damage = RoundCombatValue(damage);
            float healthBefore = target.Health;
            target.Health = Math.Max(0, target.Health - damage); target.HurtFlash = 4;
            if (target.IsPlayer && target.Health < healthBefore)
            {
                // Start a fresh list before adding hits to a newly simulated frame.
                playerHitsThisFrame ??= new List<(string, float)>();
                playerHitsThisFrame.Add((hit.Spec.Name, healthBefore - target.Health));
            }
            if (blocking)
            {
                if (target.IsPlayer) LastPlayerBlockFrame = Frame;
                LastEvent = $"{target.Name} blocked {hit.Spec.Name} ({damage} damage).";
                return;
            }
            bool armored = !hit.FireballBlast && target.Move != CombatMove.None && Spec(target, target.Move).Unstoppable;
            bool counter = target.Move != CombatMove.None && target.Elapsed < Spec(target, target.Move).Startup && !armored;
            bool stuns = target.IsAlive && !armored && hit.Spec.Stun > 0 && RollStun();
            if (!armored || !target.IsAlive)
            {
                EndMove(target);
                if (stuns) target.Stun = Math.Max(target.Stun, hit.Spec.Stun);
                else if (!target.IsAlive) target.Stun = 0;
                SetForwardSpeed(target, hit.Direction, hit.Spec.Push);
                if (hit.Spec.Launch > 0) target.VelocityY = Math.Max(target.VelocityY, hit.Spec.Launch);
            }
            string stunText = stuns ? $" Stunned for {target.Stun} frames." : "";
            LastEvent = !target.IsAlive ? $"{target.Name} defeated." : counter
                ? $"COUNTER! {target.Name}'s wind-up cancelled.{stunText}"
                : $"{target.Name} took {damage} damage.{stunText}{(armored ? " Unstoppable attack continues." : "")}";
        }

        private bool RollStun()
            => (NextCombatRoll() & 3) == 0;

        private uint NextCombatRoll()
        {
            // Keep the xorshift state in the world so a forecast rolls from the same state as playback.
            stunRandomState ^= stunRandomState << 13;
            stunRandomState ^= stunRandomState >> 17;
            stunRandomState ^= stunRandomState << 5;
            return stunRandomState;
        }

        private static void EndMove(RectangleFighter fighter)
        {
            if (fighter.IsPlayer && fighter.Move == CombatMove.Block)
                fighter.Cooldowns[(int)CombatMove.Block] = GuardRecharge(fighter, fighter.BlockFrames);
            fighter.Move = CombatMove.None;
            fighter.Elapsed = 0;
            fighter.GoblinMoveTarget = null;
            fighter.SpellTargets = Array.Empty<int>();
        }

        public static float Clamp(float value, float low, float high) => Math.Max(low, Math.Min(high, value));
    }
}
