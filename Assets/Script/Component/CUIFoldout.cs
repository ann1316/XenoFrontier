using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional collapsible controls, with symmetric event subscription.</summary>
[DisallowMultipleComponent]
public sealed class CUIFoldout : MonoBehaviour
{
    [SerializeField] private Button toggle;
    [SerializeField] private GameObject panel;
    private void Awake() => panel.SetActive(false);
    private void OnEnable() => toggle.onClick.AddListener(Toggle);
    private void OnDisable() => toggle.onClick.RemoveListener(Toggle);
    public void Toggle() => panel.SetActive(!panel.activeSelf);
}
