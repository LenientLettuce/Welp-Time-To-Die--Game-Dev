using System;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public enum FighterClass { Barbarian, Rogue, Wizard }
    public enum CombatMove
    {
        None, Move, Dash, Jump, Punch, Heavy, Block, Special, Wait, Uppercut, Kick, DashKick, Sweep,
        Backstep, RaiseRock, CoreLaser, ShieldBash, SpearThrust, AxeSwing, ThrowWeapon, UnarmedPunch,
        MagicHit, Charm, FlyUp, Hide, Dodge, MiniShield, Stomp, Taunt, Grab, Summon, Pulse
    }
    public enum GoblinRole { None, Shield, Spear, Axe }
    public sealed class RectangleFighter
    {
        public string Name;
        public FighterClass Class;
        public bool IsPlayer, Armored;
        public bool IsGolem, IsBossMage, IsTurret;
        internal float HoverFloor;
        internal int DetachedAt, ExplodedAt;
        internal Vector2 VisorPosition;
        internal Vector2 VisorVelocity;
        internal float VisorAngle;
        internal bool VisorFalling => DetachedAt > 0 && ExplodedAt == 0;
        internal bool Concealed => IsTurret && FirstSawPlayerAt < 0;
        internal bool IsTurretWreck => IsTurret && !IsAlive && !Concealed && DetachedAt == 0;
        internal int HeldBy = -1;
        internal int ThrowAt;
        public bool IsWizardPlayer => IsPlayer && Class == FighterClass.Wizard;
        public bool IsRoguePlayer => IsPlayer && Class == FighterClass.Rogue;
        public bool IsHidden { get; internal set; }
        internal bool SneakAttack;
        internal int[] CloseObserverFrames = Array.Empty<int>();
        internal int TauntedBy = -1;
        internal int TauntedUntil;
        internal int AttackTarget = -1;
        public Rect MiniShieldBounds { get; internal set; }
        public float MiniShieldHealth { get; internal set; }
        public int MiniShieldExpires { get; internal set; }
        internal int MiniShieldBrokenAt = -1;
        internal int ShieldHitTargets;
        internal int RepelledBy = -1;
        internal float RepelledDirection;
        internal bool IsRepelled => RepelledBy >= 0 &&
            (VelocityX * RepelledDirection > 0.5f || VelocityY > 0.5f || !IsGrounded);
        internal Vector2 StompOrigin;
        internal int CharmedUntil;
        public bool Charmed => CharmedUntil > 0;
        internal int[] SpellTargets = Array.Empty<int>();
        internal int BlinkFrame;
        internal Vector2 BlinkOrigin, BlinkDestination;
        public GoblinRole Goblin;
        internal int WeaponReturnsAt;
        internal int FirstSawPlayerAt = -1;
        internal float? GoblinMoveTarget;
        internal float GoblinStridePhase;
        internal float GoblinTravelSpeed;
        public bool HasWeapon(int frame) => frame >= WeaponReturnsAt;
        public const float GolemSizeMultiplier = 1.5f;
        public const float BaseHalfWidth = 0.45f, BaseHeight = 1.8f;
        public float SizeMultiplier => IsGolem ? GolemSizeMultiplier : 1f;
        public float HalfWidth => IsBossMage ? 1.45f : IsTurret ? 0.78f : BaseHalfWidth * SizeMultiplier;
        public float BodyHeight => IsBossMage ? 5.8f : IsTurret ? 1.4f : BaseHeight * SizeMultiplier;
        public float X, Y, VelocityX, VelocityY;
        internal Vector2 FrameOrigin;
        internal bool GroundedAtFrameStart;
        public int Facing = 1;
        public float Health;
        public int MaxHealth, Stun, HurtFlash, HazardCooldown;
        public CombatMove Move;
        // Captured in frame snapshots so replay can present even a move that ended this tick.
        internal CombatMove MoveCue;
        public int Elapsed;
        public int BlockFrames = RectangleCombat.DefaultBlockFrames;
        internal int WaitFrames { get; set; } = RectangleCombat.MinWaitFrames;
        public int HitTargets;
        public Rect RockSpike;
        public int RockSpikeUntil;
        public float AimX = 1, AimY, Power = 1;
        public int[] Cooldowns = new int[Enum.GetValues(typeof(CombatMove)).Length];
        public bool IsAlive => Health > 0;
        public bool IsReady => IsAlive && Move == CombatMove.None && Stun == 0;
        public bool? TerrainGrounded;
        public bool IsGrounded => VelocityY <= 0 && (TerrainGrounded ?? Y <= RectangleCombat.Ground + 0.001f);
        public int Remaining => Move == CombatMove.None ? Stun : Math.Max(0, RectangleCombat.Spec(this, Move).Duration - Elapsed);

        public RectangleFighter Copy()
        {
            var copy = (RectangleFighter)MemberwiseClone();
            copy.Cooldowns = (int[])Cooldowns.Clone();
            if (CloseObserverFrames.Length > 0) copy.CloseObserverFrames = (int[])CloseObserverFrames.Clone();
            return copy;
        }
    }
}
