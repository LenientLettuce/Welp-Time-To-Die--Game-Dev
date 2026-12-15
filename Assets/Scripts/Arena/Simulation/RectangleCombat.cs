using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        public const int FramesPerSecond = 24, PreviewFrames = 24;
        public const int DefaultBlockFrames = 8, MaxBlockFrames = PreviewFrames;
        public const int MaxMiniShieldFrames = 12;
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
        private readonly List<(Vector2 Center, int Frame, bool IsFireball, int Owner)> spellBursts =
            new List<(Vector2 Center, int Frame, bool IsFireball, int Owner)>();
        internal IReadOnlyList<(Vector2 Center, int Frame, bool IsFireball, int Owner)> SpellBursts => spellBursts;
        internal const int CombatCueFrames = 6;
        private readonly List<CombatCue> combatCues = new List<CombatCue>();
        internal IReadOnlyList<CombatCue> CombatCues => combatCues;
        internal enum CueKind { Hit, Block, Evade, Dust, LaunchDust, AirTrail, Miss }
        internal readonly struct CombatCue
        {
            public readonly Vector2 Point, Direction;
            public readonly int Frame;
            public readonly CueKind Kind;
            public readonly bool Magic;

            public CombatCue(Vector2 point, Vector2 direction, int frame, CueKind kind, bool magic = false)
            {
                Point = point;
                Direction = direction;
                Frame = frame;
                Kind = kind;
                Magic = magic;
            }
        }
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
            Terrain == null ? Width - 0.6f * fighter.SizeMultiplier :
                (IsFinal && fighter.Goblin != GoblinRole.None ? GateX : Terrain.MaxX) - fighter.HalfWidth;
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

        internal void AddPartner(FighterClass character, float? spawnHeight = null)
        {
            PartnerIndex = Fighters.Count;
            Player.Name = "P1";
            var partner = CreatePlayerWorld(character, 1).Player;
            partner.Name = "P2";
            partner.X = Clamp(Player.X + 1.6f, LeftLimit(partner), RightLimit(partner));
            var spawn = Terrain?.GroundedSpawn(partner.X, spawnHeight, partner, Fighters, Fighters.Count)
                ?? new Vector2(partner.X, Player.Y);
            partner.X = spawn.x;
            partner.Y = spawn.y;
            partner.TerrainGrounded = Terrain != null ? !Terrain.Fits(spawn.x, spawn.y - 0.035f, partner) : Player.TerrainGrounded;
            Fighters.Add(partner);
        }

        internal bool HasLivingPartner => PartnerIndex >= 0 && Fighters[0].IsAlive && Fighters[PartnerIndex].IsAlive;

        internal bool AllPlayersReady => ReadyOrDefeated(0) &&
            (PartnerIndex < 0 || ReadyOrDefeated(PartnerIndex));

        private bool ReadyOrDefeated(int index) => Fighters[index].IsReady || !Fighters[index].IsAlive;

        internal void PassTurn()
        {
            if (PartnerIndex < 0 || Finished) return;
            int other = ActiveIndex == 0 ? PartnerIndex : 0;
            if (Fighters[other].IsAlive) ActiveIndex = other;
        }

        internal void FocusNextRound()
        {
            ActiveIndex = 0;
            if (PartnerIndex < 0 || !Fighters[PartnerIndex].IsAlive) return;
            if (!Fighters[0].IsAlive || (!Fighters[0].IsReady && Fighters[PartnerIndex].IsReady))
                ActiveIndex = PartnerIndex;
        }
        public bool Lost => !Fighters[0].IsAlive && (PartnerIndex < 0 || !Fighters[PartnerIndex].IsAlive);
        public bool Won
        {
            get
            {
                if (IsPractice || Lost) return false;
                if (HasFinishPoint && !ReachedExit(Fighters[0]) &&
                    (PartnerIndex < 0 || !ReachedExit(Fighters[PartnerIndex]))) return false;
                for (int i = 1; i < Fighters.Count; i++)
                    if (!Fighters[i].IsPlayer && Fighters[i].IsAlive && (!HasFinishPoint || Fighters[i].IsGolem)) return false;
                return true;
            }
        }
        private bool ReachedExit(RectangleFighter fighter) => fighter.IsAlive &&
            fighter.X >= FinishX - 0.05f && fighter.Y <= FinishGroundY + 2 &&
            fighter.Y + fighter.BodyHeight >= FinishGroundY;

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
            int baseHealth = character == FighterClass.Barbarian ? 14 : character == FighterClass.Rogue ? 10 : 9;
            int hp = RoundCombatValue(baseHealth * 1.25f);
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

        internal void PositionGolemPair(float? spawnHeight = null)
        {
            for (int i = 1; i < Fighters.Count; i++)
            {
                var golem = Fighters[i];
                float offset = i == 1 ? CloseGolemOffset : FarGolemOffset;
                golem.X = Clamp(Player.X + offset, LeftLimit(golem), RightLimit(golem));
                var spawn = Terrain?.GroundedSpawn(golem.X, spawnHeight, golem, Fighters, i) ?? new Vector2(golem.X, Ground);
                golem.X = spawn.x;
                golem.Y = spawn.y;
                golem.TerrainGrounded = Terrain == null ? null : !Terrain.Fits(spawn.x, spawn.y - 0.035f, golem);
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
                Visors = Visors, ActiveIndex = ActiveIndex, PartnerIndex = PartnerIndex,
                Frame = Frame, LastEvent = LastEvent, HazardsEnabled = HazardsEnabled,
                IsPractice = IsPractice,
                BossIndex = BossIndex, GateX = GateX, GateNoticeUntil = GateNoticeUntil, GateRecoveryUntil = GateRecoveryUntil,
                BossAwake = BossAwake, SummonedAt = SummonedAt, GoblinsAlert = GoblinsAlert,
                TacticalEnemies = TacticalEnemies, Terrain = Terrain?.Copy(), LastPlayerBlockFrame = LastPlayerBlockFrame,
                playerHitsThisFrame = playerHitsThisFrame, RockSpikeRaisedThisFrame = RockSpikeRaisedThisFrame,
                HasFinishPoint = HasFinishPoint, goblinTunnel = goblinTunnel, shieldFollowTarget = shieldFollowTarget,
                shieldFollowTargets = shieldFollowTargets?.Count > 0
                    ? new Queue<(int DueFrame, float X)>(shieldFollowTargets) : null
            };
            foreach (var fighter in Fighters) copy.Fighters.Add(fighter.Copy());
            foreach (var projectile in Projectiles) copy.Projectiles.Add(projectile.Copy());
            copy.spellBursts.AddRange(spellBursts);
            copy.combatCues.AddRange(combatCues);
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
            combatCues.RemoveAll(cue => Frame - cue.Frame >= CombatCueFrames);

            var hits = new List<Hit>();
            var stunnedThisFrame = new HashSet<RectangleFighter>();
            foreach (var fighter in Fighters)
            {
                fighter.FrameOrigin = new Vector2(fighter.X, fighter.Y);
                fighter.GroundedAtFrameStart = fighter.IsGrounded;
            }
            bool stunEnded = BeginFighterFrame(stunnedThisFrame);
            for (int i = 0; i < Fighters.Count; i++)
            {
                var fighter = Fighters[i];
                if (fighter.IsAlive && fighter.IsWizardPlayer && fighter.Move == CombatMove.Block &&
                    !stunnedThisFrame.Contains(fighter) && fighter.Elapsed == Spec(fighter, fighter.Move).Startup)
                    CastArcanePush(i);
            }
            AdvanceMotionAndProjectiles(stunnedThisFrame, hits);
            if (IsFinal) AdvanceDungeon(hits);
            UpdateHiddenFighters();
            CollectAttackHits(stunnedThisFrame, hits);
            RecordMoveCues(stunnedThisFrame);
            foreach (var hit in hits) ApplyHit(hit);
            if (IsFinal) ResolveSummon();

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
                fighter.MoveCue = CombatMove.None;
                if (fighter.HurtFlash > 0) fighter.HurtFlash--;
                if (!fighter.IsAlive) continue;
                if (!fighter.IsRepelled) fighter.RepelledBy = -1;
                fighter.GoblinTravelSpeed = 0;
                for (int i = 0; i < fighter.Cooldowns.Length; i++)
                {
                    if (fighter.Cooldowns[i] > 0) fighter.Cooldowns[i]--;
                }
                if (fighter.HazardCooldown > 0) fighter.HazardCooldown--;
                if (fighter.Stun > 0)
                {
                    stunnedThisFrame.Add(fighter);
                    if (--fighter.Stun == 0) stunEnded = true;
                    continue;
                }
                if (fighter.Move == CombatMove.None) continue;
                fighter.Elapsed++;
                if (fighter.Elapsed == 1)
                {
                    // Attacks with a wind-up are cued at release, after interruption checks.
                    bool releaseCue = fighter.IsTurret || fighter.IsGolem ||
                        (fighter.Move == CombatMove.Special && (fighter.IsWizardPlayer || fighter.IsRoguePlayer));
                    if (!releaseCue) fighter.MoveCue = fighter.Move;
                    BeginMotion(fighter);
                }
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
                    else if ((fighter.Goblin != GoblinRole.None || fighter.IsTurretWreck) &&
                        (fighter.VelocityX != 0 || fighter.VelocityY != 0 || !fighter.IsGrounded))
                        AdvanceMotion(fighter, stunned: true);
                }
                SeparateBodies(previousX);
                if (GateLocked)
                    foreach (var fighter in Fighters)
                        if (fighter.IsPlayer && fighter.IsAlive) RepelAtGate(fighter);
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
                if (attacker.IsGolem && attacker.Elapsed == 1 &&
                    attacker.Move is CombatMove.Move or CombatMove.Dash or CombatMove.Backstep or CombatMove.Jump &&
                    (Mathf.Abs(attacker.X - attacker.FrameOrigin.x) > 0.001f || attacker.VelocityY > 0))
                    attacker.MoveCue = attacker.Move;
                if (attacker.IsRepelled && !spec.Projectile && !IsGolemRangedMove(attacker.Move)) continue;
                if (attacker.Move == CombatMove.CoreLaser && attacker.Elapsed <= spec.Startup)
                    AimLaserAtTarget(attacker);
                if (attacker.Elapsed == spec.Startup)
                {
                    if (attacker.IsGolem && (spec.Damage > 0 || attacker.Move == CombatMove.Stomp))
                        attacker.MoveCue = attacker.Move;
                    if (attacker.Move == CombatMove.Charm) CastCharm(i);
                    if (attacker.Move == CombatMove.MagicHit) CastMissiles(i);
                    if (IsBlink(attacker)) Teleport(attacker);
                    if (attacker.Move == CombatMove.Taunt) CastTaunt(i);
                }
                if (attacker.Move == CombatMove.Stomp)
                {
                    CollectStompHits(i, spec, hits);
                    continue;
                }
                if (spec.Damage == 0 || (attacker.Elapsed < spec.Startup || attacker.Elapsed >= spec.Startup + spec.Active)) continue;
                if (IsGolemRangedMove(attacker.Move))
                    StepGolemRangedAttack(i, spec, hits);
                else if (spec.Projectile)
                {
                    if (attacker.IsTurret)
                    {
                        FirePulse(i, spec);
                        continue;
                    }
                    if ((attacker.IsWizardPlayer || attacker.IsBossMage) && attacker.Move == CombatMove.Special)
                    {
                        CastFireball(i, spec);
                        if (attacker.IsWizardPlayer) attacker.MoveCue = attacker.Move;
                        continue;
                    }
                    bool fireBolt = attacker.IsRoguePlayer && attacker.Move == CombatMove.Special;
                    float speed = fireBolt ? 26f * Mathf.Lerp(0.65f, 1, attacker.Power) : 18;
                    Vector2 origin = CorePosition(attacker);
                    bool throwingWeapon = attacker.Move == CombatMove.ThrowWeapon;
                    if (throwingWeapon)
                    {
                        attacker.WeaponReturnsAt = Frame + WeaponReturnFrames;
                        speed = 22;
                    }
                    else origin = new Vector2(attacker.X + attacker.AimX * 0.7f,
                        attacker.Y + 0.9f + attacker.AimY * 0.7f);
                    var shot = new RectangleProjectile { Owner = i, X = origin.x, Y = origin.y,
                        VelocityX = attacker.AimX * speed, VelocityY = attacker.AimY * speed, Spec = spec,
                        WeaponRangeLeft = throwingWeapon ? spec.Reach : 0,
                        IsFireBolt = fireBolt, SneakAttack = attacker.SneakAttack };
                    if (!fireBolt && attacker.IsRepelled) ReflectFrom(shot, attacker.RepelledBy);
                    Projectiles.Add(shot);
                    if (fireBolt) attacker.MoveCue = attacker.Move;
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
            Vector2 origin = CorePosition(attacker);
            Vector2 reach = origin + Vector2.right * attacker.Facing * (spec.Reach + attacker.HalfWidth + 0.65f);
            if (attacker.IsPlayer)
            {
                Rect strike = MeleeBounds(attacker, spec);
                origin.y = strike.center.y;
                reach = new Vector2(attacker.Facing > 0 ? strike.xMax : strike.xMin, origin.y);
            }
            reach = Terrain?.ClipBeam(origin, reach) ?? reach;
            int shield = ShieldAt(origin, reach, out float shieldEntry, attacker.ShieldHitTargets);
            if (shield >= 0 && (attacker.ShieldHitTargets & (1 << shield)) == 0)
            {
                attacker.ShieldHitTargets |= 1 << shield;
                hits.Add(new Hit { Attacker = attackerIndex, Target = shield, Spec = spec,
                    MiniShield = true, SneakAttack = attacker.SneakAttack, DirectPhysical = true });
            }
            float shieldX = Mathf.Lerp(origin.x, reach.x, shieldEntry);
            for (int targetIndex = 0; targetIndex < Fighters.Count; targetIndex++)
            {
                var target = Fighters[targetIndex];
                int targetMask = 1 << targetIndex;
                bool teammate = attacker.IsPlayer && target.IsPlayer && attackerIndex != targetIndex;
                if ((!teammate && !Opponents(attackerIndex, targetIndex)) || !target.IsAlive ||
                    (attacker.HitTargets & targetMask) != 0 ||
                    (attacker.Move == CombatMove.Sweep && !target.IsGrounded) ||
                    !MeleeOverlaps(attacker, target, spec, out var contact) ||
                    (shield >= 0 && (target.X - shieldX) * attacker.Facing >= 0) ||
                    HasShieldCover(attacker, target) ||
                    !ClearMeleeContact(attacker, target, contact)) continue;

                attacker.HitTargets |= targetMask;
                hits.Add(new Hit { Attacker = attackerIndex, Target = targetIndex, Spec = spec,
                    Direction = attacker.Facing, SneakAttack = attacker.SneakAttack, DirectPhysical = true,
                    Contact = contact });
            }
        }

        private bool ClearMeleeContact(RectangleFighter attacker, RectangleFighter target, Vector2 contact)
        {
            if (Terrain == null) return true;
            if (!attacker.IsPlayer) return Terrain.ClearStrike(attacker, target);
            var origin = new Vector2(attacker.X, contact.y);
            return (Terrain.ClipBeam(origin, contact) - contact).sqrMagnitude < 0.000001f;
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

        internal static Rect MeleeBounds(RectangleFighter fighter, MoveSpec spec)
        {
            (float bottom, float top) = fighter.Move switch
            {
                CombatMove.Sweep => (0.02f, 0.38f),
                CombatMove.Uppercut => (0.58f, 1.95f),
                CombatMove.Kick => (0.40f, 1.25f),
                CombatMove.DashKick => (0.50f, 1.52f),
                CombatMove.Heavy => (0.25f, 1.80f),
                _ => (0.65f, 1.42f)
            };
            float farEdge = fighter.X + fighter.Facing * (fighter.HalfWidth + spec.Reach);
            return Rect.MinMaxRect(Mathf.Min(fighter.X, farEdge), fighter.Y + bottom,
                Mathf.Max(fighter.X, farEdge), fighter.Y + top);
        }

        private static bool MeleeOverlaps(RectangleFighter attacker, RectangleFighter target, MoveSpec spec, out Vector2 contact)
        {
            contact = default;
            float forward = (target.X - attacker.X) * attacker.Facing;
            if (forward <= 0) return false;
            if (!attacker.IsPlayer)
            {
                contact = CorePosition(target) - Vector2.right * (target.HalfWidth * attacker.Facing);
                return forward < spec.Reach + attacker.HalfWidth + target.HalfWidth &&
                    OverlapHeight(attacker, target, 0.2f);
            }

            Rect strike = MeleeBounds(attacker, spec);
            var body = new Rect(target.X - target.HalfWidth, target.Y, target.HalfWidth * 2, target.BodyHeight);
            if (!strike.Overlaps(body)) return false;
            contact = new Vector2(attacker.Facing > 0 ? Mathf.Max(body.xMin, strike.xMin) : Mathf.Min(body.xMax, strike.xMax),
                (Mathf.Max(strike.yMin, body.yMin) + Mathf.Min(strike.yMax, body.yMax)) * 0.5f);
            return true;
        }

        public static float Clamp(float value, float low, float high) => Math.Max(low, Math.Min(high, value));
    }
}
