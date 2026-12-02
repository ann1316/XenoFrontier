using UnityEngine;

namespace SpartaPlanet.Combat
{
    /// <summary>A passive turret: CSlowAura owns pulses; BaseTurret owns upgrades and availability.</summary>
    [RequireComponent(typeof(CSlowAura))]
    public sealed class SlowTurret : BaseTurret
    {
        private CAdditionalProjectile additionalProjectile;
        public override TurretKind Kind => TurretKind.Slow;
        public override float AttackCooldown => additionalProjectile ? additionalProjectile.PassiveCooldown : 0;
        protected override void OnInitialized() => additionalProjectile = GetComponent<CAdditionalProjectile>();
        protected override void TickAttack(float deltaTime)
        {
            if (additionalProjectile)
                additionalProjectile.TickPassive(deltaTime);
        }
        public override void RestoreCooldown(float seconds)
        {
            if (additionalProjectile)
                additionalProjectile.RestoreCooldown(seconds);
        }
    }
}
