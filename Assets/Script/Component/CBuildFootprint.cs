using UnityEngine;

/// <summary>Shared circular installation footprint for turrets, the base and mining structures.</summary>
[DisallowMultipleComponent]
public sealed class CBuildFootprint : MonoBehaviour
{
    private static readonly System.Collections.Generic.HashSet<CBuildFootprint> active = new System.Collections.Generic.HashSet<CBuildFootprint>();
    public static System.Collections.Generic.IReadOnlyCollection<CBuildFootprint> Active => active;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => active.Clear();
    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);
    [SerializeField, Min(.05f)] private float radius = .6f;
    public float Radius => radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, Radius);
    }
}
