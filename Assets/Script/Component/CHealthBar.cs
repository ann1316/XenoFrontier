using UnityEngine;

/// <summary>Shared world-space health fill and optional reveal-on-damage policy.</summary>
[DisallowMultipleComponent]
public sealed class CHealthBar : MonoBehaviour
{
    private Transform fill;
    private bool hideUntilDamage;
    private bool revealed;
    public bool IsVisible => fill && fill.parent.gameObject.activeSelf;

    public void Initialize(Transform target, bool initiallyHidden)
    {
        fill = target;
        hideUntilDamage = initiallyHidden;
        ResetVisibility();
    }

    public void ResetVisibility()
    {
        revealed = !hideUntilDamage;
        if (fill)
        {
            fill.parent.gameObject.SetActive(revealed);
        }
    }

    public void SetHealth(int current, int maximum, bool damaged = false)
    {
        if (!fill)
        {
            return;
        }
        revealed |= damaged;
        fill.parent.gameObject.SetActive(current > 0 && revealed);
        float ratio = Mathf.Clamp01(current / (float)Mathf.Max(1, maximum));
        fill.localScale = new Vector3(ratio, 1f, 1f);
        fill.localPosition = new Vector3((ratio - 1f) * 0.5f, 0f, 0f);
    }
}
