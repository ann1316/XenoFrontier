using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-authored save status and a separate, explicit full-progress reset confirmation.</summary>
public sealed class SaveHUD : MonoBehaviour
{
    [SerializeField] private SaveManager manager;
    [SerializeField] private Button newGameButton, confirmButton, cancelButton;
    [SerializeField] private GameObject confirmation;
    [SerializeField] private Text status;
    public bool ConfirmationOpen => confirmation.activeSelf;
    public Button NewGameButton => newGameButton;
    public Button ConfirmButton => confirmButton;
    public Button CancelButton => cancelButton;
    private void Awake()
    {
        newGameButton.onClick.AddListener(() => confirmation.SetActive(true));
        cancelButton.onClick.AddListener(() => confirmation.SetActive(false));
        confirmButton.onClick.AddListener(() => { if (manager.ResetAllProgress()) confirmation.SetActive(false); });
        confirmation.SetActive(false);
    }
    private void OnEnable()
    {
        if (manager)
            manager.Changed += Refresh;
        Refresh();
    }
    private void OnDisable()
    {
        if (manager)
            manager.Changed -= Refresh;
    }
    private void Refresh()
    {
        if (!manager)
            return;
        status.text = manager.Status;
        newGameButton.interactable = !manager.IsRestoring;
        confirmButton.interactable = !manager.IsRestoring;
    }
}
