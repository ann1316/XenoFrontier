using System;
using System.Collections.Generic;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEngine;

[DefaultExecutionOrder(-50), DisallowMultipleComponent]
public sealed class PermanentUpgradeManager : UpgradeManager
{
    public static PermanentUpgradeManager Instance
    {
        get; private set;
    }
    [SerializeField] private string saveKey = "SpartaPlanet.Research.v1";
    private bool explosiveEnabled;

    public override CurrencyType Currency => CurrencyType.MutationPoints;
    public override string CurrencyLabel => "MUTATION POINTS";
    public override bool IsPermanent => true;
    public bool BaseExplosiveEnabled => explosiveEnabled && Effect(ResearchEffectKind.BaseExplosive) > 0;
    public float AdditionalProjectileRatio => Effect(ResearchEffectKind.AdditionalProjectileDamage);
    public float ResearchSpecimenMultiplier => 1f + Effect(ResearchEffectKind.ResearchSpecimenReward);

    private string SaveKey
    {
        get
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("SpartaPlanet.Research.Test", false))
                return saveKey + ".Verification";
#endif
            return saveKey;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    protected override void InitializeManager() => Instance = this;
    protected override void ReleaseManager()
    {
        if (Instance == this)
            Instance = null;
    }

    public void ToggleBaseAttack()
    {
        if (!CanAct || Effect(ResearchEffectKind.BaseExplosive) <= 0)
            return;
        explosiveEnabled = !explosiveEnabled;
        SaveProgress(true);
        NotifyChanged();
    }

    public override string ExportProgress()
    {
        return JsonUtility.ToJson(new SaveData
        {
            points = Wallet ? Wallet.GetBalance(Currency) : 0,
            earned = Wallet ? Wallet.GetTotalEarned(Currency) : 0,
            explosive = explosiveEnabled,
            entries = CaptureEntries()
        });
    }

    public override bool ImportProgress(string json)
    {
        try
        {
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || (data.version != 1 && data.version != 2) || data.entries == null)
                return false;

            var identities = new HashSet<string>();
            foreach (var entry in data.entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.level < 0 || !identities.Add(entry.id))
                    return false;
            }

            // The entire old research catalog is replaced. Refund its original cost once.
            if (data.version == 1)
                RefundRetiredResearch(data);
            if (!RestoreEntries(data.entries))
                return false;

            explosiveEnabled = false;
            if (Wallet)
                Wallet.RestoreMutationPoints(data.points, data.earned);
            NotifyChanged();
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void RefundRetiredResearch(SaveData data)
    {
        long refund = 0;
        for (int i = data.entries.Count - 1; i >= 0; i--)
        {
            var entry = data.entries[i];
            if (entry == null)
                continue;
            int initialCost;
            int costPerLevel;
            switch (entry.id)
            {
                case "mining_speed":
                case "base_damage":
                case "base_fire_rate":
                case "base_range":
                    initialCost = 10;
                    costPerLevel = 5;
                    break;
                case "slow_turret":
                    initialCost = 50;
                    costPerLevel = 0;
                    break;
                case "base_explosive":
                    initialCost = 100;
                    costPerLevel = 0;
                    break;
                default:
                    continue;
            }
            long level = Mathf.Clamp(entry.level, 0, 1000000);
            refund = Math.Min(int.MaxValue, refund + level * initialCost + level * (level - 1) / 2 * costPerLevel);
            data.entries.RemoveAt(i);
        }
        data.points = (int)Math.Min(int.MaxValue, Math.Max(0L, data.points) + refund);
        data.earned = Math.Max(data.earned, data.points);
    }

    public override void SaveProgress(bool flush)
    {
        if (Instance != this || !Wallet)
            return;
        if (SaveManager.Instance)
        {
            base.SaveProgress(flush);
            return;
        }
        PlayerPrefs.SetString(SaveKey, ExportProgress());
        if (flush)
            PlayerPrefs.Save();
    }

    public override void ResetAll()
    {
        explosiveEnabled = false;
        base.ResetAll();
    }

    public void DeleteLegacySave() => PlayerPrefs.DeleteKey(SaveKey);
    public override void LoadProgress()
    {
        if (PlayerPrefs.HasKey(SaveKey) && !ImportProgress(PlayerPrefs.GetString(SaveKey)))
            Debug.LogWarning("Mutation save could not be loaded; original data was preserved.", this);
    }

    [Serializable]
    private sealed class SaveData
    {
        public int version = 2;
        public int points;
        public long earned;
        public bool explosive;
        public List<Entry> entries = new List<Entry>();
    }
}
