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
    [SerializeField] private CurrencyType currency = CurrencyType.ResearchData;
    [SerializeField, Min(1)] private int amount = 1;
    [SerializeField] private ExtraReward[] additionalRewards = System.Array.Empty<ExtraReward>();
    public CurrencyType Currency => currency;
    public int Amount => amount;
    public bool Grant()
    {
        var recipient = wallet ? wallet : CurrencyManager.Instance;
        if (!recipient) return false;
        bool granted = recipient.TryAdd(currency, amount);
        foreach (var extra in additionalRewards)
            granted |= recipient.TryAdd(extra.currency, extra.amount);
        return granted;
    }
}
