using SpartaPlanet.World;
using UnityEngine;
using UnityEngine.UI;

public sealed class StageHUD : MonoBehaviour
{
    [SerializeField] private StageManager stages;
    [SerializeField] private Text status;
    [SerializeField] private Button next;
    private void Awake()=>next.onClick.AddListener(stages.NextStage);
    private void OnEnable(){stages.Changed+=Refresh;Refresh();}
    private void OnDisable()=>stages.Changed-=Refresh;
    private void Refresh()
    {
        var layout=stages.Map?stages.Map.Layout:null;
        status.text=stages.LastError!=""?stages.LastError:layout==null?"PREPARING MAP":
            "STAGE "+stages.CurrentStage+"  /  "+layout.Environment.kind.ToString().ToUpper()+
            "\nDIFFICULTY "+stages.CurrentStage+"  /  BEACONS "+layout.Beacons.Count+"  /  SEED "+stages.CurrentSeed;
        next.interactable=!stages.IsTransitioning;
    }
}
