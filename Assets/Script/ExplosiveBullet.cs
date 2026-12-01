using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class ExplosiveBullet : TurretBullet
    {
        private float blastRadius;
        public override TurretKind Kind => TurretKind.Explosive;
        protected override Color ProjectileColor => new Color(1f, 0.55f, 0.15f);
        protected override void ResetImpactState() => blastRadius = 0f;

        protected override void ConfigureImpact(float radius, float bounceRange, int targets, float multiplier)
        {
            blastRadius = Mathf.Max(0f, radius);
        }

        protected override void ResolveImpact(Vector2 position)
        {
            // Death can change the registry or spawn fragments, so iterate a snapshot.
            var victims = new List<Monster>(Monster.Active);
            foreach (var victim in victims)
            {
                if (victim && !victim.IsDead && Vector2.Distance(position, victim.transform.position) <= blastRadius)
                    ApplyHit(victim);
            }
            FinishHit();
        }
    }
}
