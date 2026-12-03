using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class ExplosiveBullet : TurretBullet
    {
        private float blastRadius;
        private readonly List<Monster> victims = new List<Monster>();
        public override TurretKind Kind => TurretKind.Explosive;
        protected override void ResetImpactState() => blastRadius = 0f;

        protected override void ConfigureImpact(float radius, float bounceRange, int targets, float multiplier)
        {
            blastRadius = Mathf.Max(0f, radius);
        }

        protected override void ResolveImpact(Vector2 position)
        {
            // Death can change the registry or spawn fragments, so iterate a snapshot.
            victims.Clear();
            victims.AddRange(Monster.Active);
            foreach (var victim in victims)
            {
                if (victim && !victim.IsDead && (position - (Vector2)victim.transform.position).sqrMagnitude <= blastRadius * blastRadius)
                    ApplyHit(victim);
            }
            victims.Clear();
            FinishHit();
        }
    }
}
