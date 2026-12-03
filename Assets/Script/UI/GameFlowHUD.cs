using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-authored screens; buttons forward intent to the flow manager.</summary>
public sealed class GameFlowHUD : MonoBehaviour
{
    [SerializeField] private GameFlowManager flow;
    [SerializeField] private GameObject titlePanel, travelPanel, defeatPanel, confirmPanel;
    [SerializeField] private Button newGame, continueGame, restart, confirmNewGame, cancelNewGame;
    [SerializeField] private Text message;
    private void Awake()
    {
        newGame.onClick.AddListener(RequestNewGame);
        continueGame.onClick.AddListener(flow.ContinueGame);
        restart.onClick.AddListener(flow.NewGame);
        confirmNewGame.onClick.AddListener(ConfirmNewGame);
        cancelNewGame.onClick.AddListener(CancelNewGame);
    }
    private void OnEnable()
    {
        flow.Changed += Refresh;
        Refresh();
    }
    private void OnDisable() => flow.Changed -= Refresh;
    private void OnDestroy()
    {
        newGame.onClick.RemoveListener(RequestNewGame);
        continueGame.onClick.RemoveListener(flow.ContinueGame);
        restart.onClick.RemoveListener(flow.NewGame);
        confirmNewGame.onClick.RemoveListener(ConfirmNewGame);
        cancelNewGame.onClick.RemoveListener(CancelNewGame);
    }
    private void RequestNewGame()
    {
        if (flow.CanContinue)
            confirmPanel.SetActive(true);
        else
            flow.NewGame();
    }
    private void ConfirmNewGame()
    {
        confirmPanel.SetActive(false);
        flow.NewGame();
    }
    private void CancelNewGame() => confirmPanel.SetActive(false);
    private void Refresh()
    {
        titlePanel.SetActive(!flow.IsBypassed && flow.State == GameFlowState.Title);
        travelPanel.SetActive(!flow.IsBypassed && (flow.State == GameFlowState.Travelling || flow.State == GameFlowState.Loading));
        defeatPanel.SetActive(!flow.IsBypassed && flow.State == GameFlowState.Defeat);
        if (flow.State != GameFlowState.Title)
            confirmPanel.SetActive(false);
        continueGame.interactable = flow.CanContinue;
        message.text = flow.Message;
    }
}
