using SpartaPlanet.World;
using UnityEngine;
using UnityEngine.UI;

public sealed class StageHUD : MonoBehaviour
{
    [SerializeField] private StageManager stages;
    [SerializeField] private Text status;
    [SerializeField] private Button next;
    [SerializeField] private Image progress;

    private void Awake() => next.onClick.AddListener(stages.NextPlanet);
    private void OnDestroy() => next.onClick.RemoveListener(stages.NextPlanet);
    private void OnEnable()
    {
        stages.Changed += Refresh;
        Refresh();
    }
    private void OnDisable() => stages.Changed -= Refresh;

    private void Refresh()
    {
        var layout = stages.Map ? stages.Map.Layout : null;
        if (stages.LastError.Length > 0)
            status.text = stages.LastError;
        else if (layout == null)
            status.text = "행성 탐사 준비 중";
        else
            status.text = "행성 " + stages.CurrentPlanet + " · " + layout.Environment.kind.ToString().ToUpper()
                + "   STAGE " + stages.StageLevel
                + "\n" + stages.StagePoints + " / " + stages.RequiredStagePoints;

        if (progress)
            progress.fillAmount = (float)((double)stages.StagePoints / System.Math.Max(1, stages.RequiredStagePoints));

        next.interactable = stages.Ready;
        next.GetComponentInChildren<Text>().text = "행성 이동";
    }
}
