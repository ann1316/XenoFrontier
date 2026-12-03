using UnityEngine;
using UnityEngine.UI;

/// <summary>Settings forward restart and speed requests to the single game-flow owner.</summary>
public sealed class SaveHUD : MonoBehaviour
{
    [SerializeField] private SaveManager manager;
    [SerializeField] private GameFlowManager flow;
    [SerializeField] private Button newGameButton, confirmButton, cancelButton, speedButton, exitButton;
    [SerializeField] private GameObject confirmation;
    [SerializeField] private Text status, speedLabel;
    public bool ConfirmationOpen => confirmation && confirmation.activeSelf;
    public Button NewGameButton => newGameButton;
    public Button ConfirmButton => confirmButton;
    public Button CancelButton => cancelButton;

    private void OnEnable()
    {
        manager.Changed += Refresh;
        flow.Changed += Refresh;
        newGameButton.onClick.AddListener(flow.RequestRestart);
        speedButton.onClick.AddListener(flow.CycleSpeed);
        exitButton.onClick.AddListener(flow.RequestExit);
        Refresh();
    }

    private void OnDisable()
    {
        manager.Changed -= Refresh;
        flow.Changed -= Refresh;
        newGameButton.onClick.RemoveListener(flow.RequestRestart);
        speedButton.onClick.RemoveListener(flow.CycleSpeed);
        exitButton.onClick.RemoveListener(flow.RequestExit);
    }

    private void Refresh()
    {
        status.text = manager.Status;
        newGameButton.interactable = flow.IsPlaying && !manager.IsRestoring;
        speedButton.interactable = flow.IsPlaying;
        exitButton.interactable = flow.IsPlaying;
        speedLabel.text = "배속  " + flow.PlaybackSpeed.ToString("0.#") + "배";
    }
}
