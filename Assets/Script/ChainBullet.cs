using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class ChainBullet : TurretBullet
    {
        // A pooled reference may represent a later spawn; remember both object and generation.
        private readonly HashSet<(Monster, int)> visited = new HashSet<(Monster, int)>();
        private float chainRange;
        private float chainMultiplier = 1f;
        private int remainingTargets = 1;

        public override TurretKind Kind => TurretKind.Chain;
        protected override Color ProjectileColor => new Color(0.75f, 0.4f, 1f);

        protected override void ResetImpactState()
        {
            visited.Clear();
            chainRange = 0f;
            chainMultiplier = 1f;
            remainingTargets = 1;
        }

        protected override void ConfigureImpact(float radius, float bounceRange, int targets, float multiplier)
        {
            chainRange = Mathf.Max(0f, bounceRange);
            remainingTargets = Mathf.Max(1, targets);
            chainMultiplier = Mathf.Max(1f, multiplier);
        }

        protected override void ResolveImpact(Vector2 position)
        {
            visited.Add((Target, TargetVersion));
            ApplyHit(Target);
            remainingTargets--;

            Monster next = remainingTargets > 0 ? FindNextTarget(position) : null;
            if (next)
                Retarget(next, Mathf.CeilToInt(Damage * chainMultiplier));
            else
                FinishHit();
        }

        private Monster FindNextTarget(Vector2 position)
        {
            Monster nearest = null;
            float closest = chainRange;
            foreach (var candidate in Monster.Active)
            {
                if (!candidate || candidate.IsDead || !candidate.isActiveAndEnabled
                    || visited.Contains((candidate, candidate.SpawnVersion)))
                    continue;

                float distance = Vector2.Distance(position, candidate.transform.position);
                if (distance > closest)
                    continue;

                closest = distance;
                nearest = candidate;
            }
            return nearest;
        }
    }
}
