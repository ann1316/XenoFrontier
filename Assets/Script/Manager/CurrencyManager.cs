using System;
using UnityEngine;

namespace SpartaPlanet.Economy
{
    // Keep existing numeric IDs for old scenes/saves. Only Iron is mined in the current economy.
    public enum CurrencyType
    {
        Iron = 0, Copper = 1, Crystal = 2, AncientAlloy = 3, MutationPoints = 4, ResearchSpecimens = 5
    }

    [Serializable]
    public sealed class CurrencyAccount
    {
        public CurrencyType type;
        public string displayName;
        public Color color = Color.white;
        [Min(0)] public int startingAmount;
        [SerializeField] private int balance;
        [SerializeField] private long totalEarned;
        [SerializeField] private double remainder;
        public double Remainder => remainder;
        public int Balance => balance;
        public long TotalEarned => totalEarned;
        internal void Initialize()
        {
            balance = Mathf.Max(0, startingAmount);
            totalEarned = 0;
            remainder = 0;
        }
        internal void SetRemainder(double value) => remainder = Math.Max(0, Math.Min(.999999999, value));
        internal void Earn(int amount)
        {
            balance += amount;
            totalEarned += amount;
        }
        internal void Spend(int amount) => balance -= amount;
        internal void Restore(int amount, long earned)
        {
            balance = Math.Max(0, amount);
            totalEarned = Math.Max(balance, earned);
        }
        public CurrencyAccount(CurrencyType type, string name, Color color)
        {
            this.type = type;
            displayName = name;
            this.color = color;
        }
    }

    // One wallet per game scene; SaveManager owns persistent snapshots.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class CurrencyManager : MonoBehaviour
    {
        public static CurrencyManager Instance
        {
            get; private set;
        }
        [SerializeField]
        private CurrencyAccount[] accounts = {
            new CurrencyAccount(CurrencyType.Iron, "Minerals", new Color(.65f,.8f,.9f)),
            new CurrencyAccount(CurrencyType.ResearchSpecimens, "연구표본", new Color(1f,.72f,.3f)),
            new CurrencyAccount(CurrencyType.MutationPoints, "Mutation Points", new Color(.5f,1f,.65f))
        };
        public event Action<CurrencyType> Changed;
        public int AccountCount => accounts.Length;
        public CurrencyAccount GetAccount(int index) => accounts[index];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;
        private void Awake()
        {
            if (Instance && Instance != this)
            {
                Debug.LogError("Only one CurrencyManager is allowed.", this);
                enabled = false;
                return;
            }
            Instance = this;
            foreach (var account in accounts)
                account.Initialize();
        }
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
        public void ResetForStage()
        {
            foreach (var account in accounts)
            {
                if (account.type == CurrencyType.MutationPoints)
                    continue;
                account.Initialize();
                Changed?.Invoke(account.type);
            }
        }
        public void RestoreMutationPoints(int balance, long earned)
        {
            Find(CurrencyType.MutationPoints)?.Restore(balance, earned);
            Changed?.Invoke(CurrencyType.MutationPoints);
        }
        public void RestoreAccount(CurrencyType type, int balance, long earned)
        {
            Find(type)?.Restore(balance, earned);
            Changed?.Invoke(type);
        }
        public void RestoreRemainder(CurrencyType type, double remainder) => Find(type)?.SetRemainder(remainder);
        public bool TryAddScaled(CurrencyType type, int baseAmount, double multiplier, out int granted)
        {
            granted = 0;
            var account = Find(type);
            if (account == null || baseAmount <= 0 || multiplier <= 0 || double.IsNaN(multiplier) || double.IsInfinity(multiplier))
                return false;
            double total = baseAmount * multiplier + account.Remainder;
            long whole = (long)Math.Floor(Math.Min(int.MaxValue, total) + .000000001);
            if (whole > int.MaxValue - account.Balance || account.TotalEarned > long.MaxValue - whole)
                return false;
            granted = (int)whole;
            account.SetRemainder(total - whole);
            account.Earn(granted);
            Changed?.Invoke(type);
            return true;
        }
        public void ResetAll()
        {
            foreach (var account in accounts)
            {
                account.Initialize();
                Changed?.Invoke(account.type);
            }
        }
        private CurrencyAccount Find(CurrencyType type) => Array.Find(accounts, x => x.type == type);
        public int GetBalance(CurrencyType type) => Find(type)?.Balance ?? 0;
        public long GetTotalEarned(CurrencyType type) => Find(type)?.TotalEarned ?? 0;
        public bool TryAdd(CurrencyType type, int amount)
        {
            var account = Find(type);
            if (account == null || amount <= 0 || amount > int.MaxValue - account.Balance || account.TotalEarned > long.MaxValue - amount)
                return false;
            account.Earn(amount);
            Changed?.Invoke(type);
            return true;
        }
        public bool CanAfford(CurrencyType type, int amount)
            => amount > 0 && Find(type) != null && GetBalance(type) >= amount;
        public bool TrySpend(CurrencyType type, int amount)
        {
            if (!CanAfford(type, amount))
                return false;
            Find(type).Spend(amount);
            // Spending never reduces lifetime acquisition progress.
            Changed?.Invoke(type);
            return true;
        }
    }
}
