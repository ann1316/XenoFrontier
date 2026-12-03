using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200), DisallowMultipleComponent, RequireComponent(typeof(CClone))]
public sealed class PoolManager : MonoBehaviour
{
    public static PoolManager Instance
    {
        get; private set;
    }
    [SerializeField, Min(1)] private int maxStoredPerPrefab = 128;
    private readonly Dictionary<GameObject, Stack<CPooledObject>> available = new Dictionary<GameObject, Stack<CPooledObject>>();
    private readonly HashSet<CPooledObject> leased = new HashSet<CPooledObject>();
    private CClone cloning;
    public int CreatedCount
    {
        get; private set;
    }
    public int ReusedCount
    {
        get; private set;
    }
    public int ActiveCount => leased.Count;
    public int StoredCount
    {
        get
        {
            int count = 0;
            foreach (var stack in available.Values)
                count += stack.Count;
            return count;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;
    private void Awake()
    {
        if (Instance && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;
        cloning = GetComponent<CClone>();
    }
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        available.Clear();
        leased.Clear();
    }
    public GameObject Rent(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (!available.TryGetValue(prefab, out var stack))
        {
            stack = new Stack<CPooledObject>();
            available.Add(prefab, stack);
        }
        CPooledObject item = null;
        while (stack.Count > 0 && !item)
            item = stack.Pop();
        if (item)
        {
            ReusedCount++;
            item.transform.SetPositionAndRotation(position, rotation);
        }
        else
        {
            item = cloning.CreateRaw(prefab, position, rotation).GetComponent<CPooledObject>();
            CreatedCount++;
        }
        item.Owner = this;
        item.Prefab = prefab;
        item.IsStored = false;
        item.transform.SetParent(transform, true);
        item.transform.localScale = prefab.transform.localScale;
        leased.Add(item);
        item.gameObject.SetActive(true);
        return item.gameObject;
    }
    internal void Forget(CPooledObject item) => leased.Remove(item);
    public void Return(CPooledObject item)
    {
        if (!item || item.Owner != this || item.IsStored)
            return;
        item.IsStored = true;
        leased.Remove(item);
        item.gameObject.SetActive(false);
        if (!available.TryGetValue(item.Prefab, out var stack))
        {
            Destroy(item.gameObject);
            return;
        }
        if (stack.Count >= maxStoredPerPrefab)
        {
            Destroy(item.gameObject);
            return;
        }
        item.transform.SetParent(transform, true);
        stack.Push(item);
    }
}
