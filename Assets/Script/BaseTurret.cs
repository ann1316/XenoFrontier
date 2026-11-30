using UnityEngine;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;

namespace SpartaPlanet.Combat
{
    public enum TurretKind { Basic, Explosive, Chain, Slow }
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CClone))]
    [RequireComponent(typeof(CWeaponSlot))]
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
        [SerializeField] private TurretKind kind;
        [SerializeField] private bool isBaseTurret;
        public bool IsBaseTurret=>isBaseTurret;
        public bool CanOperate=>defendedBase && !defendedBase.IsDestroyed;
        private float ResearchBonus(ResearchEffectKind effect)=>isBaseTurret && PermanentUpgradeManager.Instance?PermanentUpgradeManager.Instance.Effect(effect):0;
        public float EffectiveRange=>range+ResearchBonus(ResearchEffectKind.BaseRange);
        [SerializeField,Min(.1f)] private float blastRadius=1.5f;
        [SerializeField,Min(.1f)] private float chainRange=3f;
        [SerializeField,Min(1)] private int chainTargets=3;
        [SerializeField,Min(1)] private float chainMultiplier=1.2f;
        [SerializeField, Min(1)] private int upgradeBaseCost=20;
        [SerializeField, Min(1)] private int maximumLevel=20;
        public int MaximumLevel => maximumLevel;
        public int UpgradeCost => (int)System.Math.Min(int.MaxValue,(long)upgradeBaseCost*level);
        public int NextDamage => Mathf.Max(1,Mathf.RoundToInt(baseDamage * Mathf.Min(level+1,maximumLevel)*(1+ResearchBonus(ResearchEffectKind.BaseDamage))));
        // The turret owns its level; payment is validated before changing combat stats.
        public bool TryUpgrade(CurrencyManager wallet)
        {
            if (!wallet || !defendedBase || defendedBase.IsDestroyed || level>=maximumLevel) return false;
            if (!wallet.TrySpend(CurrencyType.Iron,UpgradeCost)) return false;
            SetLevel(level+1); return true;
        }
        private CWeaponSlot equipment;
        private CClone cloning;
        private float cooldown;
        public Monster CurrentTarget { get; private set; }
        public int Damage => Mathf.Max(1,Mathf.RoundToInt(baseDamage * level*(1+ResearchBonus(ResearchEffectKind.BaseDamage))));
        public int Level => level;
        public int ShotsFired { get; private set; }
        public TurretKind Kind => isBaseTurret && PermanentUpgradeManager.Instance && PermanentUpgradeManager.Instance.BaseExplosiveEnabled?TurretKind.Explosive:kind;
        public CWeaponSlot Equipment => equipment ? equipment : GetComponent<CWeaponSlot>();
        public float EffectiveInterval => Mathf.Max(.02f,fireInterval / (Equipment.FireRateMultiplier+ResearchBonus(ResearchEffectKind.BaseFireRate)));
        public float EffectiveBlastRadius => blastRadius*Equipment.BlastMultiplier;
        public void Initialize(DefenseBase station) => defendedBase=station;
        public void SetLevel(int value) => level = Mathf.Max(1, value);
        public void ResetForStage(){SetLevel(1);Equipment.Clear();cooldown=0;CurrentTarget=null;ShotsFired=0;} private void Awake() { cloning = GetComponent<CClone>(); equipment=GetComponent<CWeaponSlot>(); }
        private void OnEnable() => cooldown = 0;
        private void OnDisable() => CurrentTarget = null;
        private void Update()
        {
            if(kind==TurretKind.Slow)return;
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
            bullet.Configure(Kind,EffectiveBlastRadius,chainRange,chainTargets,chainMultiplier,Equipment.PoisonDamage);
            cooldown = EffectiveInterval;
            ShotsFired++;
        }
        public Monster FindNearest()
        {
            Monster nearest = null;
            float best = EffectiveRange * EffectiveRange;
            foreach (var monster in Monster.Active)
            {
                if (!monster || !monster.isActiveAndEnabled || monster.IsDead) continue;
                float distance = ((Vector2)monster.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distance <= best) { best = distance; nearest = monster; }
            }
            return nearest;
        }
        private void OnDrawGizmosSelected() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, EffectiveRange); }
    }
}
