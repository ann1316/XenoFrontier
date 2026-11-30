using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Combat
{
    public sealed class ArsenalHUD : MonoBehaviour
    {
        [SerializeField] private TurretConstructionManager construction;
        [SerializeField] private WeaponInventoryManager inventory;
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private Button[] buildButtons;
        [SerializeField] private Button[] slotButtons;
        [SerializeField] private Button[] weaponButtons;
        [SerializeField] private Button previousGrade,nextGrade,equipButton,removeButton,mergeButton;
        [SerializeField] private Text gradeLabel,turretLabel,effectLabel,messageLabel;
        [SerializeField] private Button buildToggle,closeButton,upgradeButton;
        [SerializeField] private GameObject buildPanel;
        [SerializeField] private RectTransform detailPanel;
        [SerializeField] private Text statsLabel;
        private bool buildOpen;
        private BaseTurret shownTurret;
        private int selectedSlot,grade=1;
        private WeaponKind selectedKind;
        public void ResetForStage(){buildOpen=false;selectedSlot=0;grade=1;selectedKind=default;shownTurret=null;Refresh();} private void Awake()
        {
            buildToggle.onClick.AddListener(()=>{buildOpen=!buildOpen;if(buildOpen)construction.Cancel();Refresh();});
            closeButton.onClick.AddListener(()=>construction.Cancel());
            upgradeButton.onClick.AddListener(()=>{
                var turret=construction.Selected;
                bool ok=construction.CanAct && turret && turret.TryUpgrade(wallet);
                construction.Say(ok?"Upgrade complete.":"Cannot upgrade: check resources or level limit.");Refresh();
            });
            for(int i=0;i<buildButtons.Length;i++){int index=i;buildButtons[i].onClick.AddListener(()=>{construction.BeginBuild(index);buildOpen=false;Refresh();});}
            for(int i=0;i<slotButtons.Length;i++){int index=i;slotButtons[i].onClick.AddListener(()=>{selectedSlot=index;Refresh();});}
            for(int i=0;i<weaponButtons.Length;i++){int index=i;weaponButtons[i].onClick.AddListener(()=>{selectedKind=(WeaponKind)index;Refresh();});}
            previousGrade.onClick.AddListener(()=>{grade=Mathf.Max(1,grade-1);Refresh();});
            nextGrade.onClick.AddListener(()=>{grade=Mathf.Min(WeaponInventoryManager.MaxGrade,grade+1);Refresh();});
            equipButton.onClick.AddListener(()=>{
                bool ok=construction.CanAct && construction.Selected && inventory.TryEquip(construction.Selected.Equipment,selectedSlot,selectedKind,grade);
                construction.Say(ok?"Weapon equipped. Effects from all 3 slots add up.":"Cannot equip: check stock and turret type.");Refresh();
            });
            removeButton.onClick.AddListener(()=>{
                if(construction.CanAct && construction.Selected)inventory.TryUnequip(construction.Selected.Equipment,selectedSlot);Refresh();
            });
            mergeButton.onClick.AddListener(()=>{
                if(construction.CanAct && inventory.TryMerge(selectedKind,grade))construction.Say("Merged "+inventory.MergeCount+" weapons into grade "+(grade+1)+".");Refresh();
            });
        }
        private void OnEnable(){inventory.Changed+=Refresh;construction.Changed+=Refresh;wallet.Changed+=WalletChanged;if(PermanentUpgradeManager.Instance)PermanentUpgradeManager.Instance.Changed+=Refresh;Refresh();}
        private void OnDisable(){inventory.Changed-=Refresh;construction.Changed-=Refresh;wallet.Changed-=WalletChanged;if(PermanentUpgradeManager.Instance)PermanentUpgradeManager.Instance.Changed-=Refresh;}
        private void WalletChanged(CurrencyType type)=>Refresh();
        private bool wasActive=true;
        private void Update(){if(wasActive!=construction.CanAct){wasActive=construction.CanAct;Refresh();}}
        private void LateUpdate()
        {
            if(!detailPanel.gameObject.activeSelf || !construction.Selected || !Camera.main)return;
            var canvas=(RectTransform)transform;
            Vector3 screen=Camera.main.WorldToScreenPoint(construction.Selected.transform.position);
            Vector2 local;RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen,null,out local);
            // Place beside the selected turret, switching sides and clamping to the canvas edges.
            float width=detailPanel.rect.width,height=detailPanel.rect.height;
            float x=local.x+48;
            if(x+width>canvas.rect.xMax-12)x=local.x-width-48;
            x=Mathf.Clamp(x,canvas.rect.xMin+12,Mathf.Max(canvas.rect.xMin+12,canvas.rect.xMax-width-12));
            float y=Mathf.Clamp(local.y+height*.5f,canvas.rect.yMin+height+12,canvas.rect.yMax-12);
            detailPanel.localPosition=new Vector3(x,y,0);
        }
        private static void SetText(Button button,string value)=>button.GetComponentInChildren<Text>().text=value;
        private void Refresh()
        {
            bool active=construction.CanAct;
            for(int i=0;i<buildButtons.Length;i++)
            {var plan=construction.Plan(i);bool unlocked=construction.IsPlanUnlocked(i);SetText(buildButtons[i],plan.kind+"  /  "+(unlocked?plan.cost+" "+plan.currency:"RESEARCH LOCKED"));buildButtons[i].interactable=active && unlocked && wallet.CanAfford(plan.currency,plan.cost);}
            var turret=construction.Selected;
            if(shownTurret!=turret){shownTurret=turret;selectedSlot=0;if(turret)buildOpen=false;}
            buildPanel.SetActive(buildOpen);SetText(buildToggle,buildOpen?"BUILD  [-]":"BUILD  [+]");
            detailPanel.gameObject.SetActive(turret && !construction.IsBuilding);
            if(turret){
                statsLabel.text="LEVEL "+turret.Level+"   /   DAMAGE "+turret.Damage+"\nSHOT INTERVAL "+turret.EffectiveInterval.ToString("0.00")+"s";
                SetText(upgradeButton,turret.Level>=turret.MaximumLevel?"MAX LEVEL":"UPGRADE  /  "+turret.UpgradeCost+" Iron  /  DMG "+turret.NextDamage);
                if(turret.Kind==TurretKind.Slow){statsLabel.text="LEVEL "+turret.Level+" / SLOW AURA\nRADIUS "+turret.GetComponent<CSlowAura>().Radius.ToString("0.00");SetText(upgradeButton,turret.Level>=turret.MaximumLevel?"MAX LEVEL":"UPGRADE / "+turret.UpgradeCost+" Iron / RADIUS +0.15");}
            }
            upgradeButton.interactable=active && turret && turret.Level<turret.MaximumLevel && wallet.CanAfford(CurrencyType.Iron,turret.UpgradeCost);
            turretLabel.text=turret ? "SELECTED: "+turret.Kind.ToString().ToUpper()+" TURRET" : "CLICK A TURRET TO SELECT";
            for(int i=0;i<slotButtons.Length;i++)
            {
                var slot=turret?turret.Equipment.Get(i):null;
                SetText(slotButtons[i],(selectedSlot==i?"> ":"")+(i+1)+"  "+(slot!=null && slot.equipped ? WeaponInventoryManager.Name(slot.kind)+" G"+slot.grade : "Empty"));
                slotButtons[i].interactable=active && turret;
                slotButtons[i].image.color=slot!=null && slot.equipped?WeaponInventoryManager.ColorOf(slot.kind)*.7f:new Color(.13f,.21f,.3f);
                var outline=slotButtons[i].GetComponent<Outline>();if(outline)outline.enabled=selectedSlot==i;
            }
            gradeLabel.text="GRADE "+grade+" / "+WeaponInventoryManager.MaxGrade;
            for(int i=0;i<weaponButtons.Length;i++)SetText(weaponButtons[i],(selectedKind==(WeaponKind)i?"> ":"")+WeaponInventoryManager.Name((WeaponKind)i)+"  x"+inventory.Count((WeaponKind)i,grade));
            effectLabel.text=WeaponInventoryManager.Effect(selectedKind,grade)+(selectedKind==WeaponKind.BlastLens?"\nExplosive turrets only":"\nStacks across all three slots");
            equipButton.interactable=active && turret && turret.Equipment.Accepts(selectedKind) && inventory.Count(selectedKind,grade)>0;
            removeButton.interactable=active && turret && turret.Equipment.Get(selectedSlot).equipped;
            mergeButton.interactable=active && inventory.CanMerge(selectedKind,grade);
            SetText(mergeButton,grade==WeaponInventoryManager.MaxGrade ? "MAX GRADE" : "MERGE "+inventory.MergeCount+" -> 1  /  G"+(grade+1));
            previousGrade.interactable=grade>1;nextGrade.interactable=grade<WeaponInventoryManager.MaxGrade;
            messageLabel.text=active?construction.Message:"BASE DESTROYED";
        }
    }
}
