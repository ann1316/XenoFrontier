using System;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class OfflineProgressManager : MonoBehaviour
{
    [SerializeField] private OfflineProgressSettings settings;
    [SerializeField] private StageManager stages;
    [SerializeField] private DefenseBase station;
    [SerializeField] private BaseTurret starterTurret;
    [SerializeField] private TurretInventoryManager inventory;
    [SerializeField] private ResourceCollector collector;

    public event Action Settled;
    public OfflineProgressSettings Settings => settings;
    public OfflineProgressResult LastResult
    {
        get; private set;
    }
    public double CurrentRequiredPower => settings.RequiredPower(stages.StageLevel);

    public double CombatPower
    {
        get
        {
            double attack = Power(starterTurret, false);
            double support = Power(starterTurret, true);
            foreach (var item in inventory.Items)
            {
                if (!item.IsDeployed || item.Deployed == starterTurret)
                    continue;
                attack += Power(item.Deployed, false);
                support += Power(item.Deployed, true);
            }
            return attack * (1 + Math.Min(settings.maximumSlowSupport, support));
        }
    }

    private double Power(BaseTurret turret, bool support)
    {
        var component = turret ? turret.GetComponent<CCombatPower>() : null;
        if (!component)
            return 0;
        return support ? component.SlowSupport(settings) : component.AttackPower(settings);
    }

    public OfflineSnapshot Capture()
    {
        if (!settings || !stages || !station || !inventory || !collector)
            return null;
        var reward = collector.GetComponent<CReward>();
        var points = collector.GetComponent<CStagePointReward>();
        var snapshot = new OfflineSnapshot
        {
            combatPower = CombatPower,
            mineralsPerSecond = collector.isActiveAndEnabled ? reward.Amount / (double)collector.Interval : 0,
            pointsPerMineral = points ? points.PointsPerUnit : 0,
            maximumKillsPerSecond = stages.Map.Beacons.Count * 10,
            stages = stages.CaptureGrowthRules()
        };
        double weights = 0;
        foreach (var beacon in stages.Map.Beacons)
        {
            // Recover the stage-1 budget from the actual beacon intervals (including their lower bound).
            double rate = 1d / beacon.SpawnInterval;
            var prefabs = beacon.MonsterPrefabs;
            if (prefabs.Count == 0)
                continue;
            snapshot.killsPerSecond += rate / stages.SpawnRateMultiplier;
            foreach (var prefab in prefabs)
            {
                if (!prefab)
                    continue;
                double weight = rate / prefabs.Count;
                AddReward(snapshot, prefab, weight);
                if (prefab is SplitterMonster splitter && splitter.FragmentPrefab)
                    AddReward(snapshot, splitter.FragmentPrefab, weight * 2);
                weights += weight;
            }
        }
        if (weights > 0)
        {
            snapshot.pointsPerKill /= weights;
            snapshot.researchSpecimensPerKill /= weights;
        }
        if (PermanentUpgradeManager.Instance)
            snapshot.researchSpecimensPerKill *= PermanentUpgradeManager.Instance.ResearchSpecimenMultiplier;
        return snapshot;
    }

    private static void AddReward(OfflineSnapshot snapshot, Monster prefab, double weight)
    {
        var reward = prefab.GetComponent<CReward>();
        var points = prefab.GetComponent<CStagePointReward>();
        if (reward && reward.Currency == CurrencyType.ResearchSpecimens)
            snapshot.researchSpecimensPerKill += reward.Amount * weight;
        if (points)
            snapshot.pointsPerKill += points.PointsPerUnit * weight;
    }

    public OfflineProgressResult Calculate(SaveManager.Progress data, DateTime now)
        => OfflineProgressCalculator.Calculate(data, now, settings);

    public void Publish(OfflineProgressResult result)
    {
        LastResult = result;
        Settled?.Invoke();
    }

    public void ClearResult() => LastResult = null;
}
