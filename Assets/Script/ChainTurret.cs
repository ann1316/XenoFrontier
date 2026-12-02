using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class ChainTurret : ProjectileTurret
    {
        [SerializeField, Min(0.1f)] private float chainRange = 3f;
        [SerializeField, Min(1)] private int chainTargets = 3;
        [SerializeField, Min(1)] private float chainMultiplier = 1.2f;

        public override TurretKind Kind => TurretKind.Chain;
        public int ChainTargets => chainTargets;
        public float ChainMultiplier => chainMultiplier;

        protected override void ConfigureProjectile(TurretBullet bullet)
        {
            bullet.Configure(Kind, 0f, chainRange, chainTargets, chainMultiplier, Equipment.PoisonDamage);
        }
    }
}
