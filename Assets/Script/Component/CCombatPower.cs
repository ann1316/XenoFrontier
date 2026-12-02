using System;
using SpartaPlanet.Combat;
using UnityEngine;

/// <summary>Reads final turret stats once. Grades and run upgrades are already included.</summary>
[DisallowMultipleComponent]
public sealed class CCombatPower : MonoBehaviour
{
    public double AttackPower(OfflineProgressSettings settings)
    {
        var turret = GetComponent<BaseTurret>();
        if (!turret || !turret.isActiveAndEnabled || !turret.CanOperate || !settings)
            return 0;

        double hits = 1;
        if (turret.Kind == TurretKind.Slow)
            hits = 0;
        else if (turret.Kind == TurretKind.Explosive)
            hits = Math.Min(settings.maximumBlastTargets, 1 + Math.Pow(turret.EffectiveBlastRadius / Math.Max(.1, settings.referenceBlastRadius), 2));
        else if (turret is ChainTurret chain)
        {
            hits = 0;
            double damageRatio = 1;
            int count = Math.Min(chain.ChainTargets, Math.Max(1, settings.maximumChainTargets));
            for (int i = 0; i < count; i++)
            {
                hits += damageRatio;
                damageRatio *= chain.ChainMultiplier;
            }
        }

        double extra = PermanentUpgradeManager.Instance ? PermanentUpgradeManager.Instance.AdditionalProjectileRatio : 0;
        double rangeFactor = Math.Clamp(turret.EffectiveRange / Math.Max(.1, settings.referenceRange), .5, 1.5);
        double damage = turret.Damage * hits;
        if (extra > 0)
            damage += Math.Max(1, Mathf.RoundToInt((float)(turret.Damage * extra)));
        return Math.Min(1e12, damage / turret.EffectiveInterval * rangeFactor);
    }

    public double SlowSupport(OfflineProgressSettings settings)
    {
        var turret = GetComponent<BaseTurret>();
        var aura = GetComponent<CSlowAura>();
        if (!turret || !turret.isActiveAndEnabled || !turret.CanOperate || turret.Kind != TurretKind.Slow || !aura)
            return 0;
        return aura.Reduction * Math.Clamp(aura.Radius / Math.Max(.1, settings.referenceRange), 0, 1);
    }
}
