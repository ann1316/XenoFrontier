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
        inventory = owner;
        ItemId = id;
        turret = GetComponent<BaseTurret>();

    }

    private void OnDestroy()
    {
        if (inventory)
            inventory.ReleaseDeployment(ItemId, turret);
    }
}

