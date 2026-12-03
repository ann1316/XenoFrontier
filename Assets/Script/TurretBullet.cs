using System;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    /// <summary>Shared movement, target-generation validation, damage and pooled lifecycle.</summary>
    [RequireComponent(typeof(CPooledObject))]
    public abstract class TurretBullet : MonoBehaviour
    {
        private Monster target;
        private int targetVersion;
        private DefenseBase source;
        private int damage;
        private float speed;
        private float age;
        private bool launched;
        private bool hit;
        private int poisonDamage;
        private CImpactEmitter impactEmitter;
        private SpriteRenderer visual;

        protected void Awake()
        {
            impactEmitter = GetComponent<CImpactEmitter>();
            visual = GetComponentInChildren<SpriteRenderer>();
        }

        public abstract TurretKind Kind
        {
            get;
        }
        protected Monster Target => target;
        protected int TargetVersion => targetVersion;
        protected int Damage => damage;

        protected void OnEnable() => ResetState();
        protected void OnDisable() => ResetState();

        private void ResetState()
        {
            target = null;
            source = null;
            targetVersion = 0;
            age = 0f;
            damage = 0;
            speed = 0f;
            launched = false;
            hit = false;
            poisonDamage = 0;
            ResetImpactState();
        }

        protected virtual void ResetImpactState()
        {
        }

        // Retain the public configuration contract, but reject a mismatched concrete prefab.
        public void Configure(TurretKind attackKind, float radius, float bounceRange, int targets, float multiplier, int poison)
        {
            if (attackKind != Kind)
                throw new ArgumentException("Use a projectile prefab matching the attack kind.", nameof(attackKind));

            poisonDamage = poison;
            ConfigureImpact(radius, bounceRange, targets, multiplier);
            if (visual)
                visual.color = Color.white;
        }

        protected virtual void ConfigureImpact(float radius, float bounceRange, int targets, float multiplier)
        {
        }

        public void Launch(Monster victim, int amount, float moveSpeed, DefenseBase owner)
        {
            Retarget(victim, amount);
            source = owner;
            speed = Mathf.Max(0.1f, moveSpeed);
            launched = true;
        }

        protected void Update()
        {
            if (!launched || hit || Time.deltaTime <= 0f)
                return;

            age += Time.deltaTime;
            if (!source || source.IsDestroyed || !target || target.IsDead || !target.isActiveAndEnabled
                || target.SpawnVersion != targetVersion || age > 8f)
            {
                FinishHit();
                return;
            }

            Vector2 direction = target.transform.position - transform.position;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            Vector2 next = Vector2.MoveTowards(transform.position, target.transform.position, speed * Time.deltaTime);
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            if ((next - (Vector2)target.transform.position).sqrMagnitude <= 0.01f)
            {
                impactEmitter?.Emit(target.transform.position);
                ResolveImpact(target.transform.position);
            }
        }

        protected abstract void ResolveImpact(Vector2 position);

        protected void ApplyHit(Monster victim)
        {
            victim.TakeDamage(damage);
            if (poisonDamage > 0 && !victim.IsDead)
                victim.GetComponent<CDamageOverTime>().Apply(poisonDamage);
        }

        protected void Retarget(Monster victim, int amount)
        {
            target = victim;
            targetVersion = victim ? victim.SpawnVersion : 0;
            damage = Mathf.Max(1, amount);
        }

        protected void FinishHit()
        {
            hit = true;
            CPooledObject.Release(gameObject);
        }
    }
}
