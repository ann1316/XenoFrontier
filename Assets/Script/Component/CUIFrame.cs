using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared, scene-visible 9-slice styling for panels, slots and buttons.</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class CUIFrame : MonoBehaviour
{
    [SerializeField] private UITheme theme;
    [SerializeField] private UIFrameKind style;
    [SerializeField, Min(0.1f)] private float borderScale = 3f;
    [SerializeField] private Color tint = Color.white;
    public UITheme Theme => theme;

    private void OnEnable() => Refresh();
    private void OnValidate() => Refresh();

    public void SetStyle(UIFrameKind value, Color color)
    {
        style = value;
        tint = color;
        Refresh();
    }

    public void Refresh()
    {
        if (!theme)
            return;
        Image image = GetComponent<Image>();
        image.sprite = theme.Frame(style);
        image.type = style == UIFrameKind.Fill ? Image.Type.Filled : Image.Type.Sliced;
        if (style == UIFrameKind.Fill)
        {
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0;
        }
        image.pixelsPerUnitMultiplier = borderScale;
        image.color = tint;
    }
}
