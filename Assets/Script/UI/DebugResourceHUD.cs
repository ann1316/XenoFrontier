using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

// Optional development-only view. Production systems never depend on this component.
public sealed class DebugResourceHUD : MonoBehaviour
{
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private GameObject panel;
    [SerializeField] private Button toggle, previous, next, increase, decrease;
    [SerializeField] private InputField amount;
    [SerializeField] private Text selected;
    private int index;
    private void Awake()
    {
        if (!Application.isEditor && !Debug.isDebugBuild)
        {
            gameObject.SetActive(false);
            return;
        }
        toggle.onClick.AddListener(() => panel.SetActive(!panel.activeSelf));
        previous.onClick.AddListener(() => { index = (index + wallet.AccountCount - 1) % wallet.AccountCount; Refresh(); });
        next.onClick.AddListener(() => { index = (index + 1) % wallet.AccountCount; Refresh(); });
        increase.onClick.AddListener(() => Adjust(true));
        decrease.onClick.AddListener(() => Adjust(false));
        panel.SetActive(false);
        Refresh();
    }
    private void OnEnable()
    {
        if (wallet)
            wallet.Changed += OnChanged;
    }
    private void OnDisable()
    {
        if (wallet)
            wallet.Changed -= OnChanged;
    }
    private void OnChanged(CurrencyType type) => Refresh();
    private void Refresh()
    {
        if (wallet && wallet.AccountCount > 0)
        {
            var account = wallet.GetAccount(index);
            selected.text = account.displayName + " : " + account.Balance;
        }
    }
    public void Adjust(bool add)
    {
        if (!wallet || !int.TryParse(amount.text, out int value) || value <= 0)
            return;
        var type = wallet.GetAccount(index).type;
        if (add)
            wallet.TryAdd(type, value);
        else
            wallet.TrySpend(type, Mathf.Min(value, wallet.GetBalance(type)));
    }
}
