using SpartaPlanet.Research;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchRow : MonoBehaviour
{
    [SerializeField] private ResearchDefinition definition;
    [SerializeField] private Text title, description, status;
    [SerializeField] private Button purchase;
    [SerializeField] private UITheme theme;
    [SerializeField] private Image icon;
    private UpgradeManager manager;

    public ResearchDefinition Definition => definition;
    public Button PurchaseButton => purchase;
    public bool IsPermanent => manager && manager.IsPermanent;

    public void Bind(UpgradeManager owner, ResearchDefinition item)
    {
        manager = owner;
        definition = item;
        purchase.onClick.RemoveListener(Buy);
        purchase.onClick.AddListener(Buy);
        Refresh();
    }

    private void OnDestroy()
    {
        if (purchase)
            purchase.onClick.RemoveListener(Buy);
    }

    private void Buy()
    {
        if (manager)
            manager.TryPurchase(definition);
    }

    public void Refresh()
    {
        if (!manager || !definition)
            return;

        int level = manager.Level(definition);
        bool done = definition.maxLevel > 0 && level >= definition.maxLevel;
        bool available = manager.CanPurchase(definition, out string reason);
        title.text = definition.displayName + "   " + (definition.IsUnique ? "[고유]" : "Lv. " + level);
        description.text = definition.description;
        if (theme && icon)
        {
            icon.sprite = theme.UpgradeIcon(definition);
            icon.color = Color.white;
        }
        GetComponent<CUIFrame>()?.SetStyle(manager.IsPermanent ? UIFrameKind.Violet : UIFrameKind.Slot, Color.white);

        if (done)
            status.text = "완료";
        else if (manager.RepeatLevels < definition.requiredRepeatLevels)
            status.text = reason;
        else
            status.text = manager.IsPermanent ? "영구 유지" : "행성 이동 시 초기화";

        purchase.interactable = available;
        purchase.GetComponentInChildren<Text>().text = done ? "완료"
            : "강화 · " + definition.Cost(level) + (manager.IsPermanent ? " MP" : " 광물");
    }
}
