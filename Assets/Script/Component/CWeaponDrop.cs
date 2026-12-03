using SpartaPlanet.Combat;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CClone))]
public sealed class CWeaponDrop : MonoBehaviour
{
    [SerializeField, Range(0, 1)] private float chance = .25f;
    [SerializeField] private WeaponPickup pickupPrefab;
    private bool rolled;
    private void OnEnable() => rolled = false;
    public bool Roll()
    {
        if (!isActiveAndEnabled || rolled)
            return false;
        rolled = true;
        if (!pickupPrefab || !WeaponInventoryManager.Instance || chance <= 0 || (chance < 1 && Random.value >= chance))
            return false;
        var pickup = GetComponent<CClone>().Create(pickupPrefab, transform.position, Quaternion.identity);
        pickup.Initialize((WeaponKind)Random.Range(0, 3), 1, WeaponInventoryManager.Instance);
        return true;
    }
}
