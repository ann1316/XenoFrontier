using SpartaPlanet.World;
using UnityEngine;
using UnityEngine.UI;

public sealed class StageHUD : MonoBehaviour
{
    [SerializeField] private StageManager stages;
    [SerializeField] private Text status;
    [SerializeField] private Button next;

    private void Awake() => next.onClick.AddListener(stages.NextPlanet);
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
            status.text = "PREPARING PLANET";
        else
            status.text = "PLANET " + stages.CurrentPlanet + " / " + layout.Environment.kind.ToString().ToUpper()
                + " / STAGE Lv." + stages.StageLevel
                + "\nPOINTS " + stages.StagePoints + " / " + stages.RequiredStagePoints
                + " / MINING x" + stages.MiningMultiplier.ToString("0.00");

        next.interactable = stages.Ready;
        next.GetComponentInChildren<Text>().text = "NEXT PLANET / +" + stages.MutationReward + " MP";
    }
}
