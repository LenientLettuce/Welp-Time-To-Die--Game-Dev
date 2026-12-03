using System;

namespace WelpTimeToDie.RectanglePrototype
{
    public enum FighterClass { Barbarian, Rogue, Wizard }
<<<<<<< Updated upstream:Assets/RectanglePrototype/Scripts/RectangleFighter.cs
    public enum CombatMove { None, Move, Dash, Jump, Punch, Heavy, Block, Special, Wait, Uppercut, Kick, DashKick }
=======
    public enum CombatMove { None, Move, Dash, Jump, Punch, Heavy, Block, Special, Wait, Uppercut, Kick, DashKick, Sweep, Backstep, RaiseRock, CoreLaser, MagicHit, Charm, FlyUp }
>>>>>>> Stashed changes:Assets/Scripts/Arena/RectangleFighter.cs
    public sealed class RectangleFighter
    {
        public string Name;
        public FighterClass Class;
        public bool IsPlayer, Armored;
<<<<<<< Updated upstream:Assets/RectanglePrototype/Scripts/RectangleFighter.cs
=======
        public bool IsGolem;
        public bool IsWizardPlayer => IsPlayer && Class == FighterClass.Wizard;
        public bool Charmed;
        public const float GolemSizeMultiplier = 1.5f;
        public const float BaseHalfWidth = 0.45f, BaseHeight = 1.8f;
        public float SizeMultiplier => IsGolem ? GolemSizeMultiplier : 1f;
        public float HalfWidth => BaseHalfWidth * SizeMultiplier;
        public float BodyHeight => BaseHeight * SizeMultiplier;
>>>>>>> Stashed changes:Assets/Scripts/Arena/RectangleFighter.cs
        public float X, Y, VelocityX, VelocityY;
        public int Facing = 1;
        public int MaxHealth, Health, Stun, HurtFlash, HazardCooldown;
        public CombatMove Move;
        public int Elapsed;
        public int HitTargets;
        public float AimX = 1, AimY, Power = 1;
        public int[] Cooldowns = new int[Enum.GetValues(typeof(CombatMove)).Length];
        public bool IsAlive => Health > 0;
<<<<<<< Updated upstream:Assets/RectanglePrototype/Scripts/RectangleFighter.cs
        public bool IsReady => IsAlive && Move == CombatMove.None && Stun == 0;
        public bool IsGrounded => Y <= RectangleCombat.Ground + 0.001f;
=======
        public bool IsReady => IsAlive && Move == CombatMove.None && Stun == 0 && !Charmed;
        public bool? TerrainGrounded;
        public bool IsGrounded => VelocityY <= 0 && (TerrainGrounded ?? Y <= RectangleCombat.Ground + 0.001f);
>>>>>>> Stashed changes:Assets/Scripts/Arena/RectangleFighter.cs
        public int Remaining => Move == CombatMove.None ? Stun : Math.Max(0, RectangleCombat.Spec(this, Move).Duration - Elapsed);

        public RectangleFighter Copy()
        {
            var copy = (RectangleFighter)MemberwiseClone();
            copy.Cooldowns = (int[])Cooldowns.Clone();
            return copy;
        }
    }
}
