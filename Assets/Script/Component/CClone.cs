using System;
using UnityEngine;

/// <summary>Shared prefab cloning. Callers remain responsible for gameplay initialization.</summary>
[DisallowMultipleComponent]
public sealed class CClone : MonoBehaviour
{
    /// <summary>
    /// Creates a GameObject or Component prefab at a world-space position and rotation.
    /// No parent is assigned, so the creator's scale cannot distort the new object.
    /// Unity Awake/OnEnable run during creation; call Initialize/Launch after this returns.
    /// </summary>
    public T Create<T>(T prefab, Vector3 position, Quaternion rotation) where T : UnityEngine.Object
    {
        if (!prefab) throw new ArgumentNullException(nameof(prefab), "A prefab must be assigned before cloning.");
        return UnityEngine.Object.Instantiate(prefab, position, rotation);
    }
}
