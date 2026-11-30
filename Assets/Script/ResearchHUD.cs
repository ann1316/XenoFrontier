using System.Collections.Generic;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent,RequireComponent(typeof(CClone))]
public sealed class ResearchHUD : MonoBehaviour
{
    [SerializeField] private PermanentUpgradeManager manager;
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private DefenseBase station;
    [SerializeField] private BaseTurret baseTurret;
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform content;
    [SerializeField] private ResearchRow rowPrefab;
    [SerializeField] private Text summary,message;
    [SerializeField] private Button close,manageTurret,attackMode;
    private readonly List<ResearchRow> rows=new List<ResearchRow>();
    public bool IsOpen=>panel && panel.activeSelf;
    public IReadOnlyList<ResearchRow> Rows=>rows;
    private void Awake()
    {
        close.onClick.AddListener(Close);
        manageTurret.onClick.AddListener(()=>{Close();construction.Select(baseTurret);});
        attackMode.onClick.AddListener(()=>manager.ToggleBaseAttack());
        RebuildRows();Close();
    }
    private void OnEnable(){manager.Changed+=Refresh;construction.Changed+=OnConstructionChanged;}
    private void OnDisable(){manager.Changed-=Refresh;construction.Changed-=OnConstructionChanged;}
    private void OnConstructionChanged(){if(!construction.CanAct || construction.IsBuilding || construction.Selected)Close();Refresh();}
    public bool TryToggleAt(Vector2 point)
    {
        if(!construction.CanAct || construction.IsBuilding || !station)return false;
        var footprint=station.GetComponent<CBuildFootprint>();float radius=footprint?footprint.Radius:1;
        if(Vector2.Distance(point,station.transform.position)>radius)return false;
        if(IsOpen)Close();else{construction.Cancel();panel.SetActive(true);Refresh();}
        return true;
    }
    public void Close(){if(panel)panel.SetActive(false);}
    private void Update(){if(IsOpen && !construction.CanAct)Close();}
    public void RebuildRows()
    {
        foreach(var old in content.GetComponentsInChildren<ResearchRow>(true)){old.gameObject.SetActive(false);Destroy(old.gameObject);}
        rows.Clear();int index=0;
        foreach(var item in manager.Catalog)
        {
            var row=GetComponent<CClone>().Create(rowPrefab,Vector3.zero,Quaternion.identity);
            row.transform.SetParent(content,false);var rect=(RectTransform)row.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(0,-index*108);
            row.Bind(manager,item);rows.Add(row);index++;
        }
        content.sizeDelta=new Vector2(content.sizeDelta.x,index*108);
    }
    private void Refresh()
    {
        if(!manager)return;
        bool matches=rows.Count==manager.Catalog.Count;
        if(matches)for(int i=0;i<rows.Count;i++)if(rows[i].Definition!=manager.Catalog[i]){matches=false;break;}
        if(!matches)RebuildRows();
        summary.text="RESEARCH  /  "+wallet.GetBalance(CurrencyType.ResearchData)+" RP\nRepeat levels: "+manager.RepeatLevels+"  /  Permanent across planets";
        message.text=manager.LastMessage;
        attackMode.interactable=construction.CanAct && manager.Effect(SpartaPlanet.Research.ResearchEffectKind.BaseExplosive)>0;
        attackMode.GetComponentInChildren<Text>().text="BASE ATTACK: "+(manager.BaseExplosiveEnabled?"EXPLOSIVE":"SINGLE")+" / SWITCH";
        foreach(var row in rows)row.Refresh();
    }
}
