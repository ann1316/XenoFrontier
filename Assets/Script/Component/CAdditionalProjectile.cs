using SpartaPlanet.Combat;
using UnityEngine;

/// <summary>Shared mutation projectile for both attacking turrets and passive slow turrets.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(CClone))]
public sealed class CAdditionalProjectile : MonoBehaviour
{
    [SerializeField] private SingleTargetBullet projectilePrefab;
    [SerializeField, Min(.1f)] private float speed = 10f;
    private BaseTurret turret;
    private CClone cloning;
    private float passiveCooldown;
    public int ShotsFired
    {
        get; private set;
    }
    public int LastDamage
    {
        get; private set;
    }
    public float PassiveCooldown => passiveCooldown;

    private void Awake()
    {
        turret = GetComponent<BaseTurret>();
        cloning = GetComponent<CClone>();
    }

    private void OnEnable()
    {
        passiveCooldown = 0;
        ShotsFired = 0;
    }

    public void RestoreCooldown(float seconds) => passiveCooldown = Mathf.Max(0, seconds);

    public bool Fire(Monster target, Vector3 origin)
    {
        var mutation = PermanentUpgradeManager.Instance;
        if (!turret || !turret.CanOperate || !projectilePrefab || !target || target.IsDead || !mutation || mutation.AdditionalProjectileRatio <= 0)
            return false;

        LastDamage = Mathf.Max(1, Mathf.RoundToInt(turret.Damage * mutation.AdditionalProjectileRatio));
        var projectile = cloning.Create(projectilePrefab, origin + Vector3.right * .18f, Quaternion.identity);
        projectile.Launch(target, LastDamage, speed, turret.GetDefendedBase());
        projectile.Configure(TurretKind.Basic, 0, 0, 1, 1, 0);
        var visual = projectile.GetComponentInChildren<SpriteRenderer>();
        if (visual)
            visual.color = new Color(.3f, 1f, .5f);
        ShotsFired++;
        return true;
    }

    public void TickPassive(float deltaTime)
    {
        passiveCooldown = Mathf.Max(0, passiveCooldown - deltaTime);
        if (passiveCooldown > 0 || !turret)
            return;
        if (Fire(turret.FindNearest(), transform.position))
            passiveCooldown = turret.EffectiveInterval;
    }
}
