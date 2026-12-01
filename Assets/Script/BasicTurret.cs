using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class BasicTurret : ProjectileTurret
    {
        [SerializeField] private ExplosiveBullet explosiveBulletPrefab;
        protected override TurretBullet ProjectilePrefab => HasExplosiveResearch ? explosiveBulletPrefab : base.ProjectilePrefab;
        // Research changes the starter's attack without replacing its component or equipment.
        public override TurretKind Kind => HasExplosiveResearch ? TurretKind.Explosive : TurretKind.Basic;

        protected override void ConfigureProjectile(TurretBullet bullet)
        {
            bullet.Configure(Kind, EffectiveBlastRadius, 0f, 1, 1f, Equipment.PoisonDamage);
        }
    }
}
