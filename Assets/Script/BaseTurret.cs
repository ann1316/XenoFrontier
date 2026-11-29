using UnityEngine;

namespace SpartaPlanet.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CClone))]
    public sealed class BaseTurret : MonoBehaviour
    {
        [SerializeField] private DefenseBase defendedBase;
        [SerializeField] private Transform head;
        [SerializeField] private Transform muzzle;
        [SerializeField] private TurretBullet bulletPrefab;
        [SerializeField, Min(0.1f)] private float range = 6f;
        [SerializeField, Min(0.05f)] private float fireInterval = 0.5f;
        [SerializeField, Min(1)] private int baseDamage = 10;
        [SerializeField, Min(0.1f)] private float bulletSpeed = 10f;
        [SerializeField, Min(1)] private int level = 1;
        private CClone cloning;
        private float cooldown;
        public Monster CurrentTarget { get; private set; }
        public int Damage => baseDamage * level;
        public int Level => level;
        public int ShotsFired { get; private set; }
        public void SetLevel(int value) => level = Mathf.Max(1, value);
        private void Awake() => cloning = GetComponent<CClone>();
        private void OnEnable() => cooldown = 0;
        private void OnDisable() => CurrentTarget = null;
        private void Update()
        {
            if (!defendedBase || defendedBase.IsDestroyed || !bulletPrefab) { CurrentTarget = null; return; }
            cooldown = Mathf.Max(0, cooldown - Time.deltaTime);
            CurrentTarget = FindNearest();
            if (!CurrentTarget) return;
            Vector2 direction = CurrentTarget.transform.position - transform.position;
            if (head && direction.sqrMagnitude > 0.001f)
                head.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            if (cooldown > 0) return;
            var bullet = cloning.Create(bulletPrefab, muzzle ? muzzle.position : transform.position, Quaternion.identity);
            bullet.Launch(CurrentTarget, Damage, bulletSpeed, defendedBase);
            cooldown = fireInterval;
            ShotsFired++;
        }
        public Monster FindNearest()
        {
            Monster nearest = null;
            float best = range * range;
            foreach (var monster in Monster.Active)
            {
                if (!monster || !monster.isActiveAndEnabled || monster.IsDead) continue;
                float distance = ((Vector2)monster.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distance <= best) { best = distance; nearest = monster; }
            }
            return nearest;
        }
        private void OnDrawGizmosSelected() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, range); }
    }
}
