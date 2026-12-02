using SpartaPlanet.Research;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchRow : MonoBehaviour
{
    [SerializeField] private ResearchDefinition definition;
    [SerializeField] private Text title, description, status;
    [SerializeField] private Button purchase;
    private UpgradeManager manager;

    public ResearchDefinition Definition => definition;
    public Button PurchaseButton => purchase;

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
        string category = manager.IsPermanent ? "[MUTATION] " : "[RUN] ";
        title.text = category + definition.displayName + "   " + (definition.IsUnique ? "[UNIQUE]" : "Lv. " + level);
        description.text = definition.description;

        if (done)
            status.text = "COMPLETED";
        else if (manager.RepeatLevels < definition.requiredRepeatLevels)
            status.text = reason;
        else
            status.text = "Cost: " + definition.Cost(level) + " " + manager.CurrencyLabel
                + (available ? "" : "  /  " + reason);

        purchase.interactable = available;
        purchase.GetComponentInChildren<Text>().text = done ? "DONE" : "UPGRADE";
    }
}
