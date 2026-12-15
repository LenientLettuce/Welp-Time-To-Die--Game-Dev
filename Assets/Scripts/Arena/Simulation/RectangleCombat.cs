using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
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
        internal bool IsPractice { get; private set; }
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
        public int ActiveIndex { get; private set; }
        public int PartnerIndex { get; private set; } = -1;
        public RectangleFighter Player => Fighters[ActiveIndex];
        internal RectangleFighter DisplayFighter(int slot) =>
            Fighters[slot == 0 ? ActiveIndex : slot == ActiveIndex ? 0 : slot];

        internal void AddPartner(FighterClass character)
        {
            PartnerIndex = Fighters.Count;
            Player.Name = "P1";
            var partner = CreatePlayerWorld(character, 1).Player;
            partner.Name = "P2";
            partner.X = Clamp(Player.X + 1.6f, LeftLimit(partner), RightLimit(partner));
            partner.Y = IsPractice ? Player.Y : Terrain?.Surface(partner.X, partner.HalfWidth) ?? Player.Y;
            partner.TerrainGrounded = Player.TerrainGrounded;
            if (HasFinishPoint) partner.Health = partner.MaxHealth = RoundCombatValue(partner.MaxHealth * 1.25f);
            Fighters.Add(partner);
        }

        internal void PassTurn()
        {
            if (PartnerIndex < 0 || Finished) return;
            int other = ActiveIndex == 0 ? PartnerIndex : 0;
            if (Fighters[other].IsAlive) ActiveIndex = other;
        }
        public bool Lost => !Fighters[0].IsAlive && (PartnerIndex < 0 || !Fighters[PartnerIndex].IsAlive);
        public bool Won
        {
            get
            {
                if (IsPractice || Lost) return false;
                if (HasFinishPoint && (Lost || Player.X < FinishX - 0.05f ||
                    Player.Y > FinishGroundY + 2 || Player.Y + Player.BodyHeight < FinishGroundY)) return false;
                for (int i = 1; i < Fighters.Count; i++)
                    if (!Fighters[i].IsPlayer && Fighters[i].IsAlive && (!HasFinishPoint || Fighters[i].IsGolem)) return false;
                return true;
            }
        }
        public bool Finished => Lost || Won;
        public bool SpikesActive => HazardsEnabled && Frame % 48 >= 8 && Frame % 48 < 24;
        public bool SpikesWarning => HazardsEnabled && Frame % 48 < 8;

        private RectangleCombat(uint stunSeed) => stunRandomState = stunSeed == 0 ? 1 : stunSeed;

        public static RectangleCombat Create(FighterClass character, uint? stunSeed = null)
        {
            var world = CreatePlayerWorld(character, stunSeed);
            world.Fighters.Add(new RectangleFighter { Name = "GUARD", Class = FighterClass.Barbarian, X = 11, Y = Ground, Facing = -1, MaxHealth = 7, Health = 7 });
            world.Fighters.Add(new RectangleFighter { Name = "GOLEM", Class = FighterClass.Barbarian, IsGolem = true, Armored = true, X = 24, Y = Ground, Facing = -1, MaxHealth = 15, Health = 15 });
            world.PlanEnemies();
            return world;
        }

        internal static RectangleCombat CreatePractice(FighterClass character)
        {
            var world = CreatePlayerWorld(character, null);
            world.IsPractice = true;
            world.HazardsEnabled = false;
            return world;
        }

        private static RectangleCombat CreatePlayerWorld(FighterClass character, uint? stunSeed)
        {
            var world = new RectangleCombat(stunSeed ?? unchecked((uint)Guid.NewGuid().GetHashCode()));
            int hp = character == FighterClass.Barbarian ? 14 : character == FighterClass.Rogue ? 10 : 9;
            world.Fighters.Add(new RectangleFighter { Name = "YOU", Class = character, IsPlayer = true, X = 8, Y = Ground, MaxHealth = hp, Health = hp });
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
                ActiveIndex = ActiveIndex, PartnerIndex = PartnerIndex,
                Frame = Frame, LastEvent = LastEvent, HazardsEnabled = HazardsEnabled,
                IsPractice = IsPractice,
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

        public bool Step()
        {
            playerHitsThisFrame = null;
            RockSpikeRaisedThisFrame = false;
            if (Finished) return true;

            PlanEnemies();
            Frame++;
            spellBursts.RemoveAll(burst => Frame - burst.Frame >= SpellBurstFrames);

            var hits = new List<Hit>();
            var stunnedThisFrame = new HashSet<RectangleFighter>();
            bool stunEnded = BeginFighterFrame(stunnedThisFrame);
            AdvanceMotionAndProjectiles(stunnedThisFrame, hits);
            CollectAttackHits(stunnedThisFrame, hits);
            foreach (var hit in hits) ApplyHit(hit);

            bool actionBoundary = FinishFighterFrame(out bool playerCompletedMove);
            bool spawned = TrySpawnGoblins();
            if (playerCompletedMove) RecordShieldFollow();
            return spawned || stunEnded || actionBoundary || Finished;
        }

        private bool BeginFighterFrame(HashSet<RectangleFighter> stunnedThisFrame)
        {
            bool stunEnded = false;
            foreach (var fighter in Fighters)
            {
                if (!fighter.IsAlive) continue;
                fighter.GoblinTravelSpeed = 0;
                for (int i = 0; i < fighter.Cooldowns.Length; i++)
                {
                    if (fighter.Cooldowns[i] > 0) fighter.Cooldowns[i]--;
                }
                if (fighter.HurtFlash > 0) fighter.HurtFlash--;
                if (fighter.HazardCooldown > 0) fighter.HazardCooldown--;
                if (fighter.Stun > 0)
                {
                    stunnedThisFrame.Add(fighter);
                    if (--fighter.Stun == 0) stunEnded = true;
                    continue;
                }
                if (fighter.Move == CombatMove.None) continue;
                fighter.Elapsed++;
                if (fighter.Elapsed == 1) BeginMotion(fighter);
            }
            return stunEnded;
        }

        private void AdvanceMotionAndProjectiles(HashSet<RectangleFighter> stunnedThisFrame, List<Hit> hits)
        {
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
        }

        private void CollectAttackHits(HashSet<RectangleFighter> stunnedThisFrame, List<Hit> hits)
        {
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
                else
                {
                    CollectMeleeHits(i, spec, hits);
                }
            }
        }

        private void CollectMeleeHits(int attackerIndex, MoveSpec spec, List<Hit> hits)
        {
            var attacker = Fighters[attackerIndex];
            for (int targetIndex = 0; targetIndex < Fighters.Count; targetIndex++)
            {
                var target = Fighters[targetIndex];
                int targetMask = 1 << targetIndex;
                bool teammate = attacker.IsPlayer && target.IsPlayer && attackerIndex != targetIndex;
                if ((!teammate && !Opponents(attackerIndex, targetIndex)) || !target.IsAlive ||
                    (attacker.HitTargets & targetMask) != 0 ||
                    (attacker.Move == CombatMove.Sweep && !target.IsGrounded) ||
                    !MeleeOverlaps(attacker, target, spec.Reach) ||
                    HasShieldCover(attacker, target) ||
                    (Terrain != null && !Terrain.ClearStrike(attacker, target))) continue;

                attacker.HitTargets |= targetMask;
                hits.Add(new Hit { Attacker = attackerIndex, Target = targetIndex, Spec = spec, Direction = attacker.Facing });
            }
        }

        private bool FinishFighterFrame(out bool playerCompletedMove)
        {
            playerCompletedMove = false;
            bool boundary = false;
            foreach (var fighter in Fighters)
            {
                if (fighter.Charmed && Frame >= fighter.CharmedUntil)
                {
                    fighter.CharmedUntil = 0;
                    EndMove(fighter);
                    fighter.VelocityX = 0;
                }
                if (!fighter.IsAlive) {
                    fighter.Move = CombatMove.None;
                    continue;
                }
                if (SpikesActive && fighter.X + fighter.HalfWidth > SpikeLeft && fighter.X - fighter.HalfWidth < SpikeRight && fighter.Y < Ground + 0.5f && fighter.HazardCooldown == 0)
                {
                    fighter.Health = Math.Max(0, fighter.Health - 2);
                    fighter.HurtFlash = 4;
                    fighter.HazardCooldown = 12;
                    LastEvent = $"{fighter.Name} took 2 spike damage. Jump traps or knock enemies into them.";
                }
                if (!fighter.IsAlive) {
                    fighter.Move = CombatMove.None;
                    boundary = true;
                    continue;
                }
                if (fighter.Move != CombatMove.None && fighter.Elapsed >= Spec(fighter, fighter.Move).Duration)
                {
                    if (fighter.IsPlayer) playerCompletedMove = true;
                    EndMove(fighter);
                    boundary = true;
                }
            }
            return boundary;
        }

        internal static Vector2 CorePosition(RectangleFighter fighter) =>
            new Vector2(fighter.X, fighter.Y + fighter.BodyHeight / 2);

        private bool Opponents(int a, int b) => a != b &&
            (Fighters[a].IsPlayer || Fighters[a].Charmed) != (Fighters[b].IsPlayer || Fighters[b].Charmed);
        private static bool OverlapHeight(RectangleFighter a, RectangleFighter b, float clearance = 0) =>
            b.Y - a.Y < a.BodyHeight - clearance && a.Y - b.Y < b.BodyHeight - clearance;

        private static bool MeleeOverlaps(RectangleFighter a, RectangleFighter b, float reach)
        {
            float forward = (b.X - a.X) * a.Facing;
            return forward > 0 && forward < reach + a.HalfWidth + b.HalfWidth && OverlapHeight(a, b, 0.2f);
        }

        public static float Clamp(float value, float low, float high) => Math.Max(low, Math.Min(high, value));
    }
}
