using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public enum TurretKind
    {
        Basic, Explosive, Chain, Slow
    }

    /// <summary>Shared ownership, upgrades and targeting contract for all turrets.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CWeaponSlot), typeof(CCombatPower))]
    public abstract class BaseTurret : MonoBehaviour
    {
        private static readonly System.Collections.Generic.HashSet<BaseTurret> active = new System.Collections.Generic.HashSet<BaseTurret>();
        public static System.Collections.Generic.IReadOnlyCollection<BaseTurret> Active => active;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();
        [SerializeField] private DefenseBase defendedBase;
        [SerializeField, Min(0.1f)] private float range = 6f;
        [SerializeField, Min(0.05f)] private float fireInterval = 0.5f;
        [SerializeField, Min(1)] private int baseDamage = 10;
        [SerializeField, Min(1)] private int level = 1;
        [SerializeField, Range(1, 10)] private int grade = 1;
        [SerializeField] private bool isBaseTurret;
        [SerializeField, Min(1)] private int upgradeBaseCost = 20;
        [SerializeField, Min(1)] private int maximumLevel = 20;

        private CWeaponSlot equipment;

        public abstract TurretKind Kind
        {
            get;
        }
        public bool IsBaseTurret => isBaseTurret;
        public bool CanOperate => defendedBase && !defendedBase.IsDestroyed;
        public int Level => level;
        public int Grade => grade;
        public event System.Action<BaseTurret> LevelChanged;
        public static float GradeMultiplier(int value) => Mathf.Pow(1.5f, Mathf.Clamp(value, 1, 10) - 1);
        public int MaximumLevel => maximumLevel;
        public int UpgradeCost => (int)System.Math.Min(int.MaxValue, (long)upgradeBaseCost * level);
        public int Damage => DamageAtLevel(level);
        public int NextDamage => DamageAtLevel(Mathf.Min(level + 1, maximumLevel));
        public float EffectiveRange => range + ResearchBonus(ResearchEffectKind.BaseRange);
        public float EffectiveInterval => Mathf.Max(0.02f,
            fireInterval / (Equipment.FireRateMultiplier + ResearchBonus(ResearchEffectKind.BaseFireRate))
                / (RunUpgradeManager.Instance ? RunUpgradeManager.Instance.FireRateMultiplier : 1f));
        public virtual float EffectiveBlastRadius => 0f;
        public CWeaponSlot Equipment => equipment ? equipment : GetComponent<CWeaponSlot>();
        public Monster CurrentTarget
        {
            get; protected set;
        }
        public int ShotsFired
        {
            get; protected set;
        }
        public virtual float AttackCooldown => 0f;
        public virtual void RestoreCooldown(float seconds)
        {
        }

        protected DefenseBase DefendedBase => defendedBase;
        public DefenseBase GetDefendedBase() => defendedBase;
        protected bool HasExplosiveResearch => isBaseTurret && PermanentUpgradeManager.Instance
            && PermanentUpgradeManager.Instance.BaseExplosiveEnabled;

        // Keep Unity lifecycle handling here; subclasses extend the named hooks below.
        protected void Awake()
        {
            equipment = GetComponent<CWeaponSlot>();
            OnInitialized();
        }

        protected void OnEnable()
        {
            active.Add(this);
            ResetAttackState();
        }

        protected void OnDisable()
        {
            active.Remove(this);
            CurrentTarget = null;
            ResetAttackState();
        }

        protected void Update()
        {
            if (!CanOperate || (SaveManager.Instance && SaveManager.Instance.IsRestoring))
            {
                CurrentTarget = null;
                return;
            }

            TickAttack(Time.deltaTime);
        }

        protected virtual void OnInitialized()
        {
        }
        protected virtual void ResetAttackState()
        {
        }
        protected virtual void TickAttack(float deltaTime)
        {
        }

        public void Initialize(DefenseBase station) => defendedBase = station;
        public void SetLevel(int value)
        {
            level = Mathf.Clamp(value, 1, maximumLevel);
            LevelChanged?.Invoke(this);
        }
        public void SetGrade(int value) => grade = Mathf.Clamp(value, 1, 10);
        public int PreviewDamage(int itemGrade, int itemLevel) => Mathf.Max(1,
            Mathf.RoundToInt(baseDamage * itemLevel * GradeMultiplier(itemGrade) * (1 + ResearchBonus(ResearchEffectKind.BaseDamage))
                * (RunUpgradeManager.Instance ? RunUpgradeManager.Instance.DamageMultiplier : 1f)));

        public void ResetForStage()
        {
            SetLevel(1);
            Equipment.Clear();
            CurrentTarget = null;
            ShotsFired = 0;
            ResetAttackState();
        }

        public bool TryUpgrade(CurrencyManager wallet)
        {
            if (!wallet || !CanOperate || level >= maximumLevel)
                return false;
            if (!wallet.TrySpend(CurrencyType.Iron, UpgradeCost))
                return false;

            SetLevel(level + 1);
            return true;
        }

        public Monster FindNearest()
        {
            Monster nearest = null;
            float best = EffectiveRange * EffectiveRange;
            foreach (var monster in Monster.Active)
            {
                if (!monster || !monster.isActiveAndEnabled || monster.IsDead)
                    continue;

                float distance = ((Vector2)monster.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distance > best)
                    continue;

                best = distance;
                nearest = monster;
            }
            return nearest;
        }

        private float ResearchBonus(ResearchEffectKind effect) => isBaseTurret && PermanentUpgradeManager.Instance
            ? PermanentUpgradeManager.Instance.Effect(effect) : 0f;

        private int DamageAtLevel(int targetLevel) => PreviewDamage(grade, targetLevel);

        protected void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, EffectiveRange);
        }
    }
}
