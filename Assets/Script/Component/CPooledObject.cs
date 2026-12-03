using UnityEngine;

// Ownership and return guard shared by every reusable prefab.
[DisallowMultipleComponent]
public sealed class CPooledObject : MonoBehaviour
{
    public PoolManager Owner
    {
        get; internal set;
    }
    public GameObject Prefab
    {
        get; internal set;
    }
    public bool IsStored
    {
        get; internal set;
    }
    private void OnDestroy()
    {
        if (Owner)
            Owner.Forget(this);
    }
    public static void Release(GameObject target)
    {
        if (!target)
            return;
        var pooled = target.GetComponent<CPooledObject>();
        if (pooled && pooled.Owner)
            pooled.Owner.Return(pooled);
        else
        {
            target.SetActive(false);
            Destroy(target);
        }
    }
}
