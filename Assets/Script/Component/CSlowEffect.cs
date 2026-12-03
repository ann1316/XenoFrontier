using UnityEngine;

// Strongest slow wins; repeated auras refresh a short expiry rather than multiplying speeds.
[DisallowMultipleComponent]
public sealed class CSlowEffect : MonoBehaviour
{
    private float reduction, expiresAt;
    public float Multiplier => Time.time < expiresAt ? 1 - reduction : 1;
    public Vector2 CaptureProgress() => new Vector2(reduction, Mathf.Max(0, expiresAt - Time.time));
    public void RestoreProgress(Vector2 state)
    {
        reduction = Mathf.Clamp(state.x, 0, .9f);
        expiresAt = Time.time + Mathf.Max(0, state.y);
    }
    public void Apply(float amount, float duration)
    {
        if (Time.time >= expiresAt)
            reduction = 0;
        amount = Mathf.Clamp(amount, 0, .9f);
        // A weaker aura must not keep a stronger, expired source alive forever.
        if (amount < reduction)
            return;
        reduction = amount;
        expiresAt = Time.time + Mathf.Max(0, duration);
    }
    public void Clear()
    {
        reduction = expiresAt = 0;
    }
    private void OnDisable() => Clear();
}
