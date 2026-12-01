using UnityEngine;

namespace SpartaPlanet.Combat
{
    /// <summary>A passive turret: CSlowAura owns pulses; BaseTurret owns upgrades and availability.</summary>
    [RequireComponent(typeof(CSlowAura))]
    public sealed class SlowTurret : BaseTurret
    {
        public override TurretKind Kind => TurretKind.Slow;
    }
}
