using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public enum MonsterKind { Normal, Heavy, Splitter }
    [System.Serializable] public struct MonsterStatBonus
    {
        public int hp,attackDamage;
        public float moveSpeed,attackRange,attackInterval;
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CClone),typeof(CPathFollower),typeof(CPooledObject))]
    [RequireComponent(typeof(CReward))]
    [RequireComponent(typeof(CSlowEffect))]
    [RequireComponent(typeof(CWeaponDrop),typeof(CDamageOverTime))]
    [RequireComponent(typeof(CTransform), typeof(Rigidbody2D))]
    public sealed class Monster : MonoBehaviour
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
        [SerializeField] private Monster fragmentPrefab;
        [SerializeField] private Transform healthFill;
        [SerializeField] private int currentHP;
        [Header("Calculated stats (runtime)")]
        [SerializeField] private int finalMaxHP,finalAttackDamage;
        [SerializeField] private float finalMoveSpeed,finalAttackRange,finalAttackInterval;
        public int SpawnVersion {get;private set;}
        public int BaseMaxHP=>maxHP;
        public int AttackDamage=>finalAttackDamage;
        private MonsterStatBonus statBonus;
        private DefenseBase targetBase;
        private CPathFollower path; private int difficulty=1; private CClone cloning;
        private CTransform movement;
        private CSlowEffect slow;
        private Rigidbody2D body;
        private float attackTimer;
        private bool dead;
        public MonsterKind Kind => kind;
        public bool IsFragment => isFragment;
        public bool IsDead => dead || currentHP <= 0;
        public int CurrentHP => currentHP;
        public int MaxHP => finalMaxHP;
        public float MoveSpeed => finalMoveSpeed*(slow?slow.Multiplier:1);
        public DefenseBase TargetBase => targetBase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();
        private void Awake()
        {
            path=GetComponent<CPathFollower>();cloning = GetComponent<CClone>();
            movement = GetComponent<CTransform>();
            slow=GetComponent<CSlowEffect>();
            body = GetComponent<Rigidbody2D>();
            CalculateStats(1,default);currentHP = finalMaxHP;
            RefreshBar();
        }
        private void OnEnable()
        {
            if(!Application.isPlaying)return;
            SpawnVersion++;dead=false;targetBase=null;attackTimer=0;difficulty=1;statBonus=default;
            slow.Clear();
            path.SetRoute(null);GetComponent<CDamageOverTime>().Clear();CalculateStats(1,default);currentHP=finalMaxHP;
            body.linearVelocity=Vector2.zero;body.angularVelocity=0;body.position=transform.position;
            RefreshBar();active.Add(this);
        }
        private void OnDisable(){active.Remove(this);dead=true;targetBase=null;if(path)path.SetRoute(null);}
        public void Initialize(DefenseBase target) { targetBase = target; attackTimer = 0; }
        public void ConfigureRoute(Vector2[] route,int stage,MonsterStatBonus bonus=default)
        {
            difficulty=Mathf.Max(1,stage);statBonus=bonus;path.SetRoute(route);
            CalculateStats(difficulty,bonus);currentHP=finalMaxHP;RefreshBar();
        }
        private void CalculateStats(int stage,MonsterStatBonus bonus)
        {
            // Always derive from Inspector base values, never from a previous lease's final stats.
            int growth=Mathf.Clamp(stage-1,0,100);
            finalMaxHP=Mathf.Max(1,Mathf.RoundToInt(maxHP+maxHP*.18f*growth+bonus.hp));
            finalAttackDamage=Mathf.Max(1,Mathf.RoundToInt(attackDamage+attackDamage*.1f*growth+bonus.attackDamage));
            finalMoveSpeed=Mathf.Max(.01f,moveSpeed+bonus.moveSpeed);
            finalAttackRange=Mathf.Max(0,attackRange+bonus.attackRange);
            finalAttackInterval=Mathf.Max(.05f,attackInterval+bonus.attackInterval);
        }
        public CPathFollower Path=>path;
        private void FixedUpdate()
        {
            if (IsDead || !targetBase || targetBase.IsDestroyed) return;
            float baseDistance=Vector2.Distance(body.position,targetBase.transform.position);
            if(baseDistance>finalAttackRange+.001f && path.TryGetTarget(body.position,out Vector2 waypoint))
            {
                Vector2 toPoint=waypoint-body.position;
                // The final point is the base center; its usual attack boundary still applies.
                if(Vector2.Distance(waypoint,targetBase.transform.position)>.01f)
                {movement.Move(toPoint,Mathf.Min(MoveSpeed,Mathf.Min(toPoint.magnitude,Mathf.Max(0,baseDistance-finalAttackRange))/Time.fixedDeltaTime));attackTimer=0;return;}
            }
            Vector2 delta = (Vector2)targetBase.transform.position - body.position;
            float distance = delta.magnitude;
            if (distance > finalAttackRange + 0.001f)
            {
                // CTransform.Move applies fixedDeltaTime internally. Clamp speed so
                // one physics step cannot carry the monster past the attack boundary.
                float stepSpeed = Mathf.Min(MoveSpeed, (distance - finalAttackRange) / Time.fixedDeltaTime);
                movement.Move(delta, stepSpeed);
                attackTimer = 0;
                return;
            }
            attackTimer += Time.fixedDeltaTime;
            if (attackTimer >= finalAttackInterval)
            {
                attackTimer -= finalAttackInterval;
                targetBase.TakeDamage(finalAttackDamage);
            }
        }
        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return;
            currentHP = Mathf.Max(0, currentHP - amount);
            RefreshBar();
            if (currentHP > 0) return;
            dead = true;
            active.Remove(this);
            // Pay only on the first lethal hit, never on scene cleanup or despawn.
            GetComponent<CReward>().Grant();
            GetComponent<CWeaponDrop>().Roll();
            // Only the parent splitter has this prefab; fragments can never recurse.
            if (kind == MonsterKind.Splitter && !isFragment && fragmentPrefab && targetBase && !targetBase.IsDestroyed)
            {
                Vector2 direction = (Vector2)targetBase.transform.position - (Vector2)transform.position;
                if (direction.sqrMagnitude < 0.001f) direction = Vector2.up;
                Vector2 side = new Vector2(-direction.y, direction.x).normalized * 0.3f;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 offset = (Vector3)(side * (i == 0 ? -1 : 1));
                    var child = cloning.Create(fragmentPrefab, transform.position + offset, Quaternion.identity);
                    child.Initialize(targetBase);child.ConfigureRoute(null,difficulty,statBonus);path.CopyRemainingTo(child.Path);
                }
            }
            CPooledObject.Release(gameObject);
        }
        private void RefreshBar()
        {
            if (!healthFill) return;
            float ratio = (float)currentHP / finalMaxHP;
            healthFill.localScale = new Vector3(ratio, 1, 1);
            healthFill.localPosition = new Vector3((ratio - 1) * 0.5f, 0, 0);
        }
    }
}
