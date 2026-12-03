using SpartaPlanet.Economy;
using UnityEngine;

/// <summary>Shared currency payment for monster deaths and periodic mining.</summary>
[DisallowMultipleComponent]
public sealed class CReward : MonoBehaviour
{
    [System.Serializable]
    public struct ExtraReward
    {
        public CurrencyType currency;
        [Min(1)] public int amount;
    }
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private CurrencyType currency = CurrencyType.Iron;
    [SerializeField, Min(1)] private int amount = 1;
    [SerializeField] private ExtraReward[] additionalRewards = System.Array.Empty<ExtraReward>();
    public CurrencyType Currency => currency;
    public int Amount => amount;
    public int LastGrantedAmount
    {
        get; private set;
    }
    public bool Grant(float multiplier = 1f)
    {
        LastGrantedAmount = 0;
        var recipient = wallet ? wallet : CurrencyManager.Instance;
        if (!recipient)
            return false;
        if (currency == CurrencyType.ResearchSpecimens && PermanentUpgradeManager.Instance)
            multiplier *= PermanentUpgradeManager.Instance.ResearchSpecimenMultiplier;
        bool granted = recipient.TryAddScaled(currency, amount, multiplier, out int paid);
        LastGrantedAmount = paid;
        foreach (var extra in additionalRewards)
            granted |= recipient.TryAdd(extra.currency, extra.amount);
        return granted;
    }
}
