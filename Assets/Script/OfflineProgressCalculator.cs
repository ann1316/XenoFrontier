using System;
using System.Globalization;
using System.Linq;
using SpartaPlanet.Economy;
using UnityEngine;

[Serializable]
public sealed class OfflineSnapshot
{
    public double combatPower;
    public double mineralsPerSecond;
    public double pointsPerMineral;
    public double killsPerSecond;
    public double maximumKillsPerSecond = 100;
    [UnityEngine.Serialization.FormerlySerializedAs("supplyPerKill")]
    public double researchSpecimensPerKill;
    public double pointsPerKill;
    public StageGrowthRules stages;

    public bool IsValid()
    {
        return stages != null && stages.maximumLevel >= 1 && stages.maximumLevel <= 10000
            && stages.firstLevelPoints > 0 && stages.additionalPointsPerLevel >= 0
            && ValidNumber(stages.miningGrowth) && ValidNumber(stages.spawnRateGrowth)
            && ValidNumber(combatPower) && ValidNumber(mineralsPerSecond) && ValidNumber(pointsPerMineral)
            && ValidNumber(killsPerSecond) && ValidNumber(maximumKillsPerSecond) && ValidNumber(researchSpecimensPerKill) && ValidNumber(pointsPerKill);
    }

    private static bool ValidNumber(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0 && value <= 1e15;
}

public enum OfflineStopReason
{
    TimeUsed, DefenseLimit, BaseDestroyed, LegacySave, InvalidClock, ClockRollback
}

[Serializable]
public sealed class OfflineProgressResult
{
    public double elapsedSeconds, acceptedSeconds, progressedSeconds, combatPower, finalRequiredPower;
    public int startLevel, endLevel;
    public long minerals, researchSpecimens;
    public bool capped;
    public OfflineStopReason reason;
}

/// <summary>Pure numeric settlement on a copy of a save. No scene objects or rewards are spawned.</summary>
public static class OfflineProgressCalculator
{
    public static OfflineProgressResult Calculate(SaveManager.Progress data, DateTime now, OfflineProgressSettings settings)
    {
        var result = new OfflineProgressResult { startLevel = Math.Max(1, data.stageLevel), endLevel = Math.Max(1, data.stageLevel) };
        if (!DateTime.TryParse(data.savedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime saved))
        {
            result.reason = OfflineStopReason.InvalidClock;
            data.savedUtc = now.ToUniversalTime().ToString("O");
            return result;
        }

        double elapsed = (now.ToUniversalTime() - saved.ToUniversalTime()).TotalSeconds;
        // Retain a future timestamp as a high-water mark after a backwards clock change.
        data.savedUtc = (elapsed < 0 ? saved.ToUniversalTime() : now.ToUniversalTime()).ToString("O");
        result.elapsedSeconds = Math.Max(0, elapsed);
        result.acceptedSeconds = Math.Min(result.elapsedSeconds, Math.Max(1, settings.maximumHours) * 3600d);
        result.capped = result.elapsedSeconds > result.acceptedSeconds;
        if (elapsed < 0)
        {
            result.reason = OfflineStopReason.ClockRollback;
            return result;
        }
        if (data.version < 3 || !data.hasOfflineSnapshot || data.offline == null)
        {
            result.reason = OfflineStopReason.LegacySave;
            return result;
        }
        if (!data.offline.IsValid())
            throw new ArgumentException("Offline snapshot is invalid.");

        var profile = data.offline;
        result.combatPower = profile.combatPower;
        if (data.baseHealth <= 0)
        {
            result.reason = OfflineStopReason.BaseDestroyed;
            return result;
        }

        var mineral = data.accounts.First(a => a.type == CurrencyType.Iron);
        var specimens = data.accounts.First(a => a.type == CurrencyType.ResearchSpecimens);
        double remaining = result.acceptedSeconds;
        int level = Math.Clamp(data.stageLevel, 1, profile.stages.maximumLevel);
        double points = data.stagePoints + data.offlinePointRemainder;
        int segments = 0;
        while (remaining > 1e-7 && segments++ <= profile.stages.maximumLevel + 1)
        {
            double required = settings.RequiredPower(level);
            double efficiency = OfflineProgressSettings.Efficiency(profile.combatPower / required);
            if (efficiency <= 0)
            {
                result.reason = OfflineStopReason.DefenseLimit;
                break;
            }

            double mineralRate = profile.mineralsPerSecond * profile.stages.MiningMultiplier(level);
            double killRate = Math.Min(profile.maximumKillsPerSecond, profile.killsPerSecond * profile.stages.SpawnMultiplier(level)) * efficiency;
            double pointRate = mineralRate * profile.pointsPerMineral + killRate * profile.pointsPerKill;
            long threshold = profile.stages.RequiredPoints(level);
            bool canLevel = level < profile.stages.maximumLevel;
            double untilLevel = canLevel && pointRate > 0 ? Math.Max(0, threshold - points) / pointRate : double.PositiveInfinity;
            double duration = Math.Min(remaining, untilLevel);

            result.minerals += Credit(mineral, mineralRate * duration);
            result.researchSpecimens += Credit(specimens, killRate * profile.researchSpecimensPerKill * duration);
            points += pointRate * duration;
            remaining -= duration;
            result.progressedSeconds += duration;

            if (canLevel && untilLevel <= duration + 1e-8)
            {
                points = Math.Max(0, points - threshold);
                level++;
            }
            else
                break;
        }

        if (level >= profile.stages.maximumLevel)
            points = 0;
        data.stageLevel = result.endLevel = level;
        data.stagePoints = (long)Math.Floor(points + 1e-8);
        data.offlinePointRemainder = Math.Max(0, points - data.stagePoints);
        result.finalRequiredPower = settings.RequiredPower(level);
        return result;
    }

    private static int Credit(SaveManager.Account account, double amount)
    {
        double total = Math.Max(0, amount) + account.remainder;
        long available = Math.Min(int.MaxValue - account.balance, long.MaxValue - account.earned);
        int paid = (int)Math.Min(available, Math.Floor(Math.Min(int.MaxValue, total) + 1e-8));
        account.balance += paid;
        account.earned += paid;
        account.remainder = total >= available ? 0 : Math.Max(0, total - paid);
        return paid;
    }
}
