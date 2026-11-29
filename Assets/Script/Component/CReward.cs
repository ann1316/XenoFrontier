using SpartaPlanet.Economy;
using UnityEngine;

/// <summary>Shared currency payment for monster deaths and periodic mining.</summary>
[DisallowMultipleComponent]
public sealed class CReward : MonoBehaviour
{
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private CurrencyType currency = CurrencyType.ResearchData;
    [SerializeField, Min(1)] private int amount = 1;
    public CurrencyType Currency => currency;
    public int Amount => amount;
    public bool Grant()
    {
        var recipient = wallet ? wallet : CurrencyManager.Instance;
        return recipient && recipient.TryAdd(currency, amount);
    }
}
