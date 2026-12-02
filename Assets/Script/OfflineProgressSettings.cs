using System;
using UnityEngine;

[CreateAssetMenu(menuName = "SpartaPlanet/Offline Progress", fileName = "OfflineProgress")]
public sealed class OfflineProgressSettings : ScriptableObject
{
    [Header("Time")]
    [Min(1)] public float maximumHours = 8;
    [Min(0)] public float resultPopupSeconds = 60;
    [Header("Stage combat requirement")]
    [Min(.01f)] public float initialRequiredPower = 20;
    [Min(1.001f)] public float requirementGrowth = 1.18f;
    [Header("Power estimate")]
    [Min(.1f)] public float referenceRange = 6;
    [Min(.1f)] public float referenceBlastRadius = 1.5f;
    [Min(1)] public float maximumBlastTargets = 4;
    [Min(1)] public int maximumChainTargets = 5;
    [Range(0, 2)] public float maximumSlowSupport = .5f;

    public double RequiredPower(int level)
        => Math.Max(.01, initialRequiredPower) * Math.Pow(Math.Max(1.001, requirementGrowth), Math.Max(0, level - 1));

    public static double Efficiency(double ratio)
    {
        if (double.IsNaN(ratio) || ratio < .5)
            return 0;
        if (ratio < 1)
            return .25 + (ratio - .5) * 1.5;
        return Math.Min(2, ratio);
    }
}
