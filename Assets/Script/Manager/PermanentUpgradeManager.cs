using System;
using System.Collections.Generic;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEngine;

[DefaultExecutionOrder(-50),DisallowMultipleComponent]
public sealed class PermanentUpgradeManager : MonoBehaviour
{
    public static PermanentUpgradeManager Instance {get;private set;}
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private ResearchDefinition[] catalog=Array.Empty<ResearchDefinition>();
    [SerializeField] private string saveKey="SpartaPlanet.Research.v1";
    private readonly Dictionary<string,int> levels=new Dictionary<string,int>();
    private readonly List<ResearchDefinition> valid=new List<ResearchDefinition>();
    private readonly Dictionary<ResearchEffectKind,float> totals=new Dictionary<ResearchEffectKind,float>();
    private bool buying,explosiveEnabled;
    public event Action Changed;
    public IReadOnlyList<ResearchDefinition> Catalog=>valid;
    public bool IsInCatalog(ResearchDefinition item)=>item && valid.Contains(item);
    public int RepeatLevels {get;private set;}
    public bool BaseExplosiveEnabled=>explosiveEnabled && Effect(ResearchEffectKind.BaseExplosive)>0;
    public string LastMessage {get;private set;}="Research survives planet resets.";
    private string SaveKey
    {
        get {
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("SpartaPlanet.Research.Test",false))return saveKey+".Verification";
#endif
            return saveKey;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()=>Instance=null;
    private void Awake()
    {
        if(Instance && Instance!=this){enabled=false;return;}
        Instance=this;if(!wallet)wallet=CurrencyManager.Instance;
        RebuildCatalog();if(!SaveManager.Instance)LoadProgress();
    }
    private void OnEnable(){if(wallet)wallet.Changed+=WalletChanged;}
    private void OnDisable(){if(wallet)wallet.Changed-=WalletChanged;}
    private void OnDestroy(){if(Instance==this)Instance=null;}
    private void OnApplicationPause(bool paused){if(paused)SaveProgress(true);}
    private void OnApplicationQuit()=>SaveProgress(true);
    private void WalletChanged(CurrencyType type)
    {
        if(type!=CurrencyType.ResearchData || buying)return;
        SaveProgress(false);Changed?.Invoke();
    }
    public void RebuildCatalog()
    {
        valid.Clear();var ids=new HashSet<string>();
        foreach(var item in catalog)
        {
            if(!item)continue;
            if(string.IsNullOrWhiteSpace(item.id) || !ids.Add(item.id)){Debug.LogError("Research needs a unique stable ID: "+item.name,item);continue;}
            valid.Add(item);
        }
        Recalculate();Changed?.Invoke();
    }
    public int Level(ResearchDefinition item)
    {
        if(!item || string.IsNullOrWhiteSpace(item.id) || !levels.TryGetValue(item.id,out int level))return 0;
        return item.maxLevel>0?Mathf.Min(level,item.maxLevel):level;
    }
    public float Effect(ResearchEffectKind kind)=>totals.TryGetValue(kind,out float value)?value:0;
    private void Recalculate()
    {
        totals.Clear();long repeat=0;
        foreach(var item in valid)
        {
            int level=Level(item);if(!item.IsUnique)repeat+=level;
            if(item.effects==null)continue;
            foreach(var effect in item.effects)
                totals[effect.kind]=Mathf.Min(1000000,Effect(effect.kind)+Mathf.Max(0,effect.amountPerLevel)*level);
        }
        RepeatLevels=(int)Math.Min(int.MaxValue,repeat);
    }
    public bool CanPurchase(ResearchDefinition item,out string reason)
    {
        reason="";
        if(buying || !wallet || (construction && !construction.CanAct)){reason="Research unavailable.";return false;}
        if(!item || !valid.Contains(item)){reason="Not in research catalog.";return false;}
        int level=Level(item);
        if(level==int.MaxValue || (item.maxLevel>0 && level>=item.maxLevel)){reason="Completed";return false;}
        if(RepeatLevels<item.requiredRepeatLevels){reason="Requires "+item.requiredRepeatLevels+" repeat levels ("+RepeatLevels+")";return false;}
        if(!wallet.CanAfford(CurrencyType.ResearchData,item.Cost(level))){reason="Not enough research points.";return false;}
        return true;
    }
    public bool TryPurchase(ResearchDefinition item)
    {
        if(!CanPurchase(item,out string reason)){LastMessage=reason;Changed?.Invoke();return false;}
        buying=true;
        try
        {
            int level=Level(item);
            if(!wallet.TrySpend(CurrencyType.ResearchData,item.Cost(level)))return false;
            levels[item.id]=level+1;Recalculate();
            LastMessage=item.displayName+" researched. Level "+(level+1);
            SaveProgress(true);
        }
        finally{buying=false;}
        Changed?.Invoke();return true;
    }
    public void ToggleBaseAttack()
    {
        if(Effect(ResearchEffectKind.BaseExplosive)<=0 || (construction && !construction.CanAct))return;
        explosiveEnabled=!explosiveEnabled;SaveProgress(true);Changed?.Invoke();
    }
    // Deleted catalog entries stay in the save, but contribute no effects or unlock levels.
    // Re-adding the same ID restores that research without migrating other entries.
    public string ExportProgress()
    {
        var data=new SaveData{points=wallet?wallet.GetBalance(CurrencyType.ResearchData):0,
            earned=wallet?wallet.GetTotalEarned(CurrencyType.ResearchData):0,explosive=explosiveEnabled};
        foreach(var pair in levels)data.entries.Add(new Entry{id=pair.Key,level=pair.Value});
        return JsonUtility.ToJson(data);
    }
    public bool ImportProgress(string json)
    {
        try
        {
            var data=JsonUtility.FromJson<SaveData>(json);
            if(data==null || data.version!=1 || data.entries==null)return false;
            var restored=new Dictionary<string,int>();
            foreach(var entry in data.entries)if(entry!=null && !string.IsNullOrWhiteSpace(entry.id))restored[entry.id]=Math.Max(0,entry.level);
            levels.Clear();foreach(var entry in restored)levels.Add(entry.Key,entry.Value);
            explosiveEnabled=data.explosive;Recalculate();
            buying=true;try{if(wallet)wallet.RestoreResearch(data.points,data.earned);}finally{buying=false;}
            Changed?.Invoke();return true;
        }
        catch(ArgumentException){return false;}
    }
    public void SaveProgress(bool flush)
    {
        if(Instance!=this || !wallet)return;
        if(SaveManager.Instance){SaveManager.Instance.RequestSave();return;}
        PlayerPrefs.SetString(SaveKey,ExportProgress());if(flush)PlayerPrefs.Save();
    }
    public void ResetAll()
    { levels.Clear();explosiveEnabled=false;Recalculate();LastMessage="Research survives planet resets.";Changed?.Invoke(); }
    public void DeleteLegacySave()=>PlayerPrefs.DeleteKey(SaveKey);
    public void LoadProgress()
    {
        if(PlayerPrefs.HasKey(SaveKey) && !ImportProgress(PlayerPrefs.GetString(SaveKey)))
            Debug.LogWarning("Research save could not be loaded. Existing file was not deleted.",this);
    }
    [Serializable] private sealed class Entry{public string id;public int level;}
    [Serializable] private sealed class SaveData
    {public int version=1;public int points;public long earned;public bool explosive;public List<Entry> entries=new List<Entry>();}
}
