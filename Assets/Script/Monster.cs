using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public enum MonsterKind
    {
        Normal, Heavy, Splitter
    }

    [System.Serializable]
    public struct MonsterStatBonus
    {
        public int hp, attackDamage;
        public float moveSpeed, attackRange, attackInterval;
    }

    /// <summary>Shared health, route movement and pool lifecycle. Children implement attack/death behavior.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CClone), typeof(CPathFollower), typeof(CPooledObject))]
    [RequireComponent(typeof(CReward), typeof(CSlowEffect))]
    [RequireComponent(typeof(CWeaponDrop), typeof(CDamageOverTime))]
    [RequireComponent(typeof(CTransform), typeof(Rigidbody2D))]
    [RequireComponent(typeof(CHealthBar))]
    public abstract class Monster : MonoBehaviour
    {
        private static readonly HashSet<Monster> active = new HashSet<Monster>();
        public static IReadOnlyCollection<Monster> Active => active;

        [SerializeField] private MonsterKind kind;
        [SerializeField] private bool isFragment;
        [Header("Base stats (never modified by difficulty)")]
        [SerializeField, Min(1)] private int maxHP = 30;
        [SerializeField, Min(0.01f)] private float moveSpeed = 1.5f;
        [SerializeField, Min(0)] private float attackRange = 1.45f;
        [SerializeField, Min(1)] private int attackDamage = 5;
        [SerializeField, Min(0.05f)] private float attackInterval = 1f;
        [SerializeField] private Transform healthFill;
        [SerializeField] private int currentHP;
        [Header("Calculated stats (runtime)")]
        [SerializeField] private int finalMaxHP, finalAttackDamage;
        [SerializeField] private float finalMoveSpeed, finalAttackRange, finalAttackInterval;

        private MonsterStatBonus statBonus;
        private DefenseBase targetBase;
        private CPathFollower path;
        private CClone cloning;
        private CTransform movement;
        private CSlowEffect slow;
        private Rigidbody2D body;
        private CSpriteAnimation spriteAnimation;
        private CHealthBar healthBar;
        private CDamageOverTime damageOverTime;
        private CReward reward;
        private CStagePointReward stageReward;
        private CWeaponDrop weaponDrop;
        private bool simulateBody;
        private Collider2D[] hitColliders;
        private bool[] colliderStates;
        private int difficulty = 1;
        private float attackTimer;
        private bool dead;

        public int SpawnVersion
        {
            get; private set;
        }
        public MonsterKind Kind => kind;
        public bool IsFragment => isFragment;
        public bool IsDead => dead || currentHP <= 0;
        public int BaseMaxHP => maxHP;
        public int CurrentHP => currentHP;
        public int MaxHP => finalMaxHP;
        public int AttackDamage => finalAttackDamage;
        public float MoveSpeed => finalMoveSpeed * (slow ? slow.Multiplier : 1f);
        public DefenseBase TargetBase => targetBase;
        public CPathFollower Path => path;

        [System.Serializable]
        public sealed class Progress
        {
            public MonsterKind kind;
            public bool fragment;
            public Vector3 position;
            public int health, difficulty, routeIndex;
            public float attackTimer;
            public MonsterStatBonus bonus;
            public Vector2[] route;
            public Vector3 poison;
            public Vector2 slow;
        }
        public Progress CaptureProgress() => new Progress
        {
            kind = kind,
            fragment = isFragment,
            position = transform.position,
            health = currentHP,
            difficulty = difficulty,
            routeIndex = path.Index,
            attackTimer = attackTimer,
            bonus = statBonus,
            route = path.CaptureRoute(),
            poison = damageOverTime.CaptureProgress(),
            slow = slow.CaptureProgress()
        };
        public void RestoreProgress(Progress state, DefenseBase station)
        {
            Initialize(station);
            ConfigureRoute(state.route, state.difficulty, state.bonus);
            path.SetRoute(state.route, state.routeIndex);
            currentHP = Mathf.Clamp(state.health, 1, finalMaxHP);
            attackTimer = Mathf.Clamp(state.attackTimer, 0, finalAttackInterval);
            body.position = state.position;
            transform.position = state.position;
            damageOverTime.RestoreProgress(state.poison);
            slow.RestoreProgress(state.slow);
            RefreshBar();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();

        // Subclasses use hooks rather than replacing the Unity lifecycle and skipping pool cleanup.
        protected void Awake()
        {
            path = GetComponent<CPathFollower>();
            cloning = GetComponent<CClone>();
            movement = GetComponent<CTransform>();
            slow = GetComponent<CSlowEffect>();
            body = GetComponent<Rigidbody2D>();
            spriteAnimation = GetComponent<CSpriteAnimation>();
            healthBar = GetComponent<CHealthBar>();
            healthBar.Initialize(healthFill, true);
            damageOverTime = GetComponent<CDamageOverTime>();
            reward = GetComponent<CReward>();
            stageReward = GetComponent<CStagePointReward>();
            weaponDrop = GetComponent<CWeaponDrop>();
            simulateBody = body.simulated;
            hitColliders = GetComponentsInChildren<Collider2D>(true);
            colliderStates = new bool[hitColliders.Length];
            for (int i = 0; i < hitColliders.Length; i++)
                colliderStates[i] = hitColliders[i].enabled;
            CalculateStats(1, default);
            currentHP = finalMaxHP;
            RefreshBar();
        }

        protected void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            SpawnVersion++;
            dead = false;
            targetBase = null;
            attackTimer = 0f;
            difficulty = 1;
            statBonus = default;
            slow.Clear();
            path.SetRoute(null);
            damageOverTime.Clear();
            CalculateStats(1, default);
            currentHP = finalMaxHP;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = transform.position;
            body.simulated = simulateBody;
            for (int i = 0; i < hitColliders.Length; i++)
                hitColliders[i].enabled = colliderStates[i];
            healthBar.ResetVisibility();
            spriteAnimation?.ResetPlayback();
            RefreshBar();
            active.Add(this);
            OnSpawned();
        }

        protected void OnDisable()
        {
            active.Remove(this);
            dead = true;
            targetBase = null;
            if (path)
                path.SetRoute(null);
            spriteAnimation?.ResetPlayback();
            OnDespawned();
        }

        protected virtual void OnSpawned()
        {
        }
        protected virtual void OnDespawned()
        {
        }
        protected virtual void OnDeath()
        {
        }
        protected abstract void AttackBase(DefenseBase station, int damage);

        public void Initialize(DefenseBase target)
        {
            targetBase = target;
            attackTimer = 0f;
        }

        public void ConfigureRoute(Vector2[] route, int stage, MonsterStatBonus bonus = default)
        {
            difficulty = Mathf.Max(1, stage);
            statBonus = bonus;
            path.SetRoute(route);
            CalculateStats(difficulty, bonus);
            currentHP = finalMaxHP;
            RefreshBar();
        }

        private void CalculateStats(int stage, MonsterStatBonus bonus)
        {
            // Recalculate from Inspector base values, never from the previous pool lease's results.
            var stages = SpartaPlanet.World.StageManager.Instance;
            float healthMultiplier = stages ? stages.HealthMultiplier(stage) : 1f + .18f * Mathf.Max(0, stage - 1);
            float damageMultiplier = stages ? stages.DamageMultiplier(stage) : 1f + .1f * Mathf.Max(0, stage - 1);
            float speedMultiplier = stages ? stages.SpeedMultiplier(stage) : 1f + .02f * Mathf.Max(0, stage - 1);
            finalMaxHP = Mathf.Max(1, Mathf.RoundToInt(maxHP * healthMultiplier + bonus.hp));
            finalAttackDamage = Mathf.Max(1, Mathf.RoundToInt(attackDamage * damageMultiplier + bonus.attackDamage));
            finalMoveSpeed = Mathf.Max(0.01f, moveSpeed * speedMultiplier + bonus.moveSpeed);
            finalAttackRange = Mathf.Max(0f, attackRange + bonus.attackRange);
            finalAttackInterval = Mathf.Max(0.05f, attackInterval + bonus.attackInterval);
        }

        protected void FixedUpdate()
        {
            if (IsDead)
                return;

            if (!targetBase || targetBase.IsDestroyed || (SaveManager.Instance && SaveManager.Instance.IsRestoring))
            {
                spriteAnimation?.SetLocomotion(Vector2.zero, false);
                return;
            }

            float distance = Vector2.Distance(body.position, targetBase.transform.position);
            if (distance > finalAttackRange + 0.001f)
            {
                MoveTowardBase(distance);
                attackTimer = 0f;
                return;
            }

            attackTimer += Time.fixedDeltaTime;
            spriteAnimation?.PrepareAttack((Vector2)targetBase.transform.position - body.position,
                finalAttackInterval - attackTimer, finalAttackInterval);
            if (attackTimer >= finalAttackInterval)
            {
                attackTimer -= finalAttackInterval;
                AttackBase(targetBase, finalAttackDamage);
            }
        }

        public void ApplyStageLevel(int level)
        {
            if (IsDead)
                return;

            float remainingHealth = finalMaxHP > 0 ? currentHP / (float)finalMaxHP : 1f;
            difficulty = Mathf.Max(1, level);
            CalculateStats(difficulty, statBonus);
            currentHP = Mathf.Clamp(Mathf.RoundToInt(finalMaxHP * remainingHealth), 1, finalMaxHP);
            RefreshBar();
        }

        private void MoveTowardBase(float baseDistance)
        {
            if (path.TryGetTarget(body.position, out Vector2 waypoint)
                && Vector2.Distance(waypoint, targetBase.transform.position) > 0.01f)
            {
                Vector2 toPoint = waypoint - body.position;
                float travel = Mathf.Min(toPoint.magnitude, Mathf.Max(0f, baseDistance - finalAttackRange));
                spriteAnimation?.SetLocomotion(toPoint, travel > 0f);
                movement.Move(toPoint, Mathf.Min(MoveSpeed, travel / Time.fixedDeltaTime));
                return;
            }

            Vector2 direction = (Vector2)targetBase.transform.position - body.position;
            // CTransform applies fixedDeltaTime; clamp speed to stop at the attack boundary.
            float stepSpeed = Mathf.Min(MoveSpeed, (baseDistance - finalAttackRange) / Time.fixedDeltaTime);
            spriteAnimation?.SetLocomotion(direction, stepSpeed > 0f);
            movement.Move(direction, stepSpeed);
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead)
                return;

            currentHP = Mathf.Max(0, currentHP - amount);
            healthBar.SetHealth(currentHP, finalMaxHP, true);
            RefreshBar();
            if (currentHP > 0)
                return;

            dead = true;
            active.Remove(this);
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
            foreach (var hitCollider in hitColliders)
                hitCollider.enabled = false;
            if (healthFill)
                healthFill.parent.gameObject.SetActive(false);
            // Only a lethal hit grants rewards. Pool return/stage cleanup never calls OnDeath.
            try
            {
                reward.Grant();
                stageReward?.Grant();
                weaponDrop.Roll();
                OnDeath();
            }
            finally
            {
                // Rewards and target removal happen now; only the visual corpse waits for playback.
                if (!spriteAnimation || !spriteAnimation.PlayDeath(ReturnToPool))
                    ReturnToPool();
            }
        }

        private void ReturnToPool()
        {
            CPooledObject.Release(gameObject);
        }

        /// <summary>Spawn a child with this monster's target, difficulty and remaining route.</summary>
        protected Monster SpawnChild(Monster prefab, Vector3 position)
        {
            var child = cloning.Create(prefab, position, Quaternion.identity);
            child.Initialize(targetBase);
            int childLevel = SpartaPlanet.World.StageManager.Instance ? SpartaPlanet.World.StageManager.Instance.StageLevel : difficulty;
            child.ConfigureRoute(null, childLevel, statBonus);
            path.CopyRemainingTo(child.Path);
            return child;
        }

        private void RefreshBar()
        {
            healthBar?.SetHealth(currentHP, finalMaxHP, currentHP < finalMaxHP);
        }
    }
}
