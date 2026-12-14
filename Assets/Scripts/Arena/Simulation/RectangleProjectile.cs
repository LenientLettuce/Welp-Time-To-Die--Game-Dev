namespace WelpTimeToDie.RectanglePrototype
{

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
}
