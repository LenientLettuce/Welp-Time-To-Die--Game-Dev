namespace WelpTimeToDie.RectanglePrototype
{

    public sealed class RectangleProjectile
    {
        public float X, Y, VelocityX, VelocityY;
        internal float WeaponRangeLeft;
        internal bool IsFireball, IsFireBolt, SneakAttack;
        internal int MissileTarget = -1;
        public int Owner;
        internal int AppearanceOwner = -1;
        public MoveSpec Spec;
        public RectangleProjectile Copy() => (RectangleProjectile)MemberwiseClone();
    }
}
