using UnityEngine;

/// <summary>Shared circular installation footprint for turrets, the base and mining structures.</summary>
[DisallowMultipleComponent]
public sealed class CBuildFootprint : MonoBehaviour
{
    [SerializeField,Min(.05f)] private float radius=.6f;
    public float Radius => radius*Mathf.Max(Mathf.Abs(transform.lossyScale.x),Mathf.Abs(transform.lossyScale.y));
    private void OnDrawGizmosSelected(){Gizmos.color=Color.yellow;Gizmos.DrawWireSphere(transform.position,Radius);}
}
