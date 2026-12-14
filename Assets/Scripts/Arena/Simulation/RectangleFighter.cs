using System;

using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public enum FighterClass { Barbarian, Rogue, Wizard }
    public enum CombatMove
    {
        None, Move, Dash, Jump, Punch, Heavy, Block, Special, Wait, Uppercut, Kick, DashKick, Sweep,
        Backstep, RaiseRock, CoreLaser, ShieldBash, SpearThrust, AxeSwing, ThrowWeapon, UnarmedPunch,
        MagicHit, Charm, FlyUp
    }
    public enum GoblinRole { None, Shield, Spear, Axe }
    public sealed class RectangleFighter
    {
        public string Name;
        public FighterClass Class;
        public bool IsPlayer, Armored;
        public bool IsGolem;
        public bool IsWizardPlayer => IsPlayer && Class == FighterClass.Wizard;
        internal int CharmedUntil;
        public bool Charmed => CharmedUntil > 0;
        internal int[] SpellTargets = Array.Empty<int>();
        internal int BlinkFrame;
        internal Vector2 BlinkOrigin;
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
        public float HalfWidth => BaseHalfWidth * SizeMultiplier;
        public float BodyHeight => BaseHeight * SizeMultiplier;
        public float X, Y, VelocityX, VelocityY;
        public int Facing = 1;
        public float Health;
        public int MaxHealth, Stun, HurtFlash, HazardCooldown;
        public CombatMove Move;
        public int Elapsed;
        public int BlockFrames = RectangleCombat.DefaultBlockFrames;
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
            return copy;
        }
    }
}
