namespace SpartaPlanet.Combat
{
    public sealed class ExplosiveTurret : ProjectileTurret
    {
        public override TurretKind Kind => TurretKind.Explosive;

        protected override void ConfigureProjectile(TurretBullet bullet)
        {
            bullet.Configure(Kind, EffectiveBlastRadius, 0f, 1, 1f, Equipment.PoisonDamage);
        }
    }
}
