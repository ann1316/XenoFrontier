using System;
using UnityEngine;

namespace SpartaPlanet.Economy
{
    public enum CurrencyType { Iron, Copper, Crystal, AncientAlloy, ResearchData }

    [Serializable]
    public sealed class CurrencyAccount
    {
        public CurrencyType type;
        public string displayName;
        public Color color = Color.white;
        [Min(0)] public int startingAmount;
        [SerializeField] private int balance;
        [SerializeField] private long totalEarned;
        public int Balance => balance;
        public long TotalEarned => totalEarned;
        internal void Initialize() { balance = Mathf.Max(0, startingAmount); totalEarned = 0; }
        internal void Earn(int amount) { balance += amount; totalEarned += amount; }
        internal void Spend(int amount) => balance -= amount;
        internal void Restore(int amount,long earned){balance=Math.Max(0,amount);totalEarned=Math.Max(balance,earned);}
        public CurrencyAccount(CurrencyType type, string name, Color color)
        { this.type = type; displayName = name; this.color = color; }
    }

    // One wallet per game scene. Saving and planet travel can be connected later.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class CurrencyManager : MonoBehaviour
    {
        public static CurrencyManager Instance { get; private set; }
        [SerializeField] private CurrencyAccount[] accounts = {
            new CurrencyAccount(CurrencyType.Iron, "Iron", new Color(.65f,.8f,.9f)),
            new CurrencyAccount(CurrencyType.Copper, "Copper", new Color(1f,.65f,.35f)),
            new CurrencyAccount(CurrencyType.Crystal, "Crystal", new Color(.3f,.9f,1f)),
            new CurrencyAccount(CurrencyType.AncientAlloy, "Ancient Alloy", new Color(.8f,.55f,1f)),
            new CurrencyAccount(CurrencyType.ResearchData, "Research Data", new Color(.5f,1f,.65f))
        };
        public event Action<CurrencyType> Changed;
        public int AccountCount => accounts.Length;
        public CurrencyAccount GetAccount(int index) => accounts[index];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;
        private void Awake()
        {
            if (Instance && Instance != this) { Debug.LogError("Only one CurrencyManager is allowed.", this); enabled = false; return; }
            Instance = this;
            foreach (var account in accounts) account.Initialize();
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        public void ResetForStage(){foreach(var account in accounts){if(account.type==CurrencyType.ResearchData)continue;account.Initialize();Changed?.Invoke(account.type);}}
        public void RestoreResearch(int balance,long earned){Find(CurrencyType.ResearchData)?.Restore(balance,earned);Changed?.Invoke(CurrencyType.ResearchData);}
        private CurrencyAccount Find(CurrencyType type) => Array.Find(accounts, x => x.type == type);
        public int GetBalance(CurrencyType type) => Find(type)?.Balance ?? 0;
        public long GetTotalEarned(CurrencyType type) => Find(type)?.TotalEarned ?? 0;
        public bool TryAdd(CurrencyType type, int amount)
        {
            var account = Find(type);
            if (account == null || amount <= 0 || amount > int.MaxValue - account.Balance || account.TotalEarned > long.MaxValue - amount) return false;
            account.Earn(amount);
            Changed?.Invoke(type);
            return true;
        }
        public bool CanAfford(CurrencyType type, int amount)
            => amount > 0 && Find(type) != null && GetBalance(type) >= amount;
        public bool TrySpend(CurrencyType type, int amount)
        {
            if (!CanAfford(type, amount)) return false;
            Find(type).Spend(amount);
            // Spending never reduces lifetime acquisition progress.
            Changed?.Invoke(type);
            return true;
        }
    }
}
