using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class SingleTargetBullet : TurretBullet
    {
        public override TurretKind Kind => TurretKind.Basic;

        protected override void ResolveImpact(Vector2 position)
        {
            ApplyHit(Target);
            FinishHit();
        }
    }
}
