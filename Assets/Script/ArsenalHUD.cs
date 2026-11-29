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
        private int selectedSlot,grade=1;
        private WeaponKind selectedKind;
        private void Awake()
        {
            for(int i=0;i<buildButtons.Length;i++){int index=i;buildButtons[i].onClick.AddListener(()=>construction.BeginBuild(index));}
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
        private void OnEnable(){inventory.Changed+=Refresh;construction.Changed+=Refresh;wallet.Changed+=WalletChanged;Refresh();}
        private void OnDisable(){inventory.Changed-=Refresh;construction.Changed-=Refresh;wallet.Changed-=WalletChanged;}
        private void WalletChanged(CurrencyType type)=>Refresh();
        private bool wasActive=true;
        private void Update(){if(wasActive!=construction.CanAct){wasActive=construction.CanAct;Refresh();}}
        private static void SetText(Button button,string value)=>button.GetComponentInChildren<Text>().text=value;
        private void Refresh()
        {
            bool active=construction.CanAct;
            for(int i=0;i<buildButtons.Length;i++)
            {var plan=construction.Plan(i);SetText(buildButtons[i],plan.kind+"  /  "+plan.cost+" "+plan.currency);buildButtons[i].interactable=active && wallet.CanAfford(plan.currency,plan.cost);}
            var turret=construction.Selected;
            turretLabel.text=turret ? "SELECTED: "+turret.Kind.ToString().ToUpper()+" TURRET" : "CLICK A TURRET TO SELECT";
            for(int i=0;i<slotButtons.Length;i++)
            {
                var slot=turret?turret.Equipment.Get(i):null;
                SetText(slotButtons[i],(selectedSlot==i?"> ":"")+(i+1)+"  "+(slot!=null && slot.equipped ? WeaponInventoryManager.Name(slot.kind)+" G"+slot.grade : "Empty"));
                slotButtons[i].interactable=active && turret;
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
