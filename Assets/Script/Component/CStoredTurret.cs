using SpartaPlanet.Combat;
using UnityEngine;

/// <summary>Links any deployed turret subclass back to its persistent inventory identity.</summary>
[DisallowMultipleComponent]
public sealed class CStoredTurret : MonoBehaviour
{
    private TurretInventoryManager inventory;
    private BaseTurret turret;
    public string ItemId
    {
        get; private set;
    }

    public void Bind(TurretInventoryManager owner, string id)
    {
        if (turret)
            turret.LevelChanged -= OnLevelChanged;
        inventory = owner;
        ItemId = id;
        turret = GetComponent<BaseTurret>();
        turret.LevelChanged += OnLevelChanged;
    }

    private void OnLevelChanged(BaseTurret changed)
    {
        if (inventory)
            inventory.RecordLevel(ItemId, changed);
    }

    private void OnDestroy()
    {
        if (turret)
            turret.LevelChanged -= OnLevelChanged;
        if (inventory)
            inventory.ReleaseDeployment(ItemId, turret);
    }
}
