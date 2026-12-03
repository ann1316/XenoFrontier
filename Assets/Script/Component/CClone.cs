using System;
using UnityEngine;

/// <summary>Shared prefab cloning. Callers remain responsible for gameplay initialization.</summary>
[DisallowMultipleComponent]
public sealed class CClone : MonoBehaviour
{
    /// <summary>
    /// Creates a GameObject or Component prefab at a world-space position and rotation.
    /// Reusable prefabs are rented from PoolManager; others are cloned directly.
    /// Unity Awake/OnEnable run during creation; call Initialize/Launch after this returns.
    /// </summary>
    public T Create<T>(T prefab, Vector3 position, Quaternion rotation) where T : UnityEngine.Object
    {
        if (!prefab)
            throw new ArgumentNullException(nameof(prefab), "A prefab must be assigned before cloning.");
        GameObject source = prefab as GameObject;
        if (!source && prefab is Component component)
            source = component.gameObject;
        if (source && source.GetComponent<CPooledObject>() && PoolManager.Instance)
        {
            var instance = PoolManager.Instance.Rent(source, position, rotation);
            return (T)(UnityEngine.Object)(prefab is GameObject ? instance : instance.GetComponent(prefab.GetType()));
        }
        return CreateRaw(prefab, position, rotation);
    }
    internal T CreateRaw<T>(T prefab, Vector3 position, Quaternion rotation) where T : UnityEngine.Object
    {
        return UnityEngine.Object.Instantiate(prefab, position, rotation);
    }
}
