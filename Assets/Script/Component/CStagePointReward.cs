using SpartaPlanet.World;
using UnityEngine;

/// <summary>Shared explicit progress reward. Wallet edits and save restoration do not award stage points.</summary>
[DisallowMultipleComponent]
public sealed class CStagePointReward : MonoBehaviour
{
    [SerializeField, Min(0)] private int pointsPerUnit = 1;
    public int PointsPerUnit => pointsPerUnit;

    public void Grant(int units = 1)
    {
        if (units <= 0 || !StageManager.Instance)
            return;
        StageManager.Instance.AddStagePoints((long)pointsPerUnit * units);
    }
}
