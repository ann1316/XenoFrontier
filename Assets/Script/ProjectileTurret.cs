using UnityEngine;

namespace SpartaPlanet.Combat
{
    /// <summary>Shared aiming, cooldown and creation; children configure the projectile's hit behavior.</summary>
    [RequireComponent(typeof(CClone))]
    public abstract class ProjectileTurret : BaseTurret
    {
        [SerializeField] private Transform head;
        [SerializeField] private Transform muzzle;
        [SerializeField] private TurretBullet bulletPrefab;
        [SerializeField, Min(0.1f)] private float bulletSpeed = 10f;
        [SerializeField, Min(0.1f)] private float blastRadius = 1.5f;

        private CClone cloning;
        private CAdditionalProjectile additionalProjectile;
        private CStructureVisual structureVisual;
        private float cooldown;
        public override float AttackCooldown => cooldown;
        public override void RestoreCooldown(float seconds) => cooldown = Mathf.Clamp(seconds, 0, EffectiveInterval);

        public override float EffectiveBlastRadius => blastRadius * Equipment.BlastMultiplier;
        protected virtual TurretBullet ProjectilePrefab => bulletPrefab;

        protected sealed override void OnInitialized()
        {
            cloning = GetComponent<CClone>();
            additionalProjectile = GetComponent<CAdditionalProjectile>();
            structureVisual = GetComponent<CStructureVisual>();
        }
        protected sealed override void ResetAttackState() => cooldown = 0f;

        protected sealed override void TickAttack(float deltaTime)
        {
            if (!ProjectilePrefab)
            {
                CurrentTarget = null;
                return;
            }

            cooldown = Mathf.Max(0f, cooldown - deltaTime);
            CurrentTarget = FindNearest();
            if (!CurrentTarget)
                return;

            AimAt(CurrentTarget);
            if (cooldown > 0f)
                return;

            var position = structureVisual && structureVisual.IsReady ? structureVisual.MuzzlePosition
                : muzzle ? muzzle.position : transform.position;
            var bullet = cloning.Create(ProjectilePrefab, position, Quaternion.identity);
            bullet.Launch(CurrentTarget, Damage, bulletSpeed, DefendedBase);
            ConfigureProjectile(bullet);
            if (additionalProjectile)
                additionalProjectile.Fire(CurrentTarget, position);
            cooldown = EffectiveInterval;
            ShotsFired++;
            if (structureVisual)
                structureVisual.PlayShot(EffectiveInterval);
        }

        protected abstract void ConfigureProjectile(TurretBullet bullet);

        private void AimAt(Monster target)
        {
            Vector2 direction = target.transform.position - transform.position;
            if (structureVisual && structureVisual.IsReady)
            {
                structureVisual.Aim(direction);
                return;
            }
            if (head && direction.sqrMagnitude > 0.001f)
                head.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }
    }
}
