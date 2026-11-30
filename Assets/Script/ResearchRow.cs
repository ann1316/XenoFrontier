using SpartaPlanet.Research;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchRow : MonoBehaviour
{
    [SerializeField] private ResearchDefinition definition;
    [SerializeField] private Text title,description,status;
    [SerializeField] private Button purchase;
    private PermanentUpgradeManager manager;
    public ResearchDefinition Definition=>definition;
    public Button PurchaseButton=>purchase;
    public void Bind(PermanentUpgradeManager owner,ResearchDefinition item)
    {
        manager=owner;definition=item;purchase.onClick.RemoveListener(Buy);purchase.onClick.AddListener(Buy);Refresh();
    }
    private void Buy(){if(manager)manager.TryPurchase(definition);}
    public void Refresh()
    {
        if(!manager || !definition)return;
        int level=manager.Level(definition);bool done=definition.maxLevel>0 && level>=definition.maxLevel;
        title.text=definition.displayName+"   "+(definition.IsUnique?"[UNIQUE]":"Lv. "+level);
        description.text=definition.description;
        bool available=manager.CanPurchase(definition,out string reason);
        status.text=done?"COMPLETED":manager.RepeatLevels<definition.requiredRepeatLevels?reason:
            "Cost: "+definition.Cost(level)+" RP"+(available?"":"  /  "+reason);
        purchase.interactable=available;purchase.GetComponentInChildren<Text>().text=done?"DONE":"RESEARCH";
    }
}
