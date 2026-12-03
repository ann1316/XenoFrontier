using System;
using System.Collections.Generic;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEngine;

/// <summary>Shared upgrade catalog, purchase validation and effect calculation.</summary>
public abstract class UpgradeManager : MonoBehaviour
{
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private ResearchDefinition[] catalog = Array.Empty<ResearchDefinition>();
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private readonly List<ResearchDefinition> valid = new List<ResearchDefinition>();
    private readonly Dictionary<ResearchEffectKind, float> totals = new Dictionary<ResearchEffectKind, float>();
    private bool buying;

    public event Action Changed;
    public abstract CurrencyType Currency
    {
        get;
    }
    public abstract string CurrencyLabel
    {
        get;
    }
    public abstract bool IsPermanent
    {
        get;
    }
    public IReadOnlyList<ResearchDefinition> Catalog => valid;
    public int RepeatLevels
    {
        get; private set;
    }
    public string LastMessage { get; protected set; } = "Select an upgrade.";
    protected CurrencyManager Wallet => wallet;
    protected bool CanAct => !construction || construction.CanAct;

    protected void Awake()
    {
        InitializeManager();
        if (!wallet)
            wallet = CurrencyManager.Instance;
        RebuildCatalog();
        if (!SaveManager.Instance)
            LoadProgress();
    }

    protected void OnEnable()
    {
        if (wallet)
            wallet.Changed += OnWalletChanged;
    }

    protected void OnDisable()
    {
        if (wallet)
            wallet.Changed -= OnWalletChanged;
    }

    protected void OnDestroy() => ReleaseManager();
    protected void OnApplicationQuit() => SaveProgress(true);
    protected void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveProgress(true);
    }

    protected abstract void InitializeManager();
    protected abstract void ReleaseManager();
    public virtual void LoadProgress()
    {
    }
    public virtual void SaveProgress(bool flush)
    {
        if (SaveManager.Instance)
            SaveManager.Instance.RequestSave();
    }

    private void OnWalletChanged(CurrencyType type)
    {
        if (type != Currency || buying)
            return;
        SaveProgress(false);
        NotifyChanged();
    }

    public bool IsInCatalog(ResearchDefinition definition) => definition && valid.Contains(definition);
    public int Level(ResearchDefinition definition)
    {
        if (!definition || string.IsNullOrEmpty(definition.id) || !levels.TryGetValue(definition.id, out int level))
            return 0;
        return definition.maxLevel > 0 ? Mathf.Min(level, definition.maxLevel) : level;
    }

    public float Effect(ResearchEffectKind kind) => totals.TryGetValue(kind, out float value) ? value : 0f;

    public void RebuildCatalog()
    {
        valid.Clear();
        var identities = new HashSet<string>();
        foreach (var definition in catalog)
        {
            if (!definition)
                continue;
            if (string.IsNullOrWhiteSpace(definition.id) || !identities.Add(definition.id))
            {
                Debug.LogError("Upgrade requires a unique ID: " + definition.name, this);
                continue;
            }
            valid.Add(definition);
        }
        RecalculateEffects();
        NotifyChanged();
    }

    private void RecalculateEffects()
    {
        totals.Clear();
        long repeat = 0;
        foreach (var definition in valid)
        {
            int level = Level(definition);
            if (!definition.IsUnique)
                repeat += level;
            foreach (var effect in definition.effects ?? Array.Empty<ResearchEffect>())
                totals[effect.kind] = Mathf.Min(1000000f, Effect(effect.kind) + Mathf.Max(0, effect.amountPerLevel) * level);
        }
        RepeatLevels = (int)Math.Min(int.MaxValue, repeat);
    }

    public bool CanPurchase(ResearchDefinition definition, out string reason)
    {
        reason = "";
        if (buying || !wallet || !CanAct)
            reason = "Upgrades unavailable.";
        else if (!IsInCatalog(definition))
            reason = "Upgrade not in catalog.";
        else if (Level(definition) == int.MaxValue || (definition.maxLevel > 0 && Level(definition) >= definition.maxLevel))
            reason = "Completed";
        else if (RepeatLevels < definition.requiredRepeatLevels)
            reason = "Requires " + definition.requiredRepeatLevels + " repeat levels.";
        else if (!wallet.CanAfford(Currency, definition.Cost(Level(definition))))
            reason = "Not enough " + CurrencyLabel + ".";
        return reason.Length == 0;
    }

    public bool TryPurchase(ResearchDefinition definition)
    {
        if (!CanPurchase(definition, out string reason))
        {
            LastMessage = reason;
            NotifyChanged();
            return false;
        }
        buying = true;
        try
        {
            int level = Level(definition);
            if (!wallet.TrySpend(Currency, definition.Cost(level)))
                return false;
            levels[definition.id] = level + 1;
            RecalculateEffects();
            LastMessage = definition.displayName + " / Lv." + (level + 1);
            SaveProgress(true);
        }
        finally
        {
            buying = false;
        }
        NotifyChanged();
        return true;
    }

    public virtual void ResetAll()
    {
        levels.Clear();
        RecalculateEffects();
        LastMessage = IsPermanent ? "Mutation upgrades survive planet travel." : "Run upgrades reset on planet travel.";
        NotifyChanged();
    }

    protected void NotifyChanged() => Changed?.Invoke();
    protected List<Entry> CaptureEntries()
    {
        var result = new List<Entry>();
        foreach (var pair in levels)
            result.Add(new Entry { id = pair.Key, level = pair.Value });
        return result;
    }

    protected bool RestoreEntries(List<Entry> entries)
    {
        if (entries == null)
            return false;
        var restored = new Dictionary<string, int>();
        foreach (var entry in entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.level < 0 || restored.ContainsKey(entry.id))
                return false;
            restored.Add(entry.id, entry.level);
        }
        levels.Clear();
        foreach (var pair in restored)
            levels.Add(pair.Key, pair.Value);
        RecalculateEffects();
        NotifyChanged();
        return true;
    }

    public virtual string ExportProgress() => JsonUtility.ToJson(new UpgradeSave { entries = CaptureEntries() });
    public virtual bool ImportProgress(string json)
    {
        try
        {
            var data = JsonUtility.FromJson<UpgradeSave>(json);
            return data != null && data.version == 1 && RestoreEntries(data.entries);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    [Serializable]
    protected sealed class Entry
    {
        public string id; public int level;
    }
    [Serializable]
    private sealed class UpgradeSave
    {
        public int version = 1; public List<Entry> entries;
    }
}
