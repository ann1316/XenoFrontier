using UnityEngine;

// Shared route progress; physical movement remains the responsibility of CTransform.
[DisallowMultipleComponent]
public sealed class CPathFollower : MonoBehaviour
{
    private Vector2[] points = System.Array.Empty<Vector2>();
    private int index;
    public int Index => index;
    public Vector2[] CaptureRoute() => (Vector2[])points.Clone();
    public bool Complete => index >= points.Length;
    public void SetRoute(Vector2[] route, int start = 0)
    {
        points = route ?? System.Array.Empty<Vector2>();
        index = Mathf.Clamp(start, 0, points.Length);
    }
    public void CopyRemainingTo(CPathFollower child)
    {
        child.SetRoute(points, index);
    }
    public bool TryGetTarget(Vector2 position, out Vector2 target)
    {
        while (index < points.Length && Vector2.Distance(position, points[index]) < .06f)
            index++;
        target = Complete ? position : points[index];
        return !Complete;
    }
}
