using UnityEngine;

/// <summary>Shared pooled impact spawning for all projectile subclasses.</summary>
[RequireComponent(typeof(CClone))]
public sealed class CImpactEmitter : MonoBehaviour
{
    [SerializeField] private CImpactEffect prefab;
    private CClone cloning;
    private void Awake() => cloning = GetComponent<CClone>();
    public void Emit(Vector2 position)
    {
        if (prefab)
        {
            cloning.Create(prefab, position, Quaternion.identity);
        }
    }
}
