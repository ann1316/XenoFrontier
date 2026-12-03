using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-authored screens; buttons forward intent to the flow manager.</summary>
public sealed class GameFlowHUD : MonoBehaviour
{
    [SerializeField] private GameFlowManager flow;
    [SerializeField] private GameObject titlePanel, travelPanel, defeatPanel, confirmPanel;
    [SerializeField] private Button newGame, continueGame, restart, confirmNewGame, cancelNewGame;
    [SerializeField] private Text message;
    [SerializeField] private Text restartWarning, travelQuestion;
    [SerializeField] private GameObject travelConfirmation;
    [SerializeField] private Button movePlanet, deferPlanet;
    [SerializeField] private GameObject exitConfirmation;
    [SerializeField] private Button confirmExit, cancelExit;
    private void Awake()
    {
        newGame.onClick.AddListener(flow.RequestRestart);
        continueGame.onClick.AddListener(flow.ContinueGame);
        restart.onClick.AddListener(flow.NewGame);
        confirmNewGame.onClick.AddListener(flow.NewGame);
        cancelNewGame.onClick.AddListener(flow.CancelRestart);
        movePlanet.onClick.AddListener(flow.ConfirmTravel);
        deferPlanet.onClick.AddListener(flow.DeferTravel);
        confirmExit.onClick.AddListener(flow.ConfirmExit);
        cancelExit.onClick.AddListener(flow.CancelExit);
    }
    private void OnEnable()
    {
        flow.Changed += Refresh;
        Refresh();
    }
    private void OnDisable() => flow.Changed -= Refresh;
    private void OnDestroy()
    {
        newGame.onClick.RemoveListener(flow.RequestRestart);
        continueGame.onClick.RemoveListener(flow.ContinueGame);
        restart.onClick.RemoveListener(flow.NewGame);
        confirmNewGame.onClick.RemoveListener(flow.NewGame);
        cancelNewGame.onClick.RemoveListener(flow.CancelRestart);
        movePlanet.onClick.RemoveListener(flow.ConfirmTravel);
        deferPlanet.onClick.RemoveListener(flow.DeferTravel);
        confirmExit.onClick.RemoveListener(flow.ConfirmExit);
        cancelExit.onClick.RemoveListener(flow.CancelExit);
    }
    private void Refresh()
    {
        bool onTitle = flow.State == GameFlowState.Title;
        bool confirmingFromTitle = flow.State == GameFlowState.RestartConfirmation && flow.RestartFromTitle;
        titlePanel.SetActive(!flow.IsBypassed && (onTitle || confirmingFromTitle));
        travelPanel.SetActive(!flow.IsBypassed && (flow.State == GameFlowState.Travelling || flow.State == GameFlowState.Loading));
        defeatPanel.SetActive(!flow.IsBypassed && flow.State == GameFlowState.Defeat);
        confirmPanel.SetActive(!flow.IsBypassed && flow.State == GameFlowState.RestartConfirmation);
        restartWarning.text = flow.RestartFromTitle ? "기존 진행상황을 전부 초기화 합니다."
            : "모든 진행상황이 초기화됩니다. 게임을 다시 시작할까요?";
        travelConfirmation.SetActive(!flow.IsBypassed && flow.State == GameFlowState.TravelConfirmation);
        exitConfirmation.SetActive(!flow.IsBypassed && flow.State == GameFlowState.ExitConfirmation);
        travelQuestion.text = "발견할 돌연변이 포인트: " + flow.TravelReward.ToString("N0")
            + "\n\n다음 행성으로 이동할까요?";
        newGame.interactable = onTitle;
        continueGame.interactable = onTitle && flow.CanContinue;
        message.text = flow.Message;
    }
}
