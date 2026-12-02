using System;

/// <summary>Shared stage formulas used by live play and offline snapshots.</summary>
[Serializable]
public sealed class StageGrowthRules
{
    public int firstLevelPoints = 100;
    public int additionalPointsPerLevel = 50;
    public int maximumLevel = 1000;
    public float miningGrowth = .15f;
    public float spawnRateGrowth = .08f;

    public static long RequiredPoints(int first, int additional, int level)
        => (long)Math.Max(1, first) + (long)Math.Max(0, additional) * Math.Max(0, level - 1);

    public static double Multiplier(float growth, int level)
        => 1d + Math.Max(0, growth) * Math.Max(0, level - 1);

    public long RequiredPoints(int level) => RequiredPoints(firstLevelPoints, additionalPointsPerLevel, level);
    public double MiningMultiplier(int level) => Multiplier(miningGrowth, level);
    public double SpawnMultiplier(int level) => Multiplier(spawnRateGrowth, level);
}
