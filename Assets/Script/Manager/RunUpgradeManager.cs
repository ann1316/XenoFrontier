using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEngine;

[DefaultExecutionOrder(-45), DisallowMultipleComponent]
public sealed class RunUpgradeManager : UpgradeManager
{
    public static RunUpgradeManager Instance
    {
        get; private set;
    }
    public override CurrencyType Currency => CurrencyType.Iron;
    public override string CurrencyLabel => "MINERALS";
    public override bool IsPermanent => false;
    public float DamageMultiplier => 1f + Effect(ResearchEffectKind.AllTurretDamage);
    public float FireRateMultiplier => 1f + Effect(ResearchEffectKind.AllTurretFireRate);
    public float MiningSpeedMultiplier => 1f + Effect(ResearchEffectKind.MiningSpeed);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    protected override void InitializeManager() => Instance = this;
    protected override void ReleaseManager()
    {
        if (Instance == this)
            Instance = null;
    }
}
